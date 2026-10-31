using System;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Chapter rating, improvement-only payouts and migration checks with isolated wallets.
/// </summary>
public static class BeachChapterSupportValidation
{
    [MenuItem("Tools/Beach Game/Validate Chapter Star Rewards")]
    private static void Menu() => Debug.Log(Run());

    public static string Run()
    {
        int checks = 0;
        Action<bool, string> check = (ok, name) =>
        {
            if (!ok) throw new InvalidOperationException(name);
            checks++;
        };
        check(BeachChapterRating.Gold(1, 1) == 26 && BeachChapterRating.Gold(1, 2) == 39 && BeachChapterRating.Gold(1, 3) == 60, "Chapter awards are 26/39/60");
        check(BeachChapterRating.Stars(85) == 3 && BeachChapterRating.Stars(84) == 2 && BeachChapterRating.Stars(60) == 2 && BeachChapterRating.Stars(59) == 1, "Exact star boundaries");
        int goal = BeachChapterRating.KillTarget(1);
        float time = BeachChapterRating.TimeTarget(1);
        check(BeachChapterRating.Score(1, goal, 1f, time, 0) == 100, "All four components reach 100");
        check(BeachChapterRating.Score(1, 0, 1f, time, 0) == 75, "Kills contribute 25 points");
        check(BeachChapterRating.Score(1, goal, 0f, time, 0) == 75, "Health contributes 25 points");
        check(BeachChapterRating.Score(1, goal, 1f, time * 2f, 0) == 70, "Slow completion loses 30 time points");
        check(BeachChapterRating.Score(1, goal, 1f, time, 1) == 90 && BeachChapterRating.Score(1, goal, 1f, time, 2) == 80, "Actual revive count changes the score");
        check(BeachChapterRating.Score(1, goal * 10, 2f, 0f, 0) == 100, "Extra kills and overheal cannot farm points");
        check(BeachChapterRating.Score(1, 0, float.NaN, float.NaN, int.MaxValue) == 0, "Invalid input never earns extra rating points");
        for (int chapter = 1; chapter <= 25; chapter++)
        {
            check(BeachChapterRating.KillTarget(chapter) > 0 && BeachChapterRating.TimeTarget(chapter) > 0f, "Each chapter has usable rating targets " + chapter);
        }
        check(BeachChapterRating.TimeTarget(4) >= 450f && BeachChapterRating.TimeTarget(25) >= 450f, "Boss chapters include extra action time");

        var clock = new BeachRunModel();
        clock.Begin();
        clock.TickAction(10f);
        clock.Pause();
        clock.TickAction(100f);
        clock.Resume();
        clock.OpenSupply();
        clock.TickAction(100f);
        clock.CloseSupply();
        clock.OpenBuild();
        clock.TickAction(100f);
        clock.CompleteBuild();
        clock.OpenRevive();
        clock.TickAction(100f);
        check(clock.Revive() && !clock.Revive() && clock.ReviveCount == 1 && clock.ActionSeconds == 10f, "Menus and rescue wait do not count; successful revive counts once");
        clock.RecordKill();
        var checkpoint = clock.CaptureCheckpoint();
        var resumed = new BeachRunModel();
        check(resumed.Restore(checkpoint) && resumed.ChapterKills == 1 && resumed.ActionSeconds == 10f && resumed.ReviveCount == 1, "Session checkpoint preserves rating statistics");
        checkpoint.earnedCoins = 999;
        check(resumed.Restore(checkpoint) && resumed.EarnedCoins == 0, "Legacy pending coins cannot leak into settlement");
        checkpoint.actionSeconds = float.NaN;
        check(!checkpoint.Valid, "Corrupt rating statistics are rejected");

        var xp = new BeachAdventureModel();
        check(xp.Defeat(false, 99) == 0 && xp.Coins == 0 && xp.Kills == 1 && xp.Experience == 10, "Ordinary kills preserve experience but no coins");
        check(xp.Defeat(true, 99) == 0 && xp.Coins == 0 && xp.Kills == 2 && xp.Level == 2, "Boss and character bonuses cannot grant coins");
        var memory = new BeachEconomyValidation.Memory();
        var repository = new BeachSaveRepository(memory);
        var wallet = repository.Load(null);
        wallet.AddCrystals(7);
        repository.Save(wallet);
        var rewards = new BeachRewardService(wallet, repository.Save);
        var run = Victory(1, 1);
        check(rewards.SettleVictory(run) && wallet.Coins == 26 && run.EarnedCoins == 26 && wallet.BestChapterStars(1) == 1, "First one-star clear pays 26");
        check(rewards.SettleVictory(run) && wallet.Coins == 26, "Repeated settlement cannot duplicate coins");
        rewards.BeginRun();
        run = Victory(1, 2);
        check(rewards.SettleVictory(run) && wallet.Coins == 39 && run.EarnedCoins == 13 && wallet.BestChapterStars(1) == 2, "One to two stars pays only 13");
        rewards.BeginRun();
        run = Victory(1, 1);
        check(rewards.SettleVictory(run) && wallet.Coins == 39 && run.EarnedCoins == 0 && wallet.BestChapterStars(1) == 2, "Lower rating cannot pay or reduce best stars");
        rewards.BeginRun();
        run = Victory(1, 3);
        check(rewards.SettleVictory(run) && wallet.Coins == 60 && run.EarnedCoins == 21 && wallet.PaidChapterGold(1) == 60, "Two to three stars pays only 21");
        int token = rewards.TryBegin(BeachRewardPlacement.ResultBonus, 20261030);
        check(rewards.Complete(token, true, 20261030) && wallet.Coins == 70 && wallet.PaidChapterGold(1) == 60, "Video bonus remains separate from the chapter ledger");
        wallet = new BeachSaveRepository(memory).Load(null);
        check(wallet.BestChapterStars(1) == 3 && wallet.PaidChapterGold(1) == 60 && wallet.Coins == 70 && wallet.Crystals == 7, "Reload preserves rating, ledger and existing currencies");
        rewards = new BeachRewardService(wallet, repository.Save);
        run = Victory(1, 3);
        check(rewards.SettleVictory(run) && run.EarnedCoins == 0 && wallet.Coins == 70 && rewards.ResultBonus == 0, "Three-star replay after restart pays zero, with no bonus on zero coins");
        check(!rewards.CanOffer(BeachRewardPlacement.ResultBonus, 20261030), "Zero payout has no reward video offer");
        rewards.BeginRun();
        run = Victory(2, 3);
        memory.FailWrite = true;
        check(!rewards.SettleVictory(run) && wallet.Coins == 70 && wallet.BestChapterStars(2) == 0 && run.EarnedCoins == 0, "Failed save consumes neither coins nor improvement");
        check(!rewards.CanOffer(BeachRewardPlacement.ResultBonus, 20261030), "Failed save cannot offer a video bonus");
        memory.FailWrite = false;
        check(rewards.SettleVictory(run) && wallet.Coins == 130 && wallet.BestChapterStars(2) == 3 && run.EarnedCoins == 60, "Retry pays a fresh chapter exactly once");
        check(wallet.BestChapterStars(1) == 3 && wallet.PaidChapterGold(1) == 60, "Chapter ledgers are independent");
        check(BeachRunUI.ChapterResultText(run, wallet, false).Contains("完美行动") && BeachRunUI.ChapterResultText(run, wallet, false).Contains("本次金币 +60") && !BeachRunUI.ChapterResultText(run, wallet, false).Contains("综合"), "Simple results show the three-star verdict and actual payout without scoring detail");
        check(BeachRunUI.ChapterResultText(run, wallet, true).Contains("待保存") && !BeachRunUI.ChapterResultText(run, wallet, true).Contains("已入账"), "Pending result cannot claim coins are already saved");
        rewards.BeginRun();
        run.Begin(3);
        run.ClearWave();
        check(!rewards.SettleVictory(run) && run.EarnedCoins == 0, "One stage never pays chapter coins");
        run.CompleteBuild();
        run.ClearWave();
        check(!rewards.SettleVictory(run) && run.EarnedCoins == 0, "Two stages never pay chapter coins");
        run.CompleteBuild();
        run.Fail();
        check(!rewards.SettleVictory(run), "Defeat never pays");
        run.BeginShopTrial();
        run.CompleteTacticalPrototype();
        check(!rewards.SettleVictory(run), "Practice never pays");
        run.BeginTacticalPrototype();
        run.CompleteTacticalPrototype();
        check(!rewards.SettleVictory(run), "Tactical prototype never pays");
        for (int chapter = 1; chapter <= 25; chapter++)
        {
            check(!wallet.TryClaimChapterSupport(chapter) && !wallet.ClaimMilestone(chapter) && wallet.Crystals == 7, "No chapter or milestone crystal grant " + chapter);
        }
        token = rewards.TryBegin(BeachRewardPlacement.CampCrystal, 20261030);
        check(rewards.Complete(token, true, 20261030) && wallet.Crystals == 8, "Camp crystal videos remain available");
        var contractWallet = new BeachProgress();
        contractWallet.Loadout.RecordTraining(1);
        contractWallet.Loadout.Unlock(BeachLoadoutCatalog.ContractItem(0));
        check(contractWallet.Loadout.ClaimContract(0, contractWallet) && contractWallet.Coins == 100, "Contract duplicate equipment still grants 100 coins");

        BeachProgress migrated;
        bool future;
        string historic = VersionTenWallet();
        check(BeachSaveRepository.Decode(historic, out migrated, out future) && migrated.NeedsChapterRewardMigration && migrated.Coins == 77 && migrated.Crystals == 9, "Independent v10 fixture retains currencies and marks migration");
        migrated.MigrateChapterRewards(4);
        check(migrated.BestChapterStars(1) == 1 && migrated.BestChapterStars(2) == 1 && migrated.BestChapterStars(3) == 1 && migrated.BestChapterStars(4) == 0 && migrated.Coins == 77, "Historic clears migrate to paid one-star records without new coins");
        check(BeachSaveRepository.Decode(BeachSaveRepository.Encode(migrated), out wallet, out future) && !wallet.NeedsChapterRewardMigration && wallet.PaidChapterGold(3) == 26, "Migration survives restart");
        var legacyRewards = new BeachRewardService(wallet, p => true);
        run = Victory(1, 1);
        check(legacyRewards.SettleVictory(run) && wallet.Coins == 77 && run.EarnedCoins == 0, "Historic one-star replay cannot claim base coins again");
        legacyRewards.BeginRun();
        run = Victory(1, 3);
        check(legacyRewards.SettleVictory(run) && wallet.Coins == 111 && run.EarnedCoins == 34, "Historic improvement only pays the 34-coin difference");
        string encoded = BeachSaveRepository.Encode(wallet);
        check(!BeachSaveRepository.Decode(encoded.Replace("\"chapterStars\":[3", "\"chapterStars\":[2"), out migrated, out future), "Star tampering fails checksum");
        memory.Data[BeachSaveRepository.Key] = "corrupt";
        memory.Data[BeachSaveRepository.BackupKey] = encoded;
        check(new BeachSaveRepository(memory).Load(null).BestChapterStars(1) == 3, "Backup recovers chapter reward history");
        using (new BeachValidationStorageScope())
        {
            BeachPlatformStorage.EditorValidationStorage = new BeachEconomyValidation.Memory();
            var oldProfile = new BeachProfile { unlockedChapter = 4 };
            var legacyWallet = BeachProgressStore.Load(oldProfile, null);
            check(legacyWallet.BestChapterStars(1) == 1 && legacyWallet.PaidChapterGold(3) == 26, "Legacy PlayerPrefs factory also migrates known profile clears");
            check(!legacyWallet.NeedsChapterRewardMigration, "Profile-based historic migration completes durably");
        }
        BeachProgress milestoneWallet;
        check(BeachSaveRepository.Decode(VersionTenWallet(16), out milestoneWallet, out future), "Historic milestone fixture loads");
        milestoneWallet.MigrateChapterRewards(25);
        check(milestoneWallet.BestChapterStars(25) == 1 && milestoneWallet.PaidChapterGold(25) == 26 && milestoneWallet.Coins == 77, "Historic final milestone proves chapter 25 was already cleared");
        var milestoneRewards = new BeachRewardService(milestoneWallet, p => true);
        check(milestoneRewards.SettleVictory(Victory(25, 3)) && milestoneWallet.Coins == 111, "Historic final chapter improvement only pays the difference");
        check(!BeachCampaignCatalog.Briefing(1).Contains("海晶") && BeachCampaignCatalog.Briefing(1).Contains("26 / 39 / 60"), "Live chapter briefing describes star rewards without crystal promises");
        return "Chapter star rewards: " + checks + " checks passed (isolated in-memory saves).";
    }

    public static BeachRunModel Victory(int chapter, int stars)
    {
        var run = new BeachRunModel();
        run.Begin(chapter);
        if (stars > 1)
        {
            for (int i = 0; i < BeachChapterRating.KillTarget(chapter); i++)
            {
                run.RecordKill();
            }
        }
        for (int wave = 1; wave <= 3; wave++)
        {
            run.ClearWave();
            if (wave < 3) run.CompleteBuild();
        }
        run.SealChapterRating(stars == 3 ? 100f : 0f, 100f);
        return run;
    }

    private static string VersionTenWallet(int milestones = 0)
    {
        string mastery = string.Join(",", new int[BeachWeaponCatalog.Count]);
        string values = "10:77:9:1:0:1:0:0:0";
        for (int i = 0; i < BeachWeaponCatalog.Count; i++)
        {
            values += ":0";
        }
        values += ":" + milestones + ":0:0:0:-1:-1:0:5:0:0:0";
        uint hash = 2166136261;
        foreach (char c in values)
        {
            hash ^= c;
            hash = unchecked(hash * 16777619);
        }
        return "{\"version\":10,\"coins\":77,\"crystals\":9,\"weaponMask\":1,\"characterMask\":1,\"weaponMastery\":[" + mastery
            + "],\"milestoneMask\":" + milestones + ",\"shoe\":-1,\"tool\":-1,\"clearedChapters\":5,\"checksum\":\"" + hash.ToString("X8") + "\"}";
    }
}
