using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One consumed launch request; no persistent scene objects or duplicate managers.
/// </summary>
public static class BeachSceneFlow
{
    public const string MenuScene = "BeachMainMenu";
    public const string BattleScene = "SampleScene";
    public const string KingdomScene = "KingdomBattle";

    public static string BattleSceneFor(int chapter) => chapter >= 13 ? KingdomScene : BattleScene;

    private static int pendingChapter;
    private static bool pendingResume;
    private static bool pendingTacticalPrototype;
    private static BeachShopTrialSpec pendingPractice;

    public static BeachShopTrialSpec Practice { get; private set; }

    private static AsyncOperation sceneTransition;

    private static bool IsTransitioning => sceneTransition != null && !sceneTransition.isDone;

    public static int Chapter { get; private set; } = 1;
    public static bool TacticalPrototype { get; private set; }

    public static bool ResumeRequested => pendingResume;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        pendingChapter = 0;
        pendingResume = pendingTacticalPrototype = TacticalPrototype = false;
        Chapter = 1;
        sceneTransition = null;
        Practice = pendingPractice = null;
    }

    public static bool Consume(out int chapter)
    {
        bool resume;
        return Consume(out chapter, out resume);
    }

    public static bool Consume(out int chapter, out bool resume)
    {
        resume = pendingResume;
        pendingResume = false;
        chapter = pendingChapter;
        pendingChapter = 0;
        TacticalPrototype = pendingTacticalPrototype;
        pendingTacticalPrototype = false;
        Practice = pendingPractice;
        pendingPractice = null;
        if (chapter < 1 || chapter > BeachChapterCatalog.ChapterCount) return false;
        Chapter = chapter;
        return true;
    }

    public static AsyncOperation Launch(int chapter, bool deferActivation = false, bool resume = false, bool tacticalPrototype = false)
    {
        if (IsTransitioning || chapter < 1 || chapter > BeachChapterCatalog.ChapterCount) return null;
        Chapter = pendingChapter = chapter;
        pendingResume = false;
        pendingTacticalPrototype = tacticalPrototype;
        pendingPractice = null;
        Time.timeScale = 1f;
        sceneTransition = SceneManager.LoadSceneAsync(BattleSceneFor(chapter), LoadSceneMode.Single);
        sceneTransition.allowSceneActivation = !deferActivation;
        return sceneTransition;
    }

    public static AsyncOperation ReturnToHub(bool deferActivation = false)
    {
        if (IsTransitioning) return null;
        pendingChapter = 0;
        pendingResume = pendingTacticalPrototype = TacticalPrototype = false;
        Time.timeScale = 1f;
        Practice = pendingPractice = null;
        sceneTransition = SceneManager.LoadSceneAsync(MenuScene, LoadSceneMode.Single);
        sceneTransition.allowSceneActivation = !deferActivation;
        return sceneTransition;
    }

    public static AsyncOperation LaunchPractice(BeachShopTrialSpec spec)
    {
        if (spec == null) return null;
        var operation = Launch(1);
        if (operation != null)
        {
            pendingPractice = spec;
        }

        return operation;
    }
}
