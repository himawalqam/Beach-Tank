using System;

/// <summary>
/// Chapter reward tuning only. These targets never change encounters or mission deadlines.
/// </summary>
public static class BeachChapterRating
{
    public const int KillPoints = 25;
    public const int HealthPoints = 25;
    public const int TimePoints = 30;
    public const int RevivePoints = 20;
    public const int RevivePenalty = 10;
    public const int TwoStarScore = 60;
    public const int ThreeStarScore = 85;
    public const float BossTimeAllowance = 180f;

    public static int Gold(int chapter, int stars)
    {
        if (chapter < 1 || chapter > BeachChapterCatalog.ChapterCount || stars < 1 || stars > 3) return 0;
        // BaseGold = 60 / 2.3; round the final award, rather than the base, to keep three stars at exactly 60.
        int multiplier = stars == 1 ? 10 : stars == 2 ? 15 : 23;
        return (60 * multiplier + 11) / 23;
    }

    public static int KillTarget(int chapter)
    {
        if (chapter == 25) return 1;
        var definition = BeachChapterCatalog.Get(chapter);
        int target = 0;
        for (int wave = 1; wave <= BeachRunModel.WaveCount; wave++)
        {
            var stage = BeachStageCatalog.Get(chapter, wave);
            if (stage.CombatObjective != BeachCombatObjectiveKind.None)
            {
                // Objective play may end before the ordinary queue is exhausted. Do not require farming it.
                target += Math.Min(3, BeachThreatPlan.Create(chapter, wave).Length);
            }
            else if (stage.Operation != BeachOperationKind.None)
            {
                target += BeachOperationPlan.Encounter(stage.Operation, false, 0).Length;
            }
            else if (wave == BeachRunModel.WaveCount && definition.BossTier > 0)
            {
                target++;
            }
            else
            {
                target += BeachThreatPlan.Create(chapter, wave).Length + Math.Min(2, definition.WaterCount(wave));
            }
        }

        return Math.Max(1, target);
    }

    public static float TimeTarget(int chapter)
    {
        float seconds = 0f;
        for (int wave = 1; wave <= BeachRunModel.WaveCount; wave++)
        {
            var stage = BeachStageCatalog.Get(chapter, wave);
            if (stage.CombatObjective != BeachCombatObjectiveKind.None)
            {
                seconds += stage.CombatObjective == BeachCombatObjectiveKind.DualRelayDefense ? stage.Seconds + 45f
                    : stage.CombatObjective == BeachCombatObjectiveKind.ConvoyIntercept ? 105f : 135f;
                continue;
            }
            float objectiveTime = stage.Mission == BeachMissionType.Secure ? stage.Seconds * stage.Count : stage.Seconds;
            float budget = stage.Deadline > 0f ? stage.Deadline : objectiveTime + 60f;
            seconds += Math.Max(stage.Mission == BeachMissionType.Escort ? 150f : 90f, budget);
        }

        return seconds + (BeachChapterCatalog.Get(chapter).BossTier > 0 ? BossTimeAllowance : 0f);
    }

    public static int Score(int chapter, int kills, float healthFraction, float seconds, int revives)
    {
        float killsScore = KillPoints * Clamp01((float)Math.Max(0, kills) / KillTarget(chapter));
        float healthScore = HealthPoints * Clamp01(healthFraction);
        float timeRatio = float.IsNaN(seconds) || float.IsInfinity(seconds) ? 2f : Math.Max(0f, seconds) / TimeTarget(chapter);
        float timeScore = TimePoints * Clamp01(2f - timeRatio);
        float reviveScore = (float)Math.Max(0d, RevivePoints - (double)Math.Max(0, revives) * RevivePenalty);
        return (int)Math.Floor(Math.Min(100f, killsScore + healthScore + timeScore + reviveScore) + 0.00001f);
    }

    public static int Stars(int score) => score >= ThreeStarScore ? 3 : score >= TwoStarScore ? 2 : 1;

    private static float Clamp01(float value) => float.IsNaN(value) ? 0f : Math.Max(0f, Math.Min(1f, value));
}
