using System.Collections.Generic;
using UnityEngine;

/// <summary>Director-owned observed memory, role hysteresis and compatible formation steering.</summary>
public sealed class EnemySquadCoordinator
{
    private readonly List<EnemyAI> members = new List<EnemyAI>(6);
    private readonly Dictionary<EnemyAI, EnemySquadRules.Duty> duties = new Dictionary<EnemyAI, EnemySquadRules.Duty>();
    private readonly Dictionary<EnemyAI, float> blockedUntil = new Dictionary<EnemyAI, float>();
    private readonly Dictionary<EnemyAI, bool> supportOnline = new Dictionary<EnemyAI, bool>();
    private Vector3 knownPoint;
    private Vector3 knownVelocity;
    private Transform knownTarget;
    private float knownAt = float.NegativeInfinity;
    private float specialUntil;
    private float disruptedUntil;
    private float nextEvaluation;
    private EnemyAI specialOwner;
    private EnemyAI leader;
    private readonly int chapter;
    private Vector3 objective;
    private bool hasObjective;

    public EnemySquadCoordinator(int chapterId) => chapter = chapterId;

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

    public void Register(EnemyAI enemy)
    {
        if (enemy == null || members.Contains(enemy))
        {
            return;
        }
        members.Add(enemy);
        var kind = enemy.GetComponent<BeachEnemyArchetype>();
        if (kind != null && (kind.Kind == BeachEnemyKind.Healer || kind.Kind == BeachEnemyKind.Scout))
        {
            leader = enemy;
        }
        nextEvaluation = 0f;
        Evaluate(Time.time);
    }

    public EnemySquadRules.Duty Duty(EnemyAI enemy, float now)
    {
        Evaluate(now);
        EnemySquadRules.Duty value;
        return duties.TryGetValue(enemy, out value) ? value : EnemySquadRules.Duty.Front;
    }

    private void Evaluate(float now)
    {
        if (now < nextEvaluation)
        {
            return;
        }
        nextEvaluation = now + 1.25f;
        int flanks = 0;
        for (int i = 0; i < members.Count; i++)
        {
            EnemyAI member = members[i];
            if (member == null || !member.CombatActionsActive)
            {
                continue;
            }
            var archetype = member.GetComponent<BeachEnemyArchetype>();
            var mission = member.GetComponent<BeachOperationEnemy>();
            var health = member.GetComponent<Health>();
            var elite = member.GetComponent<BeachEliteController>();
            if (elite != null && elite.Kind == BeachEnemyKind.ConduitWarden && elite.NodeHealth != null)
            {
                bool online = !elite.NodeHealth.IsDead;
                bool previouslyOnline;
                if (supportOnline.TryGetValue(member, out previouslyOnline) && previouslyOnline && !online)
                {
                    disruptedUntil = now + 2f;
                }
                supportOnline[member] = online;
            }
            BeachEnemyKind kind = archetype != null ? archetype.Kind : BeachEnemyKind.Shooter;
            bool hurt = health != null && health.CurrentHealth < health.MaxHealth * 0.25f;
            var duty = EnemySquadRules.ChooseDuty(kind, mission != null && mission.Role != BeachEncounterRole.None && !mission.Resolved, hurt, Coordinated(now), members.Count, chapter, flanks);
            if (duty == EnemySquadRules.Duty.Flank)
            {
                flanks++;
            }
            duties[member] = duty;
            EnemyTactics.Role role = duty == EnemySquadRules.Duty.Flank ? EnemyTactics.Role.Flanker :
                duty == EnemySquadRules.Duty.Protect || duty == EnemySquadRules.Duty.Support ? EnemyTactics.Role.Sentinel : EnemyTactics.Role.Skirmisher;
            member.BindSquad(this, role, i % 2 == 0 ? -1 : 1);
        }
    }

    public void ReportSight(EnemyAI observer, Transform target, Vector3 point, float now)
    {
        if (target == null || !members.Contains(observer) || !observer.CombatActionsActive)
        {
            return;
        }
        float elapsed = now - knownAt;
        if (knownTarget != target || elapsed > 1f || elapsed < 0f)
        {
            knownVelocity = Vector3.zero;
        }
        else if (elapsed >= 0.04f)
        {
            Vector3 velocity = point - knownPoint;
            velocity.y = 0f;
            knownVelocity = Vector3.Lerp(knownVelocity, Vector3.ClampMagnitude(velocity / elapsed, 9f), 0.5f);
        }
        if (knownTarget == target && elapsed >= 0f && elapsed < 0.04f)
        {
            return;
        }
        knownTarget = target;
        knownPoint = point;
        knownAt = now;
    }

    public bool TryKnown(Transform target, float now, out Vector3 point)
    {
        point = knownPoint;
        return target != null && target == knownTarget && EnemySquadRules.MemoryFresh(knownAt, now, chapter >= 8 ? 5f : 3f);
    }

    public Vector3 Predict(Transform target, float now, float seconds)
    {
        Vector3 point;
        return TryKnown(target, now, out point) ? point + knownVelocity * Mathf.Clamp(seconds, 0f, 0.35f) : knownPoint;
    }

    public bool TryFire(EnemyAI enemy, float now)
    {
        if (enemy == null || !members.Contains(enemy) || !enemy.CombatActionsActive) return false;
        if (specialOwner != null && specialOwner != enemy && now < specialUntil)
        {
            Vector3 from;
            Vector3 to;
            var attack = specialOwner.GetComponent<BeachEnemyArchetype>();
            if (attack != null && attack.TryChargeLane(out from, out to) &&
                EnemyTactics.SegmentsOverlapLane(enemy.transform.position, knownPoint, from, to, 2.5f)) return false;
        }
        return EnemySquadPressure.TryFire(enemy, now, chapter);
    }

    public bool TrySpecial(EnemyAI enemy, float now, float duration)
    {
        if (enemy == null || !members.Contains(enemy) || !enemy.CombatActionsActive) return false;
        if (!enemy.IsBossCombat && !Coordinated(now)) return false;
        var duty = Duty(enemy, now);
        if (!enemy.IsBossCombat && (duty == EnemySquadRules.Duty.Retreat || duty == EnemySquadRules.Duty.Regroup)) return false;
        if (!EnemySquadPressure.TrySpecial(enemy, now, duration, chapter)) return false;
        specialOwner = enemy;
        specialUntil = now + Mathf.Clamp(duration, 0.1f, 8f);
        return true;
    }

    public void ReleaseSpecial(EnemyAI enemy)
    {
        EnemySquadPressure.Release(enemy);
        if (specialOwner != enemy)
        {
            return;
        }
        specialOwner = null;
        specialUntil = 0f;
    }

    public void Unregister(EnemyAI enemy)
    {
        members.Remove(enemy);
        duties.Remove(enemy);
        blockedUntil.Remove(enemy);
        supportOnline.Remove(enemy);
        ReleaseSpecial(enemy);
        if (leader == enemy)
        {
            leader = null;
        }
        nextEvaluation = 0f;
    }

    public void MemberDied(EnemyAI enemy, float now)
    {
        var kind = enemy != null ? enemy.GetComponent<BeachEnemyArchetype>() : null;
        if (leader == enemy || kind != null && (kind.Kind == BeachEnemyKind.Healer || kind.Kind == BeachEnemyKind.ConduitWarden || kind.Kind == BeachEnemyKind.Shield))
        {
            disruptedUntil = now + (chapter <= 5 ? 3f : 2f);
        }
        Unregister(enemy);
    }

    public bool Coordinated(float now) => now >= disruptedUntil;

    public void GoalBlocked(EnemyAI enemy, float now)
    {
        blockedUntil[enemy] = now + 2f;
    }

    public Vector3 Formation(EnemyAI enemy, Vector3 observed, Vector3 ordinary, bool retreat, float now)
    {
        if (enemy == null || !members.Contains(enemy) || enemy.IsBossCombat) return ordinary;
        var duty = Duty(enemy, now);
        if (duty == EnemySquadRules.Duty.Mission) return ordinary;
        float blocked;
        if (blockedUntil.TryGetValue(enemy, out blocked) && now < blocked) return enemy.transform.position;
        var habitat = enemy.HabitatSettings;
        var refuge = enemy.CombatTarget != null ? enemy.CombatTarget.GetComponent<PlayerWaterRefuge>() : null;
        if (habitat != null && habitat.IsWater && refuge != null && refuge.IsInWater)
        {
            var kind = enemy.GetComponent<BeachEnemyArchetype>();
            float range = retreat || duty == EnemySquadRules.Duty.Support ? 12f :
                kind != null && kind.Kind == BeachEnemyKind.Charge ? 10f :
                kind != null && kind.Kind == BeachEnemyKind.Artillery ? 18f : 8f;
            return EnemySquadPressure.WaterGoal(enemy, observed, members.IndexOf(enemy) % 3 - 1, range, now);
        }
        EnemyAI protectedUnit = ProtectedUnit(enemy);
        Vector3 anchor = protectedUnit != null ? protectedUnit.transform.position : hasObjective ? objective : ordinary;
        Vector3 outward = anchor - observed;
        outward.y = 0f;
        if (outward.sqrMagnitude < 0.01f)
        {
            outward = enemy.transform.position - observed;
        }
        outward.Normalize();
        Vector3 goal = ordinary;
        int index = members.IndexOf(enemy);
        int side = index % 2 == 0 ? -1 : 1;
        if (retreat || duty == EnemySquadRules.Duty.Retreat)
        {
            goal = protectedUnit != null ? anchor + outward * 3f : observed + (enemy.transform.position - observed).normalized * 12f;
        }
        else if (duty == EnemySquadRules.Duty.Regroup)
        {
            goal = anchor + outward * 2f + Vector3.Cross(Vector3.up, outward) * side * 2f;
        }
        else if (duty == EnemySquadRules.Duty.Protect && protectedUnit != null)
        {
            goal = anchor - outward * 3f;
        }
        else if (duty == EnemySquadRules.Duty.Support)
        {
            Vector3 away = enemy.transform.position - observed;
            away.y = 0f;
            var kind = enemy.GetComponent<BeachEnemyArchetype>();
            float range = kind != null && kind.Kind == BeachEnemyKind.Scout ? 7f : 12f;
            goal = observed + away.normalized * range + Vector3.Cross(Vector3.up, away.normalized) * side * 2f;
        }
        else if (duty == EnemySquadRules.Duty.Crossfire && chapter > 5)
        {
            goal += Vector3.Cross(Vector3.up, (enemy.transform.position - observed).normalized) * side * 2.5f;
        }
        return YieldChargeLane(enemy, goal, now);
    }

    private EnemyAI ProtectedUnit(EnemyAI enemy)
    {
        EnemyAI result = null;
        float best = float.PositiveInfinity;
        foreach (var member in members)
        {
            if (member == null || member == enemy || !member.CombatActionsActive)
            {
                continue;
            }
            var kind = member.GetComponent<BeachEnemyArchetype>();
            bool valuable = member.IsBossCombat || kind != null && (kind.Kind == BeachEnemyKind.Healer || kind.Kind == BeachEnemyKind.Artillery || kind.Kind == BeachEnemyKind.ConduitWarden || kind.Kind == BeachEnemyKind.SiegeBomber || kind.Kind == BeachEnemyKind.Shooter);
            if (!valuable)
            {
                continue;
            }
            float distance = (member.transform.position - enemy.transform.position).sqrMagnitude;
            if (distance >= best)
            {
                continue;
            }
            best = distance;
            result = member;
        }
        return result;
    }

    private Vector3 YieldChargeLane(EnemyAI enemy, Vector3 ordinary, float now)
    {
        if (specialOwner == null || specialOwner == enemy || now >= specialUntil) return ordinary;
        Vector3 from;
        Vector3 to;
        var attack = specialOwner.GetComponent<BeachEnemyArchetype>();
        if (attack == null || !attack.TryChargeLane(out from, out to)) return ordinary;
        Vector3 corridor = to - from;
        corridor.y = 0f;
        Vector3 offset = ordinary - from;
        offset.y = 0f;
        float length = corridor.magnitude;
        if (length < 0.1f) return ordinary;
        Vector3 forward = corridor / length;
        Vector3 side = Vector3.Cross(Vector3.up, forward);
        float along = Vector3.Dot(offset, forward);
        float across = Vector3.Dot(offset, side);
        if (along > 0f && along < length + 2f && Mathf.Abs(across) < 2.5f)
        {
            int lane = members.IndexOf(enemy) % 2 == 0 ? -1 : 1;
            ordinary += side * (lane * 2.5f - across);
        }
        return ordinary;
    }

    public void Clear()
    {
        foreach (var member in members)
        {
            EnemySquadPressure.Release(member);
        }
        members.Clear();
        duties.Clear();
        blockedUntil.Clear();
        supportOnline.Clear();
        leader = null;
        specialOwner = null;
        knownTarget = null;
        knownAt = float.NegativeInfinity;
        knownVelocity = Vector3.zero;
        specialUntil = 0f;
        disruptedUntil = 0f;
        nextEvaluation = 0f;
        hasObjective = false;
    }
}
