using UnityEngine;

public sealed partial class BeachEliteController
{
    private const float SiegeRadius = 3.2f;

    private void TickSiege(float delta)
    {
        int phase = cycle.Phase;
        bool expired = cycle.Advance(delta);
        if (phase == BeachEliteCycle.Windup)
        {
            ai.BeginSkillTell();
            ai.ArchetypeFace(lockedPoint - transform.position);
            if (!IsLiving(lockedTarget))
            {
                Cancel();
                return;
            }

            if (!expired) return;
            HideWarnings();
            DamageLockedArea(SiegeRadius, 24f);
            BeachVfx.Play(BeachVfx.Cue.ArtilleryBurst, lockedPoint);
            ai.EndSpecialAttack();
            cycle.Reset(3.4f);
            return;
        }

        if (cycle.Phase == BeachEliteCycle.Recovery)
        {
            ai.ArchetypeRecover();
            return;
        }

        Health target = director != null && IsLiving(director.ProtectedFacility) ? director.ProtectedFacility : TargetHealth;
        if (!IsLiving(target))
        {
            ai.BossActionStop();
            return;
        }

        Vector3 offset = target.transform.position - transform.position;
        offset.y = 0f;
        if (offset.sqrMagnitude > 784f || !ClearLine(target))
        {
            ai.ArchetypeMove(target == TargetHealth ? ai.SearchDestination : target.transform.position);
            return;
        }

        if (offset.sqrMagnitude < 64f)
        {
            ai.ArchetypeMove(transform.position - offset.normalized * 5f);
            return;
        }

        if (!cycle.Ready || !ai.TrySpecialAttack(Time.time, 2f))
        {
            ai.ArchetypeStop();
            return;
        }

        lockedTarget = target;
        lockedPoint = GroundPoint(target.transform.position);
        cycle.Begin(BeachEliteCycle.Windup, 1.65f);
        ai.BeginSkillTell();
        BeachAttackWarning.Show(ref warning, transform, lockedPoint, SiegeRadius, true);
    }

    private void DamageLockedArea(float radius, float amount)
    {
        ApplyAreaTo(lockedTarget, radius, amount);
        var current = TargetHealth;
        if (current != lockedTarget) ApplyAreaTo(current, radius, amount);
    }

    private void ApplyAreaTo(Health target, float radius, float amount)
    {
        if (!IsLiving(target) || target.GetComponent<EnemyAI>() != null) return;
        Vector3 offset = target.transform.position - lockedPoint;
        if (Mathf.Abs(offset.y) > 4f) return;
        offset.y = 0f;
        if (offset.sqrMagnitude <= radius * radius) target.TakeDamage(amount);
    }
}
