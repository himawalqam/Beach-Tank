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
    Leaper
}

public static class BeachThreatPlan
{
    public static int Cost(BeachEnemyKind kind) => kind == BeachEnemyKind.Shooter || kind == BeachEnemyKind.Scout ? 1 : kind == BeachEnemyKind.Healer || kind == BeachEnemyKind.Artillery || kind == BeachEnemyKind.Leaper ? 3 : 2;

    public static int Budget(int chapter, int wave) => chapter == 1 ? (wave == 1 ? 3 : wave == 2 ? 6 : 8) : 8 + (chapter - 1) / 5 * 2 + (wave - 1) * 2;

    public static int Unlock(BeachEnemyKind kind) => kind == BeachEnemyKind.Healer ? 6 : kind == BeachEnemyKind.Shield ? 3 : kind == BeachEnemyKind.Artillery ? 11 : kind == BeachEnemyKind.Explosive ? 16 : kind == BeachEnemyKind.Scout ? 8 : kind == BeachEnemyKind.Leaper ? 13 : 1;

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
        BeachEnemyKind[] palette;
        switch (chapter)
        {
            case 4:
                palette = new[] { G, S, C, S };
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
                palette = new[] { A, S, C, R };
                break;
            case 12:
                palette = new[] { R, C, S, G, A };
                break;
            case 13:
                palette = new[] { L, R, C, S, H };
                break;
            case 14:
                palette = new[] { R, G, L, S };
                break;
            case 15:
                palette = new[] { A, L, S, R };
                break;
            case 16:
                palette = new[] { L, S, X, G };
                break;
            case 17:
                palette = new[] { G, H, A, S, R };
                break;
            case 18:
                palette = new[] { X, A, G, L, S };
                break;
            case 19:
                palette = new[] { R, L, S, C };
                break;
            case 20:
                palette = new[] { H, G, H, S, A };
                break;
            case 21:
                palette = new[] { G, A, R, S, X };
                break;
            case 22:
                palette = wave == 2 ? new[] { C, L, S, R, C } : new[] { S, C, G, R, L };
                break;
            case 23:
                palette = new[] { X, G, A, S, R };
                break;
            case 24:
                palette = new[] { L, S, C, A, R };
                break;
            default:
                palette = new[] { G, R, L, S, H, A, X, C };
                break;
        }

        var mission = BeachStageCatalog.Get(chapter, wave).Mission;
        var result = new List<BeachEnemyKind>(8);
        int remaining = Budget(chapter, wave);
        int offset = mission == BeachMissionType.Defend ? System.Array.IndexOf(palette, G) : mission == BeachMissionType.Sprint || mission == BeachMissionType.Escort ? System.Array.IndexOf(palette, C) : wave - 1;
        offset = System.Math.Max(0, offset);
        for (int i = 0; i < 8 && remaining > 0; i++)
        {
            var kind = palette[(offset + i) % palette.Length];
            if (Unlock(kind) > chapter || Cost(kind) > remaining)
            {
                kind = S;
            }

            result.Add(kind);
            remaining -= Cost(kind);
        }

        return result.ToArray();
    }
}
