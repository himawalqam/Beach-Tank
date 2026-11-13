using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Readable attack rules composed on the existing habitat-aware navigation and death lifecycle.
/// </summary>
[DisallowMultipleComponent]
public sealed class BeachEnemyArchetype : MonoBehaviour
{
    [SerializeField]
    private BeachEnemyKind kind;

    public BeachEnemyKind Kind => kind;

    public void ConfigureRuntimeKind(BeachEnemyKind value)
    {
        Cancel();
        kind = value;
    }

    public int ThreatCost => BeachThreatPlan.Cost(kind);

    public string Title => kind == BeachEnemyKind.ConduitWarden ? "导能守卫" : kind == BeachEnemyKind.SiegeBomber ? "攻城轰击手" : kind == BeachEnemyKind.BurrowHunter ? "潜地猎手" : kind == BeachEnemyKind.Scout ? "侦察信号鱼" : kind == BeachEnemyKind.Leaper ? "跃袭突击兵" : kind == BeachEnemyKind.Charge ? "冲锋蟹" : kind == BeachEnemyKind.Healer ? "治疗幽灵" : kind == BeachEnemyKind.Shield ? "装甲守卫" : kind == BeachEnemyKind.Artillery ? "炮兵蜂" : kind == BeachEnemyKind.Explosive ? "火药蝠" : "鱼人射手";

    public float ChargeSpeed => kind == BeachEnemyKind.Leaper ? 18f : 20f;

    public float ChargeDistance => kind == BeachEnemyKind.Leaper ? 11.5f : 13f;

    public float ChargeWindup => kind == BeachEnemyKind.Leaper ? 0.65f : 0.42f;

    public const float ChargeHalfWidth = 1.5f;
    public const float MinimumChargeStartDistance = 8.5f;
    public const float ChargeRepositionRange = 9.25f;
    public const float ChargeRecoveryDuration = 0.7f;
    private const float ChargeArrivalRadius = 0.4f;
    private const float SolidChargeArrivalRadius = 0.2f;
    private const float ChargeContactClearance = 0.1f;
    private EnemyAI ai;
    private Health health;
    private NavMeshAgent agent;
    private CapsuleCollider chargeBody;
    private LineRenderer warning;
    private LineRenderer shield;
    private BeachAttackWarning skyWarning;
    private Vector3 locked;
    private Vector3 chargeDirection;
    private Vector3 chargeOrigin;
    private float releaseAt;
    private float readyAt;
    private float chargingUntil;
    private float nextHeal;
    private float recoveringUntil;
    private bool winding;
    private bool chargeHit;
    private bool detonated;
    private Health healTarget;
    private Vector3 chargePrevious;
    private float chargeBaseSpeed;
    private float chargeBaseAcceleration;
    private float chargeBaseStoppingDistance;
    private bool chargeBaseBraking;
    private ObstacleAvoidanceType chargeBaseAvoidance;
    private float shieldBrokenUntil;

    private bool FairCharge => kind == BeachEnemyKind.Charge && ai != null && !ai.IsBossCombat;

    public bool OwnsMovement => winding || Time.time < chargingUntil || Time.time < recoveringUntil;

    public bool TryChargeLane(out Vector3 from, out Vector3 to)
    {
        from = chargeOrigin;
        to = locked;
        return (kind == BeachEnemyKind.Charge || kind == BeachEnemyKind.Leaper) && (winding || Time.time < chargingUntil);
    }

    public void BreakShield(float seconds)
    {
        if (kind == BeachEnemyKind.Shield)
        {
            shieldBrokenUntil = Time.time + Mathf.Max(0f, seconds);
        }
    }

    public void RefreshShieldVisual()
    {
        if (kind == BeachEnemyKind.Shield && health != null && !health.IsDead)
        {
            DrawShield();
        }
    }

    private readonly Vector3[] points = new Vector3[33];
    private readonly HitscanWeapon sight = new HitscanWeapon();

    private void Awake()
    {
        ai = GetComponent<EnemyAI>();
        health = GetComponent<Health>();
        agent = GetComponent<NavMeshAgent>();
        chargeBody = GetComponent<CapsuleCollider>();
    }

    private void OnEnable()
    {
        Cancel();
        winding = chargeHit = detonated = false;
        readyAt = Time.time + 1.6f;
        nextHeal = 0f;
        chargingUntil = recoveringUntil = shieldBrokenUntil = 0f;
        if (health != null)
        {
            health.OnDeath += Died;
        }
    }

    private void OnDisable()
    {
        if (health != null)
        {
            health.OnDeath -= Died;
        }

        Cancel();
    }

    public void Cancel()
    {
        winding = false;
        chargingUntil = recoveringUntil = 0f;
        RestoreChargeSpeed();
        if (ai != null)
        {
            ai.EndSpecialAttack();
        }

        if (warning != null)
        {
            warning.enabled = false;
        }

        if (skyWarning != null)
        {
            skyWarning.Hide();
        }
    }

    private void RestoreChargeSpeed()
    {
        if (agent == null || chargeBaseSpeed <= 0f) return;
        var status = GetComponent<BeachEnemyStatus>();
        if (status != null)
        {
            status.SetBaseMovementSpeed(chargeBaseSpeed);
        }
        else
        {
            agent.speed = chargeBaseSpeed;
        }

        chargeBaseSpeed = 0f;
        agent.acceleration = chargeBaseAcceleration;
        agent.stoppingDistance = chargeBaseStoppingDistance;
        agent.autoBraking = chargeBaseBraking;
        agent.obstacleAvoidanceType = chargeBaseAvoidance;
    }

    private void ApplyChargeMovement()
    {
        var status = GetComponent<BeachEnemyStatus>();
        chargeBaseSpeed = status != null ? status.BaseMovementSpeed : agent.speed;
        chargeBaseAcceleration = agent.acceleration;
        chargeBaseStoppingDistance = agent.stoppingDistance;
        chargeBaseBraking = agent.autoBraking;
        chargeBaseAvoidance = agent.obstacleAvoidanceType;
        agent.acceleration = 200f;
        agent.stoppingDistance = 0.15f;
        agent.autoBraking = false;
        if (FairCharge)
        {
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
        }

        if (status != null)
        {
            status.SetBaseMovementSpeed(ChargeSpeed);
        }
        else
        {
            agent.speed = ChargeSpeed;
        }
    }

    public static float ShieldFactor(Vector3 forward, Vector3 toAttacker)
    {
        forward.y = toAttacker.y = 0;
        return toAttacker.sqrMagnitude > 0.01f && Vector3.Dot(forward.normalized, toAttacker.normalized) > 0.5f ? 0.2f : 1f;
    }

    public bool BlocksWithShield(Vector3 attacker) => DirectDamageFactor(attacker) < 1f;

    public float DirectDamageFactor(Vector3 attacker) => kind == BeachEnemyKind.Shield && Time.time >= shieldBrokenUntil
        ? ShieldFactor(transform.forward, attacker - transform.position) : 1f;

    private LineRenderer MakeLine(string name, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.sharedMaterial = Resources.Load<Material>("BeachAdventure/AbilityGlow");
        line.widthMultiplier = 0.15f;
        line.startColor = line.endColor = color;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        return line;
    }

    private void Circle(Vector3 center, float radius, Color color)
    {
        if (warning == null)
        {
            warning = MakeLine("Locked attack warning", color);
        }

        warning.enabled = true;
        warning.startColor = warning.endColor = color;
        warning.positionCount = points.Length;
        for (int i = 0; i < points.Length; i++)
        {
            float angle = i * Mathf.PI * 2 / (points.Length - 1);
            points[i] = center + new Vector3(Mathf.Sin(angle) * radius, 0.12f, Mathf.Cos(angle) * radius);
        }

        warning.SetPositions(points);
    }

    private void ShowChargeWarning()
    {
        if (warning == null)
        {
            warning = MakeLine("Charge locked corridor", new Color(1f, 0.45f, 0.08f));
        }

        warning.enabled = true;
        if (!FairCharge)
        {
            warning.positionCount = 2;
            warning.SetPosition(0, chargeOrigin + Vector3.up * 0.15f);
            warning.SetPosition(1, locked + Vector3.up * 0.15f);
            return;
        }

        Vector3 side = Vector3.Cross(Vector3.up, chargeDirection);
        // Two thin edges and rounded ends show the same swept radius as contact damage, without a filled transparent strip.
        warning.positionCount = 19;
        for (int i = 0; i <= 8; i++)
        {
            float angle = (90f + i * 22.5f) * Mathf.Deg2Rad;
            points[i] = chargeOrigin + Vector3.up * 0.15f + (chargeDirection * Mathf.Cos(angle) + side * Mathf.Sin(angle)) * ChargeHalfWidth;
            angle = (270f + i * 22.5f) * Mathf.Deg2Rad;
            points[i + 9] = locked + Vector3.up * 0.15f + (chargeDirection * Mathf.Cos(angle) + side * Mathf.Sin(angle)) * ChargeHalfWidth;
        }

        points[18] = points[0];
        for (int i = 0; i < 19; i++)
        {
            warning.SetPosition(i, points[i]);
        }
    }

    private void FinishCharge(float now, Transform target, Health targetHP)
    {
        TryHitChargeTarget(target, targetHP);
        if (TryGetSolidChargeBounds(target, out var bounds) && ChargeSweepsBounds(bounds)
            && agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            // A native movement step can overshoot contact between two AI ticks.
            Vector3 safePosition = bounds.Contains(chargePrevious) ? chargeOrigin : chargePrevious;
            if (!bounds.Contains(safePosition))
            {
                agent.Warp(safePosition);
            }

            agent.ResetPath();
        }

        chargePrevious = transform.position;
        RestoreChargeSpeed();
        chargingUntil = 0f;
        ai.EndSpecialAttack();
        if (warning != null)
        {
            warning.enabled = false;
        }

        if (FairCharge)
        {
            recoveringUntil = now + ChargeRecoveryDuration;
            ai.ArchetypeRecover();
        }
        else
        {
            ai.ArchetypeStop();
        }
    }

    private bool TryGetSolidChargeBounds(Transform target, out Bounds bounds)
    {
        bounds = default;
        if (!FairCharge || agent == null || target == null || !target.TryGetComponent(out BoxCollider box)
            || !box.enabled || box.isTrigger) return false;

        bounds = box.bounds;
        float radius = agent.radius;
        float height = agent.height;
        if (chargeBody != null)
        {
            Vector3 scale = transform.lossyScale;
            radius = Mathf.Max(radius, chargeBody.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)));
            height = Mathf.Max(height, chargeBody.height * Mathf.Abs(scale.y));
        }

        // Expand the target by the crab's footprint so the sweep can use its root position.
        bounds.Expand(new Vector3(radius * 2f, height, radius * 2f));
        bounds.center -= Vector3.up * (height * 0.5f);
        return true;
    }

    private bool TryChargeDestination(Transform target, Vector3 direction, float distance, out Vector3 destination)
    {
        if (TryGetSolidChargeBounds(target, out var bounds))
        {
            destination = transform.position;
            if (bounds.Contains(destination)) return false;
            if (bounds.IntersectRay(new Ray(destination, direction.normalized), out float contact))
            {
                distance = Mathf.Min(distance, contact - ChargeContactClearance);
                if (distance <= 0f) return false;
            }
        }

        return ai.TryChargeDestination(direction, distance, out destination);
    }

    private bool ChargeSweepsBounds(Bounds bounds)
    {
        if (bounds.Contains(chargePrevious)) return true;
        Vector3 step = transform.position - chargePrevious;
        float distance = step.magnitude;
        return distance > 0f && bounds.IntersectRay(new Ray(chargePrevious, step / distance), out float contact) && contact <= distance;
    }

    private bool ChargeTouchesSolidTarget(Bounds bounds)
    {
        float padding = (SolidChargeArrivalRadius + ChargeContactClearance) * 2f;
        bounds.Expand(new Vector3(padding, 0f, padding));
        return ChargeSweepsBounds(bounds);
    }

    private bool HasFairChargeApproach(Vector3 offset, Vector3 predicted)
    {
        if (!FairCharge) return true;
        if (predicted.sqrMagnitude < 0.01f || Vector3.Dot(offset, predicted.normalized) < MinimumChargeStartDistance) return false;
        return ai.HasChargeEscape(predicted, ChargeHalfWidth + 0.3f);
    }

    public bool Tick(float now, float delta, bool targetConcealed)
    {
        if (kind == BeachEnemyKind.Shooter || kind == BeachEnemyKind.Shield || kind == BeachEnemyKind.Scout)
        {
            if (kind == BeachEnemyKind.Shield)
            {
                DrawShield();
            }

            return false;
        }

        var target = ai.CombatTarget;
        var targetHP = target != null ? target.GetComponent<Health>() : null;
        if (target == null || targetHP == null || targetHP.IsDead || health.IsDead || targetConcealed || delta <= 0f)
        {
            Cancel();
            ai.ArchetypeStop();
            return true;
        }

        if (chargeBaseSpeed > 0f && now >= chargingUntil)
        {
            FinishCharge(now, target, targetHP);
        }

        if (FairCharge && now < recoveringUntil)
        {
            ai.ArchetypeRecover();
            return true;
        }

        if (now >= recoveringUntil)
        {
            recoveringUntil = 0f;
        }

        if (!winding && now >= chargingUntil && !ai.TargetVisible && kind != BeachEnemyKind.Healer)
        {
            ai.ArchetypeMove(ai.SearchDestination);
            return true;
        }

        Vector3 offset = target.position - transform.position;
        offset.y = 0;
        float distance = offset.magnitude;
        if (kind == BeachEnemyKind.Healer)
        {
            Heal(now);
            if (healTarget != null && (healTarget.transform.position - transform.position).sqrMagnitude > 100f)
            {
                Vector3 cover = healTarget.transform.position - ai.LastKnownTarget;
                cover.y = 0f;
                ai.ArchetypeMove(healTarget.transform.position + cover.normalized * 3f);
            }
            else if (!ai.TargetVisible)
            {
                ai.ArchetypeMove(ai.SearchDestination);
            }
            else if (distance < 9f)
            {
                ai.ArchetypeMove(transform.position - offset.normalized * 6f);
            }
            else if (distance > 16f)
            {
                ai.ArchetypeMove(ai.LastKnownTarget);
            }
            else
            {
                ai.ArchetypeStop();
            }

            return true;
        }

        if (kind == BeachEnemyKind.Charge || kind == BeachEnemyKind.Leaper)
        {
            if (now < chargingUntil)
            {
                ai.ArchetypeFace(chargeDirection);
                Vector3 remaining = locked - transform.position;
                remaining.y = 0f;
                bool solidTarget = TryGetSolidChargeBounds(target, out var bounds);
                float arrivalRadius = solidTarget ? SolidChargeArrivalRadius : ChargeArrivalRadius;
                if ((solidTarget && ChargeTouchesSolidTarget(bounds)) || (FairCharge && remaining.sqrMagnitude < arrivalRadius * arrivalRadius))
                {
                    FinishCharge(now, target, targetHP);
                    return true;
                }

                if (!solidTarget) TryHitChargeTarget(target, targetHP);
                chargePrevious = transform.position;
                return true;
            }

            if (winding)
            {
                ai.ArchetypeFace(chargeDirection);
                ai.ArchetypeStop();
                if (now < releaseAt) return true;
                winding = false;
                if (warning != null && !FairCharge)
                {
                    warning.enabled = false;
                }

                chargeHit = false;
                chargePrevious = transform.position;
                Vector3 end;
                if (TryChargeDestination(target, chargeDirection, Vector3.Distance(transform.position, locked), out end))
                {
                    locked = end;
                    if (FairCharge)
                    {
                        ShowChargeWarning();
                    }

                    ApplyChargeMovement();
                    chargingUntil = now + Vector3.Distance(transform.position, end) / Mathf.Max(1f, agent.speed) + 0.12f;
                    ai.TrySpecialAttack(now, chargingUntil - now + 0.12f);
                    if (!ai.ArchetypeMove(end))
                    {
                        chargingUntil = 0f;
                        RestoreChargeSpeed();
                        ai.ArchetypeStop();
                        ai.EndSpecialAttack();
                        if (warning != null)
                        {
                            warning.enabled = false;
                        }
                    }
                }
                else
                {
                    chargingUntil = 0f;
                    ai.ArchetypeStop();
                    ai.EndSpecialAttack();
                    if (warning != null)
                    {
                        warning.enabled = false;
                    }
                }

                readyAt = Mathf.Max(now, chargingUntil) + (kind == BeachEnemyKind.Leaper ? 2f : 1.6f);
                return true;
            }

            Vector3 predicted = ai.PredictTargetPosition(0.2f) - transform.position;
            predicted.y = 0f;
            Vector3 destination;
            // .2s response + two 30 FPS frames + acceleration from rest need more space than the short windup alone provides.
            if (now >= readyAt && distance <= ChargeDistance && distance > 1f && HasFairChargeApproach(offset, predicted) && TryChargeDestination(target, predicted, ChargeDistance, out destination) && ai.TrySpecialAttack(now, ChargeWindup + ChargeDistance / ChargeSpeed + 0.4f))
            {
                locked = destination;
                chargeOrigin = transform.position;
                chargeDirection = (locked - transform.position).normalized;
                chargeDirection.y = 0f;
                chargeDirection.Normalize();
                ai.ArchetypeFace(chargeDirection);
                winding = true;
                releaseAt = now + ChargeWindup;
                ShowChargeWarning();
                ai.ArchetypeStop();
            }
            else if (FairCharge)
            {
                ai.ArchetypeChargeReposition(ChargeRepositionRange, MinimumChargeStartDistance);
            }
            else
            {
                ai.ArchetypeMove(ai.PursuitDestination(now >= readyAt ? 2.5f : 4.5f));
            }

            return true;
        }

        if (kind == BeachEnemyKind.Artillery)
        {
            if (winding)
            {
                ai.ArchetypeStop();
                if (now < releaseAt) return true;
                winding = false;
                if (warning != null)
                {
                    warning.enabled = false;
                }

                if (skyWarning != null)
                {
                    skyWarning.Hide();
                }

                BeachVfx.Play(BeachVfx.Cue.ArtilleryBurst, locked);
                if (BeachBossController.PulseHits(target.position, locked, 2.5f))
                {
                    targetHP.TakeDamage(18f);
                }

                readyAt = now + 4.5f;
                return true;
            }

            if (now >= readyAt && distance < 35f && ai.TrySpecialAttack(now, 1.5f))
            {
                locked = target.position;
                NavMeshHit ground;
                if (NavMesh.SamplePosition(locked, out ground, 3f, NavMesh.AllAreas))
                {
                    locked = ground.position;
                }

                winding = true;
                releaseAt = now + 1.25f;
                BeachAttackWarning.Show(ref skyWarning, transform, locked, 2.5f);
                ai.ArchetypeStop();
            }
            else if (distance < 14f)
            {
                ai.ArchetypeMove(transform.position - offset.normalized * 6f);
            }
            else if (distance > 26f)
            {
                ai.ArchetypeMove(target.position);
            }
            else
            {
                ai.ArchetypeStop();
            }

            return true;
        }

        if (kind == BeachEnemyKind.Explosive)
        {
            if (winding)
            {
                ai.ArchetypeStop();
                if (now >= releaseAt)
                {
                    health.TakeDamage(health.MaxHealth + 1f);
                }

                return true;
            }

            if (distance < 2.8f && ai.TrySpecialAttack(now, 1f))
            {
                winding = true;
                releaseAt = now + 0.9f;
                Circle(transform.position, 4f, new Color(1, 0.6f, 0.1f));
                ai.ArchetypeStop();
            }
            else
            {
                ai.ArchetypeMove(target.position);
            }

            return true;
        }

        return false;
    }

    private void Heal(float now)
    {
        if (now < nextHeal) return;
        nextHeal = now + 0.12f;
        float score = 0;
        healTarget = null;
        foreach (var enemy in EnemyAI.ActiveEnemies)
        {
            if (enemy == null || enemy == ai || !ai.SharesSquad(enemy) || enemy.State == EnemyAI.AIState.Dead || (enemy.transform.position - transform.position).sqrMagnitude > 576f)
            {
                continue;
            }

            var hp = enemy.GetComponent<Health>();
            float missing = hp.MaxHealth - hp.CurrentHealth;
            if (missing <= 0f) continue;
            var boss = enemy.GetComponent<BeachBossController>();
            if (boss != null && !boss.CanReceiveGuardHealing) continue;
            float priority = missing + (boss != null && boss.EncounterChapter == 4 ? hp.MaxHealth : 0f);
            if (priority <= score) continue;
            RaycastHit obstruction;
            Vector3 from = transform.position + Vector3.up;
            Vector3 aim = enemy.transform.position + Vector3.up;
            if (sight.TryGetHit(
                new Ray(from, aim - from),
                Vector3.Distance(from, aim),
                Physics.DefaultRaycastLayers,
                transform,
                out obstruction
            ) && !obstruction.collider.transform.IsChildOf(enemy.transform))
            {
                continue;
            }

            score = priority;
            healTarget = hp;
        }

        if (healTarget != null && (healTarget.transform.position - transform.position).sqrMagnitude <= 144f)
        {
            healTarget.Heal(0.6f);
            BeachCombatBeam.Pulse(transform.position + Vector3.up, healTarget.transform.position + Vector3.up, new Color(0.25f, 1f, 0.4f));
        }
    }

    private bool TryHitChargeTarget(Transform target, Health targetHealth)
    {
        if (chargeHit || target == null || targetHealth == null || targetHealth.IsDead) return false;
        bool hit = TryGetSolidChargeBounds(target, out var bounds)
            ? ChargeTouchesSolidTarget(bounds)
            : SegmentDistance(target.position, chargePrevious, transform.position) < ChargeHalfWidth
                && Mathf.Abs(target.position.y - transform.position.y) < 2f;
        if (!hit) return false;

        chargeHit = true;
        float healthBefore = targetHealth.CurrentHealth;
        float shieldBefore = targetHealth.Shield;
        targetHealth.TakeDamage(16f);
        if (kind != BeachEnemyKind.Charge || targetHealth.CurrentHealth >= healthBefore && targetHealth.Shield >= shieldBefore)
        {
            return false;
        }

        Vector3 direction = chargeDirection.sqrMagnitude > 0.01f ? chargeDirection : transform.forward;
        var player = target.GetComponent<PlayerController>();
        if (player != null && !targetHealth.IsDead)
        {
            player.ApplyChargeImpact(direction);
        }

        BeachVfx.Play(BeachVfx.Cue.Impact, target.position + Vector3.up * 0.9f - direction * 0.3f, -direction);
        return true;
    }

    private void DrawShield()
    {
        if (shield == null)
        {
            shield = MakeLine("Front shield arc", new Color(0.3f, 0.85f, 1f));
        }

        shield.positionCount = 17;
        shield.enabled = Time.time >= shieldBrokenUntil;
        for (int i = 0; i < 17; i++)
        {
            float a = Mathf.Lerp(-60, 60, i / 16f) * Mathf.Deg2Rad;
            shield.SetPosition(
                i,
                transform.position + Vector3.up * 0.8f + (transform.forward * Mathf.Cos(a) + transform.right * Mathf.Sin(a)) * 1.1f
            );
        }
    }

    private void Died()
    {
        Cancel();
        if (shield != null)
        {
            shield.enabled = false;
        }

        if (kind != BeachEnemyKind.Explosive || detonated) return;
        detonated = true;
        var target = ai.CombatTarget;
        var hp = target != null ? target.GetComponent<Health>() : null;
        if (hp != null && (target.position - transform.position).sqrMagnitude < 16f)
        {
            hp.TakeDamage(20f);
        }

        BeachBuildCombat.Explode(transform.position, 4f, 35f, true, BeachVfx.Cue.FishBlast);
    }

    public static float SegmentDistance(Vector3 point, Vector3 from, Vector3 to)
    {
        point.y = from.y = to.y = 0f;
        Vector3 step = to - from;
        float t = step.sqrMagnitude < 0.001f ? 0f : Mathf.Clamp01(Vector3.Dot(point - from, step) / step.sqrMagnitude);
        return Vector3.Distance(point, from + step * t);
    }
}
