using System;

public enum BeachMissionType
{
    Eliminate,
    Secure,
    Recover,
    Demolish,
    Escort,
    Survive,
    Deliver,
    Defend,
    Sprint
}

public sealed class BeachChapterDefinition
{
    public readonly int Id;
    public readonly string Title;
    public readonly string Story;

    public string Briefing => ObjectiveTitle(1) + " → " + ObjectiveTitle(2) + " → " + ObjectiveTitle(3);

    public readonly BeachMissionType Mission;
    public readonly string Setpiece;
    public readonly string ObjectiveProp;
    public readonly int ObjectiveCount;
    public readonly float ObjectiveSeconds;
    public readonly int WaterPressure;
    public readonly int BossTier;
    public readonly float HazardInterval;

    public BeachChapterDefinition(
        int id,
        string title,
        string briefing,
        BeachMissionType mission,
        string setpiece,
        string objectiveProp,
        int objectiveCount,
        float objectiveSeconds,
        int waterPressure,
        int bossTier = 0,
        float hazardInterval = 0f
    )
    {
        Id = id;
        Title = title;
        Story = briefing;
        Mission = mission;
        Setpiece = setpiece;
        ObjectiveProp = objectiveProp;
        ObjectiveCount = objectiveCount;
        ObjectiveSeconds = objectiveSeconds;
        WaterPressure = waterPressure;
        BossTier = bossTier;
        HazardInterval = hazardInterval;
    }

    public int LandCount(int wave)
    {
        if (wave == BeachRunModel.WaveCount && BossTier > 0) return 0;
        return 3 + (Id - 1) / 8 + wave - 1;
    }

    public int WaterCount(int wave)
    {
        if (wave == BeachRunModel.WaveCount && BossTier > 0) return WaterPressure > 0 ? 1 : 0;
        if (MissionForWave(wave) == BeachMissionType.Escort) return WaterPressure + wave - 1;
        return wave == 1 ? 0 : WaterPressure + (wave - 2);
    }

    public BeachMissionType MissionForWave(int wave) => BeachStageCatalog.Get(Id, wave).Mission;

    public string StageTitle(int wave) => BeachStageCatalog.Get(Id, wave).Title;

    public string ObjectiveTitle(int wave)
    {
        if (BeachStageCatalog.Get(Id, wave).Operation != BeachOperationKind.None || BeachStageCatalog.Get(Id, wave).Task != BeachTaskKind.None)
        {
            return StageTitle(wave);
        }

        if (wave == BeachRunModel.WaveCount && BossTier > 0) return StageTitle(wave);
        switch (MissionForWave(wave))
        {
            case BeachMissionType.Eliminate:
                return "清除敌人";
            case BeachMissionType.Secure:
                return "夺取信标";
            case BeachMissionType.Recover:
                return "回收补给";
            case BeachMissionType.Demolish:
                return "拆除敌方设施";
            case BeachMissionType.Escort:
                return "护送补给船";
            case BeachMissionType.Survive:
                return "守住区域";
            case BeachMissionType.Deliver:
                return "物资转运";
            case BeachMissionType.Defend:
                return "补给点防守";
            default:
                return "前往撤离点";
        }
    }
}

/// <summary>
/// One authored campaign table drives menu text, mission rules, encounter pressure and set pieces.
/// </summary>
public static class BeachChapterCatalog
{
    public const int ChapterCount = 25;
    private static readonly BeachChapterDefinition[] chapters = {
        new BeachChapterDefinition(
            1,
            "海玻璃巡线",
            "沿礁岸清理三段虫群，熟悉掩体与海岸退路。",
            BeachMissionType.Eliminate,
            "palm-straight",
            "rocks-sand-a",
            0,
            0f,
            0
        ),
        new BeachChapterDefinition(
            2,
            "浮标回波",
            "依次稳住两座潮汐浮标，离开圈外时进度会回退。",
            BeachMissionType.Secure,
            "structure-platform-dock",
            "tower-watch",
            2,
            7f,
            1
        ),
        new BeachChapterDefinition(3, "沉船拾荒", "从沉船周围取回三只补给箱，同时压住来袭敌群。", BeachMissionType.Recover, "ship-wreck", "crate", 3, 0f, 1),
        new BeachChapterDefinition(4, "火药湾", "爆破炮位、搬运炸药，迎战破湾梦魇龙。", BeachMissionType.Demolish, "cannon-mobile", "cannon", 2, 0f, 0, 1),
        new BeachChapterDefinition(5, "黑雨守望", "击毁光束炮台，躲开锁定光圈。", BeachMissionType.Survive, "ship-ghost", "barrel", 0, 30f, 1, 0, 9f),
        new BeachChapterDefinition(6, "海龟保育湾", "送药后守住救护站，拦截菱形破坏者。", BeachMissionType.Recover, "palm-bend", "crate-bottles", 4, 0f, 2),
        new BeachChapterDefinition(
            7,
            "灯塔接力",
            "按顺序点亮三处岸防信标，每处都必须守满短暂时间。",
            BeachMissionType.Secure,
            "tower-complete-small",
            "tower-watch",
            3,
            6f,
            1
        ),
        new BeachChapterDefinition(
            8,
            "炮列沉默",
            "任选先拆炮击塔或增援塔，再摧毁据点。",
            BeachMissionType.Demolish,
            "ship-pirate-medium",
            "cannon",
            3,
            0f,
            1,
            0,
            12f
        ),
        new BeachChapterDefinition(
            9,
            "补给渡航",
            "沿岸护送补给船，清除水路拦截并分站转运；停靠可修复船体。",
            BeachMissionType.Escort,
            "ship-large",
            "ship-pirate-medium",
            3,
            0f,
            2
        ),
        new BeachChapterDefinition(
            10,
            "海盗梦魇",
            "突破海盗防线，迎战会角撞和扑击的梦魇龙。",
            BeachMissionType.Eliminate,
            "ship-pirate-medium",
            "barrel",
            0,
            0f,
            1,
            1
        ),
        new BeachChapterDefinition(
            11,
            "涨潮时钟",
            "夺回三个潮位控制点；潮水每隔一段时间扫过岸线。",
            BeachMissionType.Secure,
            "structure-platform",
            "tower-watch",
            3,
            8f,
            2,
            0,
            11f
        ),
        new BeachChapterDefinition(12, "海底密舱", "夺回密舱钥匙与情报，击败守护宝藏的噬魂龙。", BeachMissionType.Recover, "ship-wreck", "chest", 4, 0f, 2, 2),
        new BeachChapterDefinition(
            13,
            "旧港来信",
            "密舱情报指向岛内旧王国。护送接应船登陆，诱开守卫，从侧门进入围困小镇。",
            BeachMissionType.Escort,
            "ship-ghost",
            "ship-ghost",
            4,
            0f,
            2,
            0,
            13f
        ),
        new BeachChapterDefinition(
            14,
            "城门失联",
            "拆除报警终端，截住传令敌人，恢复镇内通讯。",
            BeachMissionType.Demolish,
            "tower-complete-small",
            "tower-watch",
            4,
            0f,
            1
        ),
        new BeachChapterDefinition(
            15,
            "风墙围城",
            "拆掉封锁城门的风墙发生器，在外广场击退灾厄龙。",
            BeachMissionType.Survive,
            "ship-ghost",
            "cannon-mobile",
            0,
            35f,
            2,
            2,
            8f
        ),
        new BeachChapterDefinition(
            16,
            "伤员转运",
            "接应救援船，向旅馆救护点运送物资，打开居民回港通路。",
            BeachMissionType.Escort,
            "ship-large",
            "ship-pirate-medium",
            4,
            0f,
            2,
            0,
            14f
        ),
        new BeachChapterDefinition(
            17,
            "集市反守",
            "夺回市场制高点，抵挡街口反扑，稳住居民撤离线路。",
            BeachMissionType.Secure,
            "tower-watch",
            "tower-complete-small",
            4,
            7f,
            2
        ),
        new BeachChapterDefinition(
            18,
            "内门压力",
            "拆除内门压力锁，回收通行芯片，在内庭迎战梦魇龙。",
            BeachMissionType.Demolish,
            "tower-complete-small",
            "cannon",
            5,
            0f,
            2,
            2,
            12f
        ),
        new BeachChapterDefinition(
            19,
            "失散商队",
            "找回商队补给，沿信号追踪幸存者，选择支援后安全撤回。",
            BeachMissionType.Recover,
            "ship-large",
            "crate-bottles",
            5,
            0f,
            2,
            0,
            10f
        ),
        new BeachChapterDefinition(
            20,
            "龙巢暗流",
            "夺下内庭供能点，切断治疗链，击败噬魂龙并确认遗迹入口。",
            BeachMissionType.Eliminate,
            "ship-ghost",
            "rocks-sand-b",
            0,
            0f,
            2,
            2
        ),
        new BeachChapterDefinition(
            21,
            "遗迹锁链",
            "引导光束断开遗迹连接，摧毁供能核心，沿打开的通道撤离。",
            BeachMissionType.Secure,
            "ship-pirate-medium",
            "cannon-mobile",
            4,
            8f,
            2,
            0,
            10f
        ),
        new BeachChapterDefinition(
            22,
            "窄街突围",
            "抢修城防装置，穿过侧巷与城门，带着供能情报撤出。",
            BeachMissionType.Survive,
            "ship-ghost",
            "barrel",
            0,
            40f,
            2,
            0,
            7f
        ),
        new BeachChapterDefinition(
            23,
            "军械库警报",
            "拆掉军械库炮位，取回最终供能图，击退守卫灾厄龙。",
            BeachMissionType.Demolish,
            "ship-pirate-medium",
            "cannon-mobile",
            5,
            0f,
            3,
            3,
            9f
        ),
        new BeachChapterDefinition(
            24,
            "最后一船",
            "护送最后一批居民登船，将巨龙锁定攻击引离救援船。",
            BeachMissionType.Escort,
            "ship-large",
            "ship-pirate-medium",
            5,
            0f,
            3,
            3,
            10f
        ),
        new BeachChapterDefinition(
            25,
            "岛屿之心",
            "击败岛心巨龙；射毁供能器可破甲、停止支援。",
            BeachMissionType.Secure,
            "ship-ghost",
            "tower-complete-small",
            3,
            9f,
            3,
            3,
            8f
        )
    };

    public static BeachChapterDefinition Get(int id)
    {
        return chapters[Math.Max(1, Math.Min(ChapterCount, id)) - 1];
    }

    public static BeachChapterMenu.Chapter[] CreateMenuEntries()
    {
        var entries = new BeachChapterMenu.Chapter[chapters.Length];
        for (int i = 0; i < chapters.Length; i++)
        {
            entries[i] = new BeachChapterMenu.Chapter {
                id = chapters[i].Id,
                title = chapters[i].Title,
                description = chapters[i].Briefing
            };
        }

        return entries;
    }
}
