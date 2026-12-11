using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

public static class PeerLabQuestBuild
{
    public const string PackageName = "kr.ac.ajou.wanggane.peerlab";
    public const string Scene = "Assets/PeerLab/PeerLab.unity";

    [MenuItem("Peer Lab/Build Quest Android APK")]
    public static void Build()
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            throw new BuildFailedException("Switch the active build target to Android first.");
        if (!File.Exists(Scene)) throw new BuildFailedException("PeerLab scene is missing.");
        var targets = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>("Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
        var xr = targets ? targets.SettingsForBuildTarget(BuildTargetGroup.Android) : null;
        if (xr == null || !xr.InitManagerOnStart || !xr.Manager.activeLoaders.Any(l => l is OpenXRLoader))
            throw new BuildFailedException("Automatic Android OpenXR loader is missing.");
        var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
        if (!settings || !settings.GetFeature<MetaQuestFeature>().enabled ||
            !settings.GetFeature<OculusTouchControllerProfile>().enabled)
            throw new BuildFailedException("Quest + Touch features are required.");

        PlayerSettings.productName = "Wanggane Peer Lab";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName);
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)32;
        PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)35;
        PlayerSettings.Android.useCustomKeystore = false;
        PlayerSettings.bundleVersion = "1.2.0";
        PlayerSettings.Android.bundleVersionCode = 120;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
        PlayerSettings.colorSpace = ColorSpace.Linear;
        EditorUserBuildSettings.buildAppBundle = false;
        EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
        string destination = Environment.GetEnvironmentVariable("PEERLAB_QUEST_APK");
        if (string.IsNullOrWhiteSpace(destination))
            destination = Path.GetFullPath(Path.Combine(Application.dataPath,"..","Builds","Quest","WangganePeerLab.apk"));
        Directory.CreateDirectory(Path.GetDirectoryName(destination));
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { Scene }, locationPathName = destination,
            target = BuildTarget.Android, options = BuildOptions.None
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException("Peer Lab Quest APK: " + report.summary.result);
        Debug.Log("PEERLAB_QUEST_BUILD_OK " + report.summary.totalSize + " " + destination);
    }
}
