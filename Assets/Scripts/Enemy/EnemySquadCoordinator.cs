using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Director-owned, bounded squad memory, formation and special-attack arbitration.
/// </summary>
public sealed class EnemySquadCoordinator
{
    private readonly List<EnemyAI> members = new List<EnemyAI>(6);
    private Vector3 knownPoint;
    private Vector3 knownVelocity;
    private Transform knownTarget;
    private float knownAt = float.NegativeInfinity;
    private float specialUntil;
    private float disruptedUntil;
    private EnemyAI specialOwner;
    private EnemyAI leader;
    private float nextFireAt;
    private readonly int chapter;
    private Vector3 objective;
    private bool hasObjective;

    public void SetObjective(Vector3 point)
    {
        objective = point;
        hasObjective = true;
    }

    public bool TryObjective(out Vector3 point)
    {
        point = objective;
        return hasObjective;
    }

    public void SetLeader(EnemyAI enemy)
    {
        if (enemy != null && members.Contains(enemy))
        {
            leader = enemy;
        }
    }

    public EnemySquadCoordinator(int chapterId) => chapter = chapterId;

    public void Register(EnemyAI enemy)
    {
        if (enemy == null || members.Contains(enemy)) return;
        members.Add(enemy);
        var kind = enemy.GetComponent<BeachEnemyArchetype>();
        int flanks = 0;
        foreach (var member in members)
        {
            if (member != enemy && member != null && member.TacticalRole == EnemyTactics.Role.Flanker)
            {
                flanks++;
            }
        }

        var role = kind != null && (kind.Kind == BeachEnemyKind.Shield || kind.Kind == BeachEnemyKind.Healer || kind.Kind == BeachEnemyKind.Artillery) ? EnemyTactics.Role.Sentinel : kind != null && (kind.Kind == BeachEnemyKind.Charge || kind.Kind == BeachEnemyKind.Leaper || flanks < (chapter >= 4 ? 2 : 1) && kind.Kind == BeachEnemyKind.Shooter) ? EnemyTactics.Role.Flanker : EnemyTactics.Role.Skirmisher;
        enemy.BindSquad(this, role, flanks % 2 == 0 ? -1 : 1);
        if (chapter >= 8 && kind != null && (kind.Kind == BeachEnemyKind.Scout || leader == null && kind.Kind == BeachEnemyKind.Healer))
        {
            leader = enemy;
        }
    }

    public void ReportSight(EnemyAI observer, Transform target, Vector3 point, float now)
    {
        if (target == null || !members.Contains(observer) || observer.State == EnemyAI.AIState.Dead) return;
        float elapsed = now - knownAt;
        if (knownTarget != target || elapsed > 1f || elapsed < 0f)
        {
            knownVelocity = Vector3.zero;
        }
        else if (elapsed >= 0.04f)
        {
            Vector3 velocity = (point - knownPoint) / elapsed;
            velocity.y = 0f;
            knownVelocity = Vector3.Lerp(knownVelocity, Vector3.ClampMagnitude(velocity, 9f), 0.5f);
        }
        // Several allies can report in one frame. Keep the time baseline until it can measure movement.
        if (knownTarget == target && elapsed >= 0f && elapsed < 0.04f) return;
        knownTarget = target;
        knownPoint = point;
        knownAt = now;
    }

    public bool TryKnown(Transform target, float now, out Vector3 point)
    {
        point = knownPoint;
        return target != null && target == knownTarget && now >= knownAt && now - knownAt <= (chapter >= 8 ? 5f : 3f);
    }

    public Vector3 Predict(Transform target, float now, float seconds)
    {
        Vector3 point;
        return TryKnown(target, now, out point) ? point + knownVelocity * Mathf.Clamp(seconds, 0f, 0.35f) : knownPoint;
    }

    public bool TryFire(EnemyAI enemy, float now)
    {
        if (enemy == null || !members.Contains(enemy) || enemy.State == EnemyAI.AIState.Dead || now < nextFireAt) return false;
        nextFireAt = now + (chapter >= 8 ? 0.12f : 0.2f);
        return true;
    }

    public void ReleaseSpecial(EnemyAI enemy)
    {
        if (specialOwner == enemy)
        {
            specialOwner = null;
            specialUntil = 0f;
        }
    }

    public void Unregister(EnemyAI enemy)
    {
        members.Remove(enemy);
        ReleaseSpecial(enemy);
        if (leader == enemy)
        {
            leader = null;
        }
    }

    public void MemberDied(EnemyAI enemy, float now)
    {
        if (leader == enemy)
        {
            disruptedUntil = now + 6f;
            leader = null;
        }

        if (specialOwner == enemy)
        {
            specialOwner = null;
            specialUntil = 0f;
        }

        members.Remove(enemy);
    }

    public bool TrySpecial(EnemyAI enemy, float now, float duration)
    {
        if (enemy == null || !members.Contains(enemy) || enemy.State == EnemyAI.AIState.Dead) return false;
        if (specialOwner != null && specialOwner != enemy && specialOwner.State != EnemyAI.AIState.Dead && now < specialUntil)
        {
            return false;
        }

        specialOwner = enemy;
        specialUntil = now + Mathf.Clamp(duration, 0.8f, 4f);
        return true;
    }

    public bool Coordinated(float now) => now >= disruptedUntil;

    public Vector3 Formation(EnemyAI enemy, Vector3 observed, Vector3 ordinary, bool retreat, float now)
    {
        if (!Coordinated(now)) return ordinary;
        Vector3 goal = YieldChargeLane(enemy, ordinary, now);
        if (chapter < 8 && !retreat) return goal;
        EnemyAI protectedUnit = null;
        float best = float.PositiveInfinity;
        foreach (var member in members)
        {
            if (member == null || member == enemy || member.State == EnemyAI.AIState.Dead) continue;
            var kind = member.GetComponent<BeachEnemyArchetype>();
            var missionRole = member.GetComponent<BeachOperationEnemy>();
            bool keyUnit = kind != null && (kind.Kind == BeachEnemyKind.Healer || kind.Kind == BeachEnemyKind.Artillery || kind.Kind == BeachEnemyKind.Scout) || missionRole != null && missionRole.Role == BeachEncounterRole.Commander;
            if (retreat && chapter >= 13 ? kind == null || kind.Kind != BeachEnemyKind.Healer : !keyUnit) continue;
            float d = (member.transform.position - enemy.transform.position).sqrMagnitude;
            if (d < best)
            {
                best = d;
                protectedUnit = member;
            }
        }

        if (protectedUnit == null) return goal;
        if (retreat) return protectedUnit.transform.position + (protectedUnit.transform.position - observed).normalized * 2f;
        var own = enemy.GetComponent<BeachEnemyArchetype>();
        return own != null && own.Kind == BeachEnemyKind.Shield ? YieldChargeLane(
            enemy,
            protectedUnit.transform.position + (observed - protectedUnit.transform.position).normalized * 3f,
            now
        ) : goal;
    }

    private Vector3 YieldChargeLane(EnemyAI enemy, Vector3 ordinary, float now)
    {
        // Support units yield the locked attack corridor instead of screening a charging ally.
        if (specialOwner != null && specialOwner != enemy && now < specialUntil)
        {
            Vector3 from;
            Vector3 to;
            var attack = specialOwner.GetComponent<BeachEnemyArchetype>();
            if (attack == null || !attack.TryChargeLane(out from, out to)) return ordinary;
            Vector3 corridor = to - from;
            corridor.y = 0f;
            Vector3 fromOwner = ordinary - from;
            fromOwner.y = 0f;
            float length = corridor.magnitude;
            if (length > 0.1f)
            {
                Vector3 forward = corridor / length;
                Vector3 side = Vector3.Cross(Vector3.up, forward);
                float along = Vector3.Dot(fromOwner, forward);
                float across = Vector3.Dot(fromOwner, side);
                if (along > 0f && along < length + 2f && Mathf.Abs(across) < 2.5f)
                {
                    int lane = members.IndexOf(enemy) % 2 == 0 ? -1 : 1;
                    ordinary += side * (lane * 2.5f - across);
                }
            }
        }

        return ordinary;
    }

    public void Clear()
    {
        members.Clear();
        leader = specialOwner = null;
        knownTarget = null;
        knownAt = float.NegativeInfinity;
        knownVelocity = Vector3.zero;
        specialUntil = disruptedUntil = nextFireAt = 0f;
        hasObjective = false;
    }
}
