using UnityEngine;

public enum BeachDragonKind
{
    Nightmare,
    SoulEater,
    TerrorBringer,
    Usurper
}

public enum BeachDragonSkill
{
    Claw,
    HornRush,
    LeapSlam,
    TailSweep,
    Fireballs,
    Breath,
    WingGust,
    AirRain,
    Roar,
    Guard
}

/// <summary>
/// Imported dragon rigs own their attacks; animation is presentation and locked shapes own damage.
/// </summary>
public sealed partial class BeachBossController
{
    [Header("Four Evil Dragons")]
    [SerializeField]
    private bool usesDragonRig;
    [SerializeField]
    private BeachDragonKind dragonKind;
    [SerializeField]
    private Animator dragonAnimator;
    [SerializeField]
    private Transform dragonVisual;
    [SerializeField]
    private Transform dragonMouth;
    private static readonly BeachDragonSkill[][] DragonSkills = {
        new[] {
            BeachDragonSkill.Claw,
            BeachDragonSkill.HornRush,
            BeachDragonSkill.LeapSlam,
            BeachDragonSkill.Roar
        },
        new[] {
            BeachDragonSkill.Fireballs,
            BeachDragonSkill.TailSweep,
            BeachDragonSkill.AirRain,
            BeachDragonSkill.Roar,
            BeachDragonSkill.Guard
        },
        new[] {
            BeachDragonSkill.Breath,
            BeachDragonSkill.Claw,
            BeachDragonSkill.WingGust,
            BeachDragonSkill.AirRain,
            BeachDragonSkill.Roar
        },
        new[] {
            BeachDragonSkill.Claw,
            BeachDragonSkill.Breath,
            BeachDragonSkill.WingGust,
            BeachDragonSkill.Guard,
            BeachDragonSkill.AirRain,
            BeachDragonSkill.Roar
        }
    };
    private readonly BeachAttackWarning[] dragonWarnings = new BeachAttackWarning[5];
    private readonly Vector3[] dragonPoints = new Vector3[5];
    private readonly Vector3[] dragonCone = new Vector3[18];
    private BeachDragonSkill dragonSkill;
    private int dragonPhase;
    private int dragonSequence;
    private int dragonReleases;
    private int dragonAttackCount;
    private float dragonClock;
    private float dragonWarning;
    private float dragonRecovery;
    private float dragonGuardUntil;
    private float dragonLandDuration = 2.5f;
    private Vector3 dragonFrom;
    private Vector3 dragonTo;
    private Vector3 dragonForward;
    private Vector3 dragonVisualRest;
    private Vector3 dragonPrevious;
    private bool dragonHit;
    private bool dragonFlying;
    private bool dragonVisualCached;
    public const float HornRushSpeed = 18f;
    public const float HornRushRange = 24f;

    public static Vector3 StepHornRush(Vector3 position, Vector3 destination, float delta, float movementFactor) => Vector3.MoveTowards(
        position,
        destination,
        Mathf.Max(0f, delta) * HornRushSpeed * Mathf.Clamp(movementFactor, 0.5f, 1f)
    );

    private UnityEngine.AI.NavMeshAgent dragonRushAgent;
    private BeachEnemyStatus dragonRushStatus;
    private LineRenderer dragonShape;

    public bool UsesDragonRig => usesDragonRig;

    public BeachDragonKind DragonKind => dragonKind;

    public bool DragonActionActive => usesDragonRig && dragonPhase != 0;

    private bool DragonGuarding => usesDragonRig && Time.time < dragonGuardUntil;

    private string DragonTitle => EncounterChapter == 25 ? "岛心暴君龙" : EncounterChapter == 24 ? "救援灾厄龙" : EncounterChapter == 23 ? "舰队灾厄龙" : EncounterChapter == 20 ? "深渊噬魂龙" : EncounterChapter == 18 ? "闸门梦魇龙" : EncounterChapter == 15 ? "风暴灾厄龙" : EncounterChapter == 12 ? "密舱噬魂龙" : EncounterChapter == 10 ? "海盗梦魇龙" : "破湾梦魇龙";

    private string DragonHint => DragonActionActive ? SkillHint(dragonSkill) : (Enraged ? "狂怒 · " : "") + (missionAirControl ? missionHint : dragonKind == BeachDragonKind.Nightmare ? ArmorClosed ? "鳞甲闭合 · 用爆破破甲，躲开角撞" : "鳞甲破裂 · 侧面集火" : dragonKind == BeachDragonKind.SoulEater ? "侧移躲火球 · 绕开扫尾与落点" : dragonKind == BeachDragonKind.TerrorBringer ? "绕到侧面避吐息 · 穿过风墙缺口" : "留意吐息、翼风和空袭 · 收招时集火");

    public static int DragonSkillCount(BeachDragonKind kind) => DragonSkills[(int)kind].Length;

    public static BeachDragonSkill DragonSkillAt(BeachDragonKind kind, int sequence) => DragonSkills[(int)kind][Mathf.Abs(sequence % DragonSkillCount(kind))];

    public static string SkillHint(BeachDragonSkill skill) => skill == BeachDragonSkill.HornRush ? "角撞蓄力 · 离开红色通道" : skill == BeachDragonSkill.LeapSlam ? "扑击落点 · 离开红圈" : skill == BeachDragonSkill.TailSweep ? "巨尾横扫 · 退到红圈外" : skill == BeachDragonSkill.Fireballs ? "龙息火球 · 侧移躲开弹道" : skill == BeachDragonSkill.Breath ? "扇形吐息 · 绕到龙的侧后方" : skill == BeachDragonSkill.WingGust ? "双翼风墙 · 穿过中央安全缺口" : skill == BeachDragonSkill.AirRain ? "腾空轰击 · 离开锁定落点" : skill == BeachDragonSkill.Roar ? "龙吼震荡 · 退到红圈外" : skill == BeachDragonSkill.Guard ? "收翼防御 · 等待防御结束再集火" : "前爪横扫 · 绕到侧后方";

    public static bool DragonConeHits(Vector3 feet, Vector3 origin, Vector3 forward, float range, float halfAngle)
    {
        Vector3 delta = feet - origin;
        if (Mathf.Abs(delta.y) > 2.5f) return false;
        delta.y = 0f;
        return delta.sqrMagnitude <= range * range && (delta.sqrMagnitude < 0.01f || Vector3.Angle(forward, delta) <= halfAngle);
    }

    public static bool DragonWingHits(Vector3 feet, Vector3 center, Vector3 across)
    {
        Vector3 delta = feet - center;
        float side = Vector3.Dot(delta, across);
        float depth = Vector3.Dot(delta, Vector3.Cross(across, Vector3.up));
        return Mathf.Abs(delta.y) < 2f && Mathf.Abs(depth) <= 2f && Mathf.Abs(side) <= 12f && Mathf.Abs(side) > 2.5f;
    }

    private void ResetDragon()
    {
        dragonPhase = dragonSequence = dragonReleases = 0;
        dragonClock = dragonGuardUntil = 0f;
        dragonFlying = false;
        if (dragonVisual != null)
        {
            dragonVisualRest = dragonVisual.localPosition;
        }

        if (dragonAnimator != null && dragonAnimator.runtimeAnimatorController != null)
        {
            foreach (var clip in dragonAnimator.runtimeAnimatorController.animationClips)
            {
                if (clip.name == "Land")
                {
                    dragonLandDuration = clip.length;
                }
            }
        }

        DragonPose("Idle");
    }

    private void DragonPose(string state)
    {
        if (dragonAnimator == null || Health != null && Health.IsDead) return;
        if (!dragonAnimator.HasState(0, Animator.StringToHash(state)))
        {
            if (state == "Idle")
            {
                state = "Idle01";
            }
            else
            {
                return;
            }
        }

        dragonAnimator.CrossFadeInFixedTime(state, 0.12f, 0);
    }

    private void TickDragon(float now, float delta)
    {
        if (refuge != null && refuge.IsInWater)
        {
            CancelDragon();
            nextPulse = now + 1f;
            return;
        }

        if (dragonPhase == 0)
        {
            TickTacticalMovement(now, delta);
            if (now < nextPulse || !tacticalVisible || director != null && director.BossMissionTelegraphing)
            {
                return;
            }

            BeachBossAttack choice = SelectTacticalAttack(now);
            if (choice == BeachBossAttack.None)
            {
                nextPulse = now + 0.6f;
                return;
            }

            if (combat != null && !combat.TrySpecialAttack(now, 8f))
            {
                nextPulse = now + 0.35f;
                return;
            }
            lastTacticalSkill = (int)choice;
            tacticalSkillReady[(int)choice] = now + (choice == BeachBossAttack.Guard ? 15f : 9f);
            BeginDragonSkill((BeachDragonSkill)choice);
        }

        if (dragonPhase == 0) return;
        RefreshBossFacing();
        dragonClock += delta;
        if (dragonPhase == 4)
        {
            if (dragonClock >= HornRushRecovery)
            {
                FinishDragon(now);
            }

            return;
        }

        if (dragonPhase == 1 && dragonSkill == BeachDragonSkill.LeapSlam)
        {
            var agent = GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.Move(Vector3.MoveTowards(transform.position, dragonTo, delta * 10f) - transform.position);
            }
        }

        if (dragonFlying && dragonVisual != null)
        {
            float rise = Mathf.Clamp01(dragonClock / Mathf.Max(0.1f, dragonWarning));
            dragonVisual.localPosition = dragonVisualRest + Vector3.up * (2.5f * rise);
        }

        if (dragonPhase == 1 && dragonClock >= dragonWarning)
        {
            dragonPhase = 2;
            Telegraphing = false;
            HideDragonWarnings();
            ReleaseDragonSkill(now);
        }

        if (dragonPhase == 2)
        {
            if (dragonSkill == BeachDragonSkill.HornRush)
            {
                Vector3 position = transform.position;
                if (dragonRushAgent != null && dragonRushAgent.enabled && dragonRushAgent.isOnNavMesh)
                {
                    float factor = dragonRushStatus != null ? dragonRushStatus.MovementFactor : 1f;
                    Vector3 origin = dragonRushAgent.nextPosition;
                    dragonRushAgent.Move(StepHornRush(origin, dragonTo, delta, factor) - origin);
                    position = dragonRushAgent.nextPosition;
                }

                if (!dragonHit && BeachEnemyArchetype.SegmentDistance(player.position, dragonPrevious, position) <= 2f && Mathf.Abs(player.position.y - position.y) < 2f)
                {
                    HitDragonPlayer(26f);
                    dragonHit = true;
                }

                dragonPrevious = position;
                Vector3 remaining = dragonTo - position;
                remaining.y = 0f;
                if (remaining.sqrMagnitude <= 0.04f)
                {
                    BeginDragonRecovery();
                    return;
                }
            }

            if (dragonSkill == BeachDragonSkill.AirRain)
            {
                int count = dragonAttackCount;
                while (dragonReleases < count && dragonClock >= dragonWarning + dragonReleases * 0.4f)
                {
                    int index = dragonReleases++;
                    if (dragonWarnings[index] != null)
                    {
                        dragonWarnings[index].Hide();
                    }

                    if (PulseHits(player.position, dragonPoints[index], 2.2f))
                    {
                        HitDragonPlayer(18f);
                    }

                    if (EncounterChapter == 24 && director != null && director.ProtectedFacility != null && PulseHits(director.ProtectedFacility.transform.position, dragonPoints[index], 2.2f))
                    {
                        director.ProtectedFacility.TakeDamage(14f);
                    }

                    BossFeedback(BeachDragonSkill.AirRain, dragonPoints[index], dragonForward);
                }
            }

            if (dragonClock >= dragonWarning + dragonRecovery)
            {
                if (dragonFlying)
                {
                    DragonPose("Land");
                    dragonPhase = 3;
                    dragonClock = 0f;
                    return;
                }

                if (dragonSkill == BeachDragonSkill.HornRush)
                {
                    BeginDragonRecovery();
                }
                else
                {
                    FinishDragon(now);
                }
            }
        }
        else if (dragonPhase == 3)
        {
            if (dragonVisual != null)
            {
                dragonVisual.localPosition = dragonVisualRest + Vector3.up * (2.5f * (1f - Mathf.Clamp01(dragonClock / dragonLandDuration)));
            }

            if (dragonClock >= dragonLandDuration)
            {
                FinishDragon(now);
            }
        }
    }

    private void BeginDragonSkill(BeachDragonSkill skill)
    {
        StopTacticalMovement();
        dragonSkill = skill;
        dragonPhase = 1;
        dragonClock = 0f;
        dragonHit = false;
        dragonReleases = 0;
        Telegraphing = true;
        dragonAttackCount = Enraged ? 5 : 3;
        if (combat != null)
        {
            combat.BossActionStop();
        }

        dragonFrom = GroundVariant(transform.position);
        Vector3 direction = player.position - transform.position;
        direction.y = 0f;
        dragonForward = direction.sqrMagnitude > 0.01f ? direction.normalized : transform.forward;
        LockBossFacing(dragonForward);
        dragonTo = GroundVariant(player.position);
        dragonWarning = skill == BeachDragonSkill.AirRain ? 2.9f : skill == BeachDragonSkill.WingGust ? 1.8f : 1.3f;
        dragonRecovery = skill == BeachDragonSkill.HornRush ? 1.4f : skill == BeachDragonSkill.AirRain ? 2.2f : skill == BeachDragonSkill.Guard ? 3f : 1.8f;
        dragonFlying = skill == BeachDragonSkill.AirRain && dragonKind != BeachDragonKind.Nightmare;
        if (skill == BeachDragonSkill.Claw || skill == BeachDragonSkill.Breath)
        {
            DragonSector(skill == BeachDragonSkill.Claw ? 7f : 18f, skill == BeachDragonSkill.Claw ? 65f : 30f);
            DragonPose(skill == BeachDragonSkill.Claw ? "Claw Attack" : "Flame Attack");
        }
        else if (skill == BeachDragonSkill.HornRush)
        {
            float distance = Mathf.Clamp(Vector3.ProjectOnPlane(dragonTo - dragonFrom, Vector3.up).magnitude + 1.5f, 6f, HornRushRange);
            Vector3 destination;
            if (combat == null || !combat.TryChargeDestination(dragonForward, distance, out destination))
            {
                FinishDragon(Time.time);
                return;
            }

            dragonTo = destination;
            RectWarning(0, dragonFrom, dragonTo, 2f, new Color(1f, 0.3f, 0.12f));
            DragonPose("Horn Attack");
        }
        else if (skill == BeachDragonSkill.WingGust)
        {
            Vector3 across = Vector3.Cross(Vector3.up, dragonForward);
            Vector3 center = dragonTo;
            RectWarning(0, center - across * 12f, center - across * 2.5f, 2f, new Color(1f, 0.3f, 0.12f));
            RectWarning(1, center + across * 2.5f, center + across * 12f, 2f, new Color(1f, 0.3f, 0.12f));
            DragonPose("Take Off");
            BeachAbilityRing.Create(center, new Color(0.2f, 1f, 0.5f), 2.5f);
        }
        else if (skill == BeachDragonSkill.AirRain)
        {
            int count = dragonAttackCount;
            var across = Vector3.Cross(Vector3.up, dragonForward);
            for (int i = 0; i < count; i++)
            {
                dragonPoints[i] = GroundVariant(dragonTo + across * (i - count / 2) * 3.5f);
                BeachAttackWarning.Show(ref dragonWarnings[i], transform, dragonPoints[i], 2.2f, true);
            }

            DragonPose("Take Off");
        }
        else if (skill == BeachDragonSkill.Fireballs)
        {
            DragonPose("Fireball Shoot");
            BeachAttackWarning.Show(ref dragonWarnings[0], transform, dragonTo, 2f, true);
        }
        else if (skill == BeachDragonSkill.Guard)
        {
            DragonPose("Defend");
        }
        else
        {
            if (skill == BeachDragonSkill.LeapSlam)
            {
                Vector3 destination;
                dragonTo = combat != null && combat.TryChargeDestination(dragonForward, Mathf.Min(8f, Vector3.Distance(dragonFrom, dragonTo)), out destination) ? destination : dragonFrom;
            }

            float radius = skill == BeachDragonSkill.TailSweep ? 7f : skill == BeachDragonSkill.Roar ? 8f : 4f;
            var center = skill == BeachDragonSkill.LeapSlam ? dragonTo : dragonFrom;
            BeachAttackWarning.Show(ref dragonWarnings[0], transform, center, radius, true);
            DragonPose(skill == BeachDragonSkill.TailSweep ? "Tail Attack" : skill == BeachDragonSkill.LeapSlam ? "Jump" : "Scream");
        }

        if (soundscape != null)
        {
            soundscape.Play(BeachAudioCue.BossTell, transform.position);
        }
    }

    private void ReleaseDragonSkill(float now)
    {
        DragonFeedback();
        if (dragonSkill == BeachDragonSkill.AirRain)
        {
            DragonPose(dragonKind == BeachDragonKind.SoulEater ? "Fly Fireball Shoot" : "Fly Flame Attack");
            for (int i = 0; i < dragonAttackCount; i++)
            {
                BeachAttackWarning.Show(ref dragonWarnings[i], transform, dragonPoints[i], 2.2f, true);
            }

            return;
        }

        if (dragonSkill == BeachDragonSkill.Guard)
        {
            dragonGuardUntil = now + 3f;
            BeachAbilityRing.Create(dragonFrom, new Color(0.3f, 0.8f, 1f), 3f);
            return;
        }

        if (dragonSkill == BeachDragonSkill.Fireballs)
        {
            Vector3 start = dragonMouth != null ? dragonMouth.position : transform.position + Vector3.up * 2f;
            var across = Vector3.Cross(Vector3.up, dragonForward);
            int count = Enraged ? 5 : 3;
            for (int i = 0; i < count; i++)
            {
                BeachEnemyBolt.Launch(
                    transform,
                    player,
                    start,
                    dragonTo + Vector3.up + across * (i - count / 2) * 1.5f,
                    18f,
                    Physics.DefaultRaycastLayers,
                    40f,
                    refuge != null ? refuge.WaterZone : null,
                    0.55f,
                    13f,
                    true
                );
            }

            return;
        }

        if (dragonSkill == BeachDragonSkill.HornRush)
        {
            dragonRushAgent = GetComponent<UnityEngine.AI.NavMeshAgent>();
            dragonRushStatus = GetComponent<BeachEnemyStatus>();
            if (dragonRushAgent == null || !dragonRushAgent.enabled || !dragonRushAgent.isOnNavMesh)
            {
                FinishDragon(now);
                return;
            }

            dragonRushAgent.isStopped = true;
            dragonRushAgent.ResetPath();
            dragonPrevious = dragonRushAgent.nextPosition;
            // The slowest supported status is 50%; arrival normally ends the rush much sooner.
            dragonRecovery = Vector3.Distance(dragonPrevious, dragonTo) / (HornRushSpeed * 0.5f) + 0.3f;
            return;
        }

        bool hit = dragonSkill == BeachDragonSkill.Claw ? DragonConeHits(player.position, dragonFrom, dragonForward, 7f, 65f) : dragonSkill == BeachDragonSkill.Breath ? DragonConeHits(player.position, dragonFrom, dragonForward, 18f, 30f) : dragonSkill == BeachDragonSkill.WingGust ? DragonWingHits(player.position, dragonTo, Vector3.Cross(Vector3.up, dragonForward)) : dragonSkill == BeachDragonSkill.TailSweep ? PulseHits(player.position, dragonFrom, 7f) : dragonSkill == BeachDragonSkill.Roar ? PulseHits(player.position, dragonFrom, 8f) : PulseHits(player.position, dragonTo, 4f);
        if (hit)
        {
            HitDragonPlayer(dragonSkill == BeachDragonSkill.Roar ? 14f : dragonSkill == BeachDragonSkill.Breath ? 28f : 24f);
        }
    }

    private void HitDragonPlayer(float damage)
    {
        if (playerHealth == null || playerHealth.IsDead || !CanObserveAttackTarget()) return;
        playerHealth.TakeDamage(damage * (Enraged ? 1.15f : 1f));
    }

    private void DragonSector(float radius, float angle)
    {
        if (dragonShape == null)
        {
            var shape = new GameObject("Locked dragon attack sector");
            shape.transform.SetParent(transform, false);
            dragonShape = shape.AddComponent<LineRenderer>();
            dragonShape.useWorldSpace = true;
            dragonShape.loop = true;
            dragonShape.sharedMaterial = Resources.Load<Material>("BeachAdventure/AbilityGlow");
            dragonShape.widthMultiplier = 0.14f;
            dragonShape.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dragonShape.receiveShadows = false;
        }

        dragonCone[0] = dragonFrom + Vector3.up * 0.15f;
        for (int i = 1; i < dragonCone.Length; i++)
        {
            dragonCone[i] = GroundVariant(dragonFrom + Quaternion.AngleAxis(Mathf.Lerp(-angle, angle, (i - 1) / (float)(dragonCone.Length - 2)), Vector3.up) * dragonForward * radius) + Vector3.up * 0.15f;
        }

        dragonShape.positionCount = dragonCone.Length;
        dragonShape.SetPositions(dragonCone);
        dragonShape.startColor = dragonShape.endColor = new Color(1f, 0.28f, 0.12f);
        dragonShape.enabled = true;
    }

    private void HideDragonWarnings()
    {
        if (dragonShape != null)
        {
            dragonShape.enabled = false;
        }

        foreach (var warning in dragonWarnings)
        {
            if (warning != null)
            {
                warning.Hide();
            }
        }

        HideVariantWarnings();
    }

    private void FinishDragon(float now)
    {
        CancelDragon(false);
        tacticalAfterAttack = EncounterChapter > 5;
        tacticalRetryAt = now + (EncounterChapter <= 5 ? 2.5f : 0.5f);
        nextPulse = now + (Enraged ? 4.8f : 6.5f);
        DragonPose("Idle");
    }

    private void CancelDragon(bool clearFeedback = true)
    {
        if (!usesDragonRig) return;
        StopTacticalMovement();
        if (dragonVisual != null && !dragonVisualCached)
        {
            dragonVisualRest = dragonVisual.localPosition;
            dragonVisualCached = true;
        }

        dragonPhase = 0;
        dragonClock = 0f;
        dragonGuardUntil = 0f;
        dragonFlying = false;
        Telegraphing = false;
        HideDragonWarnings();
        RestoreRushSpeed();
        if (dragonVisual != null)
        {
            dragonVisual.localPosition = dragonVisualRest;
        }

        if (clearFeedback)
        {
            BeachVfx.StopBoss(transform);
            if (soundscape != null)
            {
                soundscape.StopBossCues();
            }
        }

        if (combat != null)
        {
            combat.BossActionStop();
            combat.EndSpecialAttack();
        }

        dragonRushAgent = null;
        dragonRushStatus = null;
        if (!ArmorStunned)
        {
            RestoreBossFacing();
        }
    }
}
