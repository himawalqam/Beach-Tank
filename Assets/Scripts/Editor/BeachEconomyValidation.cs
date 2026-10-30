using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Behavior checks with independent old-format fixtures and in-memory storage.
/// </summary>
public static class BeachEconomyValidation
{
    public sealed class Memory : IBeachStorage
    {
        public readonly Dictionary<string, string> Data = new Dictionary<string, string>();
        public bool FailRead;
        public bool FailWrite;
        public string FailKey;

        public bool TryRead(string key, out string value)
        {
            value = null;
            return !FailRead && (Data.TryGetValue(key, out value) || true);
        }

        public bool TryWrite(string key, string value)
        {
            if (FailWrite || key == FailKey) return false;
            Data[key] = value;
            return true;
        }
    }

    public static string LegacyWallet(int version, int coins, int level, int weapons = 1, int selected = 0, int characters = 1)
    {
        string checksum;
        unchecked
        {
            checksum = ((uint)coins * 16777619u ^ (uint)level * 2166136261u ^ 0xBEAC0002u).ToString("X8");
        }

        if (version > 2)
        {
            checksum += ":" + weapons + ":" + selected + ":" + characters;
        }

        return "{\"version\":" + version + ",\"coins\":" + coins + ",\"weaponLevel\":" + level + ",\"weaponMask\":" + weapons + ",\"selectedWeapon\":" + selected + ",\"characterMask\":" + characters + ",\"checksum\":\"" + checksum + "\"}";
    }

    public static string LegacyProfile(string data, int version = 2)
    {
        uint h = 2166136261;
        foreach (char c in data)
        {
            h ^= c;
            h = unchecked(h * 16777619);
        }

        return "{\"version\":" + version + ",\"data\":\"" + data.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\",\"checksum\":\"" + h.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\"}";
    }

    [MenuItem("Tools/Beach Game/Validate Economy Migration and Rewards")]
    private static void Menu() => Debug.Log(Run());

    public static string Run()
    {
        int checks = 0;
        Action<bool, string> check = (ok, name) =>
        {
            if (!ok) throw new InvalidOperationException(name);
            checks++;
        };
        int[] refunds = { 0, 100, 275, 525, 850, 1250 };
        for (int version = 2; version <= 5; version++)
        {
            for (int level = 0; level <= 5; level++)
            {
                var memory = new Memory();
                memory.Data[BeachSaveRepository.Key] = LegacyWallet(version, 37, level);
                var first = new BeachSaveRepository(memory).Load(null);
                check(first.Coins == 37 + refunds[level] && first.Mastery(0) == 0, "Correct historic refund v" + version + " Lv" + level);
                check(new BeachSaveRepository(memory).Load(null).Coins == first.Coins, "Refund only once after restart");
            }
        }

        BeachProgress decoded;
        bool future;
        check(
            BeachSaveRepository.Decode(LegacyWallet(5, 91, 3, 15, 3, 4095), out decoded, out future)
                && decoded.SelectedWeapon == 3 && decoded.CharacterMask == 4095
                && decoded.WeaponMask == (15 | (1 << BeachWeaponCatalog.IronGuard)),
            "Old inventory slots preserved and owned Iron Guard receives its weapon"
        );
        var store = new Memory();
        var repo = new BeachSaveRepository(store);
        var bank = repo.Load(null);
        bank.AddCoins(1000);
        bank.AddCrystals(7 + BeachWeaponCatalog.Cost(1));
        bank.BuyMastery();
        bank.BuyWeapon(1);
        bank.BuyMastery();
        bank.BuyMastery();
        check(bank.Mastery(0) == 1 && bank.Mastery(1) == 2 && bank.Mastery(2) == 0, "Mastery independent per owned gun");
        check(
            repo.Save(bank) && BeachSaveRepository.Decode(store.Data[BeachSaveRepository.Key], out decoded, out future) && decoded.Coins == bank.Coins && decoded.Crystals == 7 && decoded.Mastery(1) == 2,
            "New wallet roundtrip"
        );
        check(
            !BeachSaveRepository.Decode(
                store.Data[BeachSaveRepository.Key].Replace("\"crystals\":7", "\"crystals\":8"),
                out decoded,
                out future
            ),
            "Currency tampering detected"
        );
        string futureWallet = "{\"version\":" + (BeachSaveRepository.Version + 1) + "}";
        store.Data[BeachSaveRepository.Key] = futureWallet;
        repo = new BeachSaveRepository(store);
        repo.Load(null);
        check(!repo.Save(bank) && store.Data[BeachSaveRepository.Key] == futureWallet, "Future save protected");
        store = new Memory();
        repo = new BeachSaveRepository(store);
        bank = repo.Load(null);
        var rewards = new BeachRewardService(bank, repo.Save);
        int day = 20261005;
        int token = rewards.TryBegin(BeachRewardPlacement.CampCrystal, day);
        check(!rewards.Complete(token, false, day) && bank.Crystals == 0 && bank.CampRewardsRemaining(day) == 5, "Unwatched ad never pays");
        token = rewards.TryBegin(BeachRewardPlacement.CampCrystal, day);
        rewards.Cancel();
        check(!rewards.Complete(token, true, day), "Cancelled callback ignored");
        for (int i = 0; i < 5; i++)
        {
            token = rewards.TryBegin(BeachRewardPlacement.CampCrystal, day);
            check(rewards.Complete(token, true, day) && !rewards.Complete(token, true, day), "Verified reward exactly once");
        }

        check(bank.Crystals == 5 && rewards.TryBegin(BeachRewardPlacement.CampCrystal, day) == 0, "Five daily grants maximum");
        bank = new BeachSaveRepository(store).Load(null);
        rewards = new BeachRewardService(bank, repo.Save);
        check(
            bank.CampRewardsRemaining(day) == 0 && bank.CampRewardsRemaining(day - 1) == 0,
            "Restart and clock rollback do not reset quota"
        );
        check(bank.CampRewardsRemaining(day + 1) == 5, "New day renews quota");
        token = rewards.TryBegin(BeachRewardPlacement.CampCrystal, day + 1);
        store.FailWrite = true;
        check(
            !rewards.Complete(token, true, day + 1) && bank.Crystals == 5 && bank.CampRewardsRemaining(day + 1) == 5,
            "Failed save grants neither currency nor quota"
        );
        store.FailWrite = false;
        rewards.BeginRun();
        token = rewards.TryBegin(BeachRewardPlacement.Revive, day);
        check(
            rewards.Complete(token, true, day, p => true) && rewards.TryBegin(BeachRewardPlacement.Revive, day) == 0,
            "One ad revive per run"
        );
        token = rewards.TryBegin(BeachRewardPlacement.BuildReroll, day);
        check(
            rewards.Complete(token, true, day, p => true) && rewards.TryBegin(BeachRewardPlacement.BuildReroll, day) == 0,
            "One reroll per chapter"
        );
        rewards.SealResult(101);
        token = rewards.TryBegin(BeachRewardPlacement.ResultBonus, day);
        check(
            rewards.Complete(token, true, day) && bank.Coins == 50 && rewards.TryBegin(BeachRewardPlacement.ResultBonus, day) == 0,
            "Result pays 50 percent of sealed base once"
        );
        token = rewards.TryBegin(BeachRewardPlacement.CampCrystal, day + 1);
        rewards.BeginRun();
        check(!rewards.Complete(token, true, day + 1), "Previous session callback rejected");
        var settlementMemory = new Memory();
        var settlementRepo = new BeachSaveRepository(settlementMemory);
        var settlementWallet = settlementRepo.Load(null);
        settlementWallet.AddCoins(37);
        settlementRepo.Save(settlementWallet);
        var settlement = new BeachRewardService(settlementWallet, settlementRepo.Save);
        var run = new BeachRunModel();
        run.Begin(2);
        run.AddKillReward(9);
        run.ClearWave();
        check(!settlement.SettleVictory(run) && settlementWallet.Coins == 37, "Stage completion never pays an incomplete chapter");
        run.CompleteBuild();
        run.ClearWave();
        run.CompleteBuild();
        run.ClearWave();
        settlementMemory.FailWrite = true;
        check(
            !settlement.SettleVictory(run) && settlementWallet.Coins == 37 && !settlement.CanOffer(BeachRewardPlacement.ResultBonus, day),
            "Failed victory save grants no coins or bonus offer"
        );
        settlementMemory.FailWrite = false;
        check(
            settlement.SettleVictory(run) && settlementWallet.Coins == 63 && settlement.ResultBonus == 13,
            "Successful one-star chapter pays 26 coins without kill or stage coins"
        );
        check(settlement.SettleVictory(run) && settlementWallet.Coins == 63, "Repeated result rendering cannot duplicate base coins");
        token = settlement.TryBegin(BeachRewardPlacement.ResultBonus, day);
        check(
            settlement.Complete(token, true, day) && settlementWallet.Coins == 76 && settlement.SettleVictory(run) && settlementWallet.Coins == 76,
            "Verified victory bonus and repeated settlement remain independent"
        );
        settlement.BeginRun();
        run.Begin(2);
        run.AddKillReward(9);
        run.Fail();
        check(
            run.EarnedCoins == 0 && !settlement.SettleVictory(run) && settlementWallet.Coins == 76 && settlement.TryBegin(BeachRewardPlacement.ResultBonus, day) == 0,
            "Failure discards earned coins and cannot offer a bonus"
        );
        run.Begin(2);
        run.AddKillReward(9);
        run.Menu();
        check(!settlement.SettleVictory(run) && settlementWallet.Coins == 76, "Exiting a chapter cannot settle unfinished income");
        var profileStore = new Memory();
        var profileRepo = new BeachProfileRepository(profileStore);
        string oldData = "{\"unlockedChapter\":4,\"selectedCharacter\":\"summer\",\"unlockedCharacters\":[\"default\",\"summer\",\"tide\"],\"controls\":[],\"mouseSensitivity\":1,\"touchSensitivity\":1,\"aimSensitivity\":0.75,\"musicVolume\":0.55,\"effectsVolume\":0.8,\"checkpoints\":[]}";
        profileStore.Data[BeachProfileRepository.Key] = LegacyProfile(oldData);
        var profile = profileRepo.Load();
        var historic = new BeachProfile {
            unlockedChapter = 7,
            tutorialCompleted = true,
            touchSensitivity = 1.4f
        };
        string historicData = JsonUtility.ToJson(historic);
        historicData = historicData.Substring(0, historicData.Length - 1) + ",\"checkpoints\":[{\"chapter\":7,\"wave\":3,\"earnedCoins\":21}]}";
        BeachProfile freshProfile;
        check(
            BeachProfileRepository.Decode(LegacyProfile(historicData, 4), out freshProfile, out future) && freshProfile.FindCheckpoint(7) == null && freshProfile.unlockedChapter == 7 && freshProfile.tutorialCompleted && freshProfile.touchSensitivity == 1.4f,
            "Old chapter saves are discarded while permanent chapter unlocks and settings survive"
        );
        check(
            profile.NeedsOwnershipMigration && profile.selectedCharacter == "summer" && !profileRepo.Save(profile),
            "Profile blocked until wallet ownership migration"
        );
        var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>("Assets/Gameplay/BeachCharacters.asset");
        using (new BeachValidationStorageScope())
        {
            var combined = new Memory();
            combined.Data[BeachProfileRepository.Key] = LegacyProfile(oldData);
            combined.Data[BeachSaveRepository.Key] = LegacyWallet(5, 37, 2, characters: 9);
            BeachPlatformStorage.EditorValidationStorage = combined;
            profile = BeachProfileStore.Load();
            bank = BeachProgressStore.Load(profile, catalog);
            check(
                bank.CharacterMask == 15 && profile.selectedCharacter == "summer" && profile.unlockedChapter == 4,
                "Union preserves wallet and profile characters, settings and chapter"
            );
            check(!combined.Data[BeachProfileRepository.Key].Contains("unlockedCharacters"), "New profile contains no ownership authority");
            var reloaded = BeachProgressStore.Load(BeachProfileStore.Load(), catalog);
            check(reloaded.Coins == 312 && reloaded.CharacterMask == 15, "Combined migration idempotent");
            combined.Data[BeachProfileRepository.Key] = LegacyProfile(oldData);
            combined.FailWrite = true;
            profile = BeachProfileStore.Load();
            bank = BeachProgressStore.Load(profile, catalog);
            check(
                profile.NeedsOwnershipMigration && combined.Data[BeachProfileRepository.Key].Contains("unlockedCharacters"),
                "Write failure preserves legacy ownership for retry"
            );
        }

        return checks + " economy/migration/reward behavior checks passed; in-memory stores only.";
    }
}
