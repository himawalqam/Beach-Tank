/// <summary>One price list for the shop, supplies and rescue prompts.</summary>
public static class BeachEconomy
{
    public const int AmmoCost = 12, HealingCost = 16, WaterRecoveryCost = 36, ReviveCost = 45;
    public static int SupplyCost(int index) => index == 0 ? AmmoCost : index == 1 ? HealingCost : WaterRecoveryCost;
    public static int CharacterCost(int index) => index == 1 ? 650 : index == 2 ? 450 : index == 3 ? 1000 : index == 4 ? 2400 : index == 5 ? 300
        : index >= 6 && index < BeachProgress.CharacterCount ? 400 + (index - 6) * 150 : 0;
    public static bool OwnsCharacter(BeachProgress wallet, int index) => OwnsCharacter(wallet, index, BeachRuntimeCapabilities.DeveloperVersion);
    // Development access is a build capability, never a permanent wallet grant.
    public static bool OwnsCharacter(BeachProgress wallet, int index, bool developer) => index >= 0 && index < BeachProgress.CharacterCount
        && (developer || index == 0 || wallet != null && wallet.OwnsCharacter(index));
}
