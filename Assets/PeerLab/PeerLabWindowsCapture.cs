#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

// Drives the same scene commands as the interactive controls. Screenshots are real final frames.
public sealed class PeerLabWindowsCapture : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }
    static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        Debug.Log("PeerLab Windows scene: " + scene.path + " " + scene.name);
        if (scene.name == "PeerLab" && FindAnyObjectByType<PeerLabWindowsCapture>() == null)
            new GameObject("Peer lab Windows capture").AddComponent<PeerLabWindowsCapture>();
    }

    PeerLabSession session;
    IEnumerator Start()
    {
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-peerlabCaptureFolder");
        if (i >= 0) Debug.Log("PEERLAB_WINDOWS_SCENE_OPEN");
        float deadline = Time.realtimeSinceStartup + 40;
        while (session == null || !session.Ready) {
            session = FindFirstObjectByType<PeerLabSession>();
            if (Time.realtimeSinceStartup > deadline) {
                Debug.LogError("Timed out waiting for the peer lab data.");
                if (i >= 0) Application.Quit(3);
                yield break;
            }
            yield return null;
        }
        if (i < 0) yield break;
        if (i + 1 >= args.Length) { Debug.LogError("Missing capture folder."); Application.Quit(4); yield break; }
        string folder = Path.GetFullPath(args[i+1]);
        Directory.CreateDirectory(folder);
        Debug.Log("PEERLAB_WINDOWS_CAPTURE_STARTED " + folder);
        string[][] actions = {
            new[] {"figure82"}, new[] {"step:0"}, new[] {"step:1"}, new[] {"step:2"},
            new[] {"high:2.70"}, new[] {"step:3"}, new[] {"step:1","pick:왕가네","pick:S17"}
        };
        string[] files = { "figure_21_windows", "6-5-1_home", "6-5-2_pair_S11", "6-5-3_overlap_empty", "6-5-3_overlap_four", "6-5-4_radius_141", "6-5-2_pair_S17" };
        for (int n = 0; n < actions.Length; n++) {
            foreach (string command in actions[n]) session.Command(command);
            yield return null;
            yield return new WaitForSecondsRealtime(.45f);
            string stem = Path.Combine(folder, files[n]);
            RenderCamera(Camera.main, stem + ".png");
            File.WriteAllText(stem + ".json", session.CaptureInfo(), new UTF8Encoding(false));
        }
        if (Array.IndexOf(args, "-peerlabCheckInput") >= 0 && !CheckInputPaths()) {
            Application.Quit(6); yield break;
        }
        Debug.Log("PEERLAB_WINDOWS_CAPTURE_OK");
        Application.Quit(0);
    }

    // The chart, labels and controls all live in the native scene. Render that same camera
    // to a fixed-size target so output does not depend on desktop DPI, focus or minimisation.
    static void RenderCamera(Camera camera, string path)
    {
        const int width = 1800, height = 1125;
        var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4);
        var previousTarget = camera.targetTexture;
        var previousActive = RenderTexture.active;
        var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
        try {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(path, pixels.EncodeToPNG());
        } finally {
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(target);
            Destroy(pixels);
        }
    }

    [Serializable] sealed class InputState { public double homeRadius, pairDistance; public string selected, pairA, pairB; }

    // A projected point is sent through the same camera and hit test used for a mouse click.
    // Keeping this opt-in makes it possible to repeat the input checks on a packaged player.
    bool PressAt(Transform target, string expected)
    {
        if (!target) { Debug.LogError("Missing interaction target " + expected); return false; }
        var camera = Camera.main;
        Vector3 screen = camera.WorldToScreenPoint(target.position);
        if (screen.z <= 0 || !camera.pixelRect.Contains((Vector2)screen)) {
            Debug.LogError("Off-screen interaction target " + expected); return false;
        }
        Ray ray = camera.ScreenPointToRay(screen);
        var visuals = session.GetComponent<PeerLabVisuals>();
        if (!visuals.TryHit(ray, out string action, out float distance) || action != expected) {
            Debug.LogError("Expected " + expected + ", hit " + action); return false;
        }
        session.Command(action);
        Debug.Log("PEERLAB_INPUT_HIT " + expected + " at " + screen + ", distance " + distance);
        return true;
    }

    bool CheckInputPaths()
    {
        session.Command("step:1");
        var dashboard = session.transform.Find("점포 비교 조작판");
        var chart = session.transform.Find("운영 지표 공간");
        InputState Snapshot() => JsonUtility.FromJson<InputState>(session.CaptureInfo());
        if (!dashboard || !chart) return false;
        double before = Snapshot().homeRadius;
        if (!PressAt(dashboard.Find("버튼 radius+ 대상"), "radius+") || Snapshot().homeRadius <= before) return false;
        if (!PressAt(chart.Find("S11"), "pick:S11") || Snapshot().selected != "S11") return false;
        if (!PressAt(dashboard.Find("버튼 pick:왕가네 대상"), "pick:왕가네") || Snapshot().selected != "왕가네") return false;
        if (!PressAt(chart.Find("S17"), "pick:S17")) return false;
        InputState pair = Snapshot();
        if (pair.selected != "S17" || pair.pairA != "왕가네" || pair.pairB != "S17" || pair.pairDistance <= 0) return false;
        Debug.Log("PEERLAB_INPUT_OK radius " + before + " -> " + pair.homeRadius + ", pair distance " + pair.pairDistance);
        return true;
    }

    void Update()
    {
        if (session == null || !session.Ready) return;
        if (Input.GetKeyDown(KeyCode.F12)) session.Command("capture");
    }
}
#endif
