using System;
using UnityEngine;

/// <summary>Only authority for permanent currency, inventory and weapon mastery.</summary>
public sealed class BeachProgress
{
    public const int CharacterCount = 12, MaxMastery = 3;
    private readonly int[] weaponMastery = new int[BeachWeaponCatalog.Count];
    public int Coins { get; private set; }
    public int Crystals { get; private set; }
    public int WeaponMask { get; private set; } = 1;
    public int CharacterMask { get; private set; } = 1;
    public int SelectedWeapon { get; private set; }
    public int CampRewardDay { get; private set; }
    public int CampRewardCount { get; private set; }
    public int UpgradeCost => BeachEconomy.MasteryCost(Mastery(SelectedWeapon));
    public bool CanUpgrade => Mastery(SelectedWeapon) < MaxMastery && Coins >= UpgradeCost;

    // Second argument is migration-only. No shared weapon level survives in the wallet.
    public BeachProgress(int coins = 0, int legacyWeaponLevel = 0, int weapons = 1, int selected = 0,
        int characters = 1, int crystals = 0, int[] mastery = null, int campDay = 0, int campCount = 0)
    {
        Coins = Math.Max(0, coins); AddCoins(BeachEconomy.LegacyUpgradeRefund(legacyWeaponLevel));
        Crystals = Math.Max(0, crystals);
        WeaponMask = (weapons & ((1 << BeachWeaponCatalog.Count) - 1)) | 1;
        CharacterMask = (characters & ((1 << CharacterCount) - 1)) | 1;
        SelectedWeapon = Mathf.Clamp(selected, 0, BeachWeaponCatalog.Count - 1);
        if (!OwnsWeapon(SelectedWeapon)) SelectedWeapon = 0;
        if (mastery != null) for (int i = 0; i < Math.Min(mastery.Length, weaponMastery.Length); i++)
            weaponMastery[i] = OwnsWeapon(i) ? Mathf.Clamp(mastery[i], 0, MaxMastery) : 0;
        CampRewardDay = Math.Max(0, campDay); CampRewardCount = Mathf.Clamp(campCount, 0, BeachRewardService.CampDailyLimit);
    }
    public int Mastery(int index) => index >= 0 && index < weaponMastery.Length ? weaponMastery[index] : 0;
    public int[] CopyMastery() => (int[])weaponMastery.Clone();
    public BeachProgress Copy() => new BeachProgress(Coins, 0, WeaponMask, SelectedWeapon, CharacterMask,
        Crystals, weaponMastery, CampRewardDay, CampRewardCount);
    public void CopyFrom(BeachProgress value)
    {
        Coins = value.Coins; Crystals = value.Crystals; WeaponMask = value.WeaponMask; CharacterMask = value.CharacterMask;
        SelectedWeapon = value.SelectedWeapon; CampRewardDay = value.CampRewardDay; CampRewardCount = value.CampRewardCount;
        Array.Copy(value.weaponMastery, weaponMastery, weaponMastery.Length);
    }
    public void AddCoins(int amount) { if (amount > 0) Coins = (int)Math.Min(int.MaxValue, (long)Coins + amount); }
    public void AddCrystals(int amount) { if (amount > 0) Crystals = (int)Math.Min(int.MaxValue, (long)Crystals + amount); }
    public bool TrySpendCoins(int amount) { if (amount <= 0 || Coins < amount) return false; Coins -= amount; return true; }
    public bool TrySpendCrystals(int amount) { if (amount <= 0 || Crystals < amount) return false; Crystals -= amount; return true; }
    public bool OwnsWeapon(int index) => index >= 0 && index < BeachWeaponCatalog.Count && (WeaponMask & (1 << index)) != 0;
    public bool OwnsCharacter(int index) => index >= 0 && index < CharacterCount && (CharacterMask & (1 << index)) != 0;
    public bool GrantCharacter(int index)
    {
        if (index < 0 || index >= CharacterCount || OwnsCharacter(index)) return false;
        CharacterMask |= 1 << index; return true;
    }
    public bool SelectWeapon(int index) { if (!OwnsWeapon(index)) return false; SelectedWeapon = index; return true; }
    public bool BuyMastery()
    {
        if (!CanUpgrade || !TrySpendCoins(UpgradeCost)) return false;
        weaponMastery[SelectedWeapon]++; return true;
    }
    public bool BuyWeapon(int index)
    {
        if (index < 1 || index >= BeachWeaponCatalog.Count || OwnsWeapon(index) || !TrySpendCoins(BeachWeaponCatalog.Cost(index))) return false;
        WeaponMask |= 1 << index; SelectedWeapon = index; return true;
    }
    public bool BuyCharacter(int index, int cost)
    {
        if (index < 3 || index >= CharacterCount || OwnsCharacter(index)) return false;
        bool paid = BeachEconomy.CharacterUsesCrystals(index) ? TrySpendCrystals(cost) : TrySpendCoins(cost);
        if (!paid) return false; CharacterMask |= 1 << index; return true;
    }
    public int CampRewardsRemaining(int day) => CampRewardDay == day ? BeachRewardService.CampDailyLimit - CampRewardCount : day > CampRewardDay ? BeachRewardService.CampDailyLimit : 0;
    internal bool ClaimCampReward(int day)
    {
        if (CampRewardsRemaining(day) <= 0) return false;
        if (CampRewardDay != day) { CampRewardDay = day; CampRewardCount = 0; }
        CampRewardCount++; AddCrystals(1); return true;
    }
}

public static class BeachProgressStore
{
    private static BeachSaveRepository repository;
    public static string Status => repository != null ? repository.Status : "";
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => repository = null;
    public static BeachProgress Load()
    {
        repository = new BeachSaveRepository(new BeachPlatformStorage());
        return repository.Load(() => new BeachProgress(PlayerPrefs.GetInt("BeachTank.Progress.v1.Coins", 0),
            PlayerPrefs.GetInt("BeachTank.Progress.v1.WeaponLevel", 0)));
    }
    public static BeachProgress Load(BeachProfile profile, BeachCharacterCatalog catalog)
    {
        var progress = Load();
        if (profile == null || !profile.NeedsOwnershipMigration || catalog == null || catalog.characters == null) return progress;
        var merged = progress.Copy(); bool complete = true;
        foreach (string id in profile.LegacyCharacterIds)
        {
            int index = Array.FindIndex(catalog.characters, e => e != null && e.id == id);
            if (index < 0 || index >= BeachProgress.CharacterCount) { complete = false; continue; }
            merged.GrantCharacter(index);
        }
        // Profile still contains the old IDs until a durable wallet write succeeds.
        if (Save(merged))
        {
            progress.CopyFrom(merged);
            if (complete) { profile.CompleteOwnershipMigration(); BeachProfileStore.Save(profile); }
        }
        return progress;
    }
    public static bool Save(BeachProgress progress) => repository != null && repository.Save(progress);
}
