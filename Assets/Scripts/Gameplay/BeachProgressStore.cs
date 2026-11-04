using System;
using UnityEngine;

/// <summary>
/// Only authority for permanent currency, inventory and weapon mastery.
/// </summary>
public sealed class BeachProgress
{
    public const int CharacterCount = 12;
    public const int MaxMastery = 3;
    private readonly int[] weaponMastery = new int[BeachWeaponCatalog.Count];
    private readonly int[] chapterStars = new int[BeachChapterCatalog.ChapterCount];
    private readonly int[] chapterGold = new int[BeachChapterCatalog.ChapterCount];

    public int Coins { get; private set; }
    public int Crystals { get; private set; }
    public int WeaponMask { get; private set; } = 1;
    public int CharacterMask { get; private set; } = 1;
    public int SelectedWeapon { get; private set; }
    public int CampRewardDay { get; private set; }
    public int CampRewardCount { get; private set; }
    public int MilestoneMask { get; private set; }
    public bool NeedsMilestoneMigration { get; internal set; }
    public bool NeedsChapterRewardMigration { get; internal set; }
    public BeachLoadoutState Loadout { get; private set; }

    public int UpgradeCost => BeachEconomy.MasteryCost(Mastery(SelectedWeapon));

    public bool CanUpgrade => Mastery(SelectedWeapon) < MaxMastery && Coins >= UpgradeCost;

    // Second argument is migration-only. No shared weapon level survives in the wallet.
    public BeachProgress(
        int coins = 0,
        int legacyWeaponLevel = 0,
        int weapons = 1,
        int selected = 0,
        int characters = 1,
        int crystals = 0,
        int[] mastery = null,
        int campDay = 0,
        int campCount = 0,
        int milestones = 0,
        BeachLoadoutState loadout = null,
        int[] stars = null,
        int[] paidGold = null
    )
    {
        Coins = Math.Max(0, coins);
        AddCoins(BeachEconomy.LegacyUpgradeRefund(legacyWeaponLevel));
        Crystals = Math.Max(0, crystals);
        WeaponMask = (weapons & ((1 << BeachWeaponCatalog.Count) - 1)) | 1;
        CharacterMask = (characters & ((1 << CharacterCount) - 1)) | 1;
        if (OwnsCharacter(4))
        {
            WeaponMask |= 1 << BeachWeaponCatalog.IronGuard;
        }

        SelectedWeapon = Mathf.Clamp(selected, 0, BeachWeaponCatalog.Count - 1);
        if (!OwnsWeapon(SelectedWeapon))
        {
            SelectedWeapon = 0;
        }

        if (mastery != null)
        {
            for (int i = 0; i < Math.Min(mastery.Length, weaponMastery.Length); i++)
            {
                weaponMastery[i] = OwnsWeapon(i) ? Mathf.Clamp(mastery[i], 0, MaxMastery) : 0;
            }
        }

        CampRewardDay = Math.Max(0, campDay);
        CampRewardCount = Mathf.Clamp(campCount, 0, BeachRewardService.CampDailyLimit);
        MilestoneMask = milestones & 31;
        Loadout = loadout != null ? loadout.Copy() : new BeachLoadoutState();
        if (stars != null) Array.Copy(stars, chapterStars, Math.Min(stars.Length, chapterStars.Length));
        if (paidGold != null) Array.Copy(paidGold, chapterGold, Math.Min(paidGold.Length, chapterGold.Length));
    }

    public int Mastery(int index) => index >= 0 && index < weaponMastery.Length ? weaponMastery[index] : 0;

    public int[] CopyMastery() => (int[])weaponMastery.Clone();

    public int BestChapterStars(int chapter) => chapter >= 1 && chapter <= chapterStars.Length ? chapterStars[chapter - 1] : 0;

    public int PaidChapterGold(int chapter) => chapter >= 1 && chapter <= chapterGold.Length ? chapterGold[chapter - 1] : 0;

    public int[] CopyChapterStars() => (int[])chapterStars.Clone();

    public int[] CopyChapterGold() => (int[])chapterGold.Clone();

    internal int ClaimChapterGold(int chapter, int stars)
    {
        if (chapter < 1 || chapter > chapterStars.Length || stars < 1 || stars > 3) return 0;
        int index = chapter - 1;
        if (stars <= chapterStars[index]) return 0;
        int total = BeachChapterRating.Gold(chapter, stars);
        int reward = Math.Max(0, total - chapterGold[index]);
        chapterStars[index] = stars;
        chapterGold[index] = Math.Max(chapterGold[index], total);
        AddCoins(reward);
        return reward;
    }

    public void MigrateChapterRewards(int unlockedChapter)
    {
        if (!NeedsChapterRewardMigration) return;
        int clearedThrough = Math.Max(0, Math.Min(chapterStars.Length, unlockedChapter - 1));
        for (int milestone = 0; milestone < 5; milestone++)
        {
            if ((MilestoneMask & (1 << milestone)) != 0)
            {
                clearedThrough = Math.Max(clearedThrough, (milestone + 1) * 5);
            }
        }

        for (int chapter = 1; chapter <= chapterStars.Length; chapter++)
        {
            bool cleared = chapter <= clearedThrough || (Loadout.ChapterMask & (1 << (chapter - 1))) != 0;
            if (!cleared || chapterStars[chapter - 1] != 0) continue;
            chapterStars[chapter - 1] = 1;
            chapterGold[chapter - 1] = BeachChapterRating.Gold(chapter, 1);
        }

        NeedsChapterRewardMigration = false;
    }

    public BeachProgress Copy() => new BeachProgress(
        Coins,
        0,
        WeaponMask,
        SelectedWeapon,
        CharacterMask,
        Crystals,
        weaponMastery,
        CampRewardDay,
        CampRewardCount,
        MilestoneMask,
        Loadout,
        chapterStars,
        chapterGold
    ) {
        NeedsMilestoneMigration = NeedsMilestoneMigration,
        NeedsChapterRewardMigration = NeedsChapterRewardMigration
    };

    public void CopyFrom(BeachProgress value)
    {
        Coins = value.Coins;
        Crystals = value.Crystals;
        WeaponMask = value.WeaponMask;
        CharacterMask = value.CharacterMask;
        MilestoneMask = value.MilestoneMask;
        NeedsMilestoneMigration = value.NeedsMilestoneMigration;
        NeedsChapterRewardMigration = value.NeedsChapterRewardMigration;
        SelectedWeapon = value.SelectedWeapon;
        CampRewardDay = value.CampRewardDay;
        CampRewardCount = value.CampRewardCount;
        Array.Copy(value.weaponMastery, weaponMastery, weaponMastery.Length);
        Array.Copy(value.chapterStars, chapterStars, chapterStars.Length);
        Array.Copy(value.chapterGold, chapterGold, chapterGold.Length);
        Loadout = value.Loadout.Copy();
    }

    public void AddCoins(int amount)
    {
        if (amount > 0)
        {
            Coins = (int)Math.Min(int.MaxValue, (long)Coins + amount);
        }
    }

    public void AddCrystals(int amount)
    {
        if (amount > 0)
        {
            Crystals = (int)Math.Min(int.MaxValue, (long)Crystals + amount);
        }
    }

    public bool TrySpendCoins(int amount)
    {
        if (amount <= 0 || Coins < amount) return false;
        Coins -= amount;
        return true;
    }

    public bool TrySpendCrystals(int amount)
    {
        if (amount <= 0 || Crystals < amount) return false;
        Crystals -= amount;
        return true;
    }

    public bool OwnsWeapon(int index) => index >= 0 && index < BeachWeaponCatalog.Count && (WeaponMask & (1 << index)) != 0;

    public bool OwnsCharacter(int index) => index >= 0 && index < CharacterCount && (CharacterMask & (1 << index)) != 0;

    public bool GrantCharacter(int index)
    {
        if (index < 0 || index >= CharacterCount || OwnsCharacter(index)) return false;
        CharacterMask |= 1 << index;
        if (index == 4)
        {
            WeaponMask |= 1 << BeachWeaponCatalog.IronGuard;
        }

        return true;
    }

    public bool SelectWeapon(int index)
    {
        if (!OwnsWeapon(index) || index == BeachWeaponCatalog.IronGuard && !OwnsCharacter(4)) return false;
        SelectedWeapon = index;
        return true;
    }

    public bool BuyMastery() => BuyMastery(SelectedWeapon);

    public bool BuyMastery(int index)
    {
        if (!OwnsWeapon(index) || index == BeachWeaponCatalog.IronGuard && !OwnsCharacter(4) || Mastery(index) >= MaxMastery || !TrySpendCoins(BeachEconomy.MasteryCost(Mastery(index))))
        {
            return false;
        }

        weaponMastery[index]++;
        return true;
    }

    public bool BuyWeapon(int index, bool coins = false)
    {
        if (index < 1 || index >= BeachWeaponCatalog.Count || index == BeachWeaponCatalog.IronGuard || OwnsWeapon(index))
        {
            return false;
        }

        if (coins)
        {
            // 三把新枪只走海晶：即使价格表被改回，金币路径也必须保持关闭。
            if (BeachWeaponCatalog.IsCrystalOnly(index)) return false;
            int price = BeachWeaponCatalog.CoinCost(index);
            if (price <= 0 || !TrySpendCoins(price)) return false;
        }
        else if (!TrySpendCrystals(BeachWeaponCatalog.Cost(index))) return false;
        WeaponMask |= 1 << index;
        SelectedWeapon = index;
        return true;
    }

    public bool BuyEquipment(int id)
    {
        if (!BeachLoadoutCatalog.Valid(id) || Loadout.Owns(id)) return false;
        var item = BeachLoadoutCatalog.Get(id);
        if (item.Kind == BeachLoadoutKind.Module && !OwnsWeapon(item.Weapon)) return false;
        if (item.Crystals > 0 ? !TrySpendCrystals(item.Crystals) : !TrySpendCoins(item.Coins)) return false;
        Loadout.Unlock(id);
        return true;
    }

    public bool BuyCharacter(int index, int cost)
    {
        if (index < 3 || index >= CharacterCount || index == BeachCharacterCatalog.DefaultIndex || OwnsCharacter(index) || cost != BeachEconomy.CharacterCost(index))
        {
            return false;
        }

        bool paid = BeachEconomy.CharacterUsesCrystals(index) ? TrySpendCrystals(cost) : TrySpendCoins(cost);
        if (!paid) return false;
        return GrantCharacter(index);
    }

    public bool TryClaimChapterSupport(int chapter)
    {
        // Legacy entry point: chapter clears no longer grant crystals.
        return false;
    }

    public bool ClaimMilestone(int chapter)
    {
        // Existing receipts remain readable, but milestones no longer grant crystals.
        return false;
    }

    public void MigrateMilestones(int unlockedChapter)
    {
        if (!NeedsMilestoneMigration) return;
        for (int chapter = 5; chapter < unlockedChapter; chapter += 5)
        {
            MilestoneMask |= 1 << (chapter / 5 - 1);
        }

        NeedsMilestoneMigration = false;
    }

    public int CampRewardsRemaining(int day) => CampRewardDay == day ? BeachRewardService.CampDailyLimit - CampRewardCount : day > CampRewardDay ? BeachRewardService.CampDailyLimit : 0;

    internal bool ClaimCampReward(int day)
    {
        if (CampRewardsRemaining(day) <= 0) return false;
        if (CampRewardDay != day)
        {
            CampRewardDay = day;
            CampRewardCount = 0;
        }

        CampRewardCount++;
        AddCrystals(1);
        return true;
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
        return repository.Load(() => new BeachProgress(
            PlayerPrefs.GetInt("BeachTank.Progress.v1.Coins", 0),
            PlayerPrefs.GetInt("BeachTank.Progress.v1.WeaponLevel", 0)
        ) { NeedsChapterRewardMigration = true });
    }

    public static BeachProgress Load(BeachProfile profile, BeachCharacterCatalog catalog)
    {
        var progress = Load();
        if (profile != null && progress.NeedsChapterRewardMigration)
        {
            var next = progress.Copy();
            next.MigrateChapterRewards(profile.unlockedChapter);
            if (Save(next))
            {
                progress.CopyFrom(next);
            }
        }

        if (profile != null && progress.NeedsMilestoneMigration)
        {
            var next = progress.Copy();
            next.MigrateMilestones(profile.unlockedChapter);
            if (Save(next))
            {
                progress.CopyFrom(next);
            }
        }

        if (profile == null || !profile.NeedsOwnershipMigration || catalog == null || catalog.characters == null) return progress;
        var merged = progress.Copy();
        bool complete = true;
        foreach (string id in profile.LegacyCharacterIds)
        {
            int index = Array.FindIndex(catalog.characters, e => e != null && e.id == id);
            if (index < 0 || index >= BeachProgress.CharacterCount)
            {
                complete = false;
                continue;
            }

            merged.GrantCharacter(index);
        }
        // Profile still contains the old IDs until a durable wallet write succeeds.
        if (Save(merged))
        {
            progress.CopyFrom(merged);
            if (complete)
            {
                profile.CompleteOwnershipMigration();
                BeachProfileStore.Save(profile);
            }
        }

        return progress;
    }

    public static bool Save(BeachProgress progress) => repository != null && repository.Save(progress);
}
