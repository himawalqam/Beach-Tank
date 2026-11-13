using System;

public enum BeachBuild
{
    TideRounds,
    ElectricEel,
    PowderRounds,
    ChainPowder,
    TacticalReload,
    ShoreHunter,
    PiercingRounds,
    SustainedFire,
    HuntingInstinct,
    EmergencySupply,
    LastStand,
    TidalShield,
    Recovery,
    TideFeed,
    SteamBurst,
    Breakwater
}

/// <summary>
/// Chapter-local inventory. Choice generation has no currency or combat side effects.
/// </summary>
public sealed class BeachBuildState
{
    public const int CardCount = 16;
    public const int MaxPicks = 7;
    public const int ValidMask = ((1 << CardCount) - 1) & ~(1 << (int)BeachBuild.Recovery);

    public int Mask { get; private set; }

    public int Count
    {
        get
        {
            int n = 0;
            for (int bits = Mask; bits != 0; bits &= bits - 1)
            {
                n++;
            }

            return n;
        }
    }

    public bool Has(BeachBuild card) => (Mask & (1 << (int)card)) != 0;

    public void Reset(int mask = 0) => Mask = mask & ValidMask;

    public bool Pick(BeachBuild card)
    {
        if (!IsCard((int)card) || Has(card) || Count >= MaxPicks) return false;
        Mask |= 1 << (int)card;
        return true;
    }

    public const float RecoveryThreshold = 0.5f;
    public const float RecoveryFraction = 0.2f;

    public static bool OffersRecovery(float current, float maximum) => maximum > 0f && current > 0f && current < maximum * RecoveryThreshold;

    public static bool IsCard(int card) => card >= 0 && card < CardCount && card != (int)BeachBuild.Recovery;

    private static readonly BeachBuild[][] openingPaths = {
        new[] { BeachBuild.TideRounds, BeachBuild.TidalShield },
        new[] { BeachBuild.PowderRounds, BeachBuild.PiercingRounds, BeachBuild.HuntingInstinct },
        new[] { BeachBuild.TacticalReload, BeachBuild.ShoreHunter, BeachBuild.Breakwater }
    };

    public static void OpeningChoices(BeachBuild[] result, Random random, BeachBuild[] exclude = null, int weapon = -1)
    {
        for (int i = 0; i < openingPaths.Length; i++)
        {
            var path = openingPaths[i];
            int candidates = 0;
            foreach (var card in path)
            {
                if (WorksWithWeapon(card, weapon) && (exclude == null || card != exclude[i]))
                    candidates++;
            }
            int pick = random.Next(candidates);
            foreach (var card in path)
            {
                if (!WorksWithWeapon(card, weapon) || exclude != null && card == exclude[i]) continue;
                if (pick-- != 0) continue;
                result[i] = card;
                break;
            }
        }
    }

    private static bool WorksWithWeapon(BeachBuild card, int weapon)
        => weapon != 2 || card != BeachBuild.PiercingRounds && card != BeachBuild.SustainedFire;

    public void Choices(BeachBuild[] result, Random random, BeachBuild[] exclude = null, int chapter = 0, int weapon = -1)
    {
        int excluded = 0;
        if (exclude != null)
        {
            foreach (var card in exclude)
            {
                excluded |= 1 << (int)card;
            }
        }

        int eligibleMask = ValidMask & ~Mask;
        for (int c = 0; c < CardCount; c++)
        {
            if (!WorksWithWeapon((BeachBuild)c, weapon)) eligibleMask &= ~(1 << c);
        }

        int availableMask = eligibleMask & ~excluded;
        int count = 0;
        for (int bits = availableMask; bits != 0; bits &= bits - 1)
        {
            count++;
        }

        if (count < result.Length)
        {
            availableMask = eligibleMask;
        }

        for (int i = 0; i < result.Length; i++)
        {
            int preferredMask = 0;
            if (i == 0)
            {
                for (int c = 0; c < CardCount; c++)
                    if ((availableMask & (1 << c)) != 0 && IsSynergy((BeachBuild)c)) preferredMask |= 1 << c;
            }

            int selection = preferredMask != 0 ? preferredMask : availableMask;
            int total = 0;
            for (int c = 0; c < CardCount; c++)
            {
                if ((selection & (1 << c)) != 0) total++;
            }

            int pick = random.Next(total);
            for (int c = 0; c < CardCount; c++)
            {
                if ((selection & (1 << c)) == 0) continue;
                pick--;
                if (pick >= 0) continue;
                result[i] = (BeachBuild)c;
                availableMask &= ~(1 << c);
                break;
            }
        }

        // Keep earned ammunition available for the first boss, including after a reroll.
        if (chapter == 4 && result.Length > 0 && !Has(BeachBuild.EmergencySupply)
            && Array.IndexOf(result, BeachBuild.EmergencySupply) < 0)
        {
            result[result.Length - 1] = BeachBuild.EmergencySupply;
        }
    }

    public bool IsSynergy(BeachBuild card)
    {
        switch (card)
        {
            case BeachBuild.TideRounds: return Has(BeachBuild.ElectricEel) || Has(BeachBuild.TideFeed) || Has(BeachBuild.SteamBurst);
            case BeachBuild.ElectricEel:
            case BeachBuild.TideFeed:
                return Has(BeachBuild.TideRounds) || Has(BeachBuild.ShoreHunter) || Has(BeachBuild.TidalShield);
            case BeachBuild.SteamBurst: return Has(BeachBuild.TideRounds) || Has(BeachBuild.ShoreHunter) || Has(BeachBuild.PowderRounds) || Has(BeachBuild.TidalShield);
            case BeachBuild.TidalShield: return Has(BeachBuild.ElectricEel) || Has(BeachBuild.TideFeed) || Has(BeachBuild.SteamBurst);
            case BeachBuild.PowderRounds: return Has(BeachBuild.ChainPowder) || Has(BeachBuild.SteamBurst);
            case BeachBuild.ChainPowder: return Has(BeachBuild.PowderRounds);
            case BeachBuild.TacticalReload: return Has(BeachBuild.ShoreHunter) || Has(BeachBuild.Breakwater);
            case BeachBuild.ShoreHunter: return Has(BeachBuild.TacticalReload) || Has(BeachBuild.Breakwater) || Has(BeachBuild.SteamBurst) || Has(BeachBuild.TideFeed) || Has(BeachBuild.ElectricEel);
            case BeachBuild.Breakwater: return Has(BeachBuild.TacticalReload) || Has(BeachBuild.ShoreHunter);
            default: return false;
        }
    }

    private static readonly string[] titles = { "潮汐弹", "电鳗", "火药弹", "连锁火药", "战术装填", "近海猎手", "穿透弹", "压制火力", "猎杀本能", "应急补给", "背水一战", "潮汐护盾", "应急恢复", "回潮装填", "蒸汽爆破", "迎浪护甲" };
    private static readonly string[] details = {
        "同一敌人命中 3 次：潮湿并减速 4 秒。组合：电鳗。",
        "命中潮湿或水生敌人：电击附近最多 3 个敌人（冷却 0.6 秒）。组合：潮汐弹。",
        "直接射击击杀：3 米火药爆炸。组合：连锁火药。",
        "射击使火药桶耐久减半；你的击杀爆炸也能引爆火药桶。",
        "Dash 从备弹装入 30% 弹匣；贴近或撤退时继续输出。",
        "6 米内命中收益 +30%；Dash 后 2 秒内命中将敌人短暂潮湿。",
        "每条弹道额外穿透一个敌人；墙壁仍会阻挡。",
        "持续射击收紧散布，最多 -45%；停火 0.5 秒重置。",
        "连续命中同一目标叠加收益，最多 +30%；换目标或打空重置。",
        "每 3 次击杀掉落备弹箱（+18）；靠近自动拾取，场上最多 6 箱。",
        "生命低于 35%：射击间隔 -20%，Dash 冷却 -30%。",
        "专属技能后获得 1.5 秒防护，并使附近敌人潮湿。",
        "立即恢复最大生命的 20% · 本阶段仅选一次",
        "射伤潮湿敌人：从备弹装入 1 发，冷却 1 秒。",
        "射杀潮湿敌人：3 米爆炸。与火药弹合用时强化同一次爆炸。",
        "冲刺后 2 秒内首次射伤敌人：获得 20 点护盾，持续 4 秒。"
    };

    public static string Title(BeachBuild card) => titles[(int)card];

    public static string Description(BeachBuild card) => details[(int)card];
}
