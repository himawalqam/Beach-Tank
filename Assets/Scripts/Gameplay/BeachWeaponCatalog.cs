using UnityEngine;

public enum BeachWeaponTrait
{
    Precision,
    Mobile,
    Scatter,
    Piercing,
    Electric,
    Suppression,
    Ricochet,
    Sticky,
    Charged
}

public readonly struct BeachWeaponDefinition
{
    public readonly float Damage;
    public readonly float FireInterval;
    public readonly float Reload;
    public readonly float Spread;
    public readonly float Range;
    public readonly float MoveAccuracy;
    public readonly float AimBonus;
    public readonly float Knockback;
    public readonly int Magazine;
    public readonly int PelletCount;
    public readonly int Pierce;
    public readonly BeachWeaponTrait Trait;
    public readonly BeachImpactKind ImpactKind;
    public readonly float HitSparkScale;
    public readonly float HitPush;

    public BeachWeaponDefinition(
        float damage,
        float interval,
        int magazine,
        float reload,
        int pellets,
        float spread,
        int pierce,
        float range,
        float moving,
        float aim,
        float knockback,
        BeachWeaponTrait trait,
        BeachImpactKind impactKind = BeachImpactKind.Bullet,
        float hitSparkScale = 1f,
        float hitPush = 0f
    )
    {
        Damage = damage;
        FireInterval = interval;
        Magazine = magazine;
        Reload = reload;
        PelletCount = pellets;
        Spread = spread;
        Pierce = pierce;
        Range = range;
        MoveAccuracy = moving;
        AimBonus = aim;
        Knockback = knockback;
        Trait = trait;
        ImpactKind = impactKind;
        HitSparkScale = hitSparkScale;
        HitPush = hitPush;
    }
}

public static class BeachWeaponCatalog
{
    public const int Count = 6;
    public const int IronGuard = 5;

    public static bool CanUse(string character, int weapon) => weapon >= 0 && weapon < Count && (character == "polyart" ? weapon == IronGuard : weapon != IronGuard);

    public static int ForCharacter(string character, int weapon) => character == "polyart" ? IronGuard : weapon == IronGuard ? 0 : Mathf.Clamp(weapon, 0, Count - 1);

    private static readonly BeachWeaponDefinition[] weapons = {
        new BeachWeaponDefinition(10, 0.13f, 30, 1.8f, 1, 1.6f, 0, 45, 2f, 0.25f, 0.2f, BeachWeaponTrait.Precision),
        new BeachWeaponDefinition(12, 0.18f, 24, 1.9f, 1, 0.8f, 0, 38, 1.5f, 0.15f, 0.1f, BeachWeaponTrait.Ricochet, hitSparkScale: 0.8f),
        new BeachWeaponDefinition(64, 0.85f, 5, 2.6f, 1, 0f, 0, 32, 1f, 0.05f, 0.1f, BeachWeaponTrait.Sticky, BeachImpactKind.Blast, 1.4f, 1.05f),
        new BeachWeaponDefinition(34, 0.28f, 8, 2.4f, 1, 0.15f, 0, 65, 1.5f, 0.2f, 0.3f, BeachWeaponTrait.Charged, BeachImpactKind.Heavy, 1.45f, 0.85f),
        new BeachWeaponDefinition(22, 0.4f, 12, 2.4f, 1, 0.8f, 0, 16, 1.15f, 0.1f, 0.1f, BeachWeaponTrait.Electric, BeachImpactKind.Electric, 1.1f),
        new BeachWeaponDefinition(16, 0.1f, 60, 2.6f, 1, 2f, 0, 45, 2f, 0.2f, 0.3f, BeachWeaponTrait.Suppression, hitSparkScale: 1.15f, hitPush: 0.25f)
    };

    public static BeachWeaponDefinition Get(int index) => weapons[Mathf.Clamp(index, 0, Count - 1)];

    public static FireMode Mode(int index) => index == 2 || index == 3 || index == 4 ? FireMode.Single : FireMode.Auto;

    public static string Title(int index) => index == IronGuard ? "铁卫重装步枪" : index == 1 ? "折跃脉冲枪" : index == 2 ? "潮汐黏爆炮" : index == 3 ? "潮核贯穿枪" : index == 4 ? "潮电发射器" : "海风步枪";

    public static string Description(int index) => index == IronGuard ? "铁卫专属 · 解锁角色赠送\n连续命中3发 · 额外100%枪伤\n打断普通敌人0.6秒 · 首领免控\n60发弹匣 · 有效距离45m" : index == 4 ? "命中传导 · 周围6m内敌人受45%伤害\n三次电击打断 · 首领免控\n有效距离 16m" : index == 1 ? "碰墙或护盾，向附近敌人弹射一次\n弹射伤害提高40% · 弹道可躲避\n有效距离 38m" : index == 2 ? "飞行黏弹 · 附着后1.1秒引爆\n范围衰减 · 不伤友方 · 有效距离32m" : index == 3 ? "按住蓄力 · 松开发射\n满蓄力贯穿并逐目标衰减\n墙面阻挡 · 有效距离65m" : "稳定中距 · 瞄准更精准\n有效距离 45m";

    public static string MasteryDescription(int index, int level) => level >= 3 ? "熟练度已满级" : index == IronGuard ? (level == 0 ? "弹匣 +12" : level == 1 ? "换弹时间 -15%" : "震荡压制改为连续命中2发") : index == 4 ? (level == 0 ? "弹匣 +4" : level == 1 ? "换弹时间 -15%" : "电荷保持时间 +1秒") : index == 1 ? (level == 0 ? "弹匣 +8" : level == 1 ? "移动散布降低" : "弹射伤害提高至65%") : index == 2 ? (level == 0 ? "弹匣 +1" : level == 1 ? "换弹时间 -20%" : "爆炸范围增至3.6米") : index == 3 ? (level == 0 ? "蓄力时间 -10%" : level == 1 ? "贯穿衰减降低 · 多穿一人" : "击杀后 4 秒换弹加速") : (level == 0 ? "后坐反馈 -25%" : level == 1 ? "瞄准收益提高" : "连续 4 发精准命中获得换弹加速");

    public static int Cost(int index) => index == 1 ? 2 : index == 2 ? 4 : index == 3 || index == 4 ? 3 : 0;

    // 2026-11-04：1 折跃脉冲枪 / 2 潮汐黏爆炮 / 3 潮核贯穿枪 改为仅海晶解锁。
    // 这三把原本是武器表里唯一能用金币买的槽位，禁用后武器表已无金币购买路径；
    // 商店「金币解锁」按钮、列表价格文案与 BuyWeapon(true) 都会随之失效。
    public static bool IsCrystalOnly(int index) => index >= 1 && index <= 3;

    public static int CoinCost(int index) => 0;

    public static int SoundIndex(int index) => index == 3 || index == IronGuard ? 0 : Mathf.Clamp(index, 0, 2);

    // Legacy setup helpers retain serialized prefab defaults; runtime uses the full definition.
    public static float Damage(int index) => Get(index).Damage / 10f;

    public static float Interval(int index) => Get(index).FireInterval / 0.1f;

    public static int Magazine(int index) => Get(index).Magazine - 30;

    public static Color Tint(int index) => index == 1 ? new Color(0.15f, 0.85f, 1f) : index == 2 ? new Color(1f, 0.42f, 0.3f) : new Color(0.3f, 0.65f, 0.78f);
}
