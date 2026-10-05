using System;

/// <summary>Chapter-local checkpoint. Currency is already in the wallet and is never paid again on restore.</summary>
[Serializable]
public sealed class BeachChapterCheckpoint
{
    public int chapter, wave = 1, earnedCoins;
    public bool upgradePending, freeReviveUsed, extraReviveUsed;
    public bool buildRerollUsed;
    public int[] upgrades = new int[6];
    public int level = 1, experience, objectiveDone, objectiveMask, escortStop;
    public float objectiveSeconds, holdSeconds;
    public bool cargoCarried;
    public float defenseHealth;
    public bool Valid
    {
        get
        {
            if (chapter < 1 || chapter > BeachChapterCatalog.ChapterCount || wave < 1 || wave > BeachRunModel.WaveCount
                || upgradePending && wave == BeachRunModel.WaveCount || earnedCoins < 0 || upgrades == null || upgrades.Length != 6
                || level < 1 || level > 15 || experience < 0 || experience >= 25 + (level - 1) * 15 || level == 15 && experience != 0
                || objectiveDone < 0 || objectiveDone > 5 || objectiveMask < 0 || objectiveMask > 31 || escortStop < 0 || escortStop > 5
                || !Finite(objectiveSeconds) || objectiveSeconds < 0 || objectiveSeconds > 86400
                || !Finite(holdSeconds) || holdSeconds < 0 || holdSeconds > 30
                || !Finite(defenseHealth) || defenseHealth < 0 || defenseHealth > 10000) return false;
            int total = 0;
            foreach (int value in upgrades) { if (value < 0 || value > 2) return false; total += value; }
            return total <= wave - 1;
        }
    }
    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    public string Description => "阶段 " + wave + "/" + BeachRunModel.WaveCount
        + (upgradePending ? " 已完成 · 等待选择强化" : " · " + BeachChapterCatalog.Get(chapter).StageTitle(wave))
        + " · Lv." + level;
}
