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
/// Finite encounter rules and chapter statistics. Only victory settlement awards currency.
/// </summary>
public sealed class BeachRunModel
{
    public const int WaveCount = 3;
    private readonly int[] upgrades = new int[6];

    public BeachRunPhase Phase { get; private set; } = BeachRunPhase.Menu;
    public int Wave { get; private set; }
    public int EarnedCoins { get; private set; }
    public int CompletedWaves { get; private set; }
    public int Chapter { get; private set; } = 1;
    public int ChapterKills { get; private set; }
    public int ReviveCount { get; private set; }
    public float ActionSeconds { get; private set; }
    public float ResultHealthFraction { get; private set; }
    public int ResultScore { get; private set; }
    public int ResultStars { get; private set; }
    public bool IsTacticalPrototype { get; private set; }
    public bool IsShopTrial { get; private set; }
    public bool MidWaveBuild { get; private set; }
    public bool OpeningBuild { get; private set; }

    public bool OpenStartingBuild()
    {
        if (Wave != 1 || CompletedWaves != 0 || IsTacticalPrototype || !OpenBuild()) return false;
        OpeningBuild = true;
        return true;
    }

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

        MidWaveBuild = OpeningBuild = false;
        Phase = BeachRunPhase.Combat;
        return true;
    }

    public int BossTier => Wave == WaveCount ? BeachChapterCatalog.Get(Chapter).BossTier : 0;

    public int Level(BeachUpgrade upgrade) => upgrades[(int)upgrade];

    public void AddKillReward(int amount)
    {
        // Kept for older callers; only chapter settlement can award coins.
    }

    public int LandCount => BeachChapterCatalog.Get(Chapter).LandCount(Wave);

    public int WaterCount => BeachChapterCatalog.Get(Chapter).WaterCount(Wave);

    public void TickAction(float seconds)
    {
        if (Phase != BeachRunPhase.Combat || IsTacticalPrototype || float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds <= 0f) return;
        ActionSeconds = Math.Min(86400f, ActionSeconds + seconds);
    }

    public void RecordKill()
    {
        if (Phase == BeachRunPhase.Combat && !IsTacticalPrototype && ChapterKills < int.MaxValue)
        {
            ChapterKills++;
        }
    }

    public void SealChapterRating(float health, float maximum)
    {
        if (Phase != BeachRunPhase.Victory || IsTacticalPrototype || ResultStars != 0) return;
        ResultHealthFraction = maximum > 0f ? Math.Max(0f, Math.Min(1f, health / maximum)) : 0f;
        ResultScore = BeachChapterRating.Score(Chapter, ChapterKills, ResultHealthFraction, ActionSeconds, ReviveCount);
        ResultStars = BeachChapterRating.Stars(ResultScore);
    }

    internal void RecordChapterPayout(int coins)
    {
        if (Phase == BeachRunPhase.Victory)
        {
            EarnedCoins = Math.Max(0, coins);
        }
    }

    public BeachChapterCheckpoint CaptureCheckpoint()
    {
        var checkpoint = new BeachChapterCheckpoint {
            chapter = Chapter,
            wave = Wave,
            earnedCoins = EarnedCoins,
            upgradePending = Phase == BeachRunPhase.Upgrade,
            midWaveBuild = MidWaveBuild,
            ratingVersion = 1,
            chapterKills = ChapterKills,
            actionSeconds = ActionSeconds,
            reviveCount = ReviveCount
        };
        Array.Copy(upgrades, checkpoint.upgrades, upgrades.Length);
        return checkpoint;
    }

    public bool Restore(BeachChapterCheckpoint checkpoint)
    {
        if (checkpoint == null || !checkpoint.Valid) return false;
        IsTacticalPrototype = false;
        IsShopTrial = false;
        Chapter = checkpoint.chapter;
        Wave = checkpoint.wave;
        EarnedCoins = 0;
        ChapterKills = checkpoint.ratingVersion > 0 ? checkpoint.chapterKills : 0;
        ActionSeconds = checkpoint.ratingVersion > 0 ? checkpoint.actionSeconds : 0f;
        ReviveCount = checkpoint.ratingVersion > 0 ? checkpoint.reviveCount
            : (checkpoint.freeReviveUsed ? 1 : 0) + (checkpoint.extraReviveUsed ? 1 : 0);
        ResultStars = 0;
        ResultScore = 0;
        ResultHealthFraction = 0f;
        MidWaveBuild = checkpoint.midWaveBuild;
        OpeningBuild = false;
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
        ChapterKills = 0;
        ReviveCount = 0;
        ResultStars = 0;
        ResultScore = 0;
        ActionSeconds = 0f;
        ResultHealthFraction = 0f;
        Phase = BeachRunPhase.Combat;
        MidWaveBuild = OpeningBuild = false;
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

    // Returns a completion signal, never a currency amount.
    public int ClearWave()
    {
        if (IsTacticalPrototype || Phase != BeachRunPhase.Combat) return 0;
        MidWaveBuild = false;
        CompletedWaves++;
        Phase = Wave == WaveCount ? BeachRunPhase.Victory : BeachRunPhase.Upgrade;
        return 1;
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
        int completed = 0;
        while (Phase == BeachRunPhase.Combat)
        {
            completed += ClearWave();
            if (Phase == BeachRunPhase.Upgrade)
            {
                CompleteBuild();
            }
        }

        return completed;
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
        ReviveCount++;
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
