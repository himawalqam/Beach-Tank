using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>Editor entry matches the build: one menu scene, followed by an explicit chapter launch.</summary>
[InitializeOnLoad]
public static class BeachEditorStartup
{
    static BeachEditorStartup() => EditorApplication.delayCall += Configure;
    public static void Configure()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var menu = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/BeachMainMenu.unity");
        if (menu != null) EditorSceneManager.playModeStartScene = menu;
    }
}
