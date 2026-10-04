using UnityEngine;

public static class BeachWeaponCatalog
{
    public const int Count = 4;
    public static string Title(int index) => index == 1 ? "浪花速射枪" : index == 2 ? "珊瑚重击枪" : index == 3 ? "海岸巡逻步枪" : "海风步枪";
    public static string Description(int index) => index == 1 ? "射速 +45% · 伤害 -15%\n弹匣 +12" : index == 2 ? "伤害 +60% · 射速 -25%\n弹匣 -6" : index == 3 ? "均衡步枪 · 巡逻外观\n性能与海风步枪相同" : "均衡可靠 · 初始装备";
    public static int Cost(int index) => index == 1 ? 120 : index == 2 ? 220 : index == 3 ? 160 : 0;
    public static int SoundIndex(int index) => index == 3 ? 0 : Mathf.Clamp(index, 0, 2);
    public static float Damage(int index) => index == 1 ? 0.85f : index == 2 ? 1.6f : 1f;
    public static float Interval(int index) => index == 1 ? 1f / 1.45f : index == 2 ? 1f / 0.75f : 1f;
    public static int Magazine(int index) => index == 1 ? 12 : index == 2 ? -6 : 0;
    public static Color Tint(int index) => index == 1 ? new Color(0.15f, 0.85f, 1f) : index == 2 ? new Color(1f, 0.42f, 0.3f) : new Color(0.3f, 0.65f, 0.78f);
}
