using System;

[Flags]
public enum BeachStageRule
{
    None = 0,
    Contested = 1,
    Barrage = 2,
    HotGround = 4,
    ChainReaction = 8
}

public enum BeachTaskKind
{
    None,
    RepairRoute,
    BridgeEscape,
    Evacuation,
    RelayTransfer,
    AlarmReturn,
    LureCrossing,
    LinkedGates,
    SupportChoice,
    BeamCircuit,
    TidalFork,
    PreparedRoute,
    AutomaticExit,
    CargoWindow
}

/// <summary>
/// Authored stages change the player's objective, route, urgency and combat rhythm.
/// </summary>
public sealed class BeachStageDefinition
{
    public readonly BeachMissionType Mission;
    public readonly string Title;
    public readonly int Count;
    public readonly float Seconds;
    public readonly float Deadline;
    public readonly float Radius;
    public readonly float PressureInterval;
    public readonly float DefenseHealth;
    public readonly BeachStageRule Rules;
    public readonly BeachOperationKind Operation;
    public readonly int Region;
    public readonly BeachTaskKind Task;

    public BeachStageDefinition(
        BeachMissionType mission,
        string title,
        int count = 2,
        float seconds = 6f,
        float deadline = 0f,
        BeachStageRule rules = BeachStageRule.None,
        float radius = 5f,
        float pressure = 0f,
        BeachOperationKind operation = BeachOperationKind.None,
        int region = 0,
        BeachTaskKind task = BeachTaskKind.None,
        float defenseHealth = 0f
    )
    {
        Mission = mission;
        Title = title;
        Count = count;
        Seconds = seconds;
        Deadline = deadline;
        Rules = rules;
        Radius = radius;
        PressureInterval = pressure;
        Operation = operation;
        Region = region;
        Task = task;
        DefenseHealth = defenseHealth;
    }

    public bool Has(BeachStageRule rule) => (Rules & rule) != 0;
}

public static class BeachStageCatalog
{
    private const BeachStageRule Contest = BeachStageRule.Contested;
    private const BeachStageRule Rain = BeachStageRule.Barrage;
    private const BeachStageRule Heat = BeachStageRule.HotGround;
    private const BeachStageRule Chain = BeachStageRule.ChainReaction;

    private static BeachStageDefinition Kill(string title, BeachStageRule rule = BeachStageRule.None) => new BeachStageDefinition(BeachMissionType.Eliminate, title, 0, rules: rule);

    private static BeachStageDefinition Hold(string title, int count, float seconds, BeachStageRule rule = Contest, float radius = 5f) => new BeachStageDefinition(BeachMissionType.Secure, title, count, seconds, rules: rule, radius: radius, pressure: 11f);

    private static BeachStageDefinition Collect(string title, int count, float deadline = 0f) => new BeachStageDefinition(BeachMissionType.Recover, title, count, deadline: deadline, pressure: 12f);

    private static BeachStageDefinition Break(string title, int count, BeachStageRule rule = Chain) => new BeachStageDefinition(BeachMissionType.Demolish, title, count, rules: rule, pressure: 12f);

    private static BeachStageDefinition Carry(string title, int count, float deadline, BeachStageRule rule = BeachStageRule.None) => new BeachStageDefinition(BeachMissionType.Deliver, title, count, deadline: deadline, rules: rule, pressure: 13f);

    private static BeachStageDefinition Guard(
        string title,
        float seconds,
        BeachStageRule rule = BeachStageRule.None,
        float defenseHealth = 0f
    ) => new BeachStageDefinition(
        BeachMissionType.Defend,
        title,
        1,
        Math.Min(seconds, 60f),
        rules: rule,
        pressure: 8f,
        defenseHealth: defenseHealth
    );

    private static BeachStageDefinition Route(string title, int count, float deadline, BeachStageRule rule = BeachStageRule.None) => new BeachStageDefinition(
        BeachMissionType.Sprint,
        title,
        count,
        deadline: deadline,
        rules: rule,
        radius: 3f,
        pressure: 15f
    );

    private static BeachStageDefinition Live(string title, float seconds, BeachStageRule rule) => new BeachStageDefinition(BeachMissionType.Survive, title, 0, Math.Min(seconds, 65f), rules: rule, pressure: 8f);

    private static BeachStageDefinition Ship(string title) => new BeachStageDefinition(BeachMissionType.Escort, title);

    private static BeachStageDefinition Task(string title, BeachTaskKind task, int region, int count = 2) => new BeachStageDefinition(BeachMissionType.Secure, title, count, region: region, pressure: 8f, task: task);

    private static readonly BeachStageDefinition[][] stages = {
        new[] {
            Task("登陆开路 · 夺取通路信标", BeachTaskKind.PreparedRoute, 1, 1),
            Carry("巡线补给 · 沿已开通路交付", 1, 120),
            new BeachStageDefinition(
                BeachMissionType.Sprint,
                "岸线撤离 · 启动后抵达出口",
                1,
                36f,
                region: 1,
                pressure: 8f,
                task: BeachTaskKind.AutomaticExit
            )
        },
        new[] {
            Task("浮标供电 · 搬移电池接通两站", BeachTaskKind.RelayTransfer, 1),
            Guard("保护回波中继", 45),
            Route("携带供电情报撤离", 3, 100)
        },
        new[] {
            Break("盾墙换线 · 绕侧或引爆破开设施", 1),
            Task("补给窗口 · 清路取货，可暂放货物", BeachTaskKind.CargoWindow, 1, 1),
            Route("侧口撤离 · 绕过盾卫截击", 2, 100)
        },
        new[] {
            Break("教学 · 引爆火药桶摧毁炮位", 2),
            Carry("组合 · 搬运炸药时无法 Dash", 2, 120, Chain),
            Kill("考试 · 击败破湾梦魇龙", Chain)
        },
        new[] {
            BeachOperationPlan.Stage(BeachOperationKind.BeamLesson, "击毁第一座光束炮台", 1),
            BeachOperationPlan.Stage(BeachOperationKind.Capacitor, "击毁第二座光束炮台", 2),
            BeachOperationPlan.Stage(BeachOperationKind.Commander, "击败炮击指挥官", 2)
        },
        new[] {
            BeachOperationPlan.Stage(BeachOperationKind.TacticalMedicine, "港口夺药 · 强攻、落掩体或断通信", 1),
            BeachOperationPlan.Stage(BeachOperationKind.Intercept, "救援拦截 · 先断支援还是先堵路", 1),
            BeachOperationPlan.Stage(BeachOperationKind.RescueSignal, "守住救护站 · 解决最后破坏者", 1)
        },
        new[] {
            Task("灯塔方向 · 联动两处设备", BeachTaskKind.LinkedGates, 2),
            Route("信号接力跑", 4, 100),
            Guard("最后的光 · 等待接应", 33, Heat, defenseHealth: 350f)
        },
        new[] {
            BeachOperationPlan.Stage(BeachOperationKind.TowerChoice, "单份干扰 · 关闭一条离岸主网", 2),
            BeachOperationPlan.Stage(BeachOperationKind.RemainingTower, "街口突破 · 应对保留的风险", 1),
            BeachOperationPlan.Stage(BeachOperationKind.InstallationCore, "据点核心 · 利用断网结果", 1)
        },
        new[] {
            Ship("补给渡航"),
            Carry("卸船转运", 2, 100),
            Guard("守住卸货码头", 45, defenseHealth: 375f)
        },
        new[] {
            Break("船长的炮阵", 2),
            Hold("夺取船长据点", 2, 6),
            Kill("海盗梦魇龙")
        },
        new[] {
            Hold("涨潮双区", 3, 6, Rain | Contest),
            Task("潮汐岔路 · 主桥或海侧桥", BeachTaskKind.TidalFork, 2),
            Live("潮头生存", 135, Rain)
        },
        new[] {
            Collect("密舱钥匙", 3),
            Task("打开密舱 · 警报后的返程", BeachTaskKind.AlarmReturn, 3),
            Kill("密舱噬魂龙")
        },
        new[] {
            Ship("旧港登陆 · 护送接应船"),
            Task("诱饵引流 · 趁守卫转向进入小镇", BeachTaskKind.LureCrossing, 2),
            Route("城门侧路 · 带着密舱情报入城", 4, 120, Heat)
        },
        new[] {
            Break("拆除城门报警终端", 4),
            BeachOperationPlan.Stage(BeachOperationKind.Courier, "截住传令敌人 · 回收通讯情报", 2),
            Route("恢复镇内通讯", 4, 85)
        },
        new[] {
            Live("风墙围城 · 穿过城门封锁", 155, Rain | Heat),
            Break("拆除城防风墙发生器", 2, Rain),
            Kill("广场灾厄龙", Rain)
        },
        new[] {
            Ship("旧港接应伤员"),
            Carry("旅馆救护点 · 运送物资", 3, 115, Heat),
            Route("打开居民回港通道", 3, 65, Heat)
        },
        new[] {
            Hold("夺回集市制高点", 4, 5, Contest, 4),
            Guard("守住居民街口", 55, defenseHealth: 450f),
            Hold("稳住撤离防线", 2, 8, Contest, 4)
        },
        new[] {
            Break("拆除内门压力锁", 5, Rain | Chain),
            Carry("回收内城通行芯片", 2, 95, Rain),
            Kill("内门梦魇龙", Chain)
        },
        new[] {
            Carry("找回商队物资", 4, 145),
            Route("追踪失散商队信号", 4, 90),
            Task("额外物资或战术支援 · 选择后撤回", BeachTaskKind.SupportChoice, 1)
        },
        new[] {
            Hold("夺取龙巢供能点", 2, 8, Heat | Contest),
            Task("弹药补给或切断治疗支援", BeachTaskKind.SupportChoice, 3),
            Kill("遗迹噬魂龙", Heat)
        },
        new[] {
            Task("引导光束 · 断开遗迹连接", BeachTaskKind.BeamCircuit, 1),
            Break("摧毁遗迹供能核心", 3, Rain | Chain),
            Route("沿打开的通道撤离", 4, 80, Rain)
        },
        new[] {
            new BeachStageDefinition(
                BeachMissionType.Secure,
                "抢修通路 · 启动两处控制装置",
                2,
                region: 1,
                pressure: 6f,
                task: BeachTaskKind.RepairRoute
            ),
            new BeachStageDefinition(
                BeachMissionType.Sprint,
                "被追赶的突围 · 穿过潮汐桥",
                5,
                region: 2,
                pressure: 5f,
                task: BeachTaskKind.BridgeEscape
            ),
            new BeachStageDefinition(
                BeachMissionType.Defend,
                "最后的撤离 · 启动装置并抵达出口",
                1,
                18f,
                region: 3,
                pressure: 6f,
                task: BeachTaskKind.Evacuation
            )
        },
        new[] {
            Break("拆除军械库炮位", 5, Chain | Rain),
            Task("军械库警报 · 回收供能图突围", BeachTaskKind.AlarmReturn, 3),
            Kill("军械库灾厄龙", Rain)
        },
        new[] {
            Ship("护送最后一批居民"),
            new BeachStageDefinition(BeachMissionType.Defend, "开启登船路线并撤离", 1, 22f, region: 2, pressure: 7f, task: BeachTaskKind.Evacuation),
            Kill("救援灾厄龙 · 引离救援船")
        },
        new[] {
            BeachOperationPlan.Stage(BeachOperationKind.FinalChoice, "击败岛心巨龙", 3),
            BeachOperationPlan.Stage(BeachOperationKind.DragonAnchors, "巨龙横向轰击", 3),
            BeachOperationPlan.Stage(BeachOperationKind.DragonEscape, "巨龙最终反击", 3)
        }
    };

    static BeachStageCatalog()
    {
        var routes = new[] {
            new[] { 1, 1, 1 },
            new[] { 1, 2, 1 },
            new[] { 1, 1, 2 },
            new[] { 1, 2, 3 },
            new[] { 1, 2, 2 },
            new[] { 1, 1, 1 },
            new[] { 2, 3, 2 },
            new[] { 2, 1, 1 },
            new[] { 1, 1, 2 },
            new[] { 2, 1, 3 },
            new[] { 1, 2, 1 },
            new[] { 2, 3, 2 },
            new[] { 1, 2, 1 },
            new[] { 2, 3, 2 },
            new[] { 2, 3, 3 },
            new[] { 1, 2, 1 },
            new[] { 2, 2, 3 },
            new[] { 2, 1, 2 },
            new[] { 1, 2, 1 },
            new[] { 2, 3, 3 },
            new[] { 1, 2, 1 },
            new[] { 1, 2, 3 },
            new[] { 2, 3, 2 },
            new[] { 1, 2, 3 },
            new[] { 3, 3, 3 }
        };
        for (int chapter = 0; chapter < stages.Length; chapter++)
        {
            for (int wave = 0; wave < 3; wave++)
            {
                var stage = stages[chapter][wave];
                if (stage.Region > 0) continue;
                stages[chapter][wave] = new BeachStageDefinition(
                    stage.Mission,
                    stage.Title,
                    stage.Count,
                    stage.Seconds,
                    stage.Deadline,
                    stage.Rules,
                    stage.Radius,
                    stage.PressureInterval,
                    stage.Operation,
                    routes[chapter][wave],
                    stage.Task,
                    stage.DefenseHealth
                );
            }
        }
    }

    public static BeachStageDefinition Get(int chapter, int wave) => stages[Math.Max(1, Math.Min(25, chapter)) - 1][Math.Max(1, Math.Min(3, wave)) - 1];
}
