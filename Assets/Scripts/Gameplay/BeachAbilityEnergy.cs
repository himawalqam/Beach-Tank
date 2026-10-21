using System;

/// <summary>
/// Chapter energy and activation limits. Stage changes never refill either budget.
/// </summary>
public sealed class BeachAbilityEnergy
{
    public const int Capacity = 100;
    public const int DashCost = 5;
    public const int AdAmount = 50;
    public const int DashUseLimit = 5;
    public const int SkillUseLimit = 3;

    public int Dash { get; private set; } = Capacity;
    public int Skill { get; private set; } = Capacity;
    public int DashUses { get; private set; }
    public int SkillUses { get; private set; }

    public int DashUsesRemaining => DashUseLimit - DashUses;

    public int SkillUsesRemaining => SkillUseLimit - SkillUses;

    public bool DashAdUsed { get; private set; }
    public bool SkillAdUsed { get; private set; }

    public void Reset()
    {
        Dash = Skill = Capacity;
        DashUses = SkillUses = 0;
        DashAdUsed = SkillAdUsed = false;
    }

    public void Restore(int dash, int skill, bool dashAd, bool skillAd, int dashUses = 0, int skillUses = 0)
    {
        Dash = Math.Max(0, Math.Min(Capacity, dash));
        Skill = Math.Max(0, Math.Min(Capacity, skill));
        DashAdUsed = dashAd;
        SkillAdUsed = skillAd;
        DashUses = Math.Max(0, Math.Min(DashUseLimit, dashUses));
        SkillUses = Math.Max(0, Math.Min(SkillUseLimit, skillUses));
    }

    public bool CanSpend(bool dash, int cost) => cost > 0 && (dash ? DashUsesRemaining : SkillUsesRemaining) > 0 && (dash ? Dash : Skill) >= cost;

    public bool Spend(bool dash, int cost)
    {
        if (!CanSpend(dash, cost)) return false;
        if (dash)
        {
            Dash -= cost;
            DashUses++;
        }
        else
        {
            Skill -= cost;
            SkillUses++;
        }

        return true;
    }

    public static int RefillUses(bool dash) => ((dash ? DashUseLimit : SkillUseLimit) + 1) / 2;

    public bool CanRefill(bool dash, int skillCost) => dash ? DashUsesRemaining == 0 || Dash < DashCost : SkillUsesRemaining == 0 || Skill < skillCost;

    public bool Refill(bool dash, int skillCost)
    {
        if (!CanRefill(dash, skillCost)) return false;
        if (dash)
        {
            Dash = Math.Min(Capacity, Dash + AdAmount);
            DashUses = Math.Max(0, DashUses - RefillUses(true));
            DashAdUsed = true;
        }
        else
        {
            Skill = Math.Min(Capacity, Skill + AdAmount);
            SkillUses = Math.Max(0, SkillUses - RefillUses(false));
            SkillAdUsed = true;
        }

        return true;
    }
}
