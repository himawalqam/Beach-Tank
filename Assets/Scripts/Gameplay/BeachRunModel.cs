using System;

public enum BeachRunPhase
{
    Menu,
    Combat,
    Upgrade,
    Paused,
    Victory,
    Defeat,
    Supply,
    Revive
}

public enum BeachSupply
{
    Ammo,
    Healing,
    WaterRecovery
}

public enum BeachUpgrade
{
    Damage,
    Magazine,
    Reload,
    FireRate,
    Movement,
    Recoil
}

/// <summary>
/// Finite encounter rules. Currency is awarded once per cleared wave, never on UI redraw.
/// </summary>
public sealed class BeachRunModel
{
    public const int WaveCount = 3;
    private readonly int[] upgrades = new int[6];
    private readonly int[] rewards = { 8, 12, 20 };

    public BeachRunPhase Phase { get; private set; } = BeachRunPhase.Menu;
    public int Wave { get; private set; }
    public int EarnedCoins { get; private set; }
    public int CompletedWaves { get; private set; }
    public int Chapter { get; private set; } = 1;
    public bool IsTacticalPrototype { get; private set; }
    public bool IsShopTrial { get; private set; }
    public bool MidWaveBuild { get; private set; }

    public bool OpenBuild()
    {
        if (Phase != BeachRunPhase.Combat) return false;
        MidWaveBuild = true;
        Phase = BeachRunPhase.Upgrade;
        return true;
    }

    public bool CompleteBuild()
    {
        if (Phase != BeachRunPhase.Upgrade) return false;
        if (!MidWaveBuild)
        {
            Wave++;
        }

        MidWaveBuild = false;
        Phase = BeachRunPhase.Combat;
        return true;
    }

    public int BossTier => Wave == WaveCount ? BeachChapterCatalog.Get(Chapter).BossTier : 0;

    public int Level(BeachUpgrade upgrade) => upgrades[(int)upgrade];

    public void AddKillReward(int amount)
    {
        if (Phase == BeachRunPhase.Combat && amount > 0)
        {
            EarnedCoins += amount;
        }
    }

    public int LandCount => BeachChapterCatalog.Get(Chapter).LandCount(Wave);

    public int WaterCount => BeachChapterCatalog.Get(Chapter).WaterCount(Wave);

    public BeachChapterCheckpoint CaptureCheckpoint()
    {
        var checkpoint = new BeachChapterCheckpoint {
            chapter = Chapter,
            wave = Wave,
            earnedCoins = EarnedCoins,
            upgradePending = Phase == BeachRunPhase.Upgrade,
            midWaveBuild = MidWaveBuild
        };
        Array.Copy(upgrades, checkpoint.upgrades, upgrades.Length);
        return checkpoint;
    }

    public bool Restore(BeachChapterCheckpoint checkpoint)
    {
        if (checkpoint == null || !checkpoint.Valid) return false;
        IsTacticalPrototype = false;
        Chapter = checkpoint.chapter;
        Wave = checkpoint.wave;
        EarnedCoins = checkpoint.earnedCoins;
        MidWaveBuild = checkpoint.midWaveBuild;
        CompletedWaves = Wave - 1 + (checkpoint.upgradePending && !MidWaveBuild ? 1 : 0);
        Array.Copy(checkpoint.upgrades, upgrades, upgrades.Length);
        Phase = checkpoint.upgradePending ? BeachRunPhase.Upgrade : BeachRunPhase.Combat;
        return true;
    }

    public void Begin(int chapter = 1)
    {
        IsShopTrial = false;
        IsTacticalPrototype = false;
        Chapter = Math.Max(1, Math.Min(BeachChapterCatalog.ChapterCount, chapter));
        Array.Clear(upgrades, 0, upgrades.Length);
        Wave = 1;
        EarnedCoins = CompletedWaves = 0;
        Phase = BeachRunPhase.Combat;
        MidWaveBuild = false;
    }

    public void BeginTacticalPrototype()
    {
        Begin(6);
        IsTacticalPrototype = true;
    }

    public void BeginShopTrial()
    {
        Begin(1);
        IsTacticalPrototype = IsShopTrial = true;
    }

    public bool CompleteTacticalPrototype()
    {
        if (!IsTacticalPrototype || Phase != BeachRunPhase.Combat) return false;
        CompletedWaves = 1;
        Phase = BeachRunPhase.Victory;
        return true;
    }

    public int ClearWave()
    {
        if (IsTacticalPrototype || Phase != BeachRunPhase.Combat) return 0;
        int reward = rewards[Wave - 1];
        MidWaveBuild = false;
        EarnedCoins += reward;
        CompletedWaves++;
        Phase = Wave == WaveCount ? BeachRunPhase.Victory : BeachRunPhase.Upgrade;
        return reward;
    }

    public bool Choose(BeachUpgrade upgrade)
    {
        if (Phase != BeachRunPhase.Upgrade || (int)upgrade < 0 || (int)upgrade >= upgrades.Length || upgrades[(int)upgrade] >= 2)
        {
            return false;
        }

        upgrades[(int)upgrade]++;
        Wave++;
        Phase = BeachRunPhase.Combat;
        return true;
    }

    public int CompleteBossChapter()
    {
        if (Phase != BeachRunPhase.Combat || Chapter != 25) return 0;
        int reward = 0;
        while (Phase == BeachRunPhase.Combat)
        {
            reward += ClearWave();
            if (Phase == BeachRunPhase.Upgrade)
            {
                CompleteBuild();
            }
        }

        return reward;
    }

    public bool SkipUpgrade()
    {
        if (Phase != BeachRunPhase.Upgrade) return false;
        return CompleteBuild();
    }

    public bool Pause()
    {
        if (Phase != BeachRunPhase.Combat) return false;
        Phase = BeachRunPhase.Paused;
        return true;
    }

    public bool Resume()
    {
        if (Phase != BeachRunPhase.Paused) return false;
        Phase = BeachRunPhase.Combat;
        return true;
    }

    public void Fail()
    {
        if (Phase == BeachRunPhase.Combat || Phase == BeachRunPhase.Paused || Phase == BeachRunPhase.Supply || Phase == BeachRunPhase.Revive)
        {
            EarnedCoins = 0;
            Phase = BeachRunPhase.Defeat;
        }
    }

    public bool OpenRevive()
    {
        if (Phase != BeachRunPhase.Combat && Phase != BeachRunPhase.Paused && Phase != BeachRunPhase.Supply) return false;
        Phase = BeachRunPhase.Revive;
        return true;
    }

    public bool Revive()
    {
        if (Phase != BeachRunPhase.Revive) return false;
        Phase = BeachRunPhase.Combat;
        return true;
    }

    public bool OpenSupply()
    {
        if (Phase != BeachRunPhase.Combat) return false;
        Phase = BeachRunPhase.Supply;
        return true;
    }

    public bool CloseSupply()
    {
        if (Phase != BeachRunPhase.Supply) return false;
        Phase = BeachRunPhase.Combat;
        return true;
    }

    public void Menu() => Phase = BeachRunPhase.Menu;

    public void GetChoices(BeachUpgrade[] destination, Random random)
    {
        // Six choices and two upgrade stops guarantee at least three available choices.
        int count = 0;
        for (int i = 0; i < upgrades.Length; i++)
        {
            if (upgrades[i] < 2)
            {
                count++;
            }
        }

        int[] available = new int[count];
        int next = 0;
        for (int i = 0; i < upgrades.Length; i++)
        {
            if (upgrades[i] < 2)
            {
                available[next++] = i;
            }
        }

        for (int i = 0; i < destination.Length; i++)
        {
            int pick = random.Next(i, available.Length);
            int temporary = available[i];
            available[i] = available[pick];
            available[pick] = temporary;
            destination[i] = (BeachUpgrade)available[i];
        }
    }
}
