using UnityEngine;

public enum BeachWeaponTrait
{
    Precision,
    Mobile,
    Scatter,
    Piercing,
    Electric,
    Suppression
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
        BeachWeaponTrait trait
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
        new BeachWeaponDefinition(6, 0.075f, 42, 2.1f, 1, 3.2f, 0, 22, 1.12f, 0.10f, 0.1f, BeachWeaponTrait.Mobile),
        new BeachWeaponDefinition(8, 0.65f, 8, 2f, 7, 8.5f, 0, 16, 1.6f, 0.15f, 1.1f, BeachWeaponTrait.Scatter),
        new BeachWeaponDefinition(27, 0.55f, 10, 2.3f, 1, 0.7f, 1, 75, 3f, 0.45f, 0.45f, BeachWeaponTrait.Piercing),
        new BeachWeaponDefinition(22, 0.4f, 12, 2.4f, 1, 0.8f, 0, 16, 1.15f, 0.1f, 0.1f, BeachWeaponTrait.Electric),
        new BeachWeaponDefinition(16, 0.1f, 60, 2.6f, 1, 2f, 0, 45, 2f, 0.2f, 0.3f, BeachWeaponTrait.Suppression)
    };

    public static BeachWeaponDefinition Get(int index) => weapons[Mathf.Clamp(index, 0, Count - 1)];

    public static FireMode Mode(int index) => index == 3 || index == 4 ? FireMode.Single : index == 2 ? FireMode.Burst : FireMode.Auto;

    public static string Title(int index) => index == IronGuard ? "铁卫重装步枪" : index == 1 ? "浪花冲锋枪" : index == 2 ? "珊瑚霰弹枪" : index == 3 ? "海岸精确步枪" : index == 4 ? "潮电发射器" : "海风步枪";

    public static string Description(int index) => index == IronGuard ? "铁卫专属 · 解锁角色赠送\n连续命中3发 · 额外100%枪伤\n打断普通敌人0.6秒 · 首领免控\n60发弹匣 · 有效距离45m" : index == 4 ? "命中传导 · 周围6m内敌人受45%伤害\n三次电击打断 · 首领免控\n有效距离 16m" : index == 1 ? "近战 · 移动射击 · 高射速\n有效距离 22m" : index == 2 ? "7 弹丸 · 近战击退\n瞄准收束 · 有效距离 16m" : index == 3 ? "低射速 · 穿透一个敌人\n瞄准增益 · 有效距离 75m" : "稳定中距 · 瞄准更精准\n有效距离 45m";

    public static string MasteryDescription(int index, int level) => level >= 3 ? "熟练度已满级" : index == IronGuard ? (level == 0 ? "弹匣 +12" : level == 1 ? "换弹时间 -15%" : "震荡压制改为连续命中2发") : index == 4 ? (level == 0 ? "弹匣 +4" : level == 1 ? "换弹时间 -15%" : "电荷保持时间 +1秒") : index == 1 ? (level == 0 ? "弹匣 +8" : level == 1 ? "移动散布降低" : "连续 8 发命中触发补射") : index == 2 ? (level == 0 ? "弹丸 +1" : level == 1 ? "换弹时间 -20%" : "近距 6 弹丸命中触发冲击波") : index == 3 ? (level == 0 ? "再穿透一个敌人" : level == 1 ? "瞄准弱点收益" : "击杀后 4 秒换弹加速") : (level == 0 ? "后坐反馈 -25%" : level == 1 ? "瞄准收益提高" : "连续 4 发精准命中获得换弹加速");

    public static int Cost(int index) => index == 1 ? 2 : index == 2 ? 4 : index == 3 ? 3 : 0;

    public static int CoinCost(int index) => BeachEconomy.CoinPrice(index == 1 ? 300 : index == 2 ? 500 : index == 3 ? 400 : index == 4 ? 1200 : 0);

    public static int SoundIndex(int index) => index == 3 || index == IronGuard ? 0 : Mathf.Clamp(index, 0, 2);

    // Legacy setup helpers retain serialized prefab defaults; runtime uses the full definition.
    public static float Damage(int index) => Get(index).Damage / 10f;

    public static float Interval(int index) => Get(index).FireInterval / 0.1f;

    public static int Magazine(int index) => Get(index).Magazine - 30;

    public static Color Tint(int index) => index == 1 ? new Color(0.15f, 0.85f, 1f) : index == 2 ? new Color(1f, 0.42f, 0.3f) : new Color(0.3f, 0.65f, 0.78f);
}
