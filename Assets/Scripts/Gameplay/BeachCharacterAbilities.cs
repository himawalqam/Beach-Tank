public enum BeachCharacterSkill
{
    Pulse,
    Decoy,
    Overclock,
    Grenade,
    Medic,
    Mark,
    Frost,
    Turret,
    Shield
}

/// <summary>
/// Stable character IDs define skills without renumbering inventory slots.
/// </summary>
public static class BeachCharacterAbilities
{
    public sealed class Definition
    {
        public readonly BeachCharacterSkill Skill;
        public readonly string Title;
        public readonly string Detail;
        public readonly int Cost;
        public readonly float Cooldown;
        public readonly bool UnlimitedAmmo;

        public Definition(BeachCharacterSkill skill, string title, string detail, int cost, float cooldown, bool unlimitedAmmo = false)
        {
            Skill = skill;
            Title = title;
            Detail = detail;
            Cost = cost;
            Cooldown = cooldown;
            UnlimitedAmmo = unlimitedAmmo;
        }
    }

    private static readonly Definition bakaOverclock = new Definition(BeachCharacterSkill.Overclock, "武器超载", "8 秒不耗弹、无需换弹 · 射速 +35% · 后坐力 -40%", 20, 12f, true);
    private static readonly Definition[] entries = {
        new Definition(BeachCharacterSkill.Pulse, "海浪脉冲", "4.5 米伤害 35 · 短暂保护 · 不破甲", 18, 10f),
        new Definition(BeachCharacterSkill.Decoy, "海市诱饵", "诱敌 6 秒 · 持续吸引增援 · 爆炸伤害 40", 15, 12f),
        new Definition(BeachCharacterSkill.Overclock, "武器超载", "8 秒射速 +35% · 后坐力 -40% · 换弹时间 -25%", 20, 12f),
        new Definition(BeachCharacterSkill.Grenade, "爆破榴弹", "瞄准投掷 12 米 · 4 米范围伤害最高 90", 25, 12f),
        new Definition(BeachCharacterSkill.Medic, "应急救护", "恢复 40 生命 · 5 秒减伤 35% · 修复附近友方设施", 20, 15f),
        new Definition(BeachCharacterSkill.Mark, "猎杀标记", "按住慢速瞄准 · 松手标记 8 秒 · 枪伤 +45% · 打断攻击", 20, 12f),
        new Definition(BeachCharacterSkill.Frost, "寒潮领域", "持续 8 秒 · 普通敌人减速 50% · 打断冲锋 · 累计伤害 96", 25, 14f),
        new Definition(BeachCharacterSkill.Turret, "部署哨戒炮", "持续 12 秒 · 每秒伤害 32 · 优先治疗与炮击单位", 25, 16f),
        new Definition(BeachCharacterSkill.Shield, "电磁护盾", "吸收 90 伤害 · 8 秒 · 为附近友方设施提供护盾", 25, 16f)
    };

    public static Definition Get(string id)
    {
        if (id == "baka") return bakaOverclock;
        int index = id == "pirate" ? 1 : id == "tide" ? 2 : id == "mike" ? 3 : id == "mona" || id == "default" ? 4 : id == "ryan" ? 5 : id == "stylized" ? 6 : id == "tactical" ? 7 : id == "polyart" ? 8 : 0;
        return entries[index];
    }

    public static string CardSummary(string id)
    {
        switch (Get(id).Skill)
        {
            case BeachCharacterSkill.Decoy:
                return "诱敌6秒 · 持续引开增援";
            case BeachCharacterSkill.Overclock:
                return Get(id).UnlimitedAmmo ? "8秒不耗弹 · 无需换弹" : "射速+35% · 后坐力-40%";
            case BeachCharacterSkill.Grenade:
                return "投掷榴弹 · 范围伤害90";
            case BeachCharacterSkill.Medic:
                return "生命+40 · 友方设施修复";
            case BeachCharacterSkill.Mark:
                return "打断攻击 · 枪伤+45%";
            case BeachCharacterSkill.Frost:
                return "减速50% · 克制冲锋";
            case BeachCharacterSkill.Turret:
                return "哨戒12秒 · 优先关键威胁";
            case BeachCharacterSkill.Shield:
                return "吸收90伤害 · 保护设施";
            default:
                return "近身伤害35 · 短暂保护";
        }
    }

    public static string[] Biography(string id)
    {
        if (id == "default")
        {
            return new[] {
                "机动救护员 · 支援撤离",
                "Arisa 随救援队巡查海岸，负责在转移途中照护伤员。轻便装备让她能迅速赶到需要支援的位置。",
                "用冲刺赶到安全位置，再开启救护恢复生命并修复附近友方设施。"
            };
        }

        if (id == "summer")
        {
            return new[] { "海岸巡护员 · 近身解围", "Souta 负责保护补给运输线，使用便携脉冲装置处理近身威胁，为队伍争取转移空间。", "敌人接近搬运或护送路线时使用脉冲，再配合冲刺拉开距离。" };
        }

        if (id == "tide")
        {
            return new[] { "快速射手 · 火力支援", "Yong 负责队伍的机动火力，熟练的换弹动作与武器超载装置让他能迅速接替防线。", "在弹匣充足时开启超载，集中处理关键敌人，并利用快速换弹维持火力。" };
        }

        switch (Get(id).Skill)
        {
            case BeachCharacterSkill.Decoy:
                return new[] {
                    "海岸向导 · 诱敌与脱身",
                    "Elle 熟悉海岸小路，负责引开追兵。她的投影装置会留下自己的影像，为小队争取转移时间。",
                    "在撤离或搬运时释放诱饵，把普通敌人从任务点引开；首领不会被诱导。"
                };
            case BeachCharacterSkill.Overclock:
                return new[] {
                    "装备技师 · 持续火力",
                    "Baka 是小队的装备技师，习惯在现场调整枪械。超载期间不消耗子弹，无需换弹，并能提高射速、减轻后坐力。",
                    "空弹匣也能开启超载持续射击；结束后恢复原有弹药，提前规划下一次补给。"
                };
            case BeachCharacterSkill.Grenade:
                return new[] { "爆破手 · 区域清理", "Mike 曾参与港口抢险，擅长控制爆破范围。加入海岸小队后，他负责清理路障和密集的敌方阵地。", "瞄准敌人聚集的空地投掷，利用爆炸范围处理盾兵和任务设施。" };
            case BeachCharacterSkill.Medic:
                return new[] { "随队救护员 · 稳住战线", "Mona 是海岸救援站的救护员，随队巡查受损的补给路线。她携带急救包和短效防护装备。", "受伤后在掩体旁使用救护，利用短暂减伤安全离开交火区。" };
            case BeachCharacterSkill.Mark:
                return new[] {
                    "侦察射手 · 重点击破",
                    "Ryan 负责观察敌情和标记危险目标。他的追踪器能帮助自己集中火力，优先处理妨碍任务的敌人。",
                    "按住技能进入慢动作，滑动调整瞄准；锁定可见敌人后松手标记。没有目标时松手取消，不消耗次数。"
                };
            case BeachCharacterSkill.Frost:
                return new[] { "环境技术员 · 控制通道", "Aoi 负责维护海岸冷却设备。她将便携冷却装置改成区域工具，用寒潮减缓敌人的推进。", "把领域放在敌人的进攻路线或任务点入口，边守目标边保持距离。" };
            case BeachCharacterSkill.Turret:
                return new[] {
                    "战术工程员 · 阵地支援",
                    "Tactical 是小队的阵地工程员，负责布置临时防线。便携哨戒炮能支援射击，但需要清晰的视线。",
                    "在开阔侧翼部署炮台，自己守住另一条通道；墙壁会挡住炮台射击。"
                };
            case BeachCharacterSkill.Shield:
                return new[] { "重装护卫 · 承受压力", "铁卫负责守护补给和撤离队伍。厚重装备降低了行动的灵活性，却让他能在关键时刻撑起电磁护盾。", "在穿越火力区或紧急守点前开启护盾，吸收量和持续时间都有上限。" };
            default:
                return new[] {
                    "海岸巡护员 · 基础均衡",
                    "Futaba 是新加入的巡护员，熟悉巡线和补给工作。她使用标准装备，以可靠的移动与近身脉冲应对突发情况。",
                    "敌人靠近时用脉冲争取空间，配合冲刺调整位置，保留能量应对后续阶段。"
                };
        }
    }
}
