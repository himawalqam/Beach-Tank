using UnityEngine;

public static class BeachRuntimeCapabilities
{
    public static int TestWeapon { get; private set; } = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSelection() => TestWeapon = -1;

    public static bool SelectTestWeapon(int index)
    {
        if (!DeveloperVersion || index < 0 || index >= BeachWeaponCatalog.Count) return false;
        TestWeapon = index;
        return true;
    }

    public static bool DesktopTesting => Application.isEditor || Application.platform == RuntimePlatform.WindowsPlayer;

    public static bool DeveloperVersion
    {
        get
        {
#if UNITY_EDITOR
            return UnityEditor.EditorUserBuildSettings.development;
#else
            return Debug.isDebugBuild;
#endif
        }
    }

    public static int ChapterLimit(bool developer, int unlocked) => developer ? BeachChapterCatalog.ChapterCount : Mathf.Clamp(unlocked, 1, BeachChapterCatalog.ChapterCount);

    public static int SelectableChapter(int unlocked) => ChapterLimit(DeveloperVersion, unlocked);

    public static bool CanRecordCompletion(bool developer, int chapter, int unlocked) => !developer || chapter <= unlocked;
}
