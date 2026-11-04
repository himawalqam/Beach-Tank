using UnityEngine;

/// <summary>Capability decisions shared by the runtime coordinator and deterministic editor checks.</summary>
public static class EnemySquadRules
{
    public enum Duty
    {
        Front,
        Flank,
        Crossfire,
        Protect,
        Support,
        Retreat,
        Regroup,
        Mission
    }

    public static Duty ChooseDuty(BeachEnemyKind kind, bool mission, bool hurt, bool organized, int count, int chapter, int flanks)
    {
        if (mission) return Duty.Mission;
        if (hurt && count > 1) return Duty.Retreat;
        if (!organized && count > 1) return Duty.Regroup;
        if (kind == BeachEnemyKind.Shield) return Duty.Protect;
        if (kind == BeachEnemyKind.Healer || kind == BeachEnemyKind.ConduitWarden || kind == BeachEnemyKind.Scout) return Duty.Support;
        if (kind == BeachEnemyKind.Charge || kind == BeachEnemyKind.Leaper || kind == BeachEnemyKind.Explosive) return Duty.Front;
        if (kind == BeachEnemyKind.BurrowHunter) return Duty.Flank;
        if (kind == BeachEnemyKind.Shooter && chapter > 5 && count >= 3 && flanks < 1) return Duty.Flank;
        return Duty.Crossfire;
    }

    public static bool MemoryFresh(float observedAt, float now, float lifetime)
    {
        return now >= observedAt && now - observedAt <= lifetime;
    }

    public static bool WaterReady(float enteredAt, float now, int chapter)
    {
        return now - enteredAt >= (chapter <= 5 ? 1.5f : 0.9f);
    }

    public static Vector3 WaterApproach(Vector3 observed, Vector3 entrySide, int slot, float radius)
    {
        entrySide.y = 0f;
        if (entrySide.sqrMagnitude < 0.01f)
        {
            entrySide = Vector3.forward;
        }
        // All water pressure uses one 80 degree sector; the opposite half remains a disengagement route.
        float angle = Mathf.Clamp(slot, -1, 1) * 40f;
        return observed + Quaternion.Euler(0f, angle, 0f) * entrySide.normalized * radius;
    }
}

/// <summary>A single finite commitment; caller removes dead, paused and pooled owners.</summary>
public sealed class EnemySquadAttackBudget
{
    private int owner;
    private float until = float.NegativeInfinity;

    public bool TryAcquire(int identity, float now, float duration)
    {
        if (owner != 0 && owner != identity && now < until) return false;
        owner = identity;
        until = now + Mathf.Clamp(duration, 0.1f, 8f);
        return true;
    }

    public void Release(int identity)
    {
        if (owner != identity)
        {
            return;
        }
        owner = 0;
        until = float.NegativeInfinity;
    }
}
