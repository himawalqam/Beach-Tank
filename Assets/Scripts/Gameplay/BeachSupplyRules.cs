/// <summary>Supply eligibility is shared by the view and reward gate.</summary>
public static class BeachSupplyRules
{
    public static bool NeedsAmmo(int reserve, int capacity) => capacity > 0 && reserve <= capacity * 2 && reserve < WeaponAmmo.ReserveLimit;
    public static bool NeedsHealing(float current, float maximum, bool dead) => !dead && current > 0f && current < maximum;
    public static bool CanOffer(int index, PlayerCombat combat, Health health, PlayerWaterRefuge refuge)
    {
        if (combat == null || health == null || health.IsDead) return false;
        switch (index)
        {
            case 0: return NeedsAmmo(combat.ReserveAmmo, combat.MaxAmmo);
            case 1: return NeedsHealing(health.CurrentHealth, health.MaxHealth, health.IsDead);
            case 2: return refuge != null && !refuge.RecoveryUnlocked;
            default: return false;
        }
    }
}

/// <summary>One invitation per depletion, rearmed by receiving ammunition or starting a new run.</summary>
public sealed class BeachAmmoInvitation
{
    private bool invited;
    public void Reset() => invited = false;
    public bool TryInvite(bool inCombat, int total)
    {
        if (total > 0) { invited = false; return false; }
        if (!inCombat || total != 0 || invited) return false;
        invited = true;
        return true;
    }
}
