using System;

/// <summary>Two finite chapter budgets. Stage changes never refill either budget.</summary>
public sealed class BeachAbilityEnergy
{
    public const int Capacity = 100, DashCost = 5, AdAmount = 50;
    public int Dash { get; private set; } = Capacity;
    public int Skill { get; private set; } = Capacity;
    public bool DashAdUsed { get; private set; }
    public bool SkillAdUsed { get; private set; }
    public void Reset() { Dash = Skill = Capacity; DashAdUsed = SkillAdUsed = false; }
    public void Restore(int dash, int skill, bool dashAd, bool skillAd)
    { Dash = Math.Max(0, Math.Min(Capacity, dash)); Skill = Math.Max(0, Math.Min(Capacity, skill)); DashAdUsed = dashAd; SkillAdUsed = skillAd; }
    public bool CanSpend(bool dash, int cost) => cost > 0 && (dash ? Dash : Skill) >= cost;
    public bool Spend(bool dash, int cost)
    {
        if (!CanSpend(dash, cost)) return false;
        if (dash) Dash -= cost; else Skill -= cost;
        return true;
    }
    public bool CanRefill(bool dash, int skillCost) => dash ? !DashAdUsed && Dash < DashCost : !SkillAdUsed && Skill < skillCost;
    public bool Refill(bool dash, int skillCost)
    {
        if (!CanRefill(dash, skillCost)) return false;
        if (dash) { Dash = Math.Min(Capacity, Dash + AdAmount); DashAdUsed = true; }
        else { Skill = Math.Min(Capacity, Skill + AdAmount); SkillAdUsed = true; }
        return true;
    }
}
