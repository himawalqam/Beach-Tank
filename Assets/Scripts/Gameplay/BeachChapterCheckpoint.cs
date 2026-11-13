using System;

/// <summary>
/// Chapter-local checkpoint. Currency is already in the wallet and is never paid again on restore.
/// </summary>
[Serializable]
public sealed class BeachChapterCheckpoint
{
    public int chapter;
    public int wave = 1;
    public int earnedCoins;
    public int ratingVersion;
    public int chapterKills;
    public float actionSeconds;
    public int reviveCount;
    public bool upgradePending;
    public bool freeReviveUsed;
    public bool extraReviveUsed;
    public bool buildRerollUsed;
    public int buildMask;
    public int pendingLevelBuilds;
    public bool midWaveBuild;
    public int[] buildChoices;
    public int[] upgrades = new int[6];
    public int level = 1;
    public int experience;
    public int resourceVersion;
    public int abilityUsageVersion;
    public int dashUses;
    public int skillUses;
    public string characterId;
    public float playerHealth;
    public float playerMaxHealth;
    public float dashRemaining;
    public float skillRemaining;
    public float recoverySpent;
    public int dashEnergy = 100;
    public int skillEnergy = 100;
    public int weapon;
    public int loadedAmmo;
    public int reserveAmmo;
    public bool dashAdUsed;
    public bool skillAdUsed;
    public bool recoveryUnlocked;
    public bool revivePending;
    public int healthRecoveryOfferedMask;
    public int healthRecoveryUsedMask;
    public float shield;
    public float shieldRemaining;
    public float reductionRemaining;
    public float overclockRemaining;
    public int operationCampaign;
    public bool rescueIntegrityKnown;
    public float rescueIntegrity;
    public float finalBossHealth;

    // Additive field: old checkpoints default to zero and retain their existing restart behavior.
    public int taskRewardStage;
    public int taskRewardChoice;

    // Preserve one-time support choices while the world stage restarts.
    // Current stage restarts on resume. World/enemy/objective simulation is not saved.
    [NonSerialized]
    public int objectiveDone;
    [NonSerialized]
    public int objectiveMask;
    [NonSerialized]
    public int escortStop;
    [NonSerialized]
    public float objectiveSeconds;
    [NonSerialized]
    public float holdSeconds;
    [NonSerialized]
    public bool cargoCarried;
    [NonSerialized]
    public float defenseHealth;
    [NonSerialized]
    public int operationVersion;
    [NonSerialized]
    public int operationStageId;
    [NonSerialized]
    public int operationNodes;
    [NonSerialized]
    public int operationInterceptions;
    [NonSerialized]
    public int operationFlags;
    [NonSerialized]
    public float operationIntegrity;
    [NonSerialized]
    public float operationBossHealth;

    public bool Valid
    {
        get
        {
            if (ratingVersion < 0 || ratingVersion > 1 || chapterKills < 0 || !Finite(actionSeconds) || actionSeconds < 0f || actionSeconds > 86400f || reviveCount < 0 || reviveCount > 100)
            {
                return false;
            }

            if (healthRecoveryOfferedMask < 0 || healthRecoveryOfferedMask > 7 || healthRecoveryUsedMask < 0 || healthRecoveryUsedMask > 7 || (healthRecoveryUsedMask & ~healthRecoveryOfferedMask) != 0)
            {
                return false;
            }

            if (!Finite(rescueIntegrity) || rescueIntegrity < 0f || rescueIntegrity > 100f) return false;
            if (abilityUsageVersion < 0 || abilityUsageVersion > 1 || dashUses < 0 || dashUses > BeachAbilityEnergy.DashUseLimit || skillUses < 0 || skillUses > BeachAbilityEnergy.SkillUseLimit)
            {
                return false;
            }

            if (resourceVersion < 0 || resourceVersion > 1 || resourceVersion == 1 && (string.IsNullOrEmpty(characterId) || characterId.Length > 64 || !Finite(playerMaxHealth) || playerMaxHealth < 1f || playerMaxHealth > 10000f || !Finite(playerHealth) || playerHealth < 0f || playerHealth > playerMaxHealth || dashEnergy < 0 || dashEnergy > 100 || skillEnergy < 0 || skillEnergy > 100 || !Finite(dashRemaining) || dashRemaining < 0f || dashRemaining > 60f || !Finite(skillRemaining) || skillRemaining < 0f || skillRemaining > 60f || !Finite(recoverySpent) || recoverySpent < 0f || recoverySpent > playerMaxHealth * 0.4f + 0.01f || weapon < 0 || weapon >= BeachWeaponCatalog.Count || loadedAmmo < 0 || loadedAmmo > 1000 || reserveAmmo < 0 || reserveAmmo > WeaponAmmo.ReserveLimit || !Finite(shield) || shield < 0f || shield > 90f || !Finite(shieldRemaining) || shieldRemaining < 0f || shieldRemaining > 8f || !Finite(reductionRemaining) || reductionRemaining < 0f || reductionRemaining > 5f || !Finite(overclockRemaining) || overclockRemaining < 0f || overclockRemaining > 8f || playerHealth <= 0f && !revivePending))
            {
                return false;
            }

            if (chapter < 1 || chapter > BeachChapterCatalog.ChapterCount || wave < 1 || wave > BeachRunModel.WaveCount || upgradePending && !midWaveBuild && wave == BeachRunModel.WaveCount || earnedCoins < 0 || upgrades == null || upgrades.Length != 6 || midWaveBuild && !upgradePending || buildMask < 0 || buildMask > BeachBuildState.ValidMask || pendingLevelBuilds < 0 || pendingLevelBuilds > 5 || level < 1 || level > 15 || experience < 0 || experience >= 25 + (level - 1) * 15 || level == 15 && experience != 0 || objectiveDone < 0 || objectiveDone > 5 || objectiveMask < 0 || objectiveMask > 31 || escortStop < 0 || escortStop > 5 || !Finite(objectiveSeconds) || objectiveSeconds < 0 || objectiveSeconds > 86400 || !Finite(holdSeconds) || holdSeconds < 0 || holdSeconds > 30 || !Finite(defenseHealth) || defenseHealth < 0 || defenseHealth > 10000 || operationVersion < 0 || operationVersion > 2 || operationCampaign < 0 || operationCampaign > 31 || operationNodes < 0 || operationNodes > 3 || operationInterceptions < 0 || operationInterceptions > 2 || operationFlags < 0 || operationFlags > 31 || !Finite(operationIntegrity) || operationIntegrity < 0 || operationIntegrity > 100 || !Finite(operationBossHealth) || operationBossHealth < 0 || operationBossHealth > 10000 || !Finite(finalBossHealth) || finalBossHealth < 0 || finalBossHealth > 10000 || operationVersion > 0 && operationStageId != chapter * 10 + wave)
            {
                return false;
            }

            if ((buildMask & ~BeachBuildState.ValidMask) != 0 || taskRewardChoice < 0 || taskRewardChoice > 2 || taskRewardChoice == 0 && taskRewardStage != 0 || taskRewardChoice > 0 && (taskRewardStage != chapter * 10 + wave || BeachStageCatalog.Get(chapter, wave).Task != BeachTaskKind.SupportChoice))
            {
                return false;
            }

            int total = 0;
            var build = new BeachBuildState();
            build.Reset(buildMask);
            if (build.Count > BeachBuildState.MaxPicks) return false;
            if (buildChoices != null && buildChoices.Length > 0)
            {
                if (buildChoices.Length != 3) return false;
                int seen = 0;
                foreach (int card in buildChoices)
                {
                    if (!BeachBuildState.IsCard(card) || (seen & (1 << card)) != 0 || (buildMask & (1 << card)) != 0)
                    {
                        return false;
                    }

                    seen |= 1 << card;
                }
            }

            foreach (int value in upgrades)
            {
                if (value < 0 || value > 2) return false;
                total += value;
            }

            return total <= wave - 1;
        }
    }

    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    public void MigrateAbilityUsage()
    {
        if (abilityUsageVersion != 0 || !Valid) return;
        // Legacy energy is the only usage history. Include verified ad energy so a resume cannot replenish consumed activations.
        if (resourceVersion == 1)
        {
            int dashSpent = Math.Max(0, BeachAbilityEnergy.Capacity + (dashAdUsed ? BeachAbilityEnergy.AdAmount : 0) - dashEnergy);
            int skillSpent = Math.Max(0, BeachAbilityEnergy.Capacity + (skillAdUsed ? BeachAbilityEnergy.AdAmount : 0) - skillEnergy);
            int cost = BeachCharacterAbilities.Get(characterId).Cost;
            dashUses = Math.Min(
                BeachAbilityEnergy.DashUseLimit,
                (dashSpent + BeachAbilityEnergy.DashCost - 1) / BeachAbilityEnergy.DashCost
            );
            skillUses = Math.Min(BeachAbilityEnergy.SkillUseLimit, (skillSpent + cost - 1) / cost);
        }

        abilityUsageVersion = 1;
    }

    public static BeachChapterCheckpoint MigrateOperation(BeachChapterCheckpoint previous)
    {
        if (previous == null || previous.operationVersion != 1 || BeachStageCatalog.Get(previous.chapter, previous.wave).Operation == BeachOperationKind.None)
        {
            return previous;
        }
        // A paid, completed short stage resumes the NEXT stage. A live old stage restarts itself.
        // Wallet / earned totals / characters / ad limits belong to their existing owners and are untouched.
        var migrated = UnityEngine.JsonUtility.FromJson<BeachChapterCheckpoint>(UnityEngine.JsonUtility.ToJson(previous));
        if (migrated.upgradePending && !migrated.midWaveBuild)
        {
            migrated.wave = Math.Min(BeachRunModel.WaveCount, migrated.wave + 1);
        }

        migrated.upgradePending = migrated.midWaveBuild = false;
        migrated.buildChoices = null;
        migrated.operationVersion = 0;
        migrated.operationStageId = migrated.chapter * 10 + migrated.wave;
        migrated.operationCampaign = migrated.operationNodes = migrated.operationFlags = migrated.operationInterceptions = 0;
        migrated.operationBossHealth = 0f;
        migrated.operationIntegrity = 100f;
        // Old final-boss kills already paid their kill bounty. Remove the retired signal step without spawning / rewarding another life.
        if (previous.chapter == 25 && previous.wave == 3 && (previous.operationFlags & 8) != 0)
        {
            migrated.operationVersion = 2;
            migrated.operationFlags = 8;
        }

        return migrated;
    }

    public string Description => "阶段 " + wave + "/" + BeachRunModel.WaveCount + (upgradePending ? " 已完成 · 等待选择强化" : " · " + BeachChapterCatalog.Get(chapter).StageTitle(wave)) + " · Lv." + level;
}
