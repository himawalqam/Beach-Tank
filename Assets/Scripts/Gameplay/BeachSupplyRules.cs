/// <summary>
/// Supply eligibility is shared by the view and reward gate.
/// </summary>
public static class BeachSupplyRules
{
    public static bool NeedsAmmo(int reserve, int capacity) => capacity > 0 && reserve <= capacity * 2 && reserve < WeaponAmmo.ReserveLimit;

    public static bool NeedsHealing(float current, float maximum, bool dead) => !dead && current > 0f && current < maximum;

    public static bool CanOffer(int index, PlayerCombat combat, Health health, PlayerWaterRefuge refuge)
    {
        if (combat == null || health == null || health.IsDead) return false;
        switch (index)
        {
            case 0:
                return NeedsAmmo(combat.ReserveAmmo, combat.MaxAmmo);
            case 1:
                return NeedsHealing(health.CurrentHealth, health.MaxHealth, health.IsDead);
            case 2:
                return refuge != null && !refuge.RecoveryUnlocked;
            default:
                return false;
        }
    }
}

/// <summary>
/// One invitation per depletion, rearmed by receiving ammunition or starting a new run.
/// </summary>
public sealed class BeachAmmoInvitation
{
    private bool invited;

    public void Reset() => invited = false;

    public bool TryInvite(bool inCombat, int total)
    {
        if (total > 0)
        {
            invited = false;
            return false;
        }

        if (!inCombat || total != 0 || invited) return false;
        invited = true;
        return true;
    }
}

/// <summary>
/// One low-health invitation and verified recovery per stage, retained across chapter checkpoints.
/// </summary>
public sealed class BeachHealthRecovery
{
    public const float Threshold = 20f;

    public int OfferedMask { get; private set; }
    public int UsedMask { get; private set; }

    public void Reset()
    {
        OfferedMask = UsedMask = 0;
    }

    public void Restore(int offered, int used)
    {
        OfferedMask = offered & 7;
        UsedMask = used & OfferedMask & 7;
    }

    private static int StageBit(int wave) => wave >= 1 && wave <= BeachRunModel.WaveCount ? 1 << (wave - 1) : 0;

    public bool TryOffer(bool inCombat, int wave, float health)
    {
        int bit = StageBit(wave);
        if (!inCombat || bit == 0 || float.IsNaN(health) || float.IsInfinity(health) || health <= 0f || health >= Threshold || (OfferedMask & bit) != 0)
        {
            return false;
        }

        OfferedMask |= bit;
        return true;
    }

    public bool CanHeal(int wave, float health, float maximum)
    {
        int bit = StageBit(wave);
        return bit != 0 && (OfferedMask & bit) != 0 && (UsedMask & bit) == 0 && !float.IsNaN(health) && !float.IsInfinity(health) && !float.IsNaN(maximum) && !float.IsInfinity(maximum) && health > 0f && health < maximum;
    }

    public bool TryHeal(int wave, Health health)
    {
        if (health == null || health.IsDead || !CanHeal(wave, health.CurrentHealth, health.MaxHealth) || health.Heal(health.MaxHealth) <= 0f)
        {
            return false;
        }

        UsedMask |= StageBit(wave);
        return true;
    }
}
