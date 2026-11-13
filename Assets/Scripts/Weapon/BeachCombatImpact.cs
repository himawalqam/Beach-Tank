using UnityEngine;

public enum BeachImpactKind
{
    None, Bullet, Heavy, Blast, Electric, Pollution, Fire
}

/// <summary>Presentation data carried with a damage application, independent of its amount.</summary>
public readonly struct BeachCombatImpact
{
    public readonly Vector3 Point;
    public readonly Vector3 Normal;
    public readonly Vector3 Direction;
    public readonly BeachImpactKind Kind;
    public readonly float Push;
    public readonly float SparkScale;
    public readonly int Shot;
    public readonly bool Critical;
    public readonly bool Ricochet;
    public readonly bool ShieldContact;

    private static int nextShot;

    public bool Present => Kind != BeachImpactKind.None;

    public BeachCombatImpact(Vector3 point, Vector3 normal, Vector3 direction, BeachImpactKind kind,
        float push, float sparkScale, int shot, bool critical = false, bool ricochet = false, bool shieldContact = false)
    {
        Point = point;
        Normal = normal;
        Direction = direction;
        Kind = kind;
        Push = push;
        SparkScale = sparkScale;
        Shot = shot;
        Critical = critical;
        Ricochet = ricochet;
        ShieldContact = shieldContact;
    }

    public static int NextShot()
    {
        if (++nextShot == 0) nextShot++;
        return nextShot;
    }

    public static BeachCombatImpact Explosion(Vector3 center, Vector3 point, Vector3 bodyCenter, int shot, float force = 1.05f, float sparkScale = 1.4f)
    {
        Vector3 outward = (bodyCenter - center).normalized;
        return new BeachCombatImpact(point, -outward, outward, BeachImpactKind.Blast, force, sparkScale, shot);
    }

    public Vector3 HorizontalDirection(Vector3 fallback)
    {
        Vector3 flat = Vector3.ProjectOnPlane(Direction, Vector3.up);
        return flat.sqrMagnitude > 0.0001f ? flat.normalized : Vector3.ProjectOnPlane(fallback, Vector3.up).normalized;
    }
}

public struct BeachHitCombo
{
    private int lastShot;
    private float lastAt;
    public int Count { get; private set; }
    public int Level { get; private set; }

    public bool Record(int shot, float now, float window, Vector3Int thresholds)
    {
        if (Count != 0 && now - lastAt > window) Clear();
        if (shot != 0 && shot == lastShot) return false;
        lastShot = shot;
        lastAt = now;
        int second = Mathf.Max(2, thresholds.x);
        int third = Mathf.Max(second + 1, thresholds.y);
        int fourth = Mathf.Max(third + 1, thresholds.z);
        Count = Mathf.Min(Count + 1, fourth);
        int next = Count >= fourth ? 4 : Count >= third ? 3 : Count >= second ? 2 : 1;
        bool upgraded = next > Level && next > 1;
        Level = next;
        return upgraded;
    }

    public void Expire(float now, float window)
    {
        if (Count != 0 && now - lastAt > window) Clear();
    }

    public void Clear() => this = default;
}
