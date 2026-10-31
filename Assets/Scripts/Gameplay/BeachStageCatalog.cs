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
    public readonly BeachCombatObjectiveKind CombatObjective;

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
        float defenseHealth = 0f,
        BeachCombatObjectiveKind combatObjective = BeachCombatObjectiveKind.None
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
        CombatObjective = combatObjective;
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
            Task("登陆夺口 · 打开返程路", BeachTaskKind.PreparedRoute, 1, 1),
            Carry("运送补给 · 兑现开路成果", 1, 120),
            new BeachStageDefinition(
                BeachMissionType.Sprint,
                "沿开出通路撤离",
                1,
                36f,
                region: 1,
                pressure: 8f,
                task: BeachTaskKind.AutomaticExit
            )
        },
        new[] {
            Task("搬移电池 · 接通两站", BeachTaskKind.RelayTransfer, 1),
            Guard("守住当前供电中继", 45),
            Route("携供电情报撤离", 3, 100)
        },
        new[] {
            Break("侧击设施 · 破开盾墙", 1),
            Task("抓住补给窗口取货", BeachTaskKind.CargoWindow, 1, 1),
            Route("带补给从侧口撤离", 2, 100)
        },
        new[] {
            Break("引爆火药桶 · 拆炮位", 2),
            Carry("搬运炸药 · 送往转运仓库", 2, 120, Chain),
            Kill("爆破破甲 · 迎战梦魇龙", Chain)
        },
        new[] {
            BeachOperationPlan.Stage(BeachOperationKind.BeamLesson, "躲单发光束 · 拆炮台", 1),
            BeachOperationPlan.Stage(BeachOperationKind.Capacitor, "诱导光束 · 击破电容", 2),
            BeachOperationPlan.Stage(BeachOperationKind.Commander, "抓住停火窗口 · 截指挥官", 2)
        },
        new[] {
            BeachOperationPlan.Stage(BeachOperationKind.TacticalMedicine, "取药送站 · 选择突破方式", 1),
            BeachOperationPlan.Stage(BeachOperationKind.Intercept, "标记破坏者 · 提前拦截", 1),
            BeachOperationPlan.Stage(BeachOperationKind.RescueSignal, "截住最后破坏者 · 发出信号", 1)
        },
        new[] {
            Task("联动设备 · 接通灯塔", BeachTaskKind.LinkedGates, 2),
            Route("信号接力 · 穿过岸线", 4, 100),
            Guard("守住最后的光 · 等待接应", 38, Heat, defenseHealth: 300f)
        },
        new[] {
            BeachOperationPlan.Stage(BeachOperationKind.TowerChoice, "选择先断炮击或增援主网", 2),
            BeachOperationPlan.Stage(BeachOperationKind.RemainingTower, "突破街口 · 应对剩余威胁", 1),
            BeachOperationPlan.Stage(BeachOperationKind.InstallationCore, "利用断网成果 · 拆核心", 1)
        },
        new[] {
            Ship("接应补给船 · 沿岸护航"),
            Carry("靠岸卸货 · 转运补给", 2, 100),
            Guard("守住卸货终点", 45, defenseHealth: 375f)
        },
        new[] {
            Break("拆封锁炮阵 · 打开入口", 2),
            Hold("占据据点 · 准备迎战", 2, 6),
            Kill("诱导撞击 · 迎战梦魇龙")
        },
        new[] {
            Hold("夺回潮位控制点", 3, 6, Rain | Contest),
            Task("看准潮位 · 选择岔路", BeachTaskKind.TidalFork, 2),
            Live("避开潮头 · 稳住岸线", 135, Rain)
        },
        new[] {
            Collect("找到密舱钥匙", 3),
            Task("主动开舱 · 警报后返程", BeachTaskKind.AlarmReturn, 3),
            Kill("迎战密舱守卫 · 带回线索")
        },
        new[] {
            Ship("接应船登陆 · 打开进城路"),
            Task("启动诱敌信号 · 引开守卫", BeachTaskKind.LureCrossing, 2),
            Route("带密舱情报 · 从侧门入城", 4, 120, Heat)
        },
        new[] {
            Break("拆除警报 · 减少支援", 4),
            BeachOperationPlan.Stage(BeachOperationKind.Courier, "追截撤退的通信官", 2),
            Route("带回信号 · 恢复通讯", 4, 85)
        },
        new[] {
            Live("读炮击预警 · 找安全口袋", 155, Rain | Heat),
            Break("穿过安全区 · 关发生器", 2, Rain),
            Kill("抓间歇输出 · 击退灾厄龙", Rain)
        },
        new[] {
            Ship("护送伤员船 · 接应救援"),
            Carry("运送物资 · 补给旅馆救护点", 3, 115, Heat),
            Route("穿过封锁 · 打开回港通道", 3, 65, Heat)
        },
        new[] {
            Hold("夺回集市制高点", 4, 5, Contest, 4),
            Guard("转攻为守 · 守住居民街口", 55, defenseHealth: 450f),
            Hold("再占信标 · 稳住撤离防线", 2, 8, Contest, 4)
        },
        new[] {
            Break("拆压力锁 · 打开外门", 5, Rain | Chain),
            Carry("运通行芯片 · 接通内庭", 2, 95, Rain),
            Kill("击退梦魇龙 · 打开内门", Chain)
        },
        new[] {
            Carry("找回失散商队物资", 4, 145),
            Route("沿信号 · 追踪幸存者", 4, 90),
            Task("选择补给或支援 · 安全撤回", BeachTaskKind.SupportChoice, 1)
        },
        new[] {
            Hold("夺供能点 · 接近龙巢", 2, 8, Heat | Contest),
            Task("选择补给或切断治疗链", BeachTaskKind.SupportChoice, 3),
            Kill("迎战噬魂龙 · 把握窗口", Heat)
        },
        new[] {
            Task("引光束 · 断开遗迹连接", BeachTaskKind.BeamCircuit, 1),
            Break("拆供能核心 · 打开通路", 3, Rain | Chain),
            Route("沿新通道 · 撤出遗迹", 4, 80, Rain)
        },
        new[] {
            new BeachStageDefinition(
                BeachMissionType.Secure,
                "修复装置 · 开通路线",
                2,
                region: 1,
                pressure: 6f,
                task: BeachTaskKind.RepairRoute
            ),
            new BeachStageDefinition(
                BeachMissionType.Sprint,
                "穿过潮汐桥 · 突破追击",
                5,
                region: 2,
                pressure: 5f,
                task: BeachTaskKind.BridgeEscape
            ),
            new BeachStageDefinition(
                BeachMissionType.Defend,
                "启动出口 · 越过封锁",
                1,
                18f,
                region: 3,
                pressure: 6f,
                task: BeachTaskKind.Evacuation
            )
        },
        new[] {
            Break("连爆炮位 · 解除外层封锁", 5, Chain | Rain),
            Task("开舱取供能图 · 警报后突围", BeachTaskKind.AlarmReturn, 3),
            Kill("击退军械库守卫 · 带回情报", Rain)
        },
        new[] {
            Ship("清靠岸航路 · 护送居民船"),
            new BeachStageDefinition(BeachMissionType.Defend, "守登船口 · 启动撤离", 1, 22f, region: 2, pressure: 7f, task: BeachTaskKind.Evacuation),
            Kill("引离轰炸 · 击退救援灾厄龙")
        },
        new[] {
            BeachOperationPlan.Stage(BeachOperationKind.FinalChoice, "选择供能器 · 破甲停支援", 3),
            BeachOperationPlan.Stage(BeachOperationKind.DragonAnchors, "避横向轰击 · 重新占位", 3),
            BeachOperationPlan.Stage(BeachOperationKind.DragonEscape, "终战击杀 · 关闭岛屿之心", 3)
        }
    };

    static BeachStageCatalog()
    {
        ApplyCombatCampaign();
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
                    stage.DefenseHealth,
                    stage.CombatObjective
                );
            }
        }
    }

    public static BeachStageDefinition Get(int chapter, int wave) => stages[Math.Max(1, Math.Min(25, chapter)) - 1][Math.Max(1, Math.Min(3, wave)) - 1];

    private static BeachStageDefinition Combat(string title, BeachCombatObjectiveKind kind, float seconds = 65f) =>
        new BeachStageDefinition(BeachMissionType.Defend, title, seconds: seconds, pressure: 13f, combatObjective: kind);

    private static BeachStageDefinition Rescue(string title) => new BeachStageDefinition(BeachMissionType.Escort, title, region: 1);

    private static void ApplyCombatCampaign()
    {
        const BeachCombatObjectiveKind S = BeachCombatObjectiveKind.DualRelayDefense;
        const BeachCombatObjectiveKind I = BeachCombatObjectiveKind.ConvoyIntercept;
        const BeachCombatObjectiveKind B = BeachCombatObjectiveKind.BatterySiege;
        // The first five chapters retain their short interaction lessons. Later stages ask for combat decisions.
        stages[5][0] = Guard("保卫救护中继", 45);
        stages[6] = new[] { Combat("双线保卫 · 守住灯塔供电", S, 55), Rescue("护送灯塔补给船"), Guard("守住最后的光", 38, Heat, 300f) };
        stages[8][1] = Break("拆掉卸货区火力点", 3);
        stages[9][1] = Combat("双线保卫 · 稳住进攻阵地", S, 60);
        stages[10] = new[] { Combat("机动截击 · 截停敌方运输车", I), Combat("双线保卫 · 护住潮位中继", S, 60), Live("炮雨求生 · 稳住岸线", 55, Rain) };
        stages[11][0] = Break("破开密舱外层炮阵", 3);
        stages[11][1] = Combat("双线保卫 · 掩护情报发送", S, 60);
        stages[12] = new[] { stages[12][0], Combat("机动截击 · 拦下城门补给", I), Guard("保卫旧港登陆中继", 48) };
        stages[13][0] = Break("拆除街口警报炮位", 3);
        stages[13][2] = Combat("炮组破袭 · 打断充能，击破核心", B);
        stages[14][1] = Combat("炮组破袭 · 拆掉龙巢供能炮", B);
        stages[15][1] = Guard("保卫旅馆救护中继", 50);
        stages[15][2] = Combat("机动截击 · 截住追击运输队", I);
        stages[16] = new[] { Combat("炮组破袭 · 夺回集市火力线", B), Guard("保卫居民街口", 55, defenseHealth: 450f), Combat("双线保卫 · 稳住撤离防线", S, 65) };
        stages[17][0] = Break("连爆压力锁 · 打开外门", 4, Rain | Chain);
        stages[17][1] = Combat("炮组破袭 · 阻断内庭供能", B);
        stages[18] = new[] { Rescue("护送商队救援船"), Combat("机动截击 · 截住商队掠夺者", I), Combat("双线保卫 · 守住幸存者信号", S, 65) };
        stages[19][0] = Combat("双线保卫 · 建立龙巢阵地", S, 65);
        stages[19][1] = Combat("炮组破袭 · 切断龙巢支援", B);
        stages[20] = new[] { Combat("机动截击 · 拦截遗迹运输车", I), Combat("炮组破袭 · 关闭遗迹炮网", B), Rescue("护送遗迹接应船") };
        stages[21] = new[] { Combat("炮组破袭 · 打开回港火力口", B), Rescue("护送回港救援船"), Combat("双线保卫 · 稳住回港通道", S, 70) };
        stages[22][0] = Break("连爆炮位 · 解除军械库封锁", 4, Chain | Rain);
        stages[22][1] = Combat("双线保卫 · 掩护供能图发送", S, 70);
        stages[23][1] = Guard("保卫最后登船中继", 55, defenseHealth: 500f);
    }
}
