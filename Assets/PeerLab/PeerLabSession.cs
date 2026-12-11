using System;
using System.Collections;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

public sealed class PeerLabSession : MonoBehaviour
{
    public bool Ready => model!=null && visuals!=null && rig!=null;
    public string Error { get; private set; }
    PeerLabModel model;
    PeerLabVisuals visuals;
    PeerLabXR rig;
    Camera cameraForLab;
    string status="";
    bool grabbing, gripHigh, saving;
    Vector3 gripCenter;
    float gripScale,gripStartDistance;
    double gripStartRadius;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        SceneManager.sceneLoaded-=EnteredScene;
        SceneManager.sceneLoaded+=EnteredScene;
    }
    static void EnteredScene(Scene scene,LoadSceneMode mode)
    {
        if(scene.name=="PeerLab" && FindAnyObjectByType<PeerLabSession>()==null)
            new GameObject("점포 비교 실험실").AddComponent<PeerLabSession>();
    }
    IEnumerator Start()
    {
        Application.runInBackground=true;
        cameraForLab=Camera.main;
        if(!cameraForLab){
            var go=new GameObject("PeerLab Camera");go.tag="MainCamera";cameraForLab=go.AddComponent<Camera>();
            go.AddComponent<AudioListener>();
        }
        cameraForLab.nearClipPlane=.035f;
        cameraForLab.farClipPlane=80f;
        cameraForLab.transform.SetPositionAndRotation(new Vector3(0,1.52f,-.65f),Quaternion.identity);
        string path=Application.streamingAssetsPath.TrimEnd('/','\\')+"/osiria-study-demo.json";
        string uri=path.Contains("://")?path:new Uri(Path.GetFullPath(path)).AbsoluteUri;
        using(var request=UnityWebRequest.Get(uri)){
            yield return request.SendWebRequest();
            if(request.result!=UnityWebRequest.Result.Success){
                Error="점포 자료를 불러오지 못했습니다. "+request.error;Debug.LogError(Error);yield break;
            }
            try{model=new PeerLabModel(request.downloadHandler.text.TrimStart('\uFEFF'));}
            catch(Exception ex){Error="점포 자료를 확인해 주세요. "+ex.Message;Debug.LogException(ex);yield break;}
        }
        visuals=gameObject.AddComponent<PeerLabVisuals>();
        visuals.Initialize(cameraForLab,Command);
        rig=gameObject.AddComponent<PeerLabXR>();
        rig.Initialize(cameraForLab,SelectRay,Command,CaptureInfo);
        rig.HitDistance=ray=>visuals.TryHit(ray,out _,out float distance)?distance:-1;
        rig.GripBegin=BeginGrip;
        rig.GripMove=MoveGrip;
        rig.GripEnd=()=>grabbing=false;
        Refresh();
    }
    void OnGUI()
    {
        if(!string.IsNullOrEmpty(Error))GUI.Box(new Rect(24,24,Mathf.Min(740,Screen.width-48),82),Error);
    }
    void SelectRay(Ray ray)
    {
        if(Ready && visuals.TryHit(ray,out string action,out _))Command(action);
    }
    void BeginGrip(Vector3 hand)
    {
        if(!Ready)return;
        gripHigh=model.AdjustingHigh;
        if(!visuals.TryGetBoundary(gripHigh,out gripCenter,out gripScale) || gripScale<.0001f)return;
        gripStartRadius=gripHigh?model.HighRadius:model.Radius;
        gripStartDistance=Vector3.Distance(hand,gripCenter);
        // Permit a remote grab when the hand ray passes through the selected shell;
        // a nearby hand can take hold directly, without a precise ray hit.
        float shell=(float)gripStartRadius*gripScale;
        Ray ray=rig.RightRay;
        Vector3 closest=ray.GetPoint(Mathf.Max(0,Vector3.Dot(gripCenter-ray.origin,ray.direction)));
        if(Mathf.Abs(gripStartDistance-shell)>.12f && Vector3.Distance(closest,gripCenter)>shell+.06f)return;
        grabbing=true;
    }
    void MoveGrip(Vector3 hand)
    {
        if(!grabbing || !Ready)return;
        double radius=gripStartRadius+(Vector3.Distance(hand,gripCenter)-gripStartDistance)/gripScale;
        radius=Math.Round(Math.Max(0,Math.Min(model.RadiusLimit,radius)),2,MidpointRounding.AwayFromZero);
        if(Math.Abs(radius-(gripHigh?model.HighRadius:model.Radius))<.00001)return;
        model.Apply((gripHigh?"high:":"home:")+radius.ToString("F2",CultureInfo.InvariantCulture));Refresh();
    }
    public void Command(string action)
    {
        if(!Ready || string.IsNullOrEmpty(action))return;
        if(action=="capture"){
            if(rig.Active){rig.SaveCapture();return;}
            if(!saving)StartCoroutine(CaptureDesktop());
            return;
        }
        grabbing=false;status="";
        if(model.Apply(action))Refresh();
    }
    void Refresh(){visuals.Render(model.View(status));}
    public string CaptureInfo()=>model==null?"{}":model.CaptureInfo(rig!=null && rig.Active?"OpenXR":"Windows desktop");
    IEnumerator CaptureDesktop()
    {
        saving=true;
        yield return new WaitForEndOfFrame();
        Texture2D image=null;
        try{
            string dir=Path.Combine(Application.persistentDataPath,"PeerLabCaptures");
            Directory.CreateDirectory(dir);
            string stem="Study3_PC_6-5-"+(model.Step+1)+"_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            string basePath=Path.Combine(dir,stem);
            image=ScreenCapture.CaptureScreenshotAsTexture();
            if(!image)throw new IOException("현재 화면을 읽을 수 없습니다.");
            File.WriteAllBytes(basePath+".png",image.EncodeToPNG());
            File.WriteAllText(basePath+".json",CaptureInfo());
            status="캡처 저장 · "+stem;Debug.Log("PeerLab capture: "+basePath+".png");
        }catch(Exception ex){status="캡처 저장 실패 · "+ex.Message;Debug.LogException(ex);}
        finally{if(image)Destroy(image);saving=false;}
        Refresh();
    }
}
