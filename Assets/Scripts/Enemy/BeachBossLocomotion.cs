using UnityEngine;
using UnityEngine.AI;

public sealed partial class BeachBossController
{
    private const float TacticalThinkInterval = 0.2f;
    private const float TacticalTurnSpeed = 150f;

    public bool OwnsTacticalMovement => usesDragonRig && active && Health != null && !Health.IsDead;
    public BeachBossMove MovementIntent { get; private set; }
    public BeachBossMove LastMovementDecision { get; private set; }
    public BeachBossAttack LastTacticalAttack => (BeachBossAttack)lastTacticalSkill;
    public Vector3 TacticalDestination => tacticalGoal;
    public int TacticalRouteFailures { get; private set; }
    public bool CanReceiveGuardHealing => UsesHealthArmor || !usesDragonRig || dragonKind != BeachDragonKind.SoulEater
        || Health == null || tacticalHealingReceived < Health.MaxHealth * 0.12f;

    private readonly float[] tacticalSkillReady = new float[10];
    private float nextTacticalThink;
    private float tacticalSeenUntil;
    private float tacticalGoalUntil;
    private float tacticalProgressAt;
    private float tacticalRetryAt;
    private float tacticalReactAt;
    private float tacticalDodgeReady;
    private float tacticalHealth = 1f;
    private float tacticalHealingReceived;
    private float tacticalExposedUntil;
    private Vector3 tacticalObserved;
    private Vector3 tacticalGoal;
    private Vector3 tacticalProgress;
    private Vector3 tacticalFailedGoal;
    private Vector3 tacticalLinkCenter;
    private float tacticalFailedUntil;
    private bool tacticalMoving;
    private bool tacticalVisible;
    private bool tacticalLinked;
    private bool tacticalHadLink;
    private bool tacticalAfterAttack;
    private int tacticalSide = 1;
    private int lastTacticalSkill = -1;

    private void ResetTactics()
    {
        StopTacticalMovement();
        nextTacticalThink = 0f;
        tacticalSeenUntil = 0f;
        tacticalRetryAt = 0f;
        tacticalReactAt = float.PositiveInfinity;
        tacticalDodgeReady = 0f;
        tacticalHealth = 1f;
        tacticalHealingReceived = 0f;
        tacticalExposedUntil = 0f;
        tacticalFailedUntil = 0f;
        tacticalHadLink = false;
        tacticalLinked = false;
        tacticalVisible = false;
        tacticalAfterAttack = false;
        tacticalSide = (GetInstanceID() & 1) == 0 ? 1 : -1;
        lastTacticalSkill = -1;
        TacticalRouteFailures = 0;
        LastMovementDecision = BeachBossMove.Hold;
        System.Array.Clear(tacticalSkillReady, 0, tacticalSkillReady.Length);
    }

    private void StopTacticalMovement()
    {
        if (tacticalMoving && combat != null)
        {
            combat.BossActionStop();
            if (!DragonActionActive && !ArmorStunned)
            {
                DragonPose("Idle");
            }
        }

        tacticalMoving = false;
        MovementIntent = BeachBossMove.Hold;
    }

    private void ObserveTacticalDamage(float fraction)
    {
        if (float.IsNaN(fraction)) return;
        if (fraction > tacticalHealth && Health != null)
        {
            tacticalHealingReceived += (fraction - tacticalHealth) * Health.MaxHealth;
        }

        if (fraction < tacticalHealth && Time.time >= tacticalDodgeReady && EncounterChapter > 5)
        {
            tacticalReactAt = Mathf.Min(tacticalReactAt, Time.time + 0.65f);
            tacticalDodgeReady = Time.time + 5f;
        }

        tacticalHealth = fraction;
    }

    private void ObserveTactics(float now)
    {
        tacticalVisible = (player.position - transform.position).sqrMagnitude <= 40f * 40f && CanObserveAttackTarget();
        if (tacticalVisible)
        {
            tacticalObserved = player.position;
            tacticalSeenUntil = now + 2.4f;
        }

        bool linked = dragonKind == BeachDragonKind.SoulEater && HasHealingChain;
        if (tacticalHadLink && !linked)
        {
            tacticalExposedUntil = now + 3f;
            dragonGuardUntil = 0f;
            nextPulse = Mathf.Max(nextPulse, tacticalExposedUntil);
        }

        tacticalLinked = linked;
        tacticalHadLink = linked;
        if (linked)
        {
            foreach (var enemy in EnemyAI.ActiveEnemies)
            {
                if (enemy == null || enemy.State == EnemyAI.AIState.Dead || enemy.gameObject.scene != gameObject.scene) continue;
                var archetype = enemy.GetComponent<BeachEnemyArchetype>();
                if (archetype == null || archetype.Kind != BeachEnemyKind.Healer) continue;
                if ((enemy.transform.position - transform.position).sqrMagnitude > 144f) continue;
                tacticalLinkCenter = enemy.transform.position;
                break;
            }
        }
    }

    private BeachBossAttack SelectTacticalAttack(float now)
    {
        int cooling = 0;
        for (int i = 0; i < tacticalSkillReady.Length; i++)
        {
            if (now < tacticalSkillReady[i]) cooling |= 1 << i;
        }

        Vector3 toward = tacticalObserved - transform.position;
        toward.y = 0f;
        float distance = toward.magnitude;
        Vector3 destination;
        bool corridor = combat != null && distance > 1f && distance <= HornRushRange
            && (distance < 8f || combat.HasChargeEscape(toward, 3.5f))
            && combat.TryChargeDestination(toward, Mathf.Min(HornRushRange, distance + 1.5f), out destination);
        return BeachBossTactics.Attack((int)dragonKind, distance, tacticalVisible, corridor,
            IsRearAttack(tacticalObserved), tacticalLinked, Health.CurrentHealth / Health.MaxHealth,
            lastTacticalSkill, cooling, EncounterChapter <= 5);
    }

    private void TickTacticalMovement(float now, float delta)
    {
        if (combat == null) return;
        bool think = now >= nextTacticalThink;
        if (think)
        {
            nextTacticalThink = now + TacticalThinkInterval;
            ObserveTactics(now);
        }

        if (now >= tacticalSeenUntil || now < tacticalExposedUntil)
        {
            StopTacticalMovement();
            return;
        }

        Vector3 facing = Vector3.ProjectOnPlane(tacticalObserved - transform.position, Vector3.up);
        if (facing.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(facing), TacticalTurnSpeed * delta);
        }

        if (!think) return;

        bool stalled = false;
        if (tacticalMoving)
        {
            float progress = Vector3.ProjectOnPlane(transform.position - tacticalProgress, Vector3.up).sqrMagnitude;
            if (progress >= 0.36f)
            {
                tacticalProgress = transform.position;
                tacticalProgressAt = now;
            }

            bool reached = Vector3.ProjectOnPlane(tacticalGoal - transform.position, Vector3.up).sqrMagnitude < 2.25f;
            stalled = BeachBossTactics.AbandonRoute(reached, now - tacticalProgressAt, now - tacticalGoalUntil + 5f);
            if (stalled)
            {
                tacticalFailedGoal = tacticalGoal;
                tacticalFailedUntil = now + 4f;
                TacticalRouteFailures++;
                tacticalSide = -tacticalSide;
                StopTacticalMovement();
            }
            else if (!reached)
            {
                return;
            }
            else
            {
                StopTacticalMovement();
                tacticalRetryAt = now + (EncounterChapter <= 5 ? 2.5f : 0.7f);
            }
        }

        if (now < tacticalRetryAt) return;
        Vector3 outward = Vector3.ProjectOnPlane(transform.position - tacticalObserved, Vector3.up);
        float distance = outward.magnitude;
        outward = distance > 0.1f ? outward / distance : -transform.forward;
        bool react = now >= tacticalReactAt;
        MovementIntent = BeachBossTactics.Move((int)dragonKind, distance, tacticalVisible,
            IsRearAttack(tacticalObserved), tacticalLinked, Health.CurrentHealth / Health.MaxHealth,
            stalled, tacticalAfterAttack || react, EncounterChapter <= 5);
        LastMovementDecision = MovementIntent;
        tacticalAfterAttack = false;
        if (react) tacticalReactAt = float.PositiveInfinity;
        if (MovementIntent == BeachBossMove.Hold)
        {
            combat.BossActionStop();
            return;
        }

        float range = dragonKind == BeachDragonKind.Nightmare ? 5.5f : dragonKind == BeachDragonKind.SoulEater ? 15f
            : dragonKind == BeachDragonKind.TerrorBringer ? 14f : Enraged ? 13f : 7f;
        Vector3 goal = tacticalObserved + outward * range;
        if (MovementIntent == BeachBossMove.Strafe || MovementIntent == BeachBossMove.Reposition)
        {
            float angle = (dragonKind == BeachDragonKind.TerrorBringer ? 50f : 32f) * tacticalSide;
            goal = tacticalObserved + Quaternion.Euler(0f, angle, 0f) * outward * range;
        }

        if (tacticalLinked && MovementIntent != BeachBossMove.Retreat)
        {
            goal = tacticalLinkCenter + outward * 3f + Vector3.Cross(Vector3.up, outward) * tacticalSide * 4f;
        }

        bool moved = TryTacticalGoal(goal, now);
        if (!moved)
        {
            // Local side steps let the existing complete-path navigator go around occluders.
            Vector3 side = Vector3.Cross(Vector3.up, outward) * tacticalSide;
            moved = TryTacticalGoal(transform.position + side * 5f + outward * 2f, now)
                || TryTacticalGoal(transform.position - side * 5f + outward * 2f, now);
        }

        if (!moved)
        {
            TacticalRouteFailures++;
            tacticalSide = -tacticalSide;
            StopTacticalMovement();
            tacticalRetryAt = now + 1.2f;
        }
    }

    private bool TryTacticalGoal(Vector3 goal, float now)
    {
        if (now < tacticalFailedUntil && (goal - tacticalFailedGoal).sqrMagnitude < 9f) return false;
        var agent = GetComponent<NavMeshAgent>();
        if (agent == null || !agent.enabled || !agent.isOnNavMesh) return false;
        NavMeshHit ground;
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        if (!NavMesh.SamplePosition(goal, out ground, 2f, filter) || Mathf.Abs(ground.position.y - transform.position.y) > 2.5f) return false;
        if (!combat.ArchetypeMove(ground.position)) return false;
        tacticalGoal = ground.position;
        tacticalGoalUntil = now + 5f;
        tacticalProgress = transform.position;
        tacticalProgressAt = now;
        tacticalMoving = true;
        DragonPose(MovementIntent == BeachBossMove.Retreat ? "Walk Back"
            : MovementIntent == BeachBossMove.Strafe || MovementIntent == BeachBossMove.Reposition
                ? tacticalSide < 0 ? "Walk Left" : "Walk Right" : "Walk");
        return true;
    }
}
