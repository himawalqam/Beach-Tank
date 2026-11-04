public enum BeachBossMove
{
    Hold,
    Approach,
    Strafe,
    Retreat,
    Reposition
}

public enum BeachBossAttack
{
    None = -1,
    Claw,
    HornRush,
    LeapSlam,
    TailSweep,
    Fireballs,
    Breath,
    WingGust,
    AirRain,
    Roar,
    Guard
}

/// <summary>Decisions use observed combat facts, never player input or future positions.</summary>
public static class BeachBossTactics
{
    public static bool AbandonRoute(bool reached, float stalledFor, float travellingFor)
    {
        return !reached && (stalledFor > 1.4f || travellingFor > 5f);
    }

    public static BeachBossMove Move(int kind, float distance, bool visible, bool behind, bool linked,
        float health, bool stalled, bool reposition, bool early)
    {
        if (stalled || !visible || reposition) return BeachBossMove.Reposition;
        if (kind == 0 && distance > 7f) return BeachBossMove.Approach;
        float range = kind == 0 ? 6f : kind == 1 ? 15f : kind == 2 ? 14f : health > 0.66f ? 8f : health > 0.33f ? 16f : 11f;
        if (distance > range + 3f) return BeachBossMove.Approach;
        if (distance < range - 4f || behind && distance < 7f) return BeachBossMove.Retreat;
        if (early) return BeachBossMove.Hold;
        return BeachBossMove.Strafe;
    }

    public static BeachBossAttack Attack(int kind, float distance, bool visible, bool chargeRoute, bool behind,
        bool linked, float health, int last, int cooling, bool early)
    {
        if (!visible || distance > 30f) return BeachBossAttack.None;
        BeachBossAttack first;
        BeachBossAttack second;
        if (kind == 0)
        {
            first = behind && distance <= 7f && !early ? BeachBossAttack.TailSweep : distance <= 7f ? BeachBossAttack.Claw : BeachBossAttack.HornRush;
            second = distance <= 7f ? BeachBossAttack.LeapSlam : BeachBossAttack.None;
        }
        else if (kind == 1)
        {
            first = linked ? BeachBossAttack.Guard : distance < 7f ? BeachBossAttack.TailSweep : BeachBossAttack.Fireballs;
            second = distance < 7f ? BeachBossAttack.Fireballs : BeachBossAttack.AirRain;
            if (linked && (last == (int)BeachBossAttack.Guard || (cooling & (1 << (int)BeachBossAttack.Guard)) != 0))
            {
                first = BeachBossAttack.Fireballs;
            }
        }
        else if (kind == 2)
        {
            first = distance <= 18f ? BeachBossAttack.Breath : BeachBossAttack.WingGust;
            second = distance <= 18f ? BeachBossAttack.WingGust : BeachBossAttack.AirRain;
        }
        else
        {
            first = health > 0.66f ? distance <= 7f ? BeachBossAttack.Claw : BeachBossAttack.HornRush
                : health > 0.33f ? BeachBossAttack.WingGust : distance > 18f ? BeachBossAttack.AirRain : BeachBossAttack.Breath;
            second = health > 0.66f ? BeachBossAttack.Breath : health > 0.33f && linked ? BeachBossAttack.Guard : BeachBossAttack.Fireballs;
        }

        if (Available(first, distance, chargeRoute, last, cooling)) return first;
        if (Available(second, distance, chargeRoute, last, cooling)) return second;
        // If geometry leaves only the previous action feasible, its cooldown still bounds a repeat.
        if (Available(first, distance, chargeRoute, -1, cooling)) return first;
        if (Available(second, distance, chargeRoute, -1, cooling)) return second;
        return BeachBossAttack.None;
    }

    private static bool Available(BeachBossAttack attack, float distance, bool chargeRoute, int last, int cooling)
    {
        if (attack == BeachBossAttack.None || (int)attack == last || (cooling & (1 << (int)attack)) != 0) return false;
        if (attack == BeachBossAttack.HornRush) return chargeRoute && distance >= 8f && distance <= 24f;
        if (attack == BeachBossAttack.LeapSlam) return chargeRoute && distance <= 8f;
        if (attack == BeachBossAttack.Claw || attack == BeachBossAttack.TailSweep) return distance <= 7f;
        if (attack == BeachBossAttack.Breath) return distance <= 18f;
        return true;
    }
}
