using System;

[Flags]
public enum BeachStageRule { None = 0, Contested = 1, Barrage = 2, HotGround = 4, ChainReaction = 8 }

/// <summary>Authored stages change the player's objective, route, urgency and combat rhythm.</summary>
public sealed class BeachStageDefinition
{
    public readonly BeachMissionType Mission;
    public readonly string Title;
    public readonly int Count;
    public readonly float Seconds, Deadline, Radius, PressureInterval;
    public readonly BeachStageRule Rules;
    public readonly BeachOperationKind Operation;
    public readonly int Region;
    public BeachStageDefinition(BeachMissionType mission, string title, int count = 2, float seconds = 6f,
        float deadline = 0f, BeachStageRule rules = BeachStageRule.None, float radius = 5f, float pressure = 0f, BeachOperationKind operation = BeachOperationKind.None, int region = 0)
    { Mission = mission; Title = title; Count = count; Seconds = seconds; Deadline = deadline; Rules = rules; Radius = radius; PressureInterval = pressure; Operation = operation; Region = region; }
    public bool Has(BeachStageRule rule) => (Rules & rule) != 0;
}

public static class BeachStageCatalog
{
    private const BeachStageRule Contest = BeachStageRule.Contested, Rain = BeachStageRule.Barrage,
        Heat = BeachStageRule.HotGround, Chain = BeachStageRule.ChainReaction;
    private static BeachStageDefinition Kill(string title, BeachStageRule rule = BeachStageRule.None) => new BeachStageDefinition(BeachMissionType.Eliminate, title, 0, rules: rule);
    private static BeachStageDefinition Hold(string title, int count, float seconds, BeachStageRule rule = Contest, float radius = 5f) => new BeachStageDefinition(BeachMissionType.Secure, title, count, seconds, rules: rule, radius: radius, pressure: 11f);
    private static BeachStageDefinition Collect(string title, int count, float deadline = 0f) => new BeachStageDefinition(BeachMissionType.Recover, title, count, deadline: deadline, pressure: 12f);
    private static BeachStageDefinition Break(string title, int count, BeachStageRule rule = Chain) => new BeachStageDefinition(BeachMissionType.Demolish, title, count, rules: rule, pressure: 12f);
    private static BeachStageDefinition Carry(string title, int count, float deadline, BeachStageRule rule = BeachStageRule.None) => new BeachStageDefinition(BeachMissionType.Deliver, title, count, deadline: deadline, rules: rule, pressure: 13f);
    private static BeachStageDefinition Guard(string title, float seconds, BeachStageRule rule = BeachStageRule.None) => new BeachStageDefinition(BeachMissionType.Defend, title, 1, seconds, rules: rule, pressure: 8f);
    private static BeachStageDefinition Route(string title, int count, float deadline, BeachStageRule rule = BeachStageRule.None) => new BeachStageDefinition(BeachMissionType.Sprint, title, count, deadline: deadline, rules: rule, radius: 3f, pressure: 15f);
    private static BeachStageDefinition Live(string title, float seconds, BeachStageRule rule) => new BeachStageDefinition(BeachMissionType.Survive, title, 0, seconds, rules: rule, pressure: 8f);
    private static BeachStageDefinition Ship(string title) => new BeachStageDefinition(BeachMissionType.Escort, title);
    private static readonly BeachStageDefinition[][] stages =
    {
        new[]{Kill("教学 · 移动、瞄准与射击"), Kill("组合 · 横向 Dash 躲冲锋"), Kill("考试 · 冲锋蟹与射手组合")},
        new[]{Hold("校准双浮标",2,5), Guard("保护回波中继",22), Hold("夺回岸线",1,8)},
        new[]{Collect("沉船拾荒",3), Carry("补给转运",2,100), Route("携情报撤离",3,80)},
        new[]{Break("教学 · 引爆火药桶摧毁炮位",2), Carry("组合 · 搬运炸药时无法 Dash",2,120,Chain), Kill("考试 · 环境爆破破开巨蟹甲壳",Chain)},
        new[]{BeachOperationPlan.Stage(BeachOperationKind.BeamLesson,"黑雨 · 锁定后离开法阵并接通信号",1), BeachOperationPlan.Stage(BeachOperationKind.Capacitor,"反击 · 引光束击破过载电容",2), BeachOperationPlan.Stage(BeachOperationKind.Commander,"停火窗口 · 击败炮击指挥官",2)},
        new[]{BeachOperationPlan.Stage(BeachOperationKind.Medicine,"救护站 · 搬运药包并启用",1), BeachOperationPlan.Stage(BeachOperationKind.Intercept,"西巷拦截 · 截杀两名破坏者",1), BeachOperationPlan.Stage(BeachOperationKind.RescueSignal,"反向守卫 · 拦截后发出撤离信号",1)},
        new[]{Hold("灯塔接力",3,5), Route("信号接力跑",4,85), Hold("最后的光",1,10)},
        new[]{BeachOperationPlan.Stage(BeachOperationKind.TowerChoice,"侦察炮列 · 自选先拆炮击塔或增援塔",2), BeachOperationPlan.Stage(BeachOperationKind.RemainingTower,"沿来路返回 · 关闭剩余威胁源",2), BeachOperationPlan.Stage(BeachOperationKind.InstallationCore,"突击主炮 · 指挥官解除核心护盾",1)},
        new[]{Ship("补给渡航"), Carry("卸船转运",2,100), Guard("守住卸货码头",26)},
        new[]{Break("船长的炮阵",2), Hold("夺取船长据点",2,6), Kill("巨蟹船长")},
        new[]{Hold("涨潮双区",3,6,Rain|Contest), Route("抢过潮汐线",3,70,Rain), Live("潮头生存",28,Rain)},
        new[]{Collect("密舱钥匙",3), Break("打开密舱",2), Carry("密舱宝藏归港",3,120)},
        new[]{Ship("幽灵通航"), Hold("净化幽灵泊位",2,7,Heat|Contest), Live("幽灵追猎",26,Heat)},
        new[]{Break("拆除瞭望塔",4), Guard("保护通信终端",30), Route("通信线路巡检",4,85)},
        new[]{Live("风墙突围",30,Rain|Heat), Break("风暴发生器",2,Rain), Kill("风墙海怪",Rain)},
        new[]{Ship("黑沙接应"), Carry("救援物资交付",3,115,Heat), Route("赶上最后救生艇",3,65,Heat)},
        new[]{Hold("珊瑚制高点",4,5,Contest,4), Guard("瞭望台遭袭",28), Hold("移动防线",2,8,Contest,4)},
        new[]{Break("压力闸门",5,Rain|Chain), Carry("压力芯片回收",2,95,Rain), Hold("紧急泄压",1,12,Rain|Contest)},
        new[]{Carry("失散船团",4,145), Route("追踪漂流信号",4,90), Collect("最后一箱",1,40)},
        new[]{Hold("唤醒深渊",2,8,Heat|Contest), Live("深渊涌潮",30,Rain), Kill("深渊巨兽",Heat)},
        new[]{Hold("解除锚链",4,6,Rain|Contest), Break("锚链核心",3,Rain|Chain), Route("漩涡撤离",4,80,Rain)},
        new[]{Route("逆流竞速",4,70,Heat), Live("逆流伏击",32,Heat|Rain), Guard("守住逆流信标",30,Rain)},
        new[]{Break("舰队拆解",5,Chain|Rain), Kill("弹药库连爆",Chain|Heat), Carry("夺取舰队情报",2,85,Rain)},
        new[]{Ship("风暴救援"), Guard("保护登船点",32,Rain), Kill("救援幼龙",Rain)},
        new[]{BeachOperationPlan.Stage(BeachOperationKind.FinalChoice,"岛心抉择 · 切断增援或护盾供能",2), BeachOperationPlan.Stage(BeachOperationKind.DragonAnchors,"诱导幼龙 · 按次序过载两座锚点",3), BeachOperationPlan.Stage(BeachOperationKind.DragonEscape,"核心窗口 · 击败幼龙并手动启用撤离信标",3)}
    };
    public static BeachStageDefinition Get(int chapter, int wave) => stages[Math.Max(1,Math.Min(25,chapter))-1][Math.Max(1,Math.Min(3,wave))-1];
}
