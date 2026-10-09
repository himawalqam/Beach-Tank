using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>Development Build opens the roster and chapters; release preserves normal progression.</summary>
public static class BeachAndroidBuild
{
    public static BuildReport LastReport { get; private set; }
    private const string DeveloperMenu = "Tools/Beach Game/Android/Developer Version";
    [MenuItem(DeveloperMenu)]
    public static void ToggleDeveloper() => EditorUserBuildSettings.development = !EditorUserBuildSettings.development;
    [MenuItem(DeveloperMenu, true)]
    public static bool DeveloperChecked() { Menu.SetChecked(DeveloperMenu, EditorUserBuildSettings.development); return !EditorApplication.isPlayingOrWillChangePlaymode; }
    [MenuItem("Tools/Beach Game/Android/Configure APK")]
    public static void ConfigureAPK()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only.");
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android)) throw new InvalidOperationException("Android Build Support is missing.");
        string id = PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android);
        if (id.Contains("unity.template")) PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.beach.operations");
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
        PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)34;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        EditorUserBuildSettings.buildAppBundle = false;
        AssetDatabase.SaveAssets();
    }
    [MenuItem("Tools/Beach Game/Android/Build APK")]
    public static void BuildMenu()
    {
        string path = EditorUtility.SaveFilePanel("Build Android APK", Path.GetFullPath("Builds/Android"),
            EditorUserBuildSettings.development ? "海岸行动-开发者测试版" : "海岸行动-正式版", "apk");
        if (!string.IsNullOrEmpty(path)) Debug.Log(Build(path, EditorUserBuildSettings.development));
    }
    public static string Build(string path, bool developer)
    {
        ConfigureAPK(); EditorUserBuildSettings.development = developer;
        if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android)) throw new InvalidOperationException("Android target switch failed.");
        string output = Path.GetFullPath(path); if (output.StartsWith(Application.dataPath, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Build outside Assets.");
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { BeachHubSetup.HubPath, "Assets/Scenes/SampleScene.unity" },
            locationPathName = output, target = BuildTarget.Android, options = developer ? BuildOptions.Development : BuildOptions.None });
        LastReport = report;
        if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("APK build failed: " + report.summary.totalErrors + " errors");
        return output + " · " + report.summary.totalSize + " bytes · " + (developer ? "Developer, all weapons, characters and chapters" : "Release, crystal unlocks and sequential chapters");
    }
}
