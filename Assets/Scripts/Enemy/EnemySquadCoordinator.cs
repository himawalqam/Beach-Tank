using System.Collections.Generic;
using UnityEngine;

/// <summary>Director-owned, bounded squad memory, formation and special-attack arbitration.</summary>
public sealed class EnemySquadCoordinator
{
    private readonly List<EnemyAI> members = new List<EnemyAI>(6);
    private Vector3 knownPoint;
    private Transform knownTarget;
    private float knownAt = float.NegativeInfinity, specialUntil, disruptedUntil;
    private EnemyAI specialOwner, leader;
    private readonly int chapter;
    private Vector3 objective;
    private bool hasObjective;
    public void SetObjective(Vector3 point) { objective = point; hasObjective = true; }
    public bool TryObjective(out Vector3 point) { point = objective; return hasObjective; }
    public void SetLeader(EnemyAI enemy) { if (enemy != null && members.Contains(enemy)) leader = enemy; }
    public EnemySquadCoordinator(int chapterId) => chapter = chapterId;
    public void Register(EnemyAI enemy)
    {
        if (enemy == null || members.Contains(enemy)) return;
        members.Add(enemy); var kind = enemy.GetComponent<BeachEnemyArchetype>();
        int flanks = 0; foreach (var member in members) if (member != enemy && member != null && member.TacticalRole == EnemyTactics.Role.Flanker) flanks++;
        var role = kind != null && (kind.Kind == BeachEnemyKind.Shield || kind.Kind == BeachEnemyKind.Healer || kind.Kind == BeachEnemyKind.Artillery)
            ? EnemyTactics.Role.Sentinel : chapter >= 4 && kind != null && (kind.Kind == BeachEnemyKind.Charge || kind.Kind == BeachEnemyKind.Leaper || flanks < 2 && kind.Kind == BeachEnemyKind.Shooter)
            ? EnemyTactics.Role.Flanker : EnemyTactics.Role.Skirmisher;
        enemy.BindSquad(this,role,flanks == 0 ? -1 : 1);
        if (chapter >= 8 && kind != null && (kind.Kind == BeachEnemyKind.Scout || leader == null && kind.Kind == BeachEnemyKind.Healer)) leader = enemy;
    }
    public void ReportSight(EnemyAI observer,Transform target,Vector3 point,float now)
    {
        if (chapter < 4 || target == null || !members.Contains(observer)) return;
        knownTarget = target; knownPoint = point; knownAt = now;
    }
    public bool TryKnown(Transform target,float now,out Vector3 point)
    { point = knownPoint; return target == knownTarget && now-knownAt <= (chapter >= 8 ? 5f : 3f); }
    public void MemberDied(EnemyAI enemy,float now)
    {
        if (leader == enemy) { disruptedUntil = now+6f; leader = null; }
        if (specialOwner == enemy) { specialOwner = null; specialUntil = 0f; }
        members.Remove(enemy);
    }
    public bool TrySpecial(EnemyAI enemy,float now,float duration)
    {
        if (specialOwner != null && specialOwner != enemy && specialOwner.State != EnemyAI.AIState.Dead && now < specialUntil) return false;
        specialOwner = enemy; specialUntil = now+Mathf.Clamp(duration,.8f,4f); return true;
    }
    public bool Coordinated(float now) => chapter >= 8 && now >= disruptedUntil;
    public Vector3 Formation(EnemyAI enemy,Vector3 observed,Vector3 ordinary,bool retreat,float now)
    {
        if (!Coordinated(now)) return ordinary;
        EnemyAI protectedUnit = null; float best = float.PositiveInfinity;
        foreach (var member in members)
        {
            if (member == null || member == enemy || member.State == EnemyAI.AIState.Dead) continue;
            var kind = member.GetComponent<BeachEnemyArchetype>();
            var missionRole = member.GetComponent<BeachOperationEnemy>();
            bool keyUnit = kind != null && (kind.Kind == BeachEnemyKind.Healer || kind.Kind == BeachEnemyKind.Artillery || kind.Kind == BeachEnemyKind.Scout) || missionRole != null && missionRole.Role == BeachEncounterRole.Commander;
            if (retreat && chapter >= 13 ? kind == null || kind.Kind != BeachEnemyKind.Healer : !keyUnit) continue;
            float d = (member.transform.position-enemy.transform.position).sqrMagnitude;
            if (d < best) { best = d; protectedUnit = member; }
        }
        if (protectedUnit == null) return ordinary;
        if (retreat) return protectedUnit.transform.position + (protectedUnit.transform.position-observed).normalized*2f;
        var own = enemy.GetComponent<BeachEnemyArchetype>();
        return own != null && own.Kind == BeachEnemyKind.Shield ? protectedUnit.transform.position+(observed-protectedUnit.transform.position).normalized*3f : ordinary;
    }
    public void Clear() { members.Clear(); leader = specialOwner = null; knownTarget = null; knownAt = float.NegativeInfinity; specialUntil = 0f; }
}
