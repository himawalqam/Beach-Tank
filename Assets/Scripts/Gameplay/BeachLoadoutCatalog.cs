using System;

public enum BeachLoadoutKind
{
    Module,
    Shoes,
    Tool
}

public readonly struct BeachLoadoutItem
{
    public readonly string Title;
    public readonly string Description;
    public readonly BeachLoadoutKind Kind;
    public readonly int Coins;
    public readonly int Crystals;
    public readonly int Weapon;

    public BeachLoadoutItem(string title, string description, BeachLoadoutKind kind, int coins, int crystals = 0, int weapon = -1)
    {
        Title = title;
        Description = description;
        Kind = kind;
        Coins = BeachEconomy.CoinPrice(coins);
        Crystals = crystals;
        Weapon = weapon;
    }
}

/// <summary>
/// Stable item IDs. Owned equipment changes actions, never character ownership.
/// </summary>
public static class BeachLoadoutCatalog
{
    public const int Count = 10;
    public const int ValidMask = (1 << Count) - 1;
    private static readonly BeachLoadoutItem[] items = {
        new BeachLoadoutItem("折浪枪管", "海风步枪 · 指定硬面反射一次\n直击伤害 -10%，折射保留65%", BeachLoadoutKind.Module, 150, 0, 0),
        new BeachLoadoutItem("掠浪脉冲", "折跃脉冲枪 · 冲刺后首发脉冲强化\n弹匣 -6；每次冲刺仅强化一发", BeachLoadoutKind.Module, 150, 0, 1),
        new BeachLoadoutItem("跃浪炮管", "潮汐黏爆炮 · 空中首发水平后退\n射击间隔 +15%；落地发射不后退", BeachLoadoutKind.Module, 0, 2, 2),
        new BeachLoadoutItem("礁锚弹", "潮核贯穿枪 · 满蓄力命中留下减速区\n蓄力时间增加；首领免疫新增控制", BeachLoadoutKind.Module, 0, 2, 3),
        new BeachLoadoutItem("弹簧鳍鞋", "跳跃为原高度110%（1.65）\n奔跑速度 -8%，冲刺不变", BeachLoadoutKind.Shoes, 160),
        new BeachLoadoutItem("潮汐跑鞋", "跳跃为原高度85%（1.275）\n奔跑速度 +8%，冲刺不变", BeachLoadoutKind.Shoes, 120),
        new BeachLoadoutItem("踏浪靴", "跳跃85% · 冲刺后落地推开近敌\n冷却6秒，无伤害，首领免疫", BeachLoadoutKind.Shoes, 0, 2),
        new BeachLoadoutItem("拾潮磁扣", "已有备弹箱的拾取范围 +2米\n配合局内“应急补给”，不增加掉落", BeachLoadoutKind.Tool, 100),
        new BeachLoadoutItem("船匠工具包", "同样" + BeachEconomy.BoatRepairCost + "金币，修船量额外 +25%\n不会超过船体上限", BeachLoadoutKind.Tool, 120),
        new BeachLoadoutItem("潮标浮灯", "任务旁停留2秒且近处有敌人时诱敌\n持续3秒，每章2次，首领免疫", BeachLoadoutKind.Tool, 0, 2)
    };

    public static BeachLoadoutItem Get(int id) => items[Math.Max(0, Math.Min(Count - 1, id))];

    public static bool Valid(int id) => id >= 0 && id < Count;

    public static float JumpRatio(int shoe) => shoe == 4 ? 1.1f : shoe == 5 || shoe == 6 ? 0.85f : 0.7f;

    public static float RunRatio(int shoe) => shoe == 4 ? 0.92f : shoe == 5 ? 1.08f : 1f;

    public static int ContractItem(int index) => index == 0 ? 0 : index == 1 ? 2 : index == 2 ? 3 : index == 3 ? 6 : 9;

    public static string ContractTitle(int index) => index == 0 ? "折浪入门" : index == 1 ? "跃浪试手" : index == 2 ? "沿岸守望" : index == 3 ? "潮滩巡防" : "救援搭档";

    public static string ContractDescription(int index) => index == 0 ? "试用折浪枪管，折射命中一个靶" : index == 1 ? "试用中空射黏弹命中3次，并通关任意一章" : index == 2 ? "通关包含护送任务的章节" : index == 3 ? "通关两个不同的任务章节" : "分别通关包含护送、据点任务的章节";
}

public sealed class BeachLoadoutState
{
    public int OwnedMask { get; private set; }
    public int ModuleMask { get; private set; }
    public int Shoe { get; private set; } = -1;
    public int Tool { get; private set; } = -1;
    public int TrainingMask { get; private set; }
    public int ChapterMask { get; private set; }
    public int TaskChapterMask { get; private set; }
    public int MissionFlags { get; private set; }
    public int ClaimedMask { get; private set; }

    public BeachLoadoutState(
        int owned = 0,
        int modules = 0,
        int shoe = -1,
        int tool = -1,
        int training = 0,
        int chapters = 0,
        int missions = 0,
        int claimed = 0,
        int taskChapters = 0
    )
    {
        OwnedMask = owned & BeachLoadoutCatalog.ValidMask;
        ModuleMask = modules & OwnedMask & 15;
        Shoe = shoe >= 4 && shoe <= 6 && Owns(shoe) ? shoe : -1;
        Tool = tool >= 7 && tool <= 9 && Owns(tool) ? tool : -1;
        TrainingMask = training & 3;
        ChapterMask = chapters & 0x1ffffff;
        MissionFlags = missions & 7;
        ClaimedMask = claimed & 31;
        TaskChapterMask = taskChapters & ChapterMask;
    }

    public BeachLoadoutState Copy() => new BeachLoadoutState(
        OwnedMask,
        ModuleMask,
        Shoe,
        Tool,
        TrainingMask,
        ChapterMask,
        MissionFlags,
        ClaimedMask,
        TaskChapterMask
    );

    public bool Owns(int id) => BeachLoadoutCatalog.Valid(id) && (OwnedMask & (1 << id)) != 0;

    public bool Module(int weapon) => weapon >= 0 && weapon < 4 && (ModuleMask & (1 << weapon)) != 0;

    public bool Equipped(int id) => id < 4 ? Module(id) : id < 7 ? Shoe == id : Tool == id;

    public bool Unlock(int id)
    {
        if (!BeachLoadoutCatalog.Valid(id) || Owns(id)) return false;
        OwnedMask |= 1 << id;
        return true;
    }

    public bool Equip(int id)
    {
        if (!Owns(id)) return false;
        if (id < 4)
        {
            ModuleMask ^= 1 << id;
        }
        else if (id < 7)
        {
            Shoe = Shoe == id ? -1 : id;
        }
        else
        {
            Tool = Tool == id ? -1 : id;
        }

        return true;
    }

    public void RecordTraining(int mask) => TrainingMask |= mask & 3;

    public void RecordVictory(int chapter, int missions)
    {
        if (chapter < 1 || chapter > 25) return;
        ChapterMask |= 1 << (chapter - 1);
        MissionFlags |= missions & 7;
        if ((missions & 4) != 0)
        {
            TaskChapterMask |= 1 << (chapter - 1);
        }
    }

    public bool ContractReady(int index)
    {
        if (index < 0 || index >= 5 || (ClaimedMask & (1 << index)) != 0) return false;
        int chapters = 0;
        for (int bits = ChapterMask; bits != 0; bits &= bits - 1)
        {
            chapters++;
        }

        int taskChapters = 0;
        for (int bits = TaskChapterMask; bits != 0; bits &= bits - 1)
        {
            taskChapters++;
        }

        return index == 0 ? (TrainingMask & 1) != 0 : index == 1 ? (TrainingMask & 2) != 0 && chapters > 0 : index == 2 ? (MissionFlags & 1) != 0 : index == 3 ? taskChapters >= 2 : (MissionFlags & 3) == 3;
    }

    public bool ContractClaimed(int index) => index >= 0 && index < 5 && (ClaimedMask & (1 << index)) != 0;

    public bool ClaimContract(int index, BeachProgress wallet)
    {
        if (!ContractReady(index)) return false;
        int item = BeachLoadoutCatalog.ContractItem(index);
        if (Owns(item))
        {
            wallet.AddCoins(100);
        }
        else
        {
            Unlock(item);
        }

        ClaimedMask |= 1 << index;
        return true;
    }
}

public static class BeachLoadoutAccess
{
    private static BeachLoadoutState testing;

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => testing = null;

    public static BeachLoadoutState Current(BeachProgress wallet)
    {
        if (!BeachRuntimeCapabilities.DeveloperVersion) return wallet.Loadout;
        if (testing == null)
        {
            testing = new BeachLoadoutState(BeachLoadoutCatalog.ValidMask);
        }

        return testing;
    }
}
