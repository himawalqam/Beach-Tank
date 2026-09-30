using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>One consumed launch request; no persistent scene objects or duplicate managers.</summary>
public static class BeachSceneFlow
{
    public const string MenuScene = "BeachMainMenu", BattleScene = "SampleScene";
    private static int pendingChapter;
    private static AsyncOperation sceneTransition;
    private static bool IsTransitioning => sceneTransition != null && !sceneTransition.isDone;
    public static int Chapter { get; private set; } = 1;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() { pendingChapter = 0; Chapter = 1; sceneTransition = null; }
    public static bool Consume(out int chapter)
    {
        chapter = pendingChapter; pendingChapter = 0;
        if (chapter < 1 || chapter > BeachChapterCatalog.ChapterCount) return false;
        Chapter = chapter; return true;
    }
    public static AsyncOperation Launch(int chapter)
    {
        if (IsTransitioning || chapter < 1 || chapter > BeachChapterCatalog.ChapterCount) return null;
        Chapter = pendingChapter = chapter;
        Time.timeScale = 1f;
        sceneTransition = SceneManager.LoadSceneAsync(BattleScene, LoadSceneMode.Single);
        return sceneTransition;
    }
    public static void ReturnToHub()
    {
        if (IsTransitioning) return;
        pendingChapter = 0; Time.timeScale = 1f;
        sceneTransition = SceneManager.LoadSceneAsync(MenuScene, LoadSceneMode.Single);
    }
}
