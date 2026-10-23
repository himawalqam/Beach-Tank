/// <summary>
/// One price list for the shop, supplies and rescue prompts.
/// </summary>
public static class BeachEconomy
{
    public static int LegacyUpgradeRefund(int level)
    {
        level = System.Math.Max(0, System.Math.Min(5, level));
        return 100 * level + 75 * level * (level - 1) / 2;
    }

    public static int CoinPrice(int basePrice) => basePrice <= 0 ? 0 : (int)(((long)basePrice * 3 + 1) / 2);

    public static int MasteryCost(int level) => CoinPrice(100 + System.Math.Max(0, level) * 100);

    public static bool CharacterUsesCrystals(int index) => index >= 3 && index < BeachProgress.CharacterCount && index != BeachCharacterCatalog.DefaultIndex;

    public static string CharacterCurrency(int index) => CharacterUsesCrystals(index) ? "海晶" : "金币";

    public const int AmmoCost = 150;
    public const int HealingCost = 24;
    public const int WaterRecoveryCost = 54;
    public const int ReviveCrystalCost = 2;
    public const int EnergyCrystalCost = 1;
    public const int BoatRepairCost = 45;
    public const int AmmoRefillAmount = 120;

    public static int BuildCost(BeachBuild card)
    {
        switch (card)
        {
            case BeachBuild.Recovery:
                return 0;
            case BeachBuild.ElectricEel:
            case BeachBuild.PowderRounds:
            case BeachBuild.PiercingRounds:
                return CoinPrice(20);
            case BeachBuild.TacticalReload:
            case BeachBuild.ShoreHunter:
            case BeachBuild.HuntingInstinct:
            case BeachBuild.LastStand:
                return CoinPrice(15);
            default:
                return CoinPrice(10);
        }
    }

    public static int SupplyCost(int index) => index == 0 ? AmmoCost : index == 1 ? HealingCost : WaterRecoveryCost;

    public static int CharacterCost(int index) => index == 3 ? 2 : index == 4 ? 15 : index == 6 ? 5 : index == 7 ? 5 : index == 8 ? 6 : index == 9 ? 8 : index == 10 ? 9 : index == 11 ? 11 : 0;

    public static bool OwnsCharacter(BeachProgress wallet, int index) => OwnsCharacter(wallet, index, BeachRuntimeCapabilities.DeveloperVersion);

    // Development access is a build capability, never a permanent wallet grant.
    public static bool OwnsCharacter(BeachProgress wallet, int index, bool developer) => index >= 3 && index < BeachProgress.CharacterCount && (developer || index == BeachCharacterCatalog.DefaultIndex || wallet != null && wallet.OwnsCharacter(index));

    public static bool OwnsWeapon(BeachProgress wallet, int index) => OwnsWeapon(wallet, index, BeachRuntimeCapabilities.DeveloperVersion);

    public static bool OwnsWeapon(BeachProgress wallet, int index, bool developer) => index >= 0 && index < BeachWeaponCatalog.Count && (developer || wallet != null && wallet.OwnsWeapon(index));

    public static int SelectedWeapon(BeachProgress wallet) => BeachRuntimeCapabilities.DeveloperVersion && BeachRuntimeCapabilities.TestWeapon >= 0 ? BeachRuntimeCapabilities.TestWeapon : wallet.SelectedWeapon;

    public static int SelectedWeapon(BeachProgress wallet, string character) => BeachWeaponCatalog.ForCharacter(character, SelectedWeapon(wallet));

    public static int UpgradeCost(BeachProgress wallet, string character) => MasteryCost(wallet.Mastery(SelectedWeapon(wallet, character)));

    public static bool CanUpgrade(BeachProgress wallet, string character) => wallet.OwnsWeapon(SelectedWeapon(wallet, character)) && wallet.Mastery(SelectedWeapon(wallet, character)) < BeachProgress.MaxMastery && wallet.Coins >= UpgradeCost(wallet, character);

    public static bool SelectWeapon(BeachProgress wallet, int index, string character) => BeachWeaponCatalog.CanUse(character, index) && (index != BeachWeaponCatalog.IronGuard || OwnsCharacter(wallet, 4)) && SelectWeapon(wallet, index);

    public static int UpgradeCost(BeachProgress wallet) => MasteryCost(wallet.Mastery(SelectedWeapon(wallet)));

    public static bool CanUpgrade(BeachProgress wallet) => wallet.OwnsWeapon(SelectedWeapon(wallet)) && wallet.Mastery(SelectedWeapon(wallet)) < BeachProgress.MaxMastery && wallet.Coins >= UpgradeCost(wallet);

    public static bool SelectWeapon(BeachProgress wallet, int index) => BeachRuntimeCapabilities.DeveloperVersion ? BeachRuntimeCapabilities.SelectTestWeapon(index) : wallet.SelectWeapon(index);

    public static bool CanBuyCharacter(BeachProgress wallet, int index) => index >= 3 && index < BeachProgress.CharacterCount && wallet != null && (CharacterUsesCrystals(index) ? wallet.Crystals >= CharacterCost(index) : wallet.Coins >= CharacterCost(index));
}
