using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;
using UnityEngine.XR.Management;
using XRUsages = UnityEngine.XR.CommonUsages;

// Head and Touch poses share an origin. Recenter places the current eye at the
// neutral chart viewpoint, both when the participant is standing and seated.
public sealed class PeerLabXR : MonoBehaviour
{
    public bool Active { get; private set; }
    public string LinkNotice { get; private set; } = "";
    public Func<Ray, float> HitDistance { get; set; }
    public Action<Vector3> GripBegin, GripMove;
    public Action GripEnd;
    public Ray RightRay { get; private set; }
    public string LastCapturePath { get; private set; }

    Camera eye;
    Action<Ray> select;
    Action<string> command;
    Func<string> snapshot;
    readonly List<XRDisplaySubsystem> displays = new List<XRDisplaySubsystem>();
    bool calibrated, focused = true, tracking, grabbing, capturing, requestedLink;
    Vector3 firstHead, desktopPosition;
    Quaternion fromTracking = Quaternion.identity, desktopRotation;
    Material beamMaterial;
    readonly Hand left = new Hand(XRNode.LeftHand), right = new Hand(XRNode.RightHand);

    sealed class Hand
    {
        public readonly XRNode node;
        public bool trigger, primary, secondary, stick, grip;
        public int direction;
        public float nextRepeat;
        public GameObject root, tip;
        public LineRenderer line;
        public Hand(XRNode node) { this.node = node; }
        public void Release()
        {
            trigger = primary = secondary = stick = grip = false;
            direction = 0;
            if (root) root.SetActive(false);
        }
    }

    public void Initialize(Camera camera, Action<Ray> selectRay, Action<string> issueCommand, Func<string> captureInfo)
    {
        eye = camera; select = selectRay; command = issueCommand; snapshot = captureInfo;
        desktopPosition = eye.transform.position; desktopRotation = eye.transform.rotation;
        string[] args = Environment.GetCommandLineArgs();
        requestedLink = Array.Exists(args, a => a.Equals("--quest-link", StringComparison.OrdinalIgnoreCase));
        if (Application.platform != RuntimePlatform.Android && !requestedLink && !Application.isEditor)
        {
            enabled = false;
            return;
        }
        Application.onBeforeRender += BeforeRender;
        if (requestedLink) StartCoroutine(StartLink());
    }

    IEnumerator StartLink()
    {
        LinkNotice = "Quest Link 연결 중";
        var manager = XRGeneralSettings.Instance ? XRGeneralSettings.Instance.Manager : null;
        if (manager == null) { LinkNotice = "Quest Link 설정 확인 · 마우스로 계속"; yield break; }
        if (!manager.isInitializationComplete)
            yield return manager.InitializeLoader();
        if (manager.activeLoader)
        {
            manager.StartSubsystems();
            yield return new WaitForSecondsRealtime(5);
        }
        if (!Active)
        {
            LinkNotice = "Quest Link 연결 확인 후 재실행 · 마우스로 계속";
            Debug.LogWarning("PeerLab: no running OpenXR display. Keeping desktop view.");
        }
    }

    void Update()
    {
        if (!eye || !focused) return;
        displays.Clear();
        SubsystemManager.GetSubsystems(displays);
        bool running = displays.Exists(d => d.running);
        if (running != Active)
        {
            Active = running;
            if (requestedLink) LinkNotice = running ? "" : "Quest Link 연결 확인 후 재실행 · 마우스로 계속";
            calibrated = false;
            // As with a TrackedPoseDriver, this component supplies the camera pose.
            XRDevice.DisableAutoXRCameraTracking(eye, running);
            if (!running)
            {
                tracking = false;
                ReleaseHands();
                eye.transform.SetPositionAndRotation(desktopPosition, desktopRotation);
            }
        }
        if (!Active) return;
        if (!RefreshHead())
        {
            ReleaseHands();
            return;
        }
        ReadHand(right);
        ReadHand(left);
    }

    void BeforeRender()
    {
        if (Active && focused && eye) RefreshHead();
    }

    bool RefreshHead()
    {
        var device = InputDevices.GetDeviceAtXRNode(XRNode.Head);
        if (!device.isValid || (device.TryGetFeatureValue(XRUsages.isTracked, out var tracked) && !tracked))
            return tracking = false;
        if (!device.TryGetFeatureValue(XRUsages.centerEyePosition, out var pos) &&
            !device.TryGetFeatureValue(XRUsages.devicePosition, out pos)) return tracking = false;
        if (!device.TryGetFeatureValue(XRUsages.centerEyeRotation, out var rot) &&
            !device.TryGetFeatureValue(XRUsages.deviceRotation, out rot)) return tracking = false;
        if (!calibrated)
        {
            firstHead = pos;
            Vector3 forward = rot * Vector3.forward;
            fromTracking = Quaternion.Euler(0, -Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg, 0);
            calibrated = true;
        }
        eye.transform.SetPositionAndRotation(ToWorld(pos), fromTracking * rot);
        return tracking = true;
    }

    Vector3 ToWorld(Vector3 point) => new Vector3(0, 1.55f, 0) + fromTracking * (point - firstHead);

    void ReadHand(Hand hand)
    {
        bool isRight = hand.node == XRNode.RightHand;
        var device = InputDevices.GetDeviceAtXRNode(hand.node);
        if (!device.isValid || (device.TryGetFeatureValue(XRUsages.isTracked, out var tracked) && !tracked))
        {
            if (isRight) EndGrip();
            hand.Release();
            return;
        }
        var controller = isRight ? XRController.rightHand : XRController.leftHand;
        // The OpenXR aim pose differs from the physical grip pose.
        var p = controller?.TryGetChildControl<Vector3Control>("pointerPosition");
        var q = controller?.TryGetChildControl<QuaternionControl>("pointerRotation");
        Vector3 aim;
        Quaternion rot;
        if (p != null && q != null)
        {
            aim = p.ReadValue(); rot = q.ReadValue();
            if (Quaternion.Dot(rot, rot) < .5f) { if (isRight) EndGrip(); hand.Release(); return; }
        }
        else if (device.TryGetFeatureValue(XRUsages.devicePosition, out aim) &&
                 device.TryGetFeatureValue(XRUsages.deviceRotation, out rot)) rot *= Quaternion.Euler(45f, 0, 0);
        else { if (isRight) EndGrip(); hand.Release(); return; }

        Ray ray = new Ray(ToWorld(aim), fromTracking * rot * Vector3.forward);
        if (isRight) RightRay = ray;
        device.TryGetFeatureValue(XRUsages.triggerButton, out var trigger);
        device.TryGetFeatureValue(XRUsages.primaryButton, out var primary);
        device.TryGetFeatureValue(XRUsages.secondaryButton, out var secondary);
        device.TryGetFeatureValue(XRUsages.primary2DAxisClick, out var click);
        device.TryGetFeatureValue(XRUsages.gripButton, out var grip);
        float distance = HitDistance?.Invoke(ray) ?? -1f;
        DrawRay(hand, ray, distance, isRight || trigger || !right.root || !right.root.activeSelf);
        if (trigger && !hand.trigger && !grabbing && distance > 0)
        {
            select?.Invoke(ray);
            device.SendHapticImpulse(0, .18f, .035f);
        }
        if (isRight)
        {
            if (grip && !hand.grip) { grabbing = true; GripBegin?.Invoke(ray.origin); }
            else if (grip && grabbing) GripMove?.Invoke(ray.origin);
            if (!grip && hand.grip) EndGrip();
            if (primary && !hand.primary) command?.Invoke("target");
            if (secondary && !hand.secondary) command?.Invoke("capture");
            device.TryGetFeatureValue(XRUsages.primary2DAxis, out var axis);
            int dir = Mathf.Abs(axis.y) > .55f ? (axis.y > 0 ? 1 : -1) : 0;
            if (dir != 0 && !grabbing && (dir != hand.direction || Time.unscaledTime >= hand.nextRepeat))
            {
                command?.Invoke(dir > 0 ? "radius+" : "radius-");
                hand.nextRepeat = Time.unscaledTime + (dir != hand.direction ? .38f : .12f);
            }
            hand.direction = dir;
        }
        else
        {
            if (primary && !hand.primary) command?.Invoke("prev");
            if (secondary && !hand.secondary) command?.Invoke("next");
            if (click && !hand.stick) { EndGrip(); calibrated = false; RefreshHead(); }
        }
        hand.primary = primary; hand.secondary = secondary; hand.stick = click;
        hand.trigger = trigger; hand.grip = grip;
    }

    void DrawRay(Hand hand, Ray ray, float distance, bool show)
    {
        if (!hand.root)
        {
            hand.root = new GameObject("Touch ray " + hand.node);
            hand.root.transform.SetParent(transform, false);
            hand.line = hand.root.AddComponent<LineRenderer>();
            if (!beamMaterial)
            {
                var shader = Shader.Find("Sprites/Default");
                if (!shader) shader = Shader.Find("Unlit/Color");
                beamMaterial = new Material(shader);
            }
            hand.line.sharedMaterial = beamMaterial;
            hand.line.useWorldSpace = true; hand.line.positionCount = 2;
            hand.line.startWidth = .002f; hand.line.endWidth = .003f;
            hand.tip = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(hand.tip.GetComponent<Collider>());
            hand.tip.transform.SetParent(hand.root.transform, false);
            hand.tip.transform.localScale = Vector3.one * .011f;
            hand.tip.GetComponent<Renderer>().sharedMaterial = beamMaterial;
        }
        hand.root.SetActive(show);
        if (!show) return;
        var color = distance > 0 ? new Color(1,.65f,.16f,1) : new Color(.48f,.67f,.77f,.65f);
        var end = ray.GetPoint(distance > 0 ? distance : 2.8f);
        hand.line.startColor = hand.line.endColor = color;
        hand.line.SetPosition(0, ray.GetPoint(.025f)); hand.line.SetPosition(1, end);
        hand.tip.transform.position = end; hand.tip.SetActive(distance > 0);
    }

    void EndGrip()
    {
        if (grabbing) GripEnd?.Invoke();
        grabbing = false;
    }
    void ReleaseHands() { EndGrip(); left.Release(); right.Release(); }
    void OnApplicationFocus(bool value) { focused = value; if (!value) { tracking = false; ReleaseHands(); } }
    void OnDestroy()
    {
        Application.onBeforeRender -= BeforeRender;
        if (eye && Active) XRDevice.DisableAutoXRCameraTracking(eye, false);
        if (beamMaterial) Destroy(beamMaterial);
    }

    [Serializable]
    sealed class CaptureMetadata
    {
        public string renderSource, utcTime, headset, imageFile;
        public Vector3 headWorldPosition; public Quaternion headWorldRotation;
    }
    public bool SaveCapture()
    {
        if (!Active) return false;
        if (!capturing && tracking && focused) StartCoroutine(CaptureLeftEye());
        return true;
    }
    IEnumerator CaptureLeftEye()
    {
        capturing = true;
        yield return new WaitForEndOfFrame();
        RenderTexture target = null;
        Texture2D pixels = null;
        GameObject cameraObject = null;
        RenderTexture previousRT = RenderTexture.active;
        try
        {
            if (!Active || !focused || !tracking || !eye.stereoEnabled) yield break;
            var state = snapshot?.Invoke() ?? "{}";
            // Derive the final single-eye view and projection from the active XR runtime.
            var view = eye.GetStereoViewMatrix(Camera.StereoscopicEye.Left);
            var projection = eye.GetStereoProjectionMatrix(Camera.StereoscopicEye.Left);
            int width = 1800, height = Mathf.Clamp(Mathf.RoundToInt(width * XRSettings.eyeTextureHeight /
                (float)Mathf.Max(1,XRSettings.eyeTextureWidth)), 1000, 2400);
            cameraObject = new GameObject("Active OpenXR left eye capture");
            var captureCamera = cameraObject.AddComponent<Camera>(); captureCamera.CopyFrom(eye);
            captureCamera.enabled = false;
            captureCamera.stereoTargetEye = StereoTargetEyeMask.None;
            captureCamera.transform.SetPositionAndRotation(eye.transform.position, eye.transform.rotation);
            target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            captureCamera.targetTexture = target;
            captureCamera.worldToCameraMatrix = view; captureCamera.projectionMatrix = projection;
            captureCamera.Render(); RenderTexture.active = target;
            pixels = new Texture2D(width,height,TextureFormat.RGB24,false);
            pixels.ReadPixels(new Rect(0,0,width,height),0,0); pixels.Apply(false);
            string folder = Path.Combine(Application.persistentDataPath,"Captures");
            Directory.CreateDirectory(folder);
            var now = DateTime.UtcNow;
            string stem = Path.Combine(folder, "Quest_" + now.ToString("yyyyMMdd_HHmmss_fff"));
            string png = stem+".png";
            var meta = new CaptureMetadata { renderSource="Active OpenXR left eye, monoscopic render",
                utcTime=now.ToString("O"), headset=InputDevices.GetDeviceAtXRNode(XRNode.Head).name,
                headWorldPosition=eye.transform.position, headWorldRotation=eye.transform.rotation,
                imageFile=Path.GetFileName(png) };
            string header=JsonUtility.ToJson(meta);
            File.WriteAllBytes(png,pixels.EncodeToPNG());
            File.WriteAllText(stem+".json",header.Substring(0,header.Length-1)+",\"scenario\":"+state+"}",new UTF8Encoding(false));
            LastCapturePath = png;
            InputDevices.GetDeviceAtXRNode(XRNode.RightHand).SendHapticImpulse(0, .45f, .15f);
            Debug.Log("PeerLab Quest capture "+png);
        }
        finally
        {
            RenderTexture.active = previousRT;
            if (cameraObject) Destroy(cameraObject);
            if (pixels) Destroy(pixels);
            if (target) RenderTexture.ReleaseTemporary(target);
            capturing = false;
        }
    }
}
