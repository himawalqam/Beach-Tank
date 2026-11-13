using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// One frozen chapter loadout; action procs never change permanent ownership.
/// </summary>
public sealed class BeachLoadoutRuntime : MonoBehaviour
{
    private BeachRunController owner;
    private PlayerController player;
    private PlayerCombat combat;
    private Health health;
    private BeachLoadoutState state;
    private BeachChapterMission mission;
    private float fanUntil;
    private float fanReady;
    private float landingReady;
    private float dashLandingUntil;
    private float anchorReady;
    private float anchorUntil;
    private float nextZoneTick;
    private float waitAtObjective;
    private float floatReady;
    private float floatUntil;
    private bool airRecoilUsed;
    private bool wasGrounded;
    private bool dashLanding;
    private bool airHitPending;
    private Health anchorTarget;
    private int anchorHits;
    private int airHits;
    private int floatUses;
    private Vector3 anchorPoint;
    private BeachSkillVisual anchorEffect;
    private BeachSkillVisual floatEffect;

    public int TrainingMask { get; private set; }

    public BeachLoadoutState State => state;

    public bool Module(int weapon) => state != null && combat.EquippedWeapon == weapon && state.Module(weapon);

    public float PickupRadius => state != null && state.Tool == 7 ? 4.5f : 2.5f;

    public float RepairMultiplier => state != null && state.Tool == 8 ? 1.25f : 1f;

    public void Configure(BeachRunController run, PlayerController avatar, PlayerCombat weapon, Health hp)
    {
        owner = run;
        player = avatar;
        combat = weapon;
        health = hp;
        mission = run.GetComponent<BeachChapterMission>();
        combat.BindLoadout(this);
        BeginChapter();
    }

    public void BeginChapter()
    {
        ClearWorld();
        state = owner.LoadoutForRun.Copy();
        player.SetLoadoutMovement(BeachLoadoutCatalog.JumpRatio(state.Shoe), BeachLoadoutCatalog.RunRatio(state.Shoe));
        fanUntil = fanReady = landingReady = anchorReady = nextZoneTick = waitAtObjective = floatReady = 0f;
        anchorTarget = null;
        anchorHits = airHits = floatUses = TrainingMask = 0;
        wasGrounded = player.IsGrounded;
        airRecoilUsed = dashLanding = false;
    }

    public void Dash()
    {
        fanUntil = Time.time + 2f;
        dashLanding = true;
        dashLandingUntil = Time.time + 2f;
    }

    public bool TryFan(int available)
    {
        if (!Module(1) || available < 1 || Time.time >= fanUntil || Time.time < fanReady) return false;
        fanUntil = 0f;
        fanReady = Time.time + 6f;
        return true;
    }

    public void BeginPattern(Vector3 forward)
    {
        airHitPending = Module(2) && player.IsAirborne;
        if (!airHitPending || airRecoilUsed) return;
        if (player.ApplyAerialRecoil(-forward))
        {
            airRecoilUsed = true;
        }
    }

    public void RecordRicochetHit() => TrainingMask |= 1;

    public void DirectHit(Health target, bool reflected)
    {
        if (target == null || target.GetComponent<EnemyAI>() == null) return;
        if (reflected)
        {
            RecordRicochetHit();
        }

        if (airHitPending)
        {
            airHitPending = false;
            if (++airHits >= 3)
            {
                TrainingMask |= 2;
            }
        }

        if (!Module(3) || combat.LastShotCharge < 0.99f || Time.time < anchorReady || target.IsDead) return;
        if (anchorTarget != target)
        {
            anchorTarget = target;
            anchorHits = 0;
        }

        anchorHits = 0;
        anchorReady = Time.time + 8f;
        anchorUntil = Time.time + 2f;
        anchorPoint = target.transform.position;
        if (Application.isPlaying)
        {
            anchorEffect = BeachSkillVisual.Create("礁锚牵制区", null, anchorPoint, new Color(0.15f, 0.85f, 1f), 2f);
            anchorEffect.Ring("Anchor perimeter", 1.5f, 0.1f, new Color(0.15f, 0.85f, 1f));
        }
    }

    private void LateUpdate()
    {
        if (owner == null || state == null || owner.Run.Phase != BeachRunPhase.Combat || health.IsDead) return;
        bool grounded = player.IsGrounded;
        if (grounded && !wasGrounded)
        {
            airRecoilUsed = false;
            if (state.Shoe == 6 && dashLanding && Time.time < dashLandingUntil && Time.time >= landingReady)
            {
                landingReady = Time.time + 6f;
                PushNearby();
                BeachAbilityRing.Create(transform.position, new Color(0.25f, 0.9f, 1f), 2f);
            }

            dashLanding = false;
        }

        wasGrounded = grounded;
        if (anchorEffect != null)
        {
            anchorEffect.Advance(Time.time);
        }

        if (Time.time < anchorUntil && Time.time >= nextZoneTick)
        {
            nextZoneTick = Time.time + 0.1f;
            foreach (var enemy in EnemyAI.ActiveEnemies)
            {
                if (!ValidEnemy(enemy) || enemy.GetComponent<BeachBossController>() != null || (enemy.transform.position - anchorPoint).sqrMagnitude > 2.25f)
                {
                    continue;
                }

                var status = enemy.GetComponent<BeachEnemyStatus>();
                if (status == null)
                {
                    status = enemy.gameObject.AddComponent<BeachEnemyStatus>();
                }

                status.Slow(0.15f, 0.65f);
            }
        }
        else if (Time.time >= anchorUntil && anchorEffect != null)
        {
            DestroyEffect(ref anchorEffect);
        }

        TickFloat(Time.deltaTime);
    }

    public void StickyHit(Health target, bool airborneAtLaunch, bool moduleAtLaunch)
    {
        if (target == null || !airborneAtLaunch || !moduleAtLaunch) return;
        if (++airHits >= 3) TrainingMask |= 2;
    }

    private bool ValidEnemy(EnemyAI enemy) => enemy != null && enemy.gameObject.scene == gameObject.scene && enemy.gameObject.activeInHierarchy && enemy.State != EnemyAI.AIState.Dead;

    private void PushNearby()
    {
        foreach (var enemy in EnemyAI.ActiveEnemies)
        {
            if (!ValidEnemy(enemy) || enemy.GetComponent<BeachBossController>() != null) continue;
            Vector3 delta = enemy.transform.position - transform.position;
            delta.y = 0f;
            if (delta.sqrMagnitude > 4f) continue;
            var agent = enemy.GetComponent<NavMeshAgent>();
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.Move(delta.normalized * 0.8f);
            }

            enemy.InterruptAttack(0.2f);
        }
    }

    private void TickFloat(float deltaTime)
    {
        if (floatEffect != null)
        {
            if (Time.time >= floatUntil)
            {
                ClearFloat();
            }
            else
            {
                floatEffect.Advance(Time.time);
            }

            return;
        }

        if (state.Tool != 9 || floatUses >= 2 || Time.time < floatReady || mission == null || !mission.HasObjectiveMarker || (mission.ObjectivePosition - transform.position).sqrMagnitude > 36f || player.PlanarSpeed > 0.2f)
        {
            waitAtObjective = 0f;
            return;
        }

        bool threatened = false;
        foreach (var enemy in EnemyAI.ActiveEnemies)
        {
            if (ValidEnemy(enemy) && enemy.GetComponent<BeachBossController>() == null && (enemy.transform.position - transform.position).sqrMagnitude <= 36f)
            {
                threatened = true;
                break;
            }
        }

        if (!threatened)
        {
            waitAtObjective = 0f;
            return;
        }

        waitAtObjective += Mathf.Max(0f, deltaTime);
        if (waitAtObjective < 2f) return;
        waitAtObjective = 0f;
        floatUses++;
        floatReady = Time.time + 20f;
        floatUntil = Time.time + 3f;
        floatEffect = BeachSkillVisual.Create("潮标浮灯", null, transform.position + transform.right, new Color(0.15f, 0.9f, 1f), 3f);
        floatEffect.Shape("Beacon", PrimitiveType.Sphere, Vector3.up, Vector3.one * 0.45f);
        floatEffect.Ring("Light circle", 0.75f, 0.15f, new Color(0.3f, 1f, 1f));
        var hp = floatEffect.gameObject.AddComponent<Health>();
        hp.SetEncounterMaxHealth(10000f);
        hp.Protect(3f);
        foreach (var enemy in EnemyAI.ActiveEnemies)
        {
            if (ValidEnemy(enemy) && enemy.GetComponent<BeachBossController>() == null && (enemy.transform.position - transform.position).sqrMagnitude <= 36f)
            {
                enemy.TryDecoy(floatEffect.transform, floatUntil);
            }
        }
    }

    private void ClearFloat()
    {
        if (floatEffect == null) return;
        foreach (var enemy in EnemyAI.ActiveEnemies)
        {
            if (enemy != null)
            {
                enemy.ClearDecoy(floatEffect.transform);
            }
        }

        DestroyEffect(ref floatEffect);
    }

    private static void DestroyEffect(ref BeachSkillVisual effect)
    {
        if (effect == null) return;
        effect.gameObject.SetActive(false);
        if (Application.isPlaying)
        {
            Destroy(effect.gameObject);
        }
        else
        {
            DestroyImmediate(effect.gameObject);
        }

        effect = null;
    }

    public void ClearWorld()
    {
        ClearFloat();
        DestroyEffect(ref anchorEffect);
        anchorUntil = 0f;
        waitAtObjective = 0f;
    }

    private void OnDisable() => ClearWorld();
}
