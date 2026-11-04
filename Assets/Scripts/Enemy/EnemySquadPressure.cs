using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Encounter-wide pressure, shared even by guards belonging to another squad.</summary>
public static class EnemySquadPressure
{
    private sealed class Encounter
    {
        public readonly EnemySquadAttackBudget Budget = new EnemySquadAttackBudget();
        public EnemyAI Owner;
        public float HeavyUntil;
        public float NextFire;
        public float WetAt = float.NegativeInfinity;
        public bool Wet;
        public Vector3 EntrySide;
        public readonly NavMeshPath EscapePath = new NavMeshPath();
        public float NextEscapeCheck;
        public bool HasEscape;
        public Vector3 EscapePoint;
    }

    private static readonly Dictionary<Transform, Encounter> encounters = new Dictionary<Transform, Encounter>();
    private static readonly List<Transform> expired = new List<Transform>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        encounters.Clear();
        expired.Clear();
    }

    private static Encounter Get(EnemyAI enemy, float now)
    {
        if (enemy == null || enemy.CombatTarget == null) return null;
        expired.Clear();
        foreach (var pair in encounters)
        {
            if (pair.Key == null)
            {
                expired.Add(pair.Key);
            }
        }
        foreach (var target in expired)
        {
            encounters.Remove(target);
        }

        Encounter value;
        if (!encounters.TryGetValue(enemy.CombatTarget, out value))
        {
            value = new Encounter();
            encounters.Add(enemy.CombatTarget, value);
        }
        if (value.Owner != null && (!value.Owner.CombatActionsActive || now >= value.HeavyUntil))
        {
            value.Budget.Release(value.Owner.GetInstanceID());
            value.Owner = null;
        }
        var refuge = enemy.CombatTarget.GetComponent<PlayerWaterRefuge>();
        bool wet = refuge != null && refuge.IsInWater;
        if (wet && !value.Wet)
        {
            value.WetAt = now;
            value.EntrySide = enemy.transform.position - enemy.LastKnownTarget;
            value.NextEscapeCheck = float.NegativeInfinity;
        }
        value.Wet = wet;
        return value;
    }

    public static bool TrySpecial(EnemyAI enemy, float now, float duration, int chapter)
    {
        Encounter value = Get(enemy, now);
        if (value == null || !enemy.CombatActionsActive) return false;
        if (value.Wet && !EnemySquadRules.WaterReady(value.WetAt, now, chapter)) return false;
        Vector3 exit;
        if (value.Wet && !TryWaterEscape(enemy, enemy.LastKnownTarget, now, out exit)) return false;
        if (!value.Budget.TryAcquire(enemy.GetInstanceID(), now, duration)) return false;
        value.Owner = enemy;
        value.HeavyUntil = now + Mathf.Clamp(duration, 0.1f, 8f);
        return true;
    }

    public static bool TryFire(EnemyAI enemy, float now, int chapter)
    {
        Encounter value = Get(enemy, now);
        if (value == null || !enemy.CombatActionsActive || now < value.NextFire) return false;
        if (value.Wet && !EnemySquadRules.WaterReady(value.WetAt, now, chapter)) return false;
        if (value.Owner != null && value.Owner != enemy)
        {
            Vector3 from;
            Vector3 to;
            var charge = value.Owner.GetComponent<BeachEnemyArchetype>();
            if (charge != null && charge.TryChargeLane(out from, out to) &&
                EnemyTactics.SegmentsOverlapLane(enemy.transform.position, enemy.LastKnownTarget, from, to, 2.5f)) return false;
        }
        // Heavy commitments leave guards some ordinary pressure, with a visible gap between new batches.
        float gap = value.Wet ? (chapter <= 5 ? 1.2f : 0.75f) : chapter <= 5 ? 0.35f : 0.2f;
        if (value.Owner != null && value.Owner != enemy)
        {
            gap = Mathf.Max(gap, 0.65f);
        }
        value.NextFire = now + gap;
        return true;
    }

    public static Vector3 WaterGoal(EnemyAI enemy, Vector3 observed, int slot, float radius, float now)
    {
        Encounter value = Get(enemy, now);
        if (value == null || !value.Wet) return observed;
        Vector3 exit;
        if (!TryWaterEscape(enemy, observed, now, out exit)) return enemy.transform.position;
        return EnemySquadRules.WaterApproach(observed, value.EntrySide, slot, radius);
    }

    public static bool TryWaterEscape(EnemyAI enemy, Vector3 observed, float now, out Vector3 exit)
    {
        exit = observed;
        Encounter value = Get(enemy, now);
        var refuge = enemy != null && enemy.CombatTarget != null ? enemy.CombatTarget.GetComponent<PlayerWaterRefuge>() : null;
        var agent = enemy != null ? enemy.GetComponent<NavMeshAgent>() : null;
        if (value == null || !value.Wet || refuge == null || refuge.WaterZone == null || agent == null) return false;
        if (now < value.NextEscapeCheck)
        {
            exit = value.EscapePoint;
            return value.HasEscape;
        }
        value.NextEscapeCheck = now + 2f;
        value.HasEscape = false;
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        NavMeshHit start;
        if (!NavMesh.SamplePosition(observed, out start, 4f, filter)) return false;
        for (int ring = 1; ring <= 3; ring++)
        {
            for (int direction = 0; direction < 8; direction++)
            {
                float angle = direction * Mathf.PI * 0.25f;
                Vector3 desired = observed + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * ring * 8f;
                NavMeshHit dry;
                if (!NavMesh.SamplePosition(desired, out dry, 4f, filter)) continue;
                if (!refuge.WaterZone.IsDryGround(dry.position)) continue;
                if (refuge.Arena != null && !refuge.Arena.Contains(dry.position, 2f)) continue;
                if (!NavMesh.CalculatePath(start.position, dry.position, filter, value.EscapePath) ||
                    value.EscapePath.status != NavMeshPathStatus.PathComplete) continue;
                value.HasEscape = true;
                value.EscapePoint = dry.position;
                value.EntrySide = observed - dry.position;
                exit = dry.position;
                return true;
            }
        }
        return false;
    }

    public static void Release(EnemyAI enemy)
    {
        if (enemy == null)
        {
            return;
        }
        foreach (var value in encounters.Values)
        {
            value.Budget.Release(enemy.GetInstanceID());
            if (value.Owner == enemy)
            {
                value.Owner = null;
            }
        }
    }
}
