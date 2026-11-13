using System;

public enum BeachRewardPlacement
{
    CampCrystal,
    Revive,
    BuildReroll,
    ResultBonus,
    DashEnergy,
    SkillEnergy,
    HealthRecovery,
    AmmoRefill
}

/// <summary>
/// Owns reward rules, quotas and verified grants. SDK and UI cannot decide the payout.
/// </summary>
public sealed class BeachRewardService
{
    public const int CampDailyLimit = 5;
    private readonly BeachProgress wallet;
    private readonly Func<BeachProgress, bool> save;
    private int serial;
    private int pending;
    private BeachRewardPlacement pendingPlacement;
    private int resultCoins;
    private bool resultAvailable;

    public bool ReviveUsed { get; private set; }
    public bool RerollUsed { get; private set; }
    public bool ResultUsed { get; private set; }
    public bool ChapterSupportGranted { get; private set; }
    public bool VictorySettled { get; private set; }
    public string Status { get; private set; } = "";

    public static int UtcDay => int.Parse(DateTime.UtcNow.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture));

    public BeachRewardService(BeachProgress wallet, Func<BeachProgress, bool> save)
    {
        this.wallet = wallet;
        this.save = save;
    }

    public void BeginRun(bool reviveUsed = false, bool rerollUsed = false)
    {
        Cancel();
        ReviveUsed = reviveUsed;
        RerollUsed = rerollUsed;
        ResultUsed = resultAvailable = false;
        ChapterSupportGranted = false;
        VictorySettled = false;
        resultCoins = 0;
    }

    public void SealResult(int earnedCoins)
    {
        Cancel();
        resultCoins = Math.Max(0, earnedCoins);
        resultAvailable = true;
    }

    public bool SettleVictory(BeachRunModel run) => SettleVictory(run, 1);

    public bool SettleVictory(BeachRunModel run, bool awardChapterSupport) => SettleVictory(run, 1);

    public bool SettleVictory(BeachRunModel run, int unlockedChapter)
    {
        if (run == null || run.IsTacticalPrototype || run.Phase != BeachRunPhase.Victory) return false;
        if (resultAvailable) return true;
        if (run.ResultStars == 0) run.SealChapterRating(0f, 1f);
        var next = wallet.Copy();
        // Finish an interrupted legacy migration before calculating improvement-only rewards.
        next.MigrateChapterRewards(unlockedChapter);
        int earnedCoins = next.ClaimChapterGold(run.Chapter, run.ResultStars);
        if (save == null || !save(next))
        {
            Status = "通关金币保存失败 · 可重试";
            return false;
        }

        wallet.CopyFrom(next);
        VictorySettled = true;
        ChapterSupportGranted = false;
        run.RecordChapterPayout(earnedCoins);
        SealResult(earnedCoins);
        Status = "通关金币已保存";
        return true;
    }

    public int ResultBonus => resultCoins / 2;

    public bool TryFreeBuildReroll(Func<bool> redraw)
    {
        if (pending != 0 || RerollUsed || redraw == null || !redraw()) return false;
        RerollUsed = true;
        return true;
    }

    public bool CanOffer(BeachRewardPlacement placement, int day) => pending == 0 && (placement == BeachRewardPlacement.CampCrystal ? wallet.CampRewardsRemaining(day) > 0 : placement == BeachRewardPlacement.Revive ? !ReviveUsed : placement == BeachRewardPlacement.BuildReroll ? !RerollUsed : placement == BeachRewardPlacement.DashEnergy || placement == BeachRewardPlacement.SkillEnergy ? false : placement == BeachRewardPlacement.HealthRecovery || placement == BeachRewardPlacement.AmmoRefill ? true : resultAvailable && !ResultUsed && ResultBonus > 0);

    public int TryBegin(BeachRewardPlacement placement, int day)
    {
        if (!CanOffer(placement, day)) return 0;
        pendingPlacement = placement;
        pending = ++serial;
        Status = "";
        return pending;
    }

    public bool Complete(int token, bool watched, int day, Func<BeachRewardPlacement, bool> applyRunReward = null)
    {
        if (token == 0 || token != pending) return false;
        var placement = pendingPlacement;
        pending = 0;
        if (!watched)
        {
            Status = "广告未完成 · 未领取奖励";
            return false;
        }

        if (!CanOffer(placement, day)) return false;
        if (placement == BeachRewardPlacement.CampCrystal || placement == BeachRewardPlacement.ResultBonus)
        {
            var next = wallet.Copy();
            if (placement == BeachRewardPlacement.CampCrystal)
            {
                if (!next.ClaimCampReward(day)) return false;
            }
            else
            {
                next.AddCoins(ResultBonus);
            }

            if (save == null || !save(next))
            {
                Status = "奖励保存失败 · 未消耗领取次数";
                return false;
            }

            wallet.CopyFrom(next);
            if (placement == BeachRewardPlacement.ResultBonus)
            {
                ResultUsed = true;
            }
        }
        else
        {
            if (applyRunReward == null || !applyRunReward(placement)) return false;
            if (placement == BeachRewardPlacement.Revive)
            {
                ReviveUsed = true;
            }
            else if (placement == BeachRewardPlacement.BuildReroll)
            {
                RerollUsed = true;
            }
        }

        Status = "奖励已领取";
        return true;
    }

    public void Cancel()
    {
        pending = 0;
    }
}
