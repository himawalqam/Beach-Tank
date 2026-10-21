using System;

/// <summary>
/// Session progression. Kills pay immediately, including runs that end in defeat.
/// </summary>
public sealed class BeachAdventureModel
{
    public int Level { get; private set; } = 1;
    public int Experience { get; private set; }
    public int Kills { get; private set; }
    public int Coins { get; private set; }

    public int Needed => 25 + (Level - 1) * 15;

    public void Reset()
    {
        Level = 1;
        Experience = Kills = Coins = 0;
    }

    public void Restore(int level, int experience)
    {
        Level = Math.Max(1, Math.Min(15, level));
        Experience = Level == 15 ? 0 : Math.Max(0, Math.Min(Needed - 1, experience));
    }

    public int Defeat(bool boss, int bonus = 0)
    {
        Kills++;
        int reward = (boss ? 15 : 2) + Math.Max(0, bonus);
        Coins += reward;
        AddExperience(boss ? 45 : 10);
        return reward;
    }

    public void AddExperience(int amount)
    {
        if (Level < 15)
        {
            Experience += Math.Max(0, amount);
        }

        while (Level < 15 && Experience >= Needed)
        {
            Experience -= Needed;
            Level++;
        }

        if (Level == 15)
        {
            Experience = 0;
        }
    }
}
