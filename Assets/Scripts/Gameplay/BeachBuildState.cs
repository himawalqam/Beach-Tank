using System;

public enum BeachBuild { TideRounds, ElectricEel, PowderRounds, ChainPowder, TacticalReload, ShoreHunter, PiercingRounds, SustainedFire, HuntingInstinct, EmergencySupply, LastStand, TidalShield }

/// <summary>Chapter-local inventory. Choice generation has no currency or combat side effects.</summary>
public sealed class BeachBuildState
{
    public const int CardCount = 12, MaxPicks = 7, ValidMask = (1 << CardCount) - 1;
    public int Mask { get; private set; }
    public int Count { get { int n = 0; for (int bits = Mask; bits != 0; bits &= bits - 1) n++; return n; } }
    public bool Has(BeachBuild card) => (Mask & (1 << (int)card)) != 0;
    public void Reset(int mask = 0) => Mask = mask & ValidMask;
    public bool Pick(BeachBuild card)
    {
        if ((int)card < 0 || (int)card >= CardCount || Has(card) || Count >= MaxPicks) return false;
        Mask |= 1 << (int)card; return true;
    }
    public void Choices(BeachBuild[] result, Random random, BeachBuild[] exclude = null)
    {
        int excluded = 0;
        if (exclude != null) foreach (var card in exclude) excluded |= 1 << (int)card;
        int availableMask = ValidMask & ~Mask & ~excluded;
        int count = 0; for (int bits = availableMask; bits != 0; bits &= bits - 1) count++;
        if (count < result.Length) availableMask = ValidMask & ~Mask;
        for (int i = 0; i < result.Length; i++)
        {
            int total = 0;
            for (int c = 0; c < CardCount; c++) if ((availableMask & (1 << c)) != 0) total += Weight((BeachBuild)c);
            int pick = random.Next(total);
            for (int c = 0; c < CardCount; c++)
            {
                if ((availableMask & (1 << c)) == 0) continue;
                pick -= Weight((BeachBuild)c);
                if (pick >= 0) continue;
                result[i] = (BeachBuild)c; availableMask &= ~(1 << c); break;
            }
        }
    }
    private int Weight(BeachBuild card)
    {
        if (card == BeachBuild.ElectricEel && Has(BeachBuild.TideRounds) || card == BeachBuild.TideRounds && Has(BeachBuild.ElectricEel)
            || card == BeachBuild.ChainPowder && Has(BeachBuild.PowderRounds) || card == BeachBuild.PowderRounds && Has(BeachBuild.ChainPowder)
            || card == BeachBuild.TacticalReload && Has(BeachBuild.ShoreHunter) || card == BeachBuild.ShoreHunter && Has(BeachBuild.TacticalReload)) return 4;
        return 2;
    }
    public static int LevelChoices(int before, int after)
    { int count = 0; for (int level = 2; level <= 6; level++) if (before < level && after >= level) count++; return count; }
    private static readonly string[] titles = { "潮汐弹", "电鳗", "火药弹", "连锁火药", "战术装填", "近海猎手", "穿透弹", "压制火力", "猎杀本能", "应急补给", "背水一战", "潮汐护盾" };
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
        "Nova 后获得 1.5 秒防护，并使范围内敌人潮湿。"
    };
    public static string Title(BeachBuild card) => titles[(int)card];
    public static string Description(BeachBuild card) => details[(int)card];
}
