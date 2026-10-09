public enum BeachCharacterSkill { Pulse, Decoy, Overclock, Grenade, Medic, Mark, Frost, Turret, Shield }

/// <summary>Stable character IDs define skills; retired inventory slots remain untouched.</summary>
public static class BeachCharacterAbilities
{
    public sealed class Definition
    {
        public readonly BeachCharacterSkill Skill;
        public readonly string Title, Detail;
        public readonly int Cost;
        public readonly float Cooldown;
        public Definition(BeachCharacterSkill skill, string title, string detail, int cost, float cooldown)
        { Skill = skill; Title = title; Detail = detail; Cost = cost; Cooldown = cooldown; }
    }
    private static readonly Definition[] entries = {
        new Definition(BeachCharacterSkill.Pulse, "海浪脉冲", "6 米范围伤害 45 · 短暂保护", 20, 10f),
        new Definition(BeachCharacterSkill.Decoy, "海市诱饵", "诱敌 4 秒 · 结束爆炸伤害 40 · 首领免疫诱敌", 20, 12f),
        new Definition(BeachCharacterSkill.Overclock, "武器超载", "6 秒射速 +30% · 换弹时间 -25% · 照常耗弹", 20, 12f),
        new Definition(BeachCharacterSkill.Grenade, "爆破榴弹", "瞄准投掷 12 米 · 4 米范围伤害最高 90", 25, 12f),
        new Definition(BeachCharacterSkill.Medic, "应急救护", "恢复 25 生命 · 4 秒减伤 30%", 25, 15f),
        new Definition(BeachCharacterSkill.Mark, "猎杀标记", "标记 8 秒 · 对目标枪械伤害 +30%", 20, 12f),
        new Definition(BeachCharacterSkill.Frost, "寒潮领域", "区域持续 6 秒 · 普通敌人减速 40% · 累计伤害 60", 25, 14f),
        new Definition(BeachCharacterSkill.Turret, "部署哨戒炮", "持续 8 秒 · 每秒伤害 24 · 同时最多一个", 25, 16f),
        new Definition(BeachCharacterSkill.Shield, "电磁护盾", "吸收 60 伤害 · 最多持续 6 秒", 30, 16f)
    };
    public static Definition Get(string id)
    {
        int index = id == "pirate" ? 1 : id == "baka" ? 2 : id == "mike" ? 3 : id == "mona" ? 4 : id == "ryan" ? 5
            : id == "stylized" ? 6 : id == "tactical" ? 7 : id == "polyart" ? 8 : 0;
        return entries[index];
    }
    public static string CardSummary(string id)
    {
        switch (Get(id).Skill)
        {
            case BeachCharacterSkill.Decoy: return "诱敌4秒 · 爆炸40";
            case BeachCharacterSkill.Overclock: return "射速+30% · 换弹-25%";
            case BeachCharacterSkill.Grenade: return "投掷榴弹 · 范围伤害90";
            case BeachCharacterSkill.Medic: return "生命+25 · 减伤30%";
            case BeachCharacterSkill.Mark: return "标记8秒 · 枪伤+30%";
            case BeachCharacterSkill.Frost: return "减速40% · 领域6秒";
            case BeachCharacterSkill.Turret: return "哨戒8秒 · 每秒伤害24";
            case BeachCharacterSkill.Shield: return "吸收60伤害 · 维持6秒";
            default: return "范围伤害45 · 短暂保护";
        }
    }
}
