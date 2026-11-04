using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Chapter-specific attacks keep the original boss rig, navigation, health and owner lifecycle.
/// </summary>
public sealed partial class BeachBossController
{
    public int EncounterChapter { get; private set; }

    public string AttackVariant => EncounterChapter == 10 ? "ObstacleRush" : EncounterChapter == 15 ? "WindGap" : EncounterChapter == 20 ? "HealingCrossfire" : EncounterChapter == 24 ? "RescueLock" : EncounterChapter == 25 ? "FacilityDragon" : "ShellLesson";

    private string VariantHint => EncounterChapter == 10 ? "引导冲撞撞向掩体 · 破甲后集火" : EncounterChapter == 15 ? "风墙将至 · 移向绿色安全缺口" : EncounterChapter == 20 ? "治疗链减伤 · 先击破治疗幽灵" : EncounterChapter == 24 ? "把锁定空袭引离救援船" + (director != null && director.ProtectedFacility != null ? " · 船体 " + Mathf.CeilToInt(director.ProtectedFacility.CurrentHealth) : "") : null;

    private bool HasHealingChain
    {
        get
        {
            foreach (var enemy in EnemyAI.ActiveEnemies)
            {
                if (enemy == null || enemy.State == EnemyAI.AIState.Dead || enemy.gameObject.scene != gameObject.scene) continue;
                var kind = enemy.GetComponent<BeachEnemyArchetype>();
                if (kind != null && kind.Kind == BeachEnemyKind.Healer && (enemy.transform.position - transform.position).sqrMagnitude < 144f)
                {
                    return true;
                }
            }

            return false;
        }
    }

    private readonly BeachAttackWarning[] variantWarnings = new BeachAttackWarning[2];
    private readonly Vector3[] variantPoints = new Vector3[2];
    private LineRenderer[] variantLines;
    private Vector3 attackFrom;
    private Vector3 attackTo;
    private Vector3 attackRight;
    private Vector3 previousRush;
    private float variantRelease;
    private float variantRecover;
    private float rushUntil;
    private float originalRushSpeed;
    private float windGap;
    private int variantSequence;
    private bool variantPending;
    private bool rushing;
    private bool rushBlocked;
    private bool rushDamaged;
    private NavMeshAgent rushAgent;

    private void ResetVariant()
    {
        variantSequence = 0;
        variantPending = rushing = false;
        variantRecover = 0f;
    }

    private bool TickVariant(float now, float delta)
    {
        if (EncounterChapter != 10 && EncounterChapter != 15 && EncounterChapter != 20) return false;
        if (refuge != null && refuge.IsInWater)
        {
            CancelVariant();
            return true;
        }

        if (now < variantRecover) return true;
        if (!variantPending && !rushing)
        {
            RestoreBossFacing();
        }
        if (combat != null && !variantPending && !rushing)
        {
            combat.SetEncounterActive(true);
        }

        if (rushing)
        {
            if (!rushDamaged && BeachEnemyArchetype.SegmentDistance(player.position, previousRush, transform.position) < 1.6f && Mathf.Abs(player.position.y - transform.position.y) < 2f)
            {
                playerHealth.TakeDamage(22f);
                rushDamaged = true;
            }

            previousRush = transform.position;
            if (now >= rushUntil || (transform.position - attackTo).sqrMagnitude < 1.2f)
            {
                rushing = false;
                RestoreRushSpeed();
                if (combat != null)
                {
                    combat.ArchetypeStop();
                }

                armorBrokenUntil = now + (rushBlocked ? 6f : 2f);
                variantRecover = now + (rushBlocked ? 3.5f : 2f);
                nextPulse = now + 6f;
                if (rushBlocked)
                {
                    BossFeedback(BeachDragonSkill.LeapSlam, attackTo, transform.forward);
                }
            }

            return true;
        }

        if (!variantPending)
        {
            if (now < nextPulse || Vector3.Distance(player.position, transform.position) > 30f || !CanObserveAttackTarget()) return true;
            if (combat != null && !combat.TrySpecialAttack(now, EncounterChapter == 10 ? 3f : 2f)) return true;
            attackFrom = GroundVariant(EncounterChapter == 10 ? transform.position : player.position);
            Vector3 toward = player.position - transform.position;
            toward.y = 0f;
            toward = toward.sqrMagnitude > 0.1f ? toward.normalized : transform.forward;
            LockBossFacing(toward);
            attackRight = Vector3.Cross(Vector3.up, toward).normalized;
            attackTo = attackFrom + toward * 12f;
            variantPending = Telegraphing = true;
            variantRelease = now + (EncounterChapter == 10 ? 1.4f : 1.8f);
            variantSequence++;
            if (combat != null)
            {
                combat.SetEncounterActive(false);
            }

            if (combat != null)
            {
                combat.BeginSkillTell();
            }

            if (EncounterChapter == 10)
            {
                NavMeshHit edge;
                rushBlocked = NavMesh.Raycast(attackFrom, attackTo, out edge, NavMesh.AllAreas);
                if (rushBlocked)
                {
                    attackTo = edge.position - toward * 0.6f;
                }

                RaycastHit blocker;
                Vector3 direction = attackTo - attackFrom;
                if (vision.TryGetHit(
                    new Ray(attackFrom + Vector3.up * 0.8f, direction.normalized),
                    direction.magnitude,
                    Physics.DefaultRaycastLayers,
                    transform,
                    out blocker,
                    c => c.GetComponentInParent<EnemyAI>() != null || c.GetComponentInParent<PlayerController>() != null
                ))
                {
                    attackTo = GroundVariant(blocker.point - direction.normalized * 0.7f);
                    rushBlocked = true;
                }

                RectWarning(0, attackFrom, attackTo, 1.6f, new Color(1f, 0.45f, 0.1f));
            }
            else if (EncounterChapter == 15)
            {
                windGap = variantSequence % 3 == 0 ? -6f : variantSequence % 3 == 1 ? 0f : 6f;
                RectWarning(0, attackFrom - attackRight * 12f, attackFrom + attackRight * (windGap - 2.2f), 2f, new Color(1f, 0.3f, 0.2f));
                RectWarning(1, attackFrom + attackRight * (windGap + 2.2f), attackFrom + attackRight * 12f, 2f, new Color(1f, 0.3f, 0.2f));
                BeachAbilityRing.Create(GroundVariant(attackFrom + attackRight * windGap), new Color(0.2f, 1f, 0.5f), 2f);
            }
            else
            {
                for (int i = 0; i < 2; i++)
                {
                    variantPoints[i] = GroundVariant(attackFrom + attackRight * (i == 0 ? -3f : 3f));
                    BeachAttackWarning.Show(ref variantWarnings[i], transform, variantPoints[i], 2.6f, true);
                }
            }

            if (soundscape != null)
            {
                soundscape.Play(BeachAudioCue.BossTell, attackFrom);
            }

            return true;
        }

        if (now < variantRelease) return true;
        variantPending = Telegraphing = false;
        HideVariantWarnings();
        if (EncounterChapter == 10)
        {
            rushAgent = GetComponent<NavMeshAgent>();
            if (rushAgent != null && rushAgent.isOnNavMesh)
            {
                var status = GetComponent<BeachEnemyStatus>();
                originalRushSpeed = status != null ? status.BaseMovementSpeed : rushAgent.speed;
                if (status != null)
                {
                    status.SetBaseMovementSpeed(12f);
                }
                else
                {
                    rushAgent.speed = 12f;
                }

                previousRush = transform.position;
                rushDamaged = false;
                rushing = true;
                rushUntil = now + 1.5f;
                combat.ArchetypeMove(attackTo);
                BossFeedback(BeachDragonSkill.HornRush, attackFrom, transform.forward);
            }
            else
            {
                BreakArmor();
                variantRecover = now + 3f;
                nextPulse = now + 6f;
            }
        }
        else
        {
            bool hit = EncounterChapter == 15 ? WindHits(player.position, attackFrom, attackRight, windGap) : PulseHits(player.position, variantPoints[0], 2.6f) || PulseHits(player.position, variantPoints[1], 2.6f);
            if (hit)
            {
                playerHealth.TakeDamage(EncounterChapter == 15 ? 18f : 20f);
            }

            if (EncounterChapter == 15)
            {
                // One compact gust per side leaves the existing moving safe gap visible.
                BossFeedback(
                    BeachDragonSkill.WingGust,
                    attackFrom + attackRight * ((-12f + windGap - 2.2f) * 0.5f),
                    transform.forward,
                    0.55f
                );
                BossFeedback(
                    BeachDragonSkill.WingGust,
                    attackFrom + attackRight * ((windGap + 2.2f + 12f) * 0.5f),
                    transform.forward,
                    0.55f
                );
            }
            else
            {
                foreach (var point in variantPoints)
                {
                    BossFeedback(BeachDragonSkill.AirRain, point, transform.forward);
                }
            }

            variantRecover = now + 2.5f;
            nextPulse = now + (Enraged ? 5.5f : 7f);
        }

        return true;
    }

    public static bool WindHits(Vector3 feet, Vector3 center, Vector3 across, float gap)
    {
        Vector3 delta = feet - center;
        float side = Vector3.Dot(delta, across);
        float depth = Vector3.Dot(delta, Vector3.Cross(across, Vector3.up));
        return Mathf.Abs(delta.y) < 2f && Mathf.Abs(depth) <= 2f && Mathf.Abs(side) <= 12f && Mathf.Abs(side - gap) > 2.2f;
    }

    private bool CanObserveAttackTarget()
    {
        var body = player.GetComponent<Collider>();
        Vector3 origin = transform.position + Vector3.up * 1.2f;
        Vector3 target = body != null ? body.bounds.center : player.position + Vector3.up;
        Vector3 delta = target - origin;
        RaycastHit hit;
        return delta.sqrMagnitude < 0.01f || vision.TryGetHit(
            new Ray(origin, delta.normalized),
            delta.magnitude + 0.1f,
            Physics.DefaultRaycastLayers,
            transform,
            out hit,
            collider => collider.GetComponentInParent<EnemyAI>() != null
        ) && hit.collider.transform.IsChildOf(player);
    }

    private Vector3 GroundVariant(Vector3 point)
    {
        NavMeshHit ground;
        return NavMesh.SamplePosition(point, out ground, 3f, NavMesh.AllAreas) ? ground.position : point;
    }

    private void RectWarning(int index, Vector3 from, Vector3 to, float width, Color color)
    {
        if (variantLines == null)
        {
            variantLines = new LineRenderer[2];
        }

        if (variantLines[index] == null)
        {
            var root = new GameObject("Locked boss attack strip");
            root.transform.SetParent(transform, false);
            var line = root.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.loop = true;
            line.positionCount = 4;
            line.sharedMaterial = Resources.Load<Material>("BeachAdventure/AbilityGlow");
            line.widthMultiplier = 0.15f;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            variantLines[index] = line;
        }

        var edge = Vector3.Cross(Vector3.up, to - from).normalized * width;
        var warning = variantLines[index];
        warning.enabled = true;
        warning.startColor = warning.endColor = color;
        warning.SetPosition(0, GroundVariant(from + edge) + Vector3.up * 0.15f);
        warning.SetPosition(1, GroundVariant(to + edge) + Vector3.up * 0.15f);
        warning.SetPosition(2, GroundVariant(to - edge) + Vector3.up * 0.15f);
        warning.SetPosition(3, GroundVariant(from - edge) + Vector3.up * 0.15f);
    }

    private void HideVariantWarnings()
    {
        if (variantLines != null)
        {
            foreach (var line in variantLines)
            {
                if (line != null)
                {
                    line.enabled = false;
                }
            }
        }

        foreach (var warning in variantWarnings)
        {
            if (warning != null)
            {
                warning.Hide();
            }
        }
    }

    private void CancelVariant()
    {
        if (rushing && combat != null)
        {
            combat.ArchetypeStop();
        }

        variantPending = rushing = false;
        HideVariantWarnings();
        RestoreRushSpeed();
        if (!ArmorStunned)
        {
            RestoreBossFacing();
        }
    }

    private void RestoreRushSpeed()
    {
        if (rushAgent == null || originalRushSpeed <= 0f) return;
        var status = GetComponent<BeachEnemyStatus>();
        if (status != null)
        {
            status.SetBaseMovementSpeed(originalRushSpeed);
        }
        else
        {
            rushAgent.speed = originalRushSpeed;
        }

        originalRushSpeed = 0f;
    }
}
