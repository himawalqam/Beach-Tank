/// <summary>One price list for the shop, supplies and rescue prompts.</summary>
public static class BeachEconomy
{
    public static int LegacyUpgradeRefund(int level)
    {
        level = System.Math.Max(0, System.Math.Min(5, level));
        return 100 * level + 75 * level * (level - 1) / 2;
    }
    public static int MasteryCost(int level) => 100 + System.Math.Max(0, level) * 100;
    public static bool CharacterUsesCrystals(int index) => index >= 3 && index < BeachProgress.CharacterCount && index != BeachCharacterCatalog.DefaultIndex;
    public static string CharacterCurrency(int index) => CharacterUsesCrystals(index) ? "海晶" : "金币";
    public const int AmmoCost = 12, HealingCost = 16, WaterRecoveryCost = 36, ReviveCrystalCost = 2;
    public static int BuildCost(BeachBuild card) => card == BeachBuild.Recovery ? 0 : card == BeachBuild.ElectricEel || card == BeachBuild.PowderRounds || card == BeachBuild.PiercingRounds ? 20
        : card == BeachBuild.TacticalReload || card == BeachBuild.ShoreHunter || card == BeachBuild.HuntingInstinct || card == BeachBuild.LastStand ? 15 : 10;
    public static int SupplyCost(int index) => index == 0 ? AmmoCost : index == 1 ? HealingCost : WaterRecoveryCost;
    public static int CharacterCost(int index) => index == 3 ? 2 : index == 4 ? 15 : index == 6 ? 3 : index == 7 ? 5
        : index == 8 ? 6 : index == 9 ? 8 : index == 10 ? 9 : index == 11 ? 11 : 0;
    public static bool OwnsCharacter(BeachProgress wallet, int index) => OwnsCharacter(wallet, index, BeachRuntimeCapabilities.DeveloperVersion);
    // Development access is a build capability, never a permanent wallet grant.
    public static bool OwnsCharacter(BeachProgress wallet, int index, bool developer) => index >= 3 && index < BeachProgress.CharacterCount
        && (index == BeachCharacterCatalog.DefaultIndex || wallet != null && wallet.OwnsCharacter(index));
    public static bool CanBuyCharacter(BeachProgress wallet, int index) => index >= 3 && index < BeachProgress.CharacterCount && wallet != null && (CharacterUsesCrystals(index)
        ? wallet.Crystals >= CharacterCost(index) : wallet.Coins >= CharacterCost(index));
}
