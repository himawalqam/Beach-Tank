using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Development Build opens the roster and chapters; release preserves normal progression.
/// </summary>
public static class BeachAndroidBuild
{
    public static BuildReport LastReport { get; private set; }

    private const string DeveloperMenu = "Tools/Beach Game/Android/Developer Version";

    [MenuItem(DeveloperMenu)]
    public static void ToggleDeveloper() => EditorUserBuildSettings.development = !EditorUserBuildSettings.development;

    [MenuItem(DeveloperMenu, true)]
    public static bool DeveloperChecked()
    {
        Menu.SetChecked(DeveloperMenu, EditorUserBuildSettings.development);
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    [MenuItem("Tools/Beach Game/Android/Configure APK")]
    public static void ConfigureAPK()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || BuildPipeline.isBuildingPlayer)
        {
            throw new InvalidOperationException("Wait for an idle Editor in Edit Mode.");
        }

        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
        {
            throw new InvalidOperationException("Android Build Support is missing.");
        }

        string id = PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android);
        if (id.Contains("unity.template"))
        {
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.beach.operations");
        }

        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
        PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)34;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.Android.autoRotationBehavior = AndroidAutoRotationBehavior.Sensor;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        EditorUserBuildSettings.buildAppBundle = false;
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Tools/Beach Game/Android/Build APK")]
    public static void BuildMenu() => SelectBuild("apk", false);

    [MenuItem("Tools/Beach Game/Android/Build ARM64 APK (Smaller)")]
    public static void BuildArm64Menu() => SelectBuild("apk", true);

    [MenuItem("Tools/Beach Game/Android/Build AAB")]
    public static void BuildBundleMenu() => SelectBuild("aab", false);

    private static void SelectBuild(string extension, bool arm64Only)
    {
        string name = EditorUserBuildSettings.development ? "海岸行动-开发者测试版" : "海岸行动-正式版";
        string path = EditorUtility.SaveFilePanel(
            "Build Android " + extension.ToUpperInvariant(),
            Path.GetFullPath("Builds/Android"),
            name + (arm64Only ? "-ARM64" : ""),
            extension
        );
        if (!string.IsNullOrEmpty(path))
        {
            Debug.Log(Build(path, EditorUserBuildSettings.development, arm64Only));
        }
    }

    public static string[] GetBuildScenes()
    {
        string[] scenes = { BeachEditorAssets.HubScene, "Assets/Scenes/SampleScene.unity", BeachEditorAssets.KingdomScene };
        foreach (string scene in scenes)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scene) == null)
            {
                throw new InvalidOperationException("Missing required build scene: " + scene);
            }
        }

        return scenes;
    }

    public static string Build(string path, bool developer, bool arm64Only = false)
    {
        string output = Path.GetFullPath(path);
        string assets = Path.GetFullPath(Application.dataPath) + Path.DirectorySeparatorChar;
        if (output.StartsWith(assets, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Build outside Assets.");
        }

        bool bundle = string.Equals(Path.GetExtension(output), ".aab", StringComparison.OrdinalIgnoreCase);
        if (!bundle && !string.Equals(Path.GetExtension(output), ".apk", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Choose an APK or AAB output file.");
        }

        string[] scenes = GetBuildScenes();
        ConfigureAPK();
        EditorUserBuildSettings.development = developer;
        if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
        {
            throw new InvalidOperationException("Android target switch failed.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(output));
        AndroidArchitecture architectures = PlayerSettings.Android.targetArchitectures;
        BuildReport report;
        try
        {
            if (arm64Only)
            {
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            }

            EditorUserBuildSettings.buildAppBundle = bundle;
            BuildOptions options = BuildOptions.DetailedBuildReport | BuildOptions.CompressWithLz4HC;
            if (developer)
            {
                options |= BuildOptions.Development;
            }

            report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = scenes, locationPathName = output, target = BuildTarget.Android, options = options });
            LastReport = report;
            SaveSizeReport(report, output, scenes, PlayerSettings.Android.targetArchitectures);
        }
        finally
        {
            PlayerSettings.Android.targetArchitectures = architectures;
            EditorUserBuildSettings.buildAppBundle = false;
        }

        if (report.summary.result != BuildResult.Succeeded)
        {
            throw new InvalidOperationException("APK build failed: " + report.summary.totalErrors + " errors");
        }

        return output + " · " + new FileInfo(output).Length + " bytes · " + (developer ? "Developer, all weapons, characters and chapters" : "Release, crystal unlocks and sequential chapters") + " · size report: " + output + ".build-report";
    }

    private static void SaveSizeReport(BuildReport report, string output, string[] scenes, AndroidArchitecture architectures)
    {
        string folder = output + ".build-report";
        Directory.CreateDirectory(folder);
        var summary = new StringBuilder();
        summary.AppendLine("Result: " + report.summary.result);
        summary.AppendLine("Output bytes: " + (File.Exists(output) ? new FileInfo(output).Length : 0));
        summary.AppendLine("BuildReport bytes (includes build files): " + report.summary.totalSize);
        summary.AppendLine("Architectures: " + architectures);
        summary.AppendLine("Options: " + report.summary.options);
        summary.AppendLine("Errors: " + report.summary.totalErrors + "; warnings: " + report.summary.totalWarnings);
        summary.AppendLine("Scenes:\n" + string.Join("\n", scenes));
        File.WriteAllText(Path.Combine(folder, "Summary.txt"), summary.ToString());
        var assets = report.packedAssets.SelectMany(pack => pack.contents).GroupBy(asset => asset.sourceAssetPath).Select(group => new { Path = group.Key, Bytes = group.Sum(asset => (long)asset.packedSize) }).OrderByDescending(asset => asset.Bytes);
        File.WriteAllLines(
            Path.Combine(folder, "PackedAssets.tsv"),
            new[] { "Bytes\tAsset" }.Concat(assets.Select(asset => asset.Bytes + "\t" + asset.Path))
        );
    }
}
