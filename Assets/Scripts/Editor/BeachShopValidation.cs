using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class BeachShopValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        int checks = 0;
        Action<bool, string> check = (ok, name) =>
        {
            if (!ok) throw new InvalidOperationException(name);
            checks++;
        };
        var p = new BeachProgress(coins: 4500, crystals: 20, characters: 4095, milestones: 21);
        check(p.BuyWeapon(4) && p.Coins == 2700 && p.Crystals == 20 && p.OwnsWeapon(4), "Electric gun is exactly 1800 coins");
        check(!p.BuyWeapon(4) && p.Coins == 2700, "Duplicate gun never charges twice");
        check(p.BuyWeapon(1, true) && p.Coins == 2250 && p.Crystals == 20, "Explicit coin route does not debit crystals");
        check(p.BuyWeapon(2) && p.Coins == 2250 && p.Crystals == 16, "Explicit crystal route does not debit coins");
        var poor = new BeachProgress(coins: 449, crystals: 100);
        check(!poor.BuyWeapon(1, true) && poor.Coins == 449 && poor.Crystals == 100, "No automatic fallback to other currency");
        check(!poor.BuyEquipment(1) && poor.Coins == 449, "Module requires its base weapon");
        for (int i = 0; i < 10; i++)
        {
            if (i == 3 && !p.OwnsWeapon(3))
            {
                p.BuyWeapon(3, true);
            }

            int coins = p.Coins;
            int crystals = p.Crystals;
            var item = BeachLoadoutCatalog.Get(i);
            check(
                p.BuyEquipment(i) && p.Loadout.Owns(i) && p.Coins == coins - item.Coins && p.Crystals == crystals - item.Crystals,
                "Fixed equipment currency " + i
            );
            check(!p.BuyEquipment(i), "No duplicate equipment charge " + i);
            check(p.Loadout.Equip(i) && p.Loadout.Equipped(i), "Actual slot equipment " + i);
        }

        check(
            p.Loadout.Shoe == 6 && p.Loadout.Tool == 9 && p.Loadout.ModuleMask == 15,
            "Mutually exclusive shoes/tools; one module per gun"
        );
        check(
            BeachLoadoutCatalog.JumpRatio(-1) == 0.7f && BeachLoadoutCatalog.JumpRatio(4) == 1.1f && BeachLoadoutCatalog.JumpRatio(5) == 0.85f,
            "Absolute jump ratios"
        );
        p.Loadout.RecordTraining(3);
        p.Loadout.RecordVictory(1, 7);
        p.Loadout.RecordVictory(1, 7);
        check(!p.Loadout.ContractReady(3), "Repeated same task chapter does not count twice");
        p.Loadout.RecordVictory(2, 4);
        for (int i = 0; i < 5; i++)
        {
            check(p.Loadout.ContractReady(i), "Contract ready " + i);
            int coins = p.Coins;
            check(p.Loadout.ClaimContract(i, p) && p.Coins == coins + 100, "Already-owned reward converts once " + i);
            check(!p.Loadout.ClaimContract(i, p), "Contract claim idempotent " + i);
        }

        BeachProgress decoded;
        bool future;
        string raw = BeachSaveRepository.Encode(p);
        check(
            BeachSaveRepository.Decode(raw, out decoded, out future) && decoded.Loadout.OwnedMask == 1023 && decoded.Loadout.Shoe == 6 && decoded.Loadout.Tool == 9 && decoded.Loadout.ClaimedMask == 31 && decoded.Loadout.TaskChapterMask == 3 && decoded.CharacterMask == 4095 && decoded.MilestoneMask == 21,
            "Version 8 roundtrip preserves inventory and contracts"
        );
        check(
            !BeachSaveRepository.Decode(raw.Replace("\"shoe\":6", "\"shoe\":99"), out decoded, out future),
            "Malformed equipment rejected"
        );
        uint checksum = 2166136261;
        foreach (char c in "7:888:7:15:3:4095:1:2:0:1:2:3:1:17:0")
        {
            checksum ^= c;
            checksum = unchecked(checksum * 16777619);
        }

        string legacy = "{\"version\":7,\"coins\":888,\"crystals\":7,\"weaponMask\":15,\"selectedWeapon\":3,\"characterMask\":4095,\"campRewardDay\":1,\"campRewardCount\":2,\"weaponMastery\":[1,2,3,1],\"milestoneMask\":17,\"checksum\":\"" + checksum.ToString("X8") + "\"}";
        check(
            BeachSaveRepository.Decode(legacy, out decoded, out future) && decoded.Mastery(0) == 1 && decoded.Mastery(2) == 3 && decoded.Mastery(4) == 0 && decoded.Coins == 888 && decoded.Crystals == 7 && decoded.WeaponMask == 15 && decoded.SelectedWeapon == 3 && decoded.Loadout.Shoe == -1 && decoded.Loadout.OwnedMask == 0,
            "Independent v7 fixture migrates four masteries without granting fifth weapon"
        );
        var memory = new BeachEconomyValidation.Memory();
        memory.Data[BeachSaveRepository.Key] = legacy;
        var repo = new BeachSaveRepository(memory);
        var bank = repo.Load(null);
        check(
            repo.Save(bank) && new BeachSaveRepository(memory).Load(null).Coins == 888,
            "Migration is repeatable without refunds or loss"
        );
        memory.FailWrite = true;
        var next = bank.Copy();
        next.BuyEquipment(4);
        check(!repo.Save(next) && bank.Coins == 888 && !bank.OwnsWeapon(4), "Failed save does not mutate original wallet");
        check(
            BeachWeaponCatalog.Count == 5 && BeachWeaponCatalog.Get(4).Range == 16 && BeachWeaponCatalog.Get(4).Magazine == 12,
            "Electric weapon range and magazine"
        );
        var go = new GameObject("Transient charge test");
        try
        {
            var status = go.AddComponent<BeachEnemyStatus>();
            check(!status.ElectricHit() && status.ElectricCharges == 1, "First electric charge");
            check(!status.ElectricHit() && status.ElectricCharges == 2, "Second electric charge");
            check(
                status.ElectricHit() && status.ElectricCharges == 0 && !status.ElectricHit(),
                "Third charge triggers and immediate repeat is immune"
            );
            typeof(BeachEnemyStatus).GetField("electricImmuneUntil", Hidden).SetValue(status, Time.time - 1);
            status.ElectricHit();
            status.ClearElectricCharge();
            check(status.ElectricCharges == 0, "Target switch clears charges");
            status.ElectricHit();
            typeof(BeachEnemyStatus).GetField("electricUntil", Hidden).SetValue(status, Time.time - 1);
            check(!status.ElectricHit() && status.ElectricCharges == 1, "Expired charges restart at one");
            typeof(BeachEnemyStatus).GetMethod("OnDisable", Hidden).Invoke(status, null);
            check(status.ElectricCharges == 0, "Disable clears transient electric state");
            var player = go.AddComponent<PlayerController>();
            typeof(PlayerController).GetField("jumpHeight", Hidden).SetValue(player, 1.5f);
            player.SetLoadoutMovement(0.7f, 1);
            check(Mathf.Approximately(player.EffectiveJumpHeight, 1.05f), "Basic shoes height is original 70 percent");
            player.SetLoadoutMovement(1.1f, 0.92f);
            check(Mathf.Approximately(player.EffectiveJumpHeight, 1.65f), "Spring shoes height is original 110 percent");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }

        var trial = new BeachShopTrialSpec(4, p.Loadout);
        trial.Loadout.Equip(6);
        check(p.Loadout.Shoe == 6 && trial.Loadout.Shoe == -1, "Trial loadout is a deep copy");
        var run = new BeachRunModel();
        run.BeginShopTrial();
        check(
            run.IsShopTrial && run.IsTacticalPrototype && run.ClearWave() == 0,
            "Trial cannot clear campaign or receive completion reward"
        );
        return checks + " shop economy/save/charge/movement checks passed; independent fixtures and memory storage, Edit Mode.";
    }
}
