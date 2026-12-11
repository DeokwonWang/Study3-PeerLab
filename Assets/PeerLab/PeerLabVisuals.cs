using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;

/// <summary>One physical chart and world-space dashboard shared by both flat and stereo cameras.</summary>
public sealed partial class PeerLabVisuals : MonoBehaviour
{
    static Color C(string hex) { ColorUtility.TryParseHtmlString("#"+hex,out Color result); return result; }
    static readonly Color Paper=C("F2F5F6"), Dark=C("1F3440"), Muted=C("4C626E"), Edge=C("CED9DE"),
        Green=C("237963"), Blue=C("2A58A0"), Purple=C("80629B"), Rust=C("A66B50"), Pale=C("DDECE8");
    const float BaseScale=.201f;
    const float InitialYaw=-47, InitialPitch=16;
    const string FontPath="PeerLab/NotoSansCJKkr-Regular";
    Camera cam;
    PeerLabXR inputRig;
    bool hudInXR;
    string hudLinkNotice="";
    Action<string> command;
    PeerLabVisualState current;
    Transform chart, fixedHud;
    Shader ink,surface;
    Font font;
    float fontUnit=1,yaw=InitialYaw,pitch=InitialPitch,zoom=1;
    int lastStep=-1;
    readonly Dictionary<string,Material> paints=new Dictionary<string,Material>();
    readonly Dictionary<string,PeerLabVisualPoint> points=new Dictionary<string,PeerLabVisualPoint>();
    readonly Dictionary<string,GameObject> dots=new Dictionary<string,GameObject>();
    readonly List<GameObject> labelRoots=new List<GameObject>();
    readonly Dictionary<string,Transform> shells=new Dictionary<string,Transform>();
    LineRenderer diameter;
    Transform handle;
    string displayedLabels;
    readonly List<Mark> marks=new List<Mark>();
    readonly List<Button> buttons=new List<Button>();
    readonly List<Material> owned=new List<Material>();
    Vector2 startMouse, prevMouse;
    bool pressed, dragging, chartPress;
    float lastAspect=-1;
    static readonly string[] StepNames={"유사 점포","개별 비교","고이익 교집합","범위 변화"};
    sealed class Mark {public Transform holder; public Vector3 offset; public string code;}
    sealed class Button {public Transform transform;public float width,height; public string key;}

    public void Initialize(Camera camera,Action<string> onCommand)
    {
        if(chart!=null)return;
        cam=camera; command=onCommand;
        cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Paper;
        ink=Resources.Load<Shader>("PeerLab/Ink");surface=Resources.Load<Shader>("PeerLab/BubbleSurface");
        font=Resources.Load<Font>(FontPath);
        if(!font)font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        chart=Holder("운영 지표 공간",transform,Vector3.zero);
        fixedHud=Holder("점포 비교 조작판",transform,Vector3.zero);
        var probe=Text("글자 기준","가",fixedHud,new Vector3(0,-12,0),.1f,Dark,TextAnchor.MiddleCenter,-1);
        float height=probe.GetComponent<Renderer>().localBounds.size.y;
        fontUnit=height>.01f?height:.80f;
        Destroy(probe.gameObject);
        SetupAxes();
        PositionChart();
        if(!XRSettings.isDeviceActive)SetDesktopFov();
    }

    public void Render(PeerLabVisualState state)
    {
        if(state==null||state.points==null||chart==null)return;
        current=state;
        if(lastStep!=state.step){lastStep=state.step;zoom=1;yaw=InitialYaw;pitch=InitialPitch;}
        points.Clear();
        foreach(var p in state.points)points[p.code]=p;
        PositionChart();
        RebuildChart();
        BuildHud();
        OrientLabels();
    }

    void PositionChart()
    {
        bool both=current!=null&&current.highEnabled;
        chart.localPosition=both?new Vector3(-.51f,1.40f,2.27f):new Vector3(-.49f,1.43f,2.27f);
        chart.localRotation=Quaternion.Euler(pitch,yaw,0);
        chart.localScale=Vector3.one*(BaseScale*zoom*(both?.80f:1));
    }
    void SetDesktopFov()
    {
        lastAspect=cam.aspect;
        float vertical=Mathf.Max(.73f,1.43f/Mathf.Max(.5f,cam.aspect));
        float z=Mathf.Max(1f,1.94f-cam.transform.position.z);
        cam.fieldOfView=2*Mathf.Atan2(vertical,z)*Mathf.Rad2Deg;
    }
    Transform Holder(string name,Transform parent,Vector3 pos)
    {
        var go=new GameObject(name);
        go.transform.SetParent(parent,false);go.transform.localPosition=pos;
        return go.transform;
    }
    Material Paint(Color c,bool round=false,bool film=false)
    {
        string key=ColorUtility.ToHtmlStringRGB(c)+(film?"f":round?"r":"s");
        if(paints.TryGetValue(key,out var found))return found;
        var m=new Material(film?surface:ink){name="점포 비교 "+key};
        m.color=c;if(!film)m.SetFloat("_Shape",round?1:0);
        paints.Add(key,m);owned.Add(m);return m;
    }
    static void RenderOnly(Renderer r)
    {
        r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
        r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
    }
    GameObject Shape(string name,PrimitiveType kind,Transform parent,Vector3 pos,Vector3 scale,
                     Material m,List<GameObject> tracked=null)
    {
        var go=GameObject.CreatePrimitive(kind);go.name=name;
        go.transform.SetParent(parent,false);go.transform.localPosition=pos;go.transform.localScale=scale;
        var co=go.GetComponent<Collider>();if(co){co.enabled=false;Destroy(co);}
        var r=go.GetComponent<Renderer>();r.sharedMaterial=m;RenderOnly(r);
        tracked?.Add(go);return go;
    }
    Transform Text(string id,string value,Transform parent,Vector3 position,float height,Color color,
                   TextAnchor anchor=TextAnchor.MiddleLeft,float maxWidth=0)
    {
        var t=Holder(id,parent,position);
        var mesh=t.gameObject.AddComponent<TextMesh>();
        mesh.font=font;mesh.fontSize=80;mesh.characterSize=.1f;mesh.anchor=anchor;
        mesh.alignment=anchor==TextAnchor.MiddleCenter?TextAlignment.Center:
            anchor==TextAnchor.MiddleRight?TextAlignment.Right:TextAlignment.Left;
        mesh.color=color;mesh.richText=false;mesh.text=value;
        var r=mesh.GetComponent<MeshRenderer>();r.sharedMaterial=font.material;RenderOnly(r);
        if(maxWidth!=-1){
            float scale=height/fontUnit;
            if(maxWidth>0&&r.localBounds.size.x>0)scale=Mathf.Min(scale,maxWidth/r.localBounds.size.x);
            t.localScale=Vector3.one*scale;
        }
        return t;
    }
    LineRenderer Line(string name,Transform parent,Vector3[] pts,float width,Color c,bool loop=false,List<GameObject> tracked=null)
    {
        var t=Holder(name,parent,Vector3.zero);var r=t.gameObject.AddComponent<LineRenderer>();
        r.useWorldSpace=false;r.alignment=LineAlignment.View;r.loop=loop;r.sharedMaterial=Paint(c);
        // A LineRenderer's view-aligned width is in world units, even on the scaled metric chart.
        r.startWidth=width*.40f;r.endWidth=width*.40f;r.positionCount=pts.Length;r.SetPositions(pts);
        r.numCapVertices=2;r.numCornerVertices=2;RenderOnly(r);tracked?.Add(t.gameObject);return r;
    }
    void SetupAxes()
    {
        Color grid=C("D4DEE2");
        for(int i=-3;i<=3;i++){
            if(i==0)continue;
            Line("바닥 눈금",chart,new[]{new Vector3(i,0,-3),new Vector3(i,0,3)},.006f,grid);
            Line("바닥 눈금",chart,new[]{new Vector3(-3,0,i),new Vector3(3,0,i)},.006f,grid);
        }
        Vector3[] dir={Vector3.right,Vector3.up,Vector3.forward};
        Color[] tones={C("A67661"),C("508579"),C("6685A2")};
        for(int i=0;i<3;i++){
            float length=i==1?2.13f:3.20f;
            Line("지표 축",chart,new[]{Vector3.zero,dir[i]*length},.010f,tones[i]);
            for(int j=0;j<(i==1?6:10);j++)Line("음의 지표 눈금",chart,new[]{dir[i]*(-j*.32f),dir[i]*(-j*.32f-.17f)},.006f,Edge);
        }
    }
    static void ClearObjects(List<GameObject> refs)
    {
        foreach(var o in refs)if(o){o.SetActive(false);Destroy(o);}
        refs.Clear();
    }
    void RebuildChart()
    {
        foreach(var p in current.points){
            if(!dots.TryGetValue(p.code,out GameObject node)){
                node=Shape(p.code,PrimitiveType.Sphere,chart,p.position,Vector3.one,Paint(Dark,true));
                dots.Add(p.code,node);
            }
            node.transform.localPosition=p.position;
            bool home=p.code==current.homeCode;
            bool special=home||p.code==current.selectedCode||p.code==current.pairA||p.code==current.pairB;
            node.transform.localScale=Vector3.one*(home?.202f:special?.160f:.118f);
            node.GetComponent<Renderer>().sharedMaterial=Paint(home?Dark:p.included?Green:Rust,true);
        }
        if(points.TryGetValue(current.homeCode,out var h))Shell(current.homeCode,h.position,current.radius,Green,false);
        if(current.highEnabled&&points.TryGetValue(current.highCode,out var rich))Shell("고이익",rich.position,current.highRadius,Purple,false);
        else HideShell("고이익");
        bool pair=TryPair(out var a,out var b);
        if(pair){
            Vector3 delta=b.position-a.position,mid=(a.position+b.position)*.5f;
            Shell("두 점포",mid,delta.magnitude*.5f,Blue,true);
            if(!diameter)diameter=Line("선택한 두 점의 지름",chart,new[]{a.position,b.position},.030f,Blue);
            diameter.gameObject.SetActive(true);diameter.SetPosition(0,a.position);diameter.SetPosition(1,b.position);
        }else{
            HideShell("두 점포");
            if(diameter)diameter.gameObject.SetActive(false);
        }
        if(!handle)handle=Shape("반경 조절점",PrimitiveType.Cube,chart,
            Vector3.zero,Vector3.one*.087f,Paint(Dark,true)).transform;
        string key=current.homeCode+"|"+current.selectedCode+"|"+current.pairA+"|"+current.pairB+"|"+current.highEnabled;
        if(key==displayedLabels)return;
        displayedLabels=key;
        ClearObjects(labelRoots);marks.Clear();
        AddMark(current.homeCode,new Vector3(.00f,-.20f,0),Dark);
        if(current.highEnabled&&current.homeCode!=current.highCode)AddMark(current.highCode,new Vector3(.03f,.20f,0),Purple);
        if(current.pairA!=current.homeCode&&current.pairA!=current.highCode)AddMark(current.pairA,new Vector3(0,-.17f,0),Blue);
        if(current.pairB!=current.homeCode&&(!current.highEnabled||current.pairB!=current.highCode))
            AddMark(current.pairB,new Vector3(.01f,.19f,0),Blue);
        if(current.selectedCode!=current.homeCode&&current.selectedCode!=current.pairA&&current.selectedCode!=current.pairB&&
           (!current.highEnabled||current.selectedCode!=current.highCode))AddMark(current.selectedCode,new Vector3(0,.20f,0),Dark);
        AxisMark(new Vector3(3.35f,0,0),"X  객단가",C("825846"));
        AxisMark(new Vector3(0,2.27f,0),"Y  영업이익",C("427565"));
        AxisMark(new Vector3(0,0,3.35f),"Z  주문 수",C("4C6C88"));
    }
    bool TryPair(out PeerLabVisualPoint a,out PeerLabVisualPoint b)
    {
        a=null;b=null;
        return current.pairA!=null&&current.pairB!=null&&current.pairA!=current.pairB
            &&points.TryGetValue(current.pairA,out a)&&points.TryGetValue(current.pairB,out b);
    }
    void HideShell(string key)
    {
        if(shells.TryGetValue(key,out var root))root.gameObject.SetActive(false);
    }
    void Shell(string key,Vector3 c,float r,Color tint,bool measure)
    {
        if(r<.002f){HideShell(key);return;}
        if(!shells.TryGetValue(key,out var root)){
            root=Holder(key+" 버블",chart,c);shells.Add(key,root);
            Shape("버블 경계",PrimitiveType.Sphere,root,Vector3.zero,Vector3.one*2,Paint(tint,false,true));
            int rings=measure?2:4;
            for(int j=0;j<rings;j++){
                float lat=j==2?-.48f:j==3?.48f:0;
                float rr=Mathf.Sqrt(1-lat*lat);
                var pts=new Vector3[72];
                for(int i=0;i<pts.Length;i++){
                    float ang=2*Mathf.PI*i/pts.Length,co=Mathf.Cos(ang),si=Mathf.Sin(ang);
                    pts[i]=j==1?new Vector3(co,si,0):new Vector3(rr*co,lat,rr*si);
                }
                Line("버블 격자",root,pts,measure?.009f:.008f,Color.Lerp(Paper,tint,measure?.58f:.45f),true);
            }
        }
        root.gameObject.SetActive(true);root.localPosition=c;root.localScale=Vector3.one*r;
    }
    void AxisMark(Vector3 at,string label,Color c)
    {
        Transform parent=Holder(label,chart,at);
        Text(label,label,parent,Vector3.zero,.197f,c,TextAnchor.MiddleCenter);
        labelRoots.Add(parent.gameObject);marks.Add(new Mark{holder=parent});
    }
    void AddMark(string code,Vector3 offset,Color color)
    {
        if(string.IsNullOrEmpty(code)||!points.TryGetValue(code,out var pt))return;
        if(marks.Exists(v=>v.code==code))return;
        Transform holder=Holder("점포 표식 "+code,chart,pt.position);
        float width=code==current.homeCode?.75f:.57f;
        Shape("표식 바탕",PrimitiveType.Quad,holder,Vector3.zero,new Vector3(width,.215f,1),Paint(Color.white));
        Text(code,code,holder,new Vector3(0,0,-.018f),.208f,color,TextAnchor.MiddleCenter,width*.91f);
        labelRoots.Add(holder.gameObject);marks.Add(new Mark{holder=holder,offset=offset*1.22f,code=code});
    }
    void OrientLabels()
    {
        if(!cam)return;
        foreach(var m in marks){
            if(!m.holder)continue;
            if(m.code!=null&&points.TryGetValue(m.code,out var pt)){
                m.holder.position=chart.TransformPoint(pt.position)+cam.transform.rotation*(m.offset*chart.lossyScale.x);
            }
            m.holder.rotation=cam.transform.rotation;
        }
        if(handle&&TryGetBoundary(current.adjustingHigh,out var c,out float scale)){
            float r=(current.adjustingHigh?current.highRadius:current.radius)*scale;
            handle.position=c+cam.transform.right*r;
            handle.rotation=cam.transform.rotation*Quaternion.Euler(0,0,45);
        }
    }
    public bool TryGetBoundary(bool high,out Vector3 center,out float unitsToWorld)
    {
        center=Vector3.zero;unitsToWorld=chart?chart.lossyScale.x:1;
        if(current==null||high&&!current.highEnabled)return false;
        string id=high?current.highCode:current.homeCode;
        if(id==null||!points.TryGetValue(id,out var p))return false;
        center=chart.TransformPoint(p.position);return true;
    }
    public bool TryHit(Ray ray,out string key) => TryHit(ray,out key,out _);
    public bool TryHit(Ray ray,out string key,out float distance)
    {
        key=null;distance=float.PositiveInfinity;if(current==null)return false;
        Vector3 dir=ray.direction.normalized;
        foreach(Button b in buttons){
            Transform t=b.transform;
            Vector3 local=t.InverseTransformPoint(ray.origin),dv=t.InverseTransformDirection(dir);
            if(Mathf.Abs(dv.z)<.001f)continue;
            float d=-local.z/dv.z;if(d<0||d>distance)continue;
            Vector3 at=local+dv*d;
            if(Mathf.Abs(at.x)<=b.width*.5f&&Mathf.Abs(at.y)<=b.height*.5f){key=b.key;distance=d;}
        }
        if(key!=null)return true;
        float quality=float.MaxValue;
        foreach(var p in current.points){
            Vector3 point=chart.TransformPoint(p.position);
            Vector3 dirTo=point-ray.origin;
            float depth=Vector3.Dot(dirTo,dir);
            if(depth<=0)continue;
            float gap=(ray.origin+dir*depth-point).magnitude;
            float radius=Mathf.Max(.023f,depth*.009f);
            if(gap>radius)continue;
            float rank=gap/Mathf.Max(.1f,depth)+depth*.00005f;
            if(rank<quality){key="pick:"+p.code;distance=depth;quality=rank;}
        }
        return key!=null;
    }
    void Update()
    {
        if(current==null||!cam)return;
        if(!inputRig)inputRig=GetComponent<PeerLabXR>();
        bool inXR=inputRig?inputRig.Active:XRSettings.isDeviceActive;
        string notice=inputRig?inputRig.LinkNotice:"";
        if(inXR!=hudInXR || notice!=hudLinkNotice){
            hudInXR=inXR;hudLinkNotice=notice;pressed=dragging=false;
            BuildHud();
            if(!inXR)SetDesktopFov();
        }
        if(inXR)return;
        if(Mathf.Abs(cam.aspect-lastAspect)>.015f)SetDesktopFov();
        Vector2 mouse=Input.mousePosition;
        if(Input.GetMouseButtonDown(0)){
            startMouse=prevMouse=mouse;pressed=true;dragging=false;
            chartPress=!TryHit(cam.ScreenPointToRay(mouse),out var k)||k.StartsWith("pick:",StringComparison.Ordinal);
        }
        if(pressed&&Input.GetMouseButton(0)&&chartPress){
            if((mouse-startMouse).sqrMagnitude>24)dragging=true;
            if(dragging){
                Vector2 d=mouse-prevMouse;
                yaw-=d.x*.22f;pitch=Mathf.Clamp(pitch+d.y*.18f,-68,68);
                PositionChart();
            }
            prevMouse=mouse;
        }
        if(pressed&&Input.GetMouseButtonUp(0)){
            pressed=false;
            if(!dragging&&TryHit(cam.ScreenPointToRay(mouse),out string k))command?.Invoke(k);
        }
        float wheel=Input.mouseScrollDelta.y;
        if(Mathf.Abs(wheel)>.001f){zoom=Mathf.Clamp(zoom*Mathf.Pow(1.10f,wheel),.60f,1.75f);PositionChart();}
    }
    void LateUpdate(){if(current!=null)OrientLabels();}
    void OnDestroy(){foreach(var m in owned)if(m)Destroy(m);}
}
