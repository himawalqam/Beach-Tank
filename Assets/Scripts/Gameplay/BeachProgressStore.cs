using UnityEngine;

public sealed class BeachProgress
{
    public const int MaxWeaponLevel = 5;
    // Stable catalog slots: the original six stay in place, supplied models append after them.
    public const int CharacterCount = 12;
    public int Coins { get; private set; }
    public int WeaponLevel { get; private set; }
    public int WeaponMask { get; private set; } = 1;
    public int SelectedWeapon { get; private set; }
    public int CharacterMask { get; private set; } = 1;
    public int UpgradeCost => 100 + WeaponLevel * 75;
    public bool CanUpgrade => WeaponLevel < MaxWeaponLevel && Coins >= UpgradeCost;

    public BeachProgress(int coins = 0, int level = 0, int weapons = 1, int selected = 0, int characters = 1)
    {
        Coins = Mathf.Max(0, coins);
        WeaponLevel = Mathf.Clamp(level, 0, MaxWeaponLevel);
        WeaponMask = (weapons & ((1 << BeachWeaponCatalog.Count) - 1)) | 1;
        SelectedWeapon = Mathf.Clamp(selected, 0, BeachWeaponCatalog.Count - 1);
        if (!OwnsWeapon(SelectedWeapon)) SelectedWeapon = 0;
        CharacterMask = (characters & ((1 << CharacterCount) - 1)) | 1;
    }

    public void AddCoins(int amount)
    {
        if (amount > 0) Coins = (int)System.Math.Min(int.MaxValue, (long)Coins + amount);
    }

    public bool BuyUpgrade()
    {
        if (!CanUpgrade) return false;
        Coins -= UpgradeCost;
        WeaponLevel++;
        return true;
    }

    public bool TrySpendCoins(int amount)
    {
        if (amount <= 0 || Coins < amount) return false;
        Coins -= amount; return true;
    }
    public bool OwnsWeapon(int index) => index >= 0 && index < BeachWeaponCatalog.Count && (WeaponMask & (1 << index)) != 0;
    public bool OwnsCharacter(int index) => index >= 0 && index < CharacterCount && (CharacterMask & (1 << index)) != 0;
    public bool SelectWeapon(int index) { if (!OwnsWeapon(index)) return false; SelectedWeapon = index; return true; }
    public bool BuyWeapon(int index)
    {
        if (index < 1 || index >= BeachWeaponCatalog.Count || OwnsWeapon(index)) return false;
        int cost = BeachWeaponCatalog.Cost(index);
        if (Coins < cost) return false;
        Coins -= cost; WeaponMask |= 1 << index; SelectedWeapon = index; return true;
    }
    public bool BuyCharacter(int index, int cost)
    {
        if (index < 1 || index >= CharacterCount || cost <= 0 || OwnsCharacter(index) || Coins < cost) return false;
        Coins -= cost; CharacterMask |= 1 << index; return true;
    }
    public bool GrantRewardedUpgrade()
    {
        if (WeaponLevel >= MaxWeaponLevel) return false;
        WeaponLevel++; return true;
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
    public static bool Save(BeachProgress progress) => repository != null && repository.Save(progress);
}
