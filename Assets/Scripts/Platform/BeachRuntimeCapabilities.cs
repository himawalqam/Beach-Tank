using UnityEngine;

public static class BeachRuntimeCapabilities
{
    public static bool DesktopTesting => Application.isEditor || Application.platform == RuntimePlatform.WindowsPlayer;
    public static int SelectableChapter(int unlocked) => DesktopTesting ? BeachChapterCatalog.ChapterCount : Mathf.Clamp(unlocked, 1, BeachChapterCatalog.ChapterCount);
}
