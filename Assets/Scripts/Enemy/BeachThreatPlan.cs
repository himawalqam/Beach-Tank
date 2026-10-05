using System.Collections.Generic;

public enum BeachEnemyKind { Shooter, Charge, Healer, Shield, Artillery, Explosive }

public static class BeachThreatPlan
{
    public static int Cost(BeachEnemyKind kind) => kind == BeachEnemyKind.Shooter ? 1 : kind == BeachEnemyKind.Healer || kind == BeachEnemyKind.Artillery ? 3 : 2;
    public static int Budget(int chapter, int wave) => chapter == 1 ? (wave == 1 ? 3 : wave == 2 ? 6 : 8) : 8 + (chapter-1)/5*2 + (wave-1)*2;
    public static int Unlock(BeachEnemyKind kind) => kind == BeachEnemyKind.Healer ? 6 : kind == BeachEnemyKind.Shield ? 7 : kind == BeachEnemyKind.Artillery ? 11 : kind == BeachEnemyKind.Explosive ? 16 : 1;
    public static BeachEnemyKind[] Create(int chapter, int wave)
    {
        var allowed = new List<BeachEnemyKind> { BeachEnemyKind.Shooter };
        if (chapter > 1 || wave > 1) allowed.Add(BeachEnemyKind.Charge);
        foreach (var kind in new[]{BeachEnemyKind.Healer,BeachEnemyKind.Shield,BeachEnemyKind.Artillery,BeachEnemyKind.Explosive}) if (chapter >= Unlock(kind)) allowed.Add(kind);
        var result = new List<BeachEnemyKind>(8); int remaining = Budget(chapter,wave);
        while (remaining > 0 && result.Count < 8)
        {
            // Start with the new threat, then combine it with familiar enemies. Stable authored order makes learning repeatable.
            var kind = allowed[(allowed.Count-1 + result.Count) % allowed.Count];
            if (Cost(kind)>remaining) kind=BeachEnemyKind.Shooter;
            result.Add(kind); remaining-=Cost(kind);
        }
        return result.ToArray();
    }
}
