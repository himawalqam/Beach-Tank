using System;

/// <summary>Chapter-local checkpoint. Currency is already in the wallet and is never paid again on restore.</summary>
[Serializable]
public sealed class BeachChapterCheckpoint
{
    public int chapter, wave = 1, earnedCoins;
    public bool upgradePending, freeReviveUsed, extraReviveUsed;
    public bool buildRerollUsed;
    public int buildMask, pendingLevelBuilds;
    public bool midWaveBuild;
    public int[] buildChoices;
    public int[] upgrades = new int[6];
    public int level = 1, experience, objectiveDone, objectiveMask, escortStop;
    public float objectiveSeconds, holdSeconds;
    public bool cargoCarried;
    public float defenseHealth;
    public int operationVersion, operationStageId, operationCampaign, operationNodes, operationInterceptions, operationFlags;
    public float operationIntegrity, operationBossHealth;
    public bool Valid
    {
        get
        {
            if (chapter < 1 || chapter > BeachChapterCatalog.ChapterCount || wave < 1 || wave > BeachRunModel.WaveCount
                || upgradePending && !midWaveBuild && wave == BeachRunModel.WaveCount || earnedCoins < 0 || upgrades == null || upgrades.Length != 6
                || midWaveBuild && !upgradePending || buildMask < 0 || buildMask > BeachBuildState.ValidMask || pendingLevelBuilds < 0 || pendingLevelBuilds > 5
                || level < 1 || level > 15 || experience < 0 || experience >= 25 + (level - 1) * 15 || level == 15 && experience != 0
                || objectiveDone < 0 || objectiveDone > 5 || objectiveMask < 0 || objectiveMask > 31 || escortStop < 0 || escortStop > 5
                || !Finite(objectiveSeconds) || objectiveSeconds < 0 || objectiveSeconds > 86400
                || !Finite(holdSeconds) || holdSeconds < 0 || holdSeconds > 30
                || !Finite(defenseHealth) || defenseHealth < 0 || defenseHealth > 10000
                || operationVersion < 0 || operationVersion > 2 || operationCampaign < 0 || operationCampaign > 31 || operationNodes < 0 || operationNodes > 3
                || operationInterceptions < 0 || operationInterceptions > 2 || operationFlags < 0 || operationFlags > 31
                || !Finite(operationIntegrity) || operationIntegrity < 0 || operationIntegrity > 100
                || !Finite(operationBossHealth) || operationBossHealth < 0 || operationBossHealth > 10000
                || operationVersion > 0 && operationStageId != chapter * 10 + wave) return false;
            int total = 0;
            var build = new BeachBuildState(); build.Reset(buildMask); if (build.Count > BeachBuildState.MaxPicks) return false;
            if (buildChoices != null && buildChoices.Length > 0)
            {
                if (buildChoices.Length != 3) return false;
                int seen = 0;
                foreach (int card in buildChoices) { if (card < 0 || card >= BeachBuildState.CardCount || (seen & (1 << card)) != 0 || (buildMask & (1 << card)) != 0) return false; seen |= 1 << card; }
            }
            foreach (int value in upgrades) { if (value < 0 || value > 2) return false; total += value; }
            return total <= wave - 1;
        }
    }
    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    public static BeachChapterCheckpoint MigrateOperation(BeachChapterCheckpoint previous)
    {
        if (previous == null || previous.operationVersion != 1 || BeachStageCatalog.Get(previous.chapter, previous.wave).Operation == BeachOperationKind.None) return previous;
        // A paid, completed short stage resumes the NEXT stage. A live old stage restarts itself.
        // Wallet / earned totals / characters / ad limits belong to their existing owners and are untouched.
        var migrated = UnityEngine.JsonUtility.FromJson<BeachChapterCheckpoint>(UnityEngine.JsonUtility.ToJson(previous));
        if (migrated.upgradePending && !migrated.midWaveBuild) migrated.wave = Math.Min(BeachRunModel.WaveCount, migrated.wave + 1);
        migrated.upgradePending = migrated.midWaveBuild = false; migrated.buildChoices = null;
        migrated.operationVersion = 0; migrated.operationStageId = migrated.chapter * 10 + migrated.wave;
        migrated.operationCampaign = migrated.operationNodes = migrated.operationFlags = migrated.operationInterceptions = 0;
        migrated.operationBossHealth = 0f; migrated.operationIntegrity = 100f;
        // Old final-boss kills already paid their kill bounty. Remove the retired signal step without spawning / rewarding another life.
        if (previous.chapter == 25 && previous.wave == 3 && (previous.operationFlags & 8) != 0)
        { migrated.operationVersion = 2; migrated.operationFlags = 8; }
        return migrated;
    }
    public string Description => "阶段 " + wave + "/" + BeachRunModel.WaveCount
        + (upgradePending ? " 已完成 · 等待选择强化" : " · " + BeachChapterCatalog.Get(chapter).StageTitle(wave))
        + " · Lv." + level;
}
