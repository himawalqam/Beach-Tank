using System;
using UnityEditor;
using UnityEngine;

/// <summary>
/// First-clear support checks use isolated wallets and in-memory saves only.
/// </summary>
public static class BeachChapterSupportValidation
{
    [MenuItem("Tools/Beach Game/Validate Chapter Support Rewards")]
    private static void Menu() => Debug.Log(Run());

    public static string Run()
    {
        int checks = 0;
        Action<bool, string> check = (ok, name) =>
        {
            if (!ok) throw new InvalidOperationException(name);
            checks++;
        };

        var memory = new BeachEconomyValidation.Memory();
        var repository = new BeachSaveRepository(memory);
        var wallet = repository.Load(null);
        var rewards = new BeachRewardService(wallet, repository.Save);
        var run = Victory(1);
        check(rewards.SettleVictory(run, true) && wallet.Crystals == 1 && rewards.ChapterSupportGranted, "First chapter victory grants one permanent crystal");
        check(wallet.Coins == 40 && wallet.Loadout.ChapterMask == 1, "First-clear coins and chapter record are saved together");
        check(rewards.SettleVictory(run, true) && wallet.Crystals == 1 && wallet.Coins == 40, "Repeated settlement cannot duplicate first-clear rewards");

        wallet = new BeachSaveRepository(memory).Load(null);
        check(wallet.Crystals == 1 && wallet.Loadout.ChapterMask == 1, "Reload preserves first-clear reward and chapter record");
        repository = new BeachSaveRepository(memory);
        wallet = repository.Load(null);
        rewards = new BeachRewardService(wallet, repository.Save);
        run = Victory(1);
        check(
            rewards.SettleVictory(run, true) && wallet.Crystals == 1 && wallet.Coins == 80 && !rewards.ChapterSupportGranted,
            "Replaying a cleared chapter pays coins without another crystal"
        );

        rewards.BeginRun();
        run = Victory(2);
        memory.FailWrite = true;
        check(!rewards.SettleVictory(run, true), "Failed save rejects the entire victory transaction");
        check(
            wallet.Crystals == 1 && wallet.Coins == 80 && wallet.Loadout.ChapterMask == 1 && !rewards.ChapterSupportGranted,
            "Failed save consumes neither first-clear reward nor chapter record"
        );
        check(!rewards.CanOffer(BeachRewardPlacement.ResultBonus, 20261030), "Failed victory save cannot offer a result bonus");
        memory.FailWrite = false;
        check(
            rewards.SettleVictory(run, true) && wallet.Crystals == 2 && wallet.Coins == 120 && rewards.ChapterSupportGranted,
            "Save retry grants the first-clear reward once"
        );
        int token = rewards.TryBegin(BeachRewardPlacement.ResultBonus, 20261030);
        check(rewards.Complete(token, true, 20261030) && wallet.Coins == 140 && wallet.Crystals == 2, "Verified result bonus changes only coins");
        check(!rewards.Complete(token, true, 20261030) && wallet.Crystals == 2, "Repeated ad callback cannot duplicate support rewards");

        rewards.BeginRun();
        check(!rewards.ChapterSupportGranted, "Starting a new run resets first-clear result presentation");
        run.Begin(3);
        run.ClearWave();
        check(!rewards.SettleVictory(run, true) && wallet.Crystals == 2, "An incomplete chapter cannot grant first-clear support");
        run.Fail();
        check(!rewards.SettleVictory(run, true) && wallet.Crystals == 2, "A failed chapter cannot grant first-clear support");
        run = Victory(3);
        run.Menu();
        check(!rewards.SettleVictory(run, true) && wallet.Crystals == 2, "Leaving a chapter cannot grant first-clear support");
        run.BeginShopTrial();
        run.CompleteTacticalPrototype();
        check(!rewards.SettleVictory(run, true) && wallet.Crystals == 2, "Shop practice cannot grant permanent first-clear support");

        var legacyMemory = new BeachEconomyValidation.Memory();
        var legacyRepository = new BeachSaveRepository(legacyMemory);
        var legacyWallet = legacyRepository.Load(null);
        legacyWallet.AddCrystals(7);
        legacyWallet.Loadout.RecordVictory(1, 3);
        legacyRepository.Save(legacyWallet);
        legacyWallet = new BeachSaveRepository(legacyMemory).Load(null);
        var legacyRewards = new BeachRewardService(legacyWallet, legacyRepository.Save);
        check(legacyRewards.SettleVictory(Victory(1), true) && legacyWallet.Crystals == 7, "Existing chapter records do not receive retroactive support");
        check(legacyWallet.Loadout.MissionFlags == 3, "First-clear support preserves existing mission records");

        var campaignMemory = new BeachEconomyValidation.Memory();
        var campaignRepository = new BeachSaveRepository(campaignMemory);
        var campaignWallet = campaignRepository.Load(null);
        var campaignRewards = new BeachRewardService(campaignWallet, campaignRepository.Save);
        for (int chapter = 1; chapter <= 25; chapter++)
        {
            campaignRewards.BeginRun();
            check(campaignRewards.SettleVictory(Victory(chapter), true), "Campaign chapter settles " + chapter);
            campaignWallet.ClaimMilestone(chapter);
        }

        check(campaignWallet.Crystals == 30 && campaignWallet.Coins == 1000, "Twenty-five first clears and five milestones grant thirty crystals");
        check(campaignWallet.Loadout.ChapterMask == 0x1ffffff && campaignWallet.MilestoneMask == 31, "Campaign reward records cover each chapter and milestone once");
        check(campaignRepository.Save(campaignWallet), "Campaign reward totals save successfully");
        var restored = new BeachSaveRepository(campaignMemory).Load(null);
        check(restored.Crystals == 30 && restored.Loadout.ChapterMask == 0x1ffffff, "Campaign support survives a full save round trip");

        var policyMemory = new BeachEconomyValidation.Memory();
        var policyRepository = new BeachSaveRepository(policyMemory);
        var policyWallet = policyRepository.Load(null);
        var policyRewards = new BeachRewardService(policyWallet, policyRepository.Save);
        check(policyRewards.SettleVictory(Victory(1), false), "Development policy can settle victory coins");
        check(
            policyWallet.Coins == 40 && policyWallet.Crystals == 0 && policyWallet.Loadout.ChapterMask == 0 && !policyRewards.ChapterSupportGranted,
            "Development policy never grants or displays first-clear support"
        );
        policyRewards.BeginRun();
        check(
            policyRewards.SettleVictory(Victory(1), true) && policyWallet.Crystals == 1,
            "An excluded development settlement does not consume regular first-clear support"
        );

        var defaultMemory = new BeachEconomyValidation.Memory();
        var defaultRepository = new BeachSaveRepository(defaultMemory);
        var defaultWallet = defaultRepository.Load(null);
        var defaultRewards = new BeachRewardService(defaultWallet, defaultRepository.Save);
        int expectedSupport = BeachRuntimeCapabilities.DeveloperVersion ? 0 : 1;
        check(
            defaultRewards.SettleVictory(Victory(1)) && defaultWallet.Crystals == expectedSupport,
            "The default runtime entry respects the current development capability"
        );
        check(defaultRewards.ChapterSupportGranted == (expectedSupport == 1), "Default result presentation matches the actual saved support");

        var boundaries = new BeachProgress();
        check(!boundaries.TryClaimChapterSupport(0) && !boundaries.TryClaimChapterSupport(26) && boundaries.Crystals == 0, "Out-of-range chapters cannot grant support");
        check(
            boundaries.TryClaimChapterSupport(25) && boundaries.Crystals == 1 && boundaries.Loadout.ChapterMask == 1 << 24,
            "The final chapter has its own first-clear record"
        );
        check(!boundaries.TryClaimChapterSupport(25) && boundaries.Crystals == 1, "Direct duplicate claims do not duplicate support");

        return "Chapter support rewards: " + checks + " checks passed (isolated in-memory saves).";
    }

    private static BeachRunModel Victory(int chapter)
    {
        var run = new BeachRunModel();
        run.Begin(chapter);
        for (int wave = 0; wave < 3; wave++)
        {
            run.ClearWave();
            if (wave < 2)
            {
                run.CompleteBuild();
            }
        }

        return run;
    }
}
