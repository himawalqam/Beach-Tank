using System;

/// <summary>
/// Campaign presentation derives progress from existing saves and never changes combat rules.
/// </summary>
public static class BeachCampaignCatalog
{
    public const string Goal = "护送居民离岛 · 关闭岛屿之心";
    public const string Introduction = "港口断航，居民还在等船。\n你带海岸小队打通补给线，逐步查明潮汐与龙群的异常。\n港口领航员负责接应，灯塔联络员为你传递岸线消息。\n阶段之间可以自由走走、交接补给，再继续前进。";

    public sealed class Act
    {
        public readonly int Id;
        public readonly int First;
        public readonly int Last;
        public readonly string Title;
        public readonly string Theme;
        public readonly string Completion;

        public string Tag => "幕" + Id + " · " + Title;

        public Act(int id, int first, int last, string title, string theme, string completion)
        {
            Id = id;
            First = first;
            Last = last;
            Title = title;
            Theme = theme;
            Completion = completion;
        }
    }

    private static readonly Act[] acts = {
        new Act(1, 1, 5, "岸边来信", "接通补给、供电与岸线回音", "岸线补给线已打通"),
        new Act(2, 6, 12, "航路开通", "护船、取舍、摸到遗迹入口", "遗迹入口线索已确认"),
        new Act(3, 13, 18, "围城突进", "进城、切断支援、打开内门", "内门已打开，居民可向港移动"),
        new Act(4, 19, 22, "遗迹抉择", "选择支援与路线、打开岛心通道", "岛心通道已打开"),
        new Act(5, 23, 25, "撤离终局", "取图、引开轰炸、关闭岛心", "居民已撤离 · 岛屿之心已关闭")
    };

    // Wording follows the missions currently authored, including chapters awaiting a later mechanics pass.
    private static readonly string[] memories = {
        "先把路打开，返程更轻松",
        "搬移电池接通两站，守住中继再撤离",
        "先破开设施，再抓住取货窗口撤离",
        "位置与爆破打开破甲窗口",
        "用敌人光束打装置",
        "标记破坏者要提前截",
        "先联动设备，再接力跑回守最后的光",
        "先拆炮击还是先拆增援，立刻见效",
        "船会走：护航、运货后守住终点",
        "诱导冲撞破甲，再抓住输出窗口",
        "看准潮位，选路后稳住生存节奏",
        "先找钥匙再开舱，警报响后准备返程",
        "诱饵决定敌人追谁",
        "先拆警报，再截住会撤退的通信官",
        "找安全口袋再输出",
        "先护船送物资，再打开居民回港通道",
        "夺下集市转为防守，再稳住撤离防线",
        "先破压力锁，再运芯片打开内门",
        "先找回商队，再选额外物资或战术支援",
        "先断治疗链，再抓住首领输出窗口",
        "引光束断连接，再拆核心沿通路撤离",
        "先修通路，再穿桥启动出口撤离",
        "连爆清炮位，开舱取供能图后迎战守卫",
        "把轰炸引离救援船与登船口",
        "射供能器破甲停支援，关闭岛屿之心"
    };

    public static Act ActForChapter(int chapter)
    {
        chapter = Math.Max(1, Math.Min(BeachChapterCatalog.ChapterCount, chapter));
        return Array.Find(acts, act => chapter <= act.Last);
    }

    public static string Memory(int chapter) => memories[Math.Max(1, Math.Min(memories.Length, chapter)) - 1];

    public static int HighestCleared(BeachProfile profile, BeachProgress progress)
    {
        int highest = profile != null ? Math.Max(0, Math.Min(24, profile.unlockedChapter - 1)) : 0;
        int mask = progress != null ? progress.Loadout.ChapterMask : 0;
        for (int chapter = BeachChapterCatalog.ChapterCount; chapter > highest; chapter--)
        {
            if ((mask & (1 << (chapter - 1))) != 0) return chapter;
        }

        // Older wallets can predate loadout chapter records but retain the chapter-25 milestone.
        return progress != null && (progress.MilestoneMask & 16) != 0 ? 25 : highest;
    }

    public static int ChipState(int chip, int highestCleared)
    {
        switch (chip)
        {
            case 0:
                return highestCleared >= 12 ? 2 : highestCleared >= 5 ? 1 : 0;
            case 1:
                return highestCleared >= 24 ? 2 : highestCleared >= 18 ? 1 : 0;
            default:
                return highestCleared >= 25 ? 2 : 0;
        }
    }

    public static string ActHint(int chapter)
    {
        var act = ActForChapter(chapter);
        return "当前：" + act.Title + " · 第" + act.First + "–" + act.Last + "章";
    }

    public static string Completion(int chapter)
    {
        var act = ActForChapter(chapter);
        return chapter == act.Last ? act.Completion : chapter == 24 ? "最后一船已离港 · 居民已撤离" : "";
    }

    public static string Briefing(int chapter)
    {
        var definition = BeachChapterCatalog.Get(chapter);
        return ActForChapter(chapter).Tag + "\n" + BeachStoryCatalog.Briefing(chapter)
            + "\n行动线索：" + definition.Memory
            + "\n\n阶段1 · " + definition.StageTitle(1)
            + "\n阶段2 · " + definition.StageTitle(2)
            + "\n阶段3 · " + definition.StageTitle(3)
            + "\n\n<size=80%>整章综合评星 · 金币 26 / 39 / 60 · 提升星级只补差额</size>";
    }
}
