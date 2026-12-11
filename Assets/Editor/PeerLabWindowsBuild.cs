using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class PeerLabWindowsBuild
{
    public const string EntryScene = "Assets/PeerLab/PeerLab.unity";

    [MenuItem("Bubble Ruler/Build Windows peer lab")]
    public static void Build()
    {
        string output = Environment.GetEnvironmentVariable("PEERLAB_WINDOWS_EXE");
        if (string.IsNullOrWhiteSpace(output))
            output = Path.GetFullPath(Path.Combine(Application.dataPath, "../Builds/Windows/WangganePeerLab.exe"));
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        PlayerSettings.productName = "Wanggane PeerLab";
        PlayerSettings.companyName = "Bubble Research";
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1440;
        PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = new[] { EntryScene },
            locationPathName = output,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new Exception("Windows peer lab build " + report.summary.result + ", errors " + report.summary.totalErrors);
        Debug.Log("PeerLab Windows built: " + output);
    }
}
