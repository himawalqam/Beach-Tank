public sealed class BeachShopTrialSpec
{
    public readonly int Weapon;
    public readonly BeachLoadoutState Loadout;

    public BeachShopTrialSpec(int weapon, BeachLoadoutState loadout)
    {
        Weapon = UnityEngine.Mathf.Clamp(weapon, 0, BeachWeaponCatalog.Count - 1);
        Loadout = loadout.Copy();
    }
}
