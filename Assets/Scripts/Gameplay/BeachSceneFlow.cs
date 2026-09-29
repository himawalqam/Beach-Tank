using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>One consumed launch request; no persistent scene objects or duplicate managers.</summary>
public static class BeachSceneFlow
{
    public const string MenuScene = "BeachMainMenu", BattleScene = "SampleScene";
    private static int pendingChapter;
    public static int Chapter { get; private set; } = 1;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() { pendingChapter = 0; Chapter = 1; }
    public static bool Consume(out int chapter)
    {
        chapter = pendingChapter; pendingChapter = 0;
        if (chapter == 0) return false;
        Chapter = chapter; return true;
    }
    public static AsyncOperation Launch(int chapter)
    {
        Chapter = pendingChapter = Mathf.Clamp(chapter, 1, BeachChapterCatalog.ChapterCount);
        Time.timeScale = 1f;
        return SceneManager.LoadSceneAsync(BattleScene, LoadSceneMode.Single);
    }
    public static void ReturnToHub()
    {
        pendingChapter = 0; Time.timeScale = 1f;
        SceneManager.LoadSceneAsync(MenuScene, LoadSceneMode.Single);
    }
}
