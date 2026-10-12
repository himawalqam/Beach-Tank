using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent), typeof(Animator), typeof(Health))]
[DefaultExecutionOrder(200)]
public class EnemyAI : MonoBehaviour
{
    // Keep the original serialized values 0 / 1 / 2.
    public enum AIState { ChaseAndAttack = 0, Hit = 1, Dead = 2, Patrol, Search, Pursue, Engage, Reposition, Retreat }
    [Header("状态（运行时）")]
    [SerializeField] private AIState currentState = AIState.Patrol;
    [SerializeField] private EnemyTactics.Role role;
    [Header("感知 / 决策")]
    [SerializeField, Min(1f)] private float detectionRange = 28f;
    [SerializeField, Range(30f, 360f)] private float fieldOfView = 170f;
    [SerializeField, Min(0f)] private float memoryDuration = 5f;
    [SerializeField, Min(0.1f)] private float decisionInterval = 0.3f;
    [SerializeField, Min(1f)] private float patrolRadius = 6f;
    [Header("选位 / 分散")]
    [SerializeField] private float attackRange = 10f;
    [SerializeField] private float maintainDistance = 6f;
    [SerializeField, Min(0.5f)] private float separationRadius = 2.4f;
    [SerializeField, Range(0f, 1f)] private float retreatHealthFraction = 0.25f;
    [Header("射击：一次蓄力只释放一个可躲避弹道")]
    [SerializeField] private Transform firePoint;
    [SerializeField, Min(0f)] private float shotDamage = 10f;
    [SerializeField, Min(1f)] private float shotRange = 100f;
    [SerializeField] private LayerMask hitMask = Physics.DefaultRaycastLayers;
    [SerializeField, Min(0.1f)] private float fireRate = 2f;
    [SerializeField, Min(0f)] private float attackWindup = 0.45f;
    [SerializeField] private ShotFeedback shotFeedback;
    [SerializeField] private float hitStunDuration = 0.5f;
    [SerializeField, Min(.1f)] private float hitReactionCooldown = .9f;
    [Header("渐进火力：fireRate 表示两轮攻击之间的秒数")]
    [SerializeField] private Vector3 roleIntervalMultipliers = new Vector3(1f, .82f, 1.12f);
    [SerializeField, Min(1f)] private float openingIntervalMultiplier = 1.6f;
    [SerializeField, Min(1f)] private float openingWindupMultiplier = 1.35f;
    [SerializeField, Min(2)] private int fullPressureChapter = 10;
    [SerializeField, Range(1, 3)] private int burstCount = 1;
    [SerializeField, Min(2)] private int burstFromChapter = 4;
    [SerializeField, Range(.1f, .4f)] private float burstInterval = .22f;
    [Header("Boss 连射配置")]
    [SerializeField] private Vector3 bossIntervals = new Vector3(1.8f, 1.55f, 1.35f);
    [SerializeField] private Vector3Int bossBurstCounts = new Vector3Int(3, 3, 4);
    [SerializeField] private Vector3 bossDamage = new Vector3(14f, 16f, 18f);
    [SerializeField, Range(.5f, 1f)] private float enrageIntervalMultiplier = .82f;
    [SerializeField, Range(1f, 1.5f)] private float enrageDamageMultiplier = 1.2f;
    [Header("低空悬浮：每个实例有独立高度 / 速度 / 相位")]
    [SerializeField, Min(0.2f)] private float flightHeight = 1.4f;
    [SerializeField, Min(0f)] private float heightVariation = 0.4f;
    [SerializeField] private float hoverBobAmplitude = 0.12f;
    [SerializeField] private float hoverBobSpeed = 1.6f;
    [Header("Controller 中真实的状态名")]
    [SerializeField] private string idleAnimation = "Idle";
    [SerializeField] private string moveAnimation = "Swarm09_MoveBWD";
    [SerializeField] private string attackAnimation = "Swarm09_Attack";
    [SerializeField] private string hitAnimation = "Swarm09_GetHit";
    [SerializeField] private string deathAnimation = "Die";

    private static readonly List<EnemyAI> activeEnemies = new List<EnemyAI>();
    private static int nextIdentity;
    private static readonly System.Predicate<Collider> IgnoreAllyForVision = IsEnemyCollider;
    private static bool IsEnemyCollider(Collider collider) => collider.GetComponentInParent<EnemyAI>() != null;
    public static IReadOnlyList<EnemyAI> ActiveEnemies => activeEnemies;
    public AIState State => currentState;
    public EnemyTactics.Role TacticalRole => role;
    public Transform CombatTarget => playerTarget;
    private EnemySquadCoordinator squad;
    private int flankSide = 1;
    public bool TargetVisible => visible;
    public bool IsDecoyed => decoyOriginal != null;
    public void InterruptAttack(float seconds)
    {
        if (currentState == AIState.Dead) return;
        CancelPendingShot(); if (archetype != null) archetype.Cancel();
        currentState = AIState.Hit; stunUntil = Mathf.Max(stunUntil,Time.time+Mathf.Clamp(seconds,.1f,1.5f)); Stop();
    }
    public bool HasTargetMemory => visible || Time.time-lastSeenAt <= memoryDuration;
    public Vector3 LastKnownTarget => lastSeenPoint;
    public Vector3 SearchDestination { get { Vector3 point; return HasTargetMemory ? lastSeenPoint : squad != null && squad.TryObjective(out point) ? point : home; } }
    public bool TrySpecialAttack(float now,float duration) => squad == null || squad.TrySpecial(this,now,duration);
    public void BindSquad(EnemySquadCoordinator value,EnemyTactics.Role assignment,int side)
    {
        squad = value; role = assignment; flankSide = side;
        cadence = Mathf.Max(.65f,roleIntervalMultipliers[(int)role]); preferredRange = Mathf.Clamp(maintainDistance+(role == EnemyTactics.Role.Sentinel ? 1.3f : 0f),3f,attackRange-1f);
    }
    private Transform decoyOriginal;
    private PlayerWaterRefuge decoyRefuge;
    private float decoyUntil;
    public bool TryDecoy(Transform target, float until)
    {
        if (target == null || currentState == AIState.Dead || configuredBossTier > 0 || GetComponent<BeachBossController>() != null || operationEnemy != null) return false;
        if (decoyOriginal == null) { decoyOriginal = playerTarget; decoyRefuge = refuge; }
        decoyUntil = until; ConfigureTarget(target, null); lastSeenPoint = target.position; lastSeenAt = Time.time; return true;
    }
    public void ClearDecoy(Transform target)
    {
        if (decoyOriginal == null || playerTarget != target) return;
        var original = decoyOriginal; var originalRefuge = decoyRefuge;
        decoyOriginal = null; decoyRefuge = null; ConfigureTarget(original, originalRefuge);
    }
    private int identity;
    private NavMeshAgent agent;
    private Animator animator;
    private Health health;
    private Transform playerTarget;
    private Collider playerCollider;
    private Health playerHealth;
    private PlayerWaterRefuge refuge;
    private WaterRefugeZone waterZone;
    private ArenaBoundary arena;
    private EnemyHabitat habitat;
    public EnemyHabitat HabitatSettings => habitat;
    private readonly HitscanWeapon hitscan = new HitscanWeapon();
    private readonly EnemyShotSchedule attackSchedule = new EnemyShotSchedule();
    private NavMeshPath navigationPath;
    private Vector3 home, lastSeenPoint;
    private BeachAudio soundscape;
    private float lastSeenAt = float.NegativeInfinity;
    private float nextThink, nextPatrol, stunUntil, personalHeight, bobPhase, preferredRange, cadence, baseSpeed;
    private float waterHeightOffset;
    private bool visible, hasHome;
    private bool encounterActive = true;
    private int encounterChapter = 1, configuredBossTier;
    private bool bossEnraged;
    private float nextHitReaction;
    private float baseDecisionInterval;
    private float PressureProgress => encounterChapter <= 3 ? 0f : encounterChapter <= 7 ? .4f : encounterChapter <= Mathf.Max(12,fullPressureChapter+2) ? .65f : encounterChapter <= 18 ? .75f : .85f;
    public float EffectiveFireInterval => configuredBossTier > 0
        ? bossIntervals[configuredBossTier - 1] * (bossEnraged ? enrageIntervalMultiplier : 1f)
        : fireRate * cadence * Mathf.Lerp(openingIntervalMultiplier, 1f, PressureProgress);
    public float EffectiveWindup => Mathf.Max(.55f,attackWindup * Mathf.Lerp(openingWindupMultiplier, 1f, PressureProgress));
    public int EffectiveBurstCount => configuredBossTier > 0 ? Mathf.Clamp(bossBurstCounts[configuredBossTier - 1], 1, 4)
        : encounterChapter >= burstFromChapter ? burstCount : 1;
    public void ConfigureChapterPressure(int chapter)
    {
        encounterChapter = Mathf.Clamp(chapter,1,BeachChapterCatalog.ChapterCount);
        decisionInterval = baseDecisionInterval*(chapter >= 19 ? .75f : chapter >= 8 ? .8f : chapter >= 4 ? .9f : 1f);
    }
    private int idleHash, moveHash, attackHash, hitHash, deathHash, playedHash;
    private static readonly int MoveXHash = Animator.StringToHash("MoveX"), MoveZHash = Animator.StringToHash("MoveZ");
    private bool directionalAnimation;
    private bool CanNavigate => agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh;
    private bool TargetConcealedByWater => refuge != null && playerTarget == refuge.transform && refuge.IsInWater
        && (habitat == null || !habitat.IsWater);
    private BeachEnemyArchetype archetype;
    private BeachOperationEnemy operationEnemy;
    public void BindOperation(BeachOperationEnemy role) => operationEnemy = role;
    public bool OperationInterrupted => !encounterActive || currentState == AIState.Dead || currentState == AIState.Hit && Time.time < stunUntil;
    public void ArchetypeMove(Vector3 point) { currentState=AIState.Pursue; Navigate(point); UpdateMovementAnimation(); }
    public void ArchetypeStop() { Stop(); UpdateMovementAnimation(); }
    public void BeginSkillTell() { if (currentState == AIState.Dead) return; CancelPendingShot(); Stop(); Play(attackHash); }
    public void ArchetypeFace(Vector3 direction)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(direction);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRegistry() { activeEnemies.Clear(); nextIdentity = 0; }
    private void Awake()
    {
        baseDecisionInterval = decisionInterval;
        agent = GetComponent<NavMeshAgent>();
        navigationPath = new NavMeshPath();
        animator = GetComponent<Animator>();
        health = GetComponent<Health>();
        habitat = GetComponent<EnemyHabitat>();
        archetype = GetComponent<BeachEnemyArchetype>();
        if (shotFeedback == null) shotFeedback = GetComponent<ShotFeedback>();
        baseSpeed = agent.speed;
        idleHash = Animator.StringToHash(idleAnimation);
        moveHash = Animator.StringToHash(moveAnimation);
        attackHash = Animator.StringToHash(attackAnimation);
        hitHash = Animator.StringToHash(hitAnimation);
        deathHash = Animator.StringToHash(deathAnimation);
        bool moveX = false, moveZ = false;
        foreach (var parameter in animator.parameters)
        {
            if (parameter.type != AnimatorControllerParameterType.Float) continue;
            moveX |= parameter.nameHash == MoveXHash; moveZ |= parameter.nameHash == MoveZHash;
        }
        directionalAnimation = moveX && moveZ;
        animator.applyRootMotion = false;
    }
    private void OnEnable()
    {
        if (soundscape == null) soundscape = BeachAudio.FindInScene(this);
        encounterActive = true;
        identity = nextIdentity++;
        if (!activeEnemies.Contains(this)) activeEnemies.Add(this);
        health.OnDeath += HandleDeath;
        health.OnTakeDamageEvent += HandleTakeDamage;
        squad = null; role = EnemyTactics.Role.Skirmisher;
        agent.speed = baseSpeed * (role == EnemyTactics.Role.Flanker ? 1.1f : 1f);
        personalHeight = Mathf.Max(0.4f, flightHeight + Random.Range(-heightVariation, heightVariation));
        if (habitat != null) personalHeight = Random.Range(habitat.FlightHeightRange.x, habitat.FlightHeightRange.y);
        waterHeightOffset = 0f;
        bobPhase = Random.Range(0f, Mathf.PI * 2f);
        preferredRange = Mathf.Clamp(maintainDistance
            + (role == EnemyTactics.Role.Sentinel ? 1.3f : 0f), 3f, attackRange - 1f);
        cadence = Mathf.Max(.5f, roleIntervalMultipliers[(int)role]) * (1f + (identity % 5) * .025f);
        encounterChapter = 1; configuredBossTier = 0; bossEnraged = false; nextHitReaction = 0f;
        agent.baseOffset = personalHeight;
        agent.avoidancePriority = 25 + identity * 7 % 50;
        agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
        agent.stoppingDistance = 0.6f;
        agent.updateRotation = false;
        currentState = AIState.Patrol;
        hasHome = visible = false;
        lastSeenAt = float.NegativeInfinity;
        nextThink = Time.time + Random.Range(0f, decisionInterval);
        nextPatrol = 0f;
        playedHash = 0;
        attackSchedule.Reset(Time.time + Random.Range(0.6f, 1.4f));
    }
    private void Start()
    {
        if (playerTarget != null) return;
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null) ConfigureTarget(player.transform, player.GetComponent<PlayerWaterRefuge>());
    }
    public void ConfigureBossCombat(int tier, bool enraged)
    {
        configuredBossTier = Mathf.Clamp(tier, 1, 3); bossEnraged = enraged;
        shotDamage = bossDamage[configuredBossTier - 1] * (enraged ? enrageDamageMultiplier : 1f);
        if (agent != null)
        {
            var status = GetComponent<BeachEnemyStatus>(); float speed = baseSpeed*(enraged ? 1.18f : 1f);
            if (status != null) status.SetBaseMovementSpeed(speed); else agent.speed = speed;
        }
    }
    public void ConfigureTarget(Transform target, PlayerWaterRefuge playerRefuge)
    {
        if (playerTarget != target)
        {
            CancelPendingShot(); visible = false; lastSeenAt = float.NegativeInfinity; nextThink = 0f;
        }
        playerTarget = target;
        playerCollider = target != null ? target.GetComponent<Collider>() : null;
        playerHealth = target != null ? target.GetComponent<Health>() : null;
        refuge = playerRefuge;
        waterZone = refuge != null ? refuge.WaterZone : null;
        arena = refuge != null ? refuge.Arena : null;
    }
    private void Update()
    {
        if (!encounterActive || currentState == AIState.Dead) return;
        if (decoyOriginal != null && (Time.time >= decoyUntil || playerTarget == null))
        {
            var original = decoyOriginal; var originalRefuge = decoyRefuge;
            decoyOriginal = null; decoyRefuge = null; ConfigureTarget(original, originalRefuge);
        }
        if (CanNavigate)
        {
            if (!hasHome)
            {
                NavMeshHit homeGround;
                home = NavMesh.SamplePosition(agent.nextPosition, out homeGround, 4f, agent.areaMask)
                    ? homeGround.position : agent.nextPosition;
                hasHome = true;
            }
            UpdateHoverHeight(Time.time, Time.deltaTime);
        }
        if (TargetConcealedByWater) { visible = false; CancelPendingShot(); }
        if (currentState == AIState.Hit)
        {
            if (Time.time < stunUntil) return;
            currentState = AIState.Search;
            nextThink = 0f;
        }
        if (operationEnemy != null && operationEnemy.Tick(Time.deltaTime)) return;
        if (Time.time >= nextThink)
        {
            nextThink = Time.time + decisionInterval * Random.Range(0.85f, 1.25f);
            if (archetype != null && archetype.OwnsMovement)
            {
                visible = CanSeePlayer(true);
                if (visible) { lastSeenPoint = playerTarget.position; lastSeenAt = Time.time; if (squad != null) squad.ReportSight(this,playerTarget,lastSeenPoint,Time.time); }
            }
            else Think();
        }
        if(archetype!=null && archetype.Tick(Time.time,Time.deltaTime,TargetConcealedByWater))return;
        if (visible && playerTarget != null) Face(playerTarget.position - transform.position);
        else if (CanNavigate && agent.velocity.sqrMagnitude > 0.05f) Face(agent.velocity);
        if (!attackSchedule.IsPending) UpdateMovementAnimation();
        if (attackSchedule.IsPending)
        {
            Vector3 lockedAim;
            if (attackSchedule.TryRelease(Time.time, out lockedAim))
            {
                if (CanSeePlayer(false)) FireAtLockedPoint(lockedAim);
                else CancelPendingShot();
            }
        }
        else if (visible && currentState == AIState.Engage && CanNavigate && !agent.pathPending)
        {
            Vector3 aim = playerCollider != null ? playerCollider.bounds.center : playerTarget.position + Vector3.up;
            if (attackSchedule.TryBegin(Time.time, EffectiveFireInterval, EffectiveWindup, aim, EffectiveBurstCount, burstInterval))
            {
                Stop();
                Play(attackHash);
                if (shotFeedback != null) shotFeedback.BeginCharge(firePoint, aim, EffectiveWindup);
            }
        }
    }
    private bool CanSeePlayer(bool useFieldOfView)
    {
        if (playerTarget == null || firePoint == null || (playerHealth != null && playerHealth.IsDead)
            || TargetConcealedByWater) return false;
        Vector3 aim = playerCollider != null ? playerCollider.bounds.center : playerTarget.position + Vector3.up;
        Vector3 direction = aim - firePoint.position;
        if (direction.sqrMagnitude > detectionRange * detectionRange) return false;
        Vector3 planar = direction; planar.y = 0f;
        if (useFieldOfView && Time.time - lastSeenAt > memoryDuration && planar.sqrMagnitude > 16f
            && Vector3.Angle(transform.forward, planar) > fieldOfView * 0.5f) return false;
        RaycastHit hit;
        return hitscan.TryGetHit(new Ray(firePoint.position, direction.normalized), direction.magnitude + 0.1f,
            hitMask, transform, out hit, IgnoreAllyForVision) && hit.collider.transform.IsChildOf(playerTarget);
    }

    private bool AllyBlocksFire()
    {
        if (playerTarget == null || firePoint == null) return false;
        Vector3 aim = playerCollider != null ? playerCollider.bounds.center : playerTarget.position + Vector3.up;
        Vector3 delta = aim - firePoint.position;
        RaycastHit hit;
        return hitscan.TryGetHit(new Ray(firePoint.position, delta.normalized), delta.magnitude + 0.1f,
            hitMask, transform, out hit) && IsEnemyCollider(hit.collider);
    }
    private void Think()
    {
        // Agent avoidance can nudge even a valid path beyond the shore. Repair only this
        // agent's runtime position, never terrain or the baked mesh.
        NavMeshHit habitatGround;
        // Test the navigation surface, not the hovering agent's baseOffset-adjusted height.
        if (habitat != null && CanNavigate
            && NavMesh.SamplePosition(agent.nextPosition, out habitatGround, Mathf.Max(4f, agent.baseOffset + 1f), agent.areaMask)
            && !habitat.Allows(habitatGround.position, waterZone, arena))
        {
            Vector3 safeGround;
            if (habitat.TryProject(habitatGround.position, waterZone, arena, agent.areaMask, out safeGround, 12f))
            {
                CancelPendingShot();
                if (!agent.Warp(safeGround)) { Stop(); return; }
                agent.ResetPath();
            }
            else { CancelPendingShot(); Stop(); return; }
        }
        if (habitat != null && !habitat.GroundedMovement && habitat.IsWater && waterZone != null && CanNavigate)
        {
            Vector3 surface;
            NavMeshHit ground;
            if (waterZone.TryGetSurfacePoint(transform.position, out surface)
                && NavMesh.SamplePosition(agent.nextPosition, out ground, 12f, agent.areaMask))
                waterHeightOffset = Mathf.Max(0f, surface.y - ground.position.y);
        }
        visible = CanSeePlayer(true);
        if (!visible)
        {
            CancelPendingShot();
            if (encounterChapter >= 13 && squad != null && health.CurrentHealth < health.MaxHealth*retreatHealthFraction)
            {
                Vector3 regroup = squad.Formation(this,lastSeenPoint,home,true,Time.time);
                if ((regroup-home).sqrMagnitude > 1f) { currentState = AIState.Retreat; Navigate(regroup); return; }
            }
            Vector3 shared;
            if (!TargetConcealedByWater && squad != null && squad.TryKnown(playerTarget,Time.time,out shared)) { lastSeenPoint = shared; lastSeenAt = Time.time-memoryDuration+.5f; }
            if (!TargetConcealedByWater && Time.time - lastSeenAt <= memoryDuration)
            {
                currentState = AIState.Search;
                // Last known position still respects the enemy's own habitat.
                Navigate(lastSeenPoint);
            }
            else
            {
                if (squad != null && squad.TryObjective(out shared)) { currentState = AIState.Pursue; Navigate(shared); return; }
                currentState = AIState.Patrol;
                if (Time.time >= nextPatrol || (CanNavigate && !agent.pathPending && agent.remainingDistance < 1f))
                {
                    nextPatrol = Time.time + Random.Range(3f, 6f);
                    Navigate(EnemyTactics.Slot(home, identity, Random.Range(2f, patrolRadius), Random.Range(-180f, 180f)));
                }
            }
            return;
        }
        lastSeenPoint = playerTarget.position;
        lastSeenAt = Time.time;
        if (squad != null) squad.ReportSight(this,playerTarget,lastSeenPoint,Time.time);
        Vector3 delta = playerTarget.position - transform.position; delta.y = 0f;
        float distance = delta.magnitude;
        float radius = preferredRange;
        float angle = 0f;
        bool retreat = health.CurrentHealth < health.MaxHealth * retreatHealthFraction;
        bool allyBlocking = distance <= attackRange && AllyBlocksFire();
        if (retreat) radius = attackRange + 3f;
        else if (encounterChapter >= 4 && role == EnemyTactics.Role.Flanker && (encounterChapter < 8 || squad == null || squad.Coordinated(Time.time))) angle = flankSide*(encounterChapter >= 8 ? 60f : 32f);
        if (allyBlocking) angle += identity % 2 == 0 ? 45f : -45f;
        Vector3 separation = GetSeparation();
        // Approach from the current lane, with a modest fixed flank. Stable positions allow readable attacks.
        Vector3 outward = -delta.normalized;
        if(outward.sqrMagnitude < .1f) outward = transform.forward;
        Vector3 goal = lastSeenPoint + Quaternion.Euler(0,angle,0)*outward*radius + separation;
        if (squad != null) goal = squad.Formation(this,lastSeenPoint,goal,retreat,Time.time);
        currentState = retreat ? AIState.Retreat : distance > attackRange ? AIState.Pursue
            : allyBlocking || separation.sqrMagnitude > 0.5f || distance < 3f ? AIState.Reposition : AIState.Engage;
        if (archetype != null && archetype.Kind == BeachEnemyKind.Shield && squad != null && (goal-transform.position).sqrMagnitude > 9f) currentState = AIState.Reposition;
        if (currentState != AIState.Engage) CancelPendingShot();
        if (!attackSchedule.IsPending)
        {
            Vector3 toGoal = transform.position - goal; toGoal.y = 0f;
            if (currentState == AIState.Engage && distance >= preferredRange - 1f) Stop();
            else Navigate(goal);
        }
    }
    private Vector3 GetSeparation()
    {
        Vector3 offset = Vector3.zero;
        for (int i = 0; i < activeEnemies.Count; i++)
        {
            EnemyAI other = activeEnemies[i];
            if (other == null || other == this || other.currentState == AIState.Dead) continue;
            offset += EnemyTactics.Separation(transform.position, other.transform.position, identity, other.identity, separationRadius);
        }
        return Vector3.ClampMagnitude(offset * 2.2f, 3f);
    }
    private bool Navigate(Vector3 desired)
    {
        if (!CanNavigate) return false;
        if (arena != null) desired = arena.Clamp(desired, 2f);
        NavMeshHit hit;
        for (int i = 0; i < 5; i++)
        {
            Vector3 candidate = i == 0 ? desired : EnemyTactics.Slot(desired, identity + i, 1f + i * 0.7f, 0f);
            if (arena != null) candidate = arena.Clamp(candidate, 2f);
            if (habitat != null)
            {
                Vector3 projected;
                if (!habitat.TryProject(candidate, waterZone, arena, agent.areaMask, out projected)) continue;
                candidate = projected;
            }
            if (!NavMesh.SamplePosition(candidate, out hit, 3f, agent.areaMask)) continue;
            if (arena != null && !arena.Contains(hit.position, 1.5f)) continue;
            if (habitat != null ? !habitat.Allows(hit.position, waterZone, arena)
                : waterZone != null && !waterZone.IsDryGround(hit.position)) continue;
            if (!agent.CalculatePath(hit.position, navigationPath) || navigationPath.status != NavMeshPathStatus.PathComplete) continue;
            if (habitat != null && !habitat.AllowsPath(navigationPath, waterZone, arena)) continue;
            agent.isStopped = false;
            return agent.SetPath(navigationPath);
        }
        Stop();
        return false;
    }
    private void Stop() { if (CanNavigate) agent.isStopped = true; }
    private void UpdateHoverHeight(float now, float deltaTime)
    {
        if (!CanNavigate) return;
        if (habitat != null && habitat.GroundedMovement) { agent.baseOffset = 0f; return; }
        float height = personalHeight + waterHeightOffset + Mathf.Sin(now * hoverBobSpeed + bobPhase) * hoverBobAmplitude;
        agent.baseOffset = Mathf.Lerp(agent.baseOffset, height, deltaTime * 3f);
    }
    private void UpdateMovementAnimation()
    {
        Vector3 velocity = CanNavigate && !agent.isStopped ? agent.velocity : Vector3.zero;
        velocity.y = 0f;
        bool moving = velocity.sqrMagnitude > .02f;
        if (directionalAnimation)
        {
            Vector3 local = moving ? transform.InverseTransformDirection(velocity) / Mathf.Max(.1f, agent.speed) : Vector3.zero;
            Vector2 direction = Vector2.ClampMagnitude(new Vector2(local.x, local.z), 1f);
            animator.SetFloat(MoveXHash, direction.x); animator.SetFloat(MoveZHash, direction.y);
        }
        Play(moving ? moveHash : idleHash);
    }
    private void Play(int hash)
    {
        if (!animator.HasState(0, hash)) return;
        bool currentMatches = animator.GetCurrentAnimatorStateInfo(0).shortNameHash == hash;
        bool nextMatches = animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).shortNameHash == hash;
        if (playedHash == hash && (currentMatches || nextMatches)) return;
        playedHash = hash;
        animator.CrossFadeInFixedTime(hash, 0.12f, 0);
    }
    private void Face(Vector3 direction)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), Time.deltaTime * 6f);
    }
    private void HandleTakeDamage(float amount)
    {
        if (soundscape != null) soundscape.Play(BeachAudioCue.Hit, transform.position);
        if (health.IsDead || currentState == AIState.Dead) return;
        // A held automatic weapon must not indefinitely reset every enemy's windup.
        if (Time.time < nextHitReaction) return;
        nextHitReaction = Time.time + hitReactionCooldown;
        currentState = AIState.Hit;
        stunUntil = Time.time + hitStunDuration;
        CancelPendingShot();
        attackSchedule.DelayUntil(stunUntil + .15f);
        Stop();
        Play(hitHash);
    }
    private void HandleDeath()
    {
        if (squad != null) squad.MemberDied(this,Time.time);
        if (soundscape != null) soundscape.Play(BeachAudioCue.EnemyDeath, transform.position);
        currentState = AIState.Dead;
        CancelPendingShot();
        Stop();
        agent.enabled = false;
        foreach (var collider in GetComponentsInChildren<Collider>()) collider.enabled = false;
        Play(deathHash);
        StartCoroutine(FallToGroundRoutine());
        Destroy(gameObject, 3f);
    }
    private IEnumerator FallToGroundRoutine()
    {
        float speed = 0f;
        float ground = transform.position.y - personalHeight;
        RaycastHit hit;
        if (Physics.Raycast(transform.position, Vector3.down, out hit, 50f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            ground = hit.point.y + 0.2f;
        while (transform.position.y > ground)
        {
            speed += 25f * Time.deltaTime;
            Vector3 position = transform.position;
            position.y = Mathf.Max(ground, position.y - speed * Time.deltaTime);
            transform.position = position;
            yield return null;
        }
    }
    private void FireAtLockedPoint(Vector3 aimPoint)
    {
        if (firePoint == null || playerTarget == null || TargetConcealedByWater) return;
        if (soundscape != null) soundscape.Play(BeachAudioCue.EnemyAttack, firePoint.position);
        Vector3 direction = (aimPoint - firePoint.position).normalized;
        if (shotFeedback != null) shotFeedback.CancelCharge();
        BeachEnemyBolt.Launch(transform,playerTarget,firePoint.position,aimPoint,shotDamage,hitMask,shotRange,waterZone);
        BeachVfx.Play(BeachVfx.Cue.Muzzle,firePoint.position,direction);
    }
    private void CancelPendingShot()
    {
        attackSchedule.CancelPending();
        if (shotFeedback != null) shotFeedback.CancelCharge();
    }
    public void SetEncounterActive(bool active)
    {
        encounterActive = active;
        if (!active) { CancelPendingShot(); if(archetype!=null)archetype.Cancel(); Stop(); }
    }
    private void OnDisable()
    {
        if (decoyOriginal != null)
        {
            var original = decoyOriginal; var originalRefuge = decoyRefuge;
            decoyOriginal = null; decoyRefuge = null; ConfigureTarget(original, originalRefuge);
        }
        activeEnemies.Remove(this);
        if (health != null) { health.OnDeath -= HandleDeath; health.OnTakeDamageEvent -= HandleTakeDamage; }
        CancelPendingShot();
    }
}
