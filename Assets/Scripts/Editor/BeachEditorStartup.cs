using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// Play Mode starts from the scenes currently open in the Editor.
/// </summary>
[InitializeOnLoad]
public static class BeachEditorStartup
{
    static BeachEditorStartup() => EditorApplication.delayCall += Configure;

    public static void Configure()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        EditorSceneManager.playModeStartScene = null;
    }
}
