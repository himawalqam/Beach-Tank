using System.Collections.Generic;

public enum BeachEnemyKind
{
    Shooter,
    Charge,
    Healer,
    Shield,
    Artillery,
    Explosive,
    Scout,
    Leaper,
    ConduitWarden,
    SiegeBomber,
    BurrowHunter
}

public static class BeachThreatPlan
{
    public static bool IsSpecialist(BeachEnemyKind kind) => kind >= BeachEnemyKind.ConduitWarden && kind <= BeachEnemyKind.BurrowHunter;

    public static int Cost(BeachEnemyKind kind) => IsSpecialist(kind) ? 3 : kind == BeachEnemyKind.Shooter || kind == BeachEnemyKind.Scout ? 1 : kind == BeachEnemyKind.Healer || kind == BeachEnemyKind.Artillery || kind == BeachEnemyKind.Leaper ? 3 : 2;

    public static int Budget(int chapter, int wave) => chapter == 1 ? (wave == 1 ? 3 : wave == 2 ? 6 : 8) : 8 + (chapter - 1) / 5 * 2 + (wave - 1) * 2;

    public static int Unlock(BeachEnemyKind kind) => kind == BeachEnemyKind.ConduitWarden ? 11 : kind == BeachEnemyKind.SiegeBomber ? 15 : kind == BeachEnemyKind.BurrowHunter ? 19 : kind == BeachEnemyKind.Healer ? 6 : kind == BeachEnemyKind.Shield ? 3 : kind == BeachEnemyKind.Artillery ? 11 : kind == BeachEnemyKind.Explosive ? 16 : kind == BeachEnemyKind.Scout ? 8 : kind == BeachEnemyKind.Leaper ? 13 : 1;

    public static BeachEnemyKind[] Create(int chapter, int wave)
    {
        if (chapter >= 4) return TaskSquad(chapter, wave);
        var allowed = new List<BeachEnemyKind> {
            BeachEnemyKind.Shooter
        };
        if (chapter > 1 || wave > 1)
        {
            allowed.Add(BeachEnemyKind.Charge);
        }

        foreach (var kind in new[] { BeachEnemyKind.Healer, BeachEnemyKind.Shield, BeachEnemyKind.Artillery, BeachEnemyKind.Explosive })
        {
            if (chapter >= Unlock(kind))
            {
                allowed.Add(kind);
            }
        }

        var result = new List<BeachEnemyKind>(8);
        int remaining = Budget(chapter, wave);
        while (remaining > 0 && result.Count < 8)
        {
            // Start with the new threat, then combine it with familiar enemies. Stable authored order makes learning repeatable.
            var kind = allowed[(allowed.Count - 1 + result.Count) % allowed.Count];
            if (Cost(kind) > remaining)
            {
                kind = BeachEnemyKind.Shooter;
            }

            result.Add(kind);
            remaining -= Cost(kind);
        }

        bool chargeSeen = false;
        bool shieldSeen = false;
        for (int i = 0; i < result.Count; i++)
        {
            if (result[i] == BeachEnemyKind.Charge)
            {
                if (chargeSeen)
                {
                    result[i] = BeachEnemyKind.Shooter;
                }

                chargeSeen = true;
            }

            if (chapter == 3 && wave == 1 && result[i] == BeachEnemyKind.Shield)
            {
                if (shieldSeen)
                {
                    result[i] = BeachEnemyKind.Shooter;
                }

                shieldSeen = true;
            }
        }

        return result.ToArray();
    }

    private static BeachEnemyKind[] TaskSquad(int chapter, int wave)
    {
        const BeachEnemyKind S = BeachEnemyKind.Shooter;
        const BeachEnemyKind C = BeachEnemyKind.Charge;
        const BeachEnemyKind H = BeachEnemyKind.Healer;
        const BeachEnemyKind G = BeachEnemyKind.Shield;
        const BeachEnemyKind A = BeachEnemyKind.Artillery;
        const BeachEnemyKind X = BeachEnemyKind.Explosive;
        const BeachEnemyKind R = BeachEnemyKind.Scout;
        const BeachEnemyKind L = BeachEnemyKind.Leaper;
        const BeachEnemyKind W = BeachEnemyKind.ConduitWarden;
        const BeachEnemyKind B = BeachEnemyKind.SiegeBomber;
        const BeachEnemyKind U = BeachEnemyKind.BurrowHunter;
        BeachEnemyKind[] palette;
        switch (chapter)
        {
            case 4:
                palette = new[] { S, C, S, S };
                break;
            case 5:
                palette = new[] { S, C, S, G };
                break;
            case 6:
                palette = new[] { S, H, G, C };
                break;
            case 7:
                palette = new[] { C, S, G, S, H };
                break;
            case 8:
                palette = new[] { G, R, S, C, H };
                break;
            case 9:
                palette = new[] { S, R, C, S, G };
                break;
            case 10:
                palette = new[] { G, C, R, S, H };
                break;
            case 11:
                palette = new[] { W, S, C, R, A };
                break;
            case 12:
                palette = new[] { R, W, S, C, A };
                break;
            case 13:
                palette = new[] { L, W, R, S, H };
                break;
            case 14:
                palette = new[] { R, W, G, S, L };
                break;
            case 15:
                palette = new[] { B, S, L, R, W };
                break;
            case 16:
                palette = new[] { L, B, S, X, G };
                break;
            case 17:
                palette = new[] { W, B, S, G, R };
                break;
            case 18:
                palette = new[] { X, B, S, W, R };
                break;
            case 19:
                palette = new[] { U, R, S, C, W };
                break;
            case 20:
                palette = new[] { U, W, S, G, R };
                break;
            case 21:
                palette = new[] { B, U, R, S, G };
                break;
            case 22:
                palette = wave == 2 ? new[] { U, C, S, R, W } : new[] { S, W, G, R, U };
                break;
            case 23:
                palette = new[] { B, U, G, S, R };
                break;
            case 24:
                palette = new[] { W, B, U, S, R };
                break;
            default:
                palette = new[] { W, B, U, S, R, G };
                break;
        }

        var mission = BeachStageCatalog.Get(chapter, wave).Mission;
        var result = new List<BeachEnemyKind>(8);
        int remaining = chapter >= 11 ? System.Math.Min(12, Budget(chapter, wave)) : Budget(chapter, wave);
        int offset = mission == BeachMissionType.Defend ? System.Array.IndexOf(palette, G) : mission == BeachMissionType.Sprint || mission == BeachMissionType.Escort ? System.Array.IndexOf(palette, C) : wave - 1;
        offset = System.Math.Max(0, offset);
        if (wave == 1 && (chapter == 11 || chapter == 15 || chapter == 19)) offset = 0;
        var specialists = new HashSet<BeachEnemyKind>();
        for (int i = 0; i < (chapter >= 11 ? 6 : 8) && remaining > 0; i++)
        {
            var kind = palette[(offset + i) % palette.Length];
            if (Unlock(kind) > chapter || Cost(kind) > remaining || IsSpecialist(kind) && !specialists.Add(kind))
            {
                kind = S;
            }

            result.Add(kind);
            remaining -= Cost(kind);
        }

        return result.ToArray();
    }
}
