using UnityEngine;

public sealed class BeachProgress
{
    public const int MaxWeaponLevel = 5;
    public int Coins { get; private set; }
    public int WeaponLevel { get; private set; }
    public int UpgradeCost => 80 + WeaponLevel * 40;
    public bool CanUpgrade => WeaponLevel < MaxWeaponLevel && Coins >= UpgradeCost;

    public BeachProgress(int coins = 0, int level = 0)
    {
        Coins = Mathf.Max(0, coins);
        WeaponLevel = Mathf.Clamp(level, 0, MaxWeaponLevel);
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
