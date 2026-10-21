using UnityEngine;

/// <summary>
/// Long holds escalate through readable environmental pressure, without larger enemy quotas.
/// </summary>
public static class BeachMissionPacing
{
    public static float InstallationSeconds(int chapter) => chapter <= 3 ? 1f : chapter <= 15 ? 1.5f : 2f;

    public static int Band(float elapsed, float duration)
    {
        float progress = Mathf.Clamp01(elapsed / Mathf.Max(1f, duration));
        return progress < 0.4f ? 0 : progress < 0.75f ? 1 : 2;
    }

    public static bool TargetsDepot(int ordinal, int band) => band == 0 ? ordinal % 3 == 0 : band == 1 ? ordinal % 2 == 0 : ordinal % 3 != 2;

    public static float HeatInterval(int chapter, float elapsed, float duration)
    {
        int band = Band(elapsed, duration);
        return chapter <= 3 ? band == 0 ? 14f : band == 1 ? 10f : 7f : band == 0 ? 10f : band == 1 ? 8f : 6f;
    }

    public static float Warning(int chapter, float elapsed, float duration) => chapter <= 3 ? 2.4f - Band(elapsed, duration) * 0.3f : 1.9f;

    public static float HeatDamage(int chapter, float elapsed, float duration) => chapter <= 3 ? 8f + Band(elapsed, duration) * 2f : 14f;

    public static float BarrageInterval(float baseline, float elapsed, float duration) => baseline * (Band(elapsed, duration) == 0 ? 1.4f : Band(elapsed, duration) == 1 ? 1.15f : 1f);
}
