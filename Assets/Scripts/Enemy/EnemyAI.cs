using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent), typeof(Animator), typeof(Health))]
[DefaultExecutionOrder(200)]
public partial class EnemyAI : MonoBehaviour
{
    // Keep the original serialized values 0 / 1 / 2.
    public enum AIState
    {
        ChaseAndAttack = 0,
        Hit = 1,
        Dead = 2,
        Patrol,
        Search,
        Pursue,
        Engage,
        Reposition,
        Retreat
    }

    [Header("状态（运行时）")]
    [SerializeField]
    private AIState currentState = AIState.Patrol;
    [SerializeField]
    private EnemyTactics.Role role;
    [Header("感知 / 决策")]
    [SerializeField, Min(1f)]
    private float detectionRange = 28f;
    [SerializeField, Range(30f, 360f)]
    private float fieldOfView = 170f;
    [SerializeField, Min(0f)]
    private float memoryDuration = 5f;
    [SerializeField, Min(0.1f)]
    private float decisionInterval = 0.3f;
    [SerializeField, Min(1f)]
    private float patrolRadius = 6f;
    [Header("选位 / 分散")]
    [SerializeField]
    private float attackRange = 10f;
    [SerializeField]
    private float maintainDistance = 6f;
    [SerializeField, Min(0.5f)]
    private float separationRadius = 2.4f;
    [SerializeField, Range(0f, 1f)]
    private float retreatHealthFraction = 0.25f;
    [Header("射击：一次蓄力只释放一个可躲避弹道")]
    [SerializeField]
    private Transform firePoint;
    [SerializeField, Min(0f)]
    private float shotDamage = 10f;
    [SerializeField, Min(1f)]
    private float shotRange = 100f;
    [SerializeField]
    private LayerMask hitMask = Physics.DefaultRaycastLayers;
    [SerializeField, Min(0.1f)]
    private float fireRate = 2f;
    [SerializeField, Min(0f)]
    private float attackWindup = 0.45f;
    [SerializeField]
    private ShotFeedback shotFeedback;
    [SerializeField]
    private float hitStunDuration = 0.5f;
    [SerializeField, Min(0.1f)]
    private float hitReactionCooldown = 0.9f;
    [Header("渐进火力：fireRate 表示两轮攻击之间的秒数")]
    [SerializeField]
    private Vector3 roleIntervalMultipliers = new Vector3(1f, 0.82f, 1.12f);
    [SerializeField, Min(1f)]
    private float openingIntervalMultiplier = 1.6f;
    [SerializeField, Min(1f)]
    private float openingWindupMultiplier = 1.35f;
    [SerializeField, Min(2)]
    private int fullPressureChapter = 10;
    [SerializeField, Range(1, 3)]
    private int burstCount = 1;
    [SerializeField, Min(2)]
    private int burstFromChapter = 4;
    [SerializeField, Range(0.1f, 0.4f)]
    private float burstInterval = 0.22f;
    [Header("Boss 连射配置")]
    [SerializeField]
    private Vector3 bossIntervals = new Vector3(1.8f, 1.55f, 1.35f);
    [SerializeField]
    private Vector3Int bossBurstCounts = new Vector3Int(3, 3, 4);
    [SerializeField]
    private Vector3 bossDamage = new Vector3(14f, 16f, 18f);
    [SerializeField, Range(0.5f, 1f)]
    private float enrageIntervalMultiplier = 0.82f;
    [SerializeField, Range(1f, 1.5f)]
    private float enrageDamageMultiplier = 1.2f;
    [Header("低空悬浮：每个实例有独立高度 / 速度 / 相位")]
    [SerializeField, Min(0.2f)]
    private float flightHeight = 1.4f;
    [SerializeField, Min(0f)]
    private float heightVariation = 0.4f;
    [SerializeField]
    private float hoverBobAmplitude = 0.12f;
    [SerializeField]
    private float hoverBobSpeed = 1.6f;
    [Header("Controller 中真实的状态名")]
    [SerializeField]
    private string idleAnimation = "Idle";
    [SerializeField]
    private string moveAnimation = "Swarm09_MoveBWD";
    [SerializeField]
    private string backwardMoveAnimation = "Walk Back";
    [SerializeField]
    private string attackAnimation = "Swarm09_Attack";
    [SerializeField]
    private string hitAnimation = "Swarm09_GetHit";
    [SerializeField]
    private string deathAnimation = "Die";
    private static readonly List<EnemyAI> activeEnemies = new List<EnemyAI>();
    private static int nextIdentity;
    private static readonly System.Predicate<Collider> IgnoreAllyForVision = IsEnemyCollider;

    private static bool IsEnemyCollider(Collider collider) => collider.GetComponentInParent<EnemyAI>() != null;

    public static IReadOnlyList<EnemyAI> ActiveEnemies => activeEnemies;

    public AIState State => currentState;

    internal int SpawnIdentity => identity;

    public bool TrainingDummy { get; set; }

    public EnemyTactics.Role TacticalRole => role;

    public Transform CombatTarget => playerTarget;

    public bool SharesSquad(EnemyAI other) => other != null && (squad == null ? other.squad == null : squad == other.squad);

    private EnemySquadCoordinator squad;
    private int flankSide = 1;

    public bool TargetVisible => visible;

    public bool IsDecoyed => decoyOriginal != null;

    public bool IsBossCombat => configuredBossTier > 0 || bossController != null;

    public void InterruptAttack(float seconds)
    {
        if (currentState == AIState.Dead) return;
        EndSpecialAttack();
        CancelPendingShot();
        if (archetype != null)
        {
            archetype.Cancel();
        }

        if (elite != null) elite.Cancel();

        currentState = AIState.Hit;
        stunUntil = Mathf.Max(stunUntil, Time.time + Mathf.Clamp(seconds, 0.1f, 1.5f));
        Stop();
    }

    public bool HasTargetMemory => visible || Time.time - lastSeenAt <= memoryDuration;

    public Vector3 LastKnownTarget => lastSeenPoint;

    public Vector3 SearchDestination
    {
        get
        {
            Vector3 point;
            return HasTargetMemory ? lastSeenPoint : squad != null && squad.TryObjective(out point) ? point : home;
        }
    }

    public bool TrySpecialAttack(float now, float duration) => squad != null ? squad.TrySpecial(this, now, duration) : EnemySquadPressure.TrySpecial(this, now, duration, encounterChapter);

    public EnemySquadRules.Duty SquadDuty => squad != null ? squad.Duty(this, Time.time) : EnemySquadRules.Duty.Front;

    public void BindSquad(EnemySquadCoordinator value, EnemyTactics.Role assignment, int side)
    {
        if (squad != null && squad != value)
        {
            squad.Unregister(this);
        }

        squad = value;
        role = assignment;
        flankSide = side;
        cadence = Mathf.Max(0.65f, roleIntervalMultipliers[(int)role]);
        preferredRange = Mathf.Clamp(maintainDistance + (role == EnemyTactics.Role.Sentinel ? 1.3f : 0f), 3f, attackRange - 1f);
        UpdateMovementProfile();
    }

    private Transform decoyOriginal;
    private PlayerWaterRefuge decoyRefuge;
    private float decoyUntil;

    public bool TryDecoy(Transform target, float until)
    {
        if (target == null || currentState == AIState.Dead || configuredBossTier > 0 || GetComponent<BeachBossController>() != null || operationEnemy != null)
        {
            return false;
        }

        if (decoyOriginal == null)
        {
            decoyOriginal = playerTarget;
            decoyRefuge = refuge;
        }

        decoyUntil = until;
        ConfigureTarget(target, null);
        lastSeenPoint = target.position;
        lastSeenAt = Time.time;
        return true;
    }

    public void ClearDecoy(Transform target)
    {
        if (decoyOriginal == null || playerTarget != target) return;
        var original = decoyOriginal;
        var originalRefuge = decoyRefuge;
        decoyOriginal = null;
        decoyRefuge = null;
        ConfigureTarget(original, originalRefuge);
    }

    private int identity;
    private NavMeshAgent agent;
    private Animator animator;
    [SerializeField]
    private Animator animatedRig;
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
    private Vector3 home;
    private Vector3 lastSeenPoint;
    private BeachAudio soundscape;
    private float lastSeenAt = float.NegativeInfinity;
    private float nextThink;
    private float nextPatrol;
    private float stunUntil;
    private float personalHeight;
    private float bobPhase;
    private float preferredRange;
    private float cadence;
    private float baseSpeed;
    private float waterHeightOffset;
    private bool visible;
    private bool hasHome;
    private bool encounterActive = true;
    private int encounterChapter = 1;
    private int encounterWave = 1;
    private int configuredBossTier;
    private bool bossEnraged;
    private float nextHitReaction;
    private float baseDecisionInterval;
    private Vector3 lastNavigationGoal;
    private float nextPathRefresh;
    private Vector3 crowdBase;
    private Vector3 crowdDestination;
    private Vector3 reservedNavigationPoint;
    private float crowdChoiceUntil;
    private bool hasCrowdChoice;
    private bool hasNavigationGoal;
    private float shieldFacingUntil;
    private Quaternion shieldAttackFacing;

    private bool ShieldFacingLocked => archetype != null && archetype.Kind == BeachEnemyKind.Shield && !IsBossCombat && Time.time < shieldFacingUntil;

    private float PressureProgress => encounterChapter <= 3 ? 0f : encounterChapter <= 7 ? 0.4f : encounterChapter <= Mathf.Max(12, fullPressureChapter + 2) ? 0.65f : encounterChapter <= 18 ? 0.75f : 0.85f;

    private float FireIntervalMultiplier => encounterChapter <= 3 ? Mathf.Max(1f, openingIntervalMultiplier - 0.15f * (encounterWave - 1)) : Mathf.Lerp(openingIntervalMultiplier, 1f, PressureProgress);

    public float EffectiveFireInterval => configuredBossTier > 0 ? bossIntervals[configuredBossTier - 1] * (bossEnraged ? enrageIntervalMultiplier : 1f) : fireRate * cadence * FireIntervalMultiplier;

    public float EffectiveWindup => Mathf.Max(0.55f, attackWindup * Mathf.Lerp(openingWindupMultiplier, 1f, PressureProgress));

    public int EffectiveBurstCount => configuredBossTier > 0 ? Mathf.Clamp(bossBurstCounts[configuredBossTier - 1], 1, 4) : encounterChapter >= burstFromChapter ? burstCount : 1;

    public void ConfigureChapterPressure(int chapter)
    {
        encounterChapter = Mathf.Clamp(chapter, 1, BeachChapterCatalog.ChapterCount);
        encounterWave = 1;
        decisionInterval = EnemyTactics.DecisionInterval(baseDecisionInterval, encounterChapter);
        UpdateMovementProfile();
    }

    public void ConfigureStagePressure(int chapter, int wave)
    {
        ConfigureChapterPressure(chapter);
        encounterWave = Mathf.Clamp(wave, 1, 3);
    }

    private void UpdateMovementProfile()
    {
        if (agent == null || baseSpeed <= 0f || configuredBossTier > 0) return;
        float speed = baseSpeed * EnemyTactics.MovementMultiplier(role, encounterChapter);
        var status = GetComponent<BeachEnemyStatus>();
        if (status != null)
        {
            status.SetBaseMovementSpeed(speed);
        }
        else
        {
            agent.speed = speed;
        }

        agent.acceleration = Mathf.Max(agent.acceleration, 24f);
        agent.angularSpeed = Mathf.Max(agent.angularSpeed, 540f);
    }

    private int idleHash;
    private int moveHash;
    private int backwardMoveHash;
    private int attackHash;
    private int hitHash;
    private int deathHash;
    private int playedHash;
    private static readonly int MoveXHash = Animator.StringToHash("MoveX");
    private static readonly int MoveZHash = Animator.StringToHash("MoveZ");
    private bool directionalAnimation;

    private bool CanNavigate => agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh;

    private bool TargetConcealedByWater => refuge != null && playerTarget == refuge.transform && refuge.IsInWater && (habitat == null || !habitat.IsWater);

    private BeachEnemyArchetype archetype;
    private BeachEliteController elite;
    private BeachBossController bossController;
    private BeachOperationEnemy operationEnemy;
    private readonly Vector3[] chargeCorners = new Vector3[32];
    private Vector3 chargeRepositionGoal;
    private float nextChargeReposition;
    private bool chargeRepositionValid;

    public void BindOperation(BeachOperationEnemy role) => operationEnemy = role;

    public void BindElite(BeachEliteController value) => elite = value;

    public bool OperationInterrupted => !encounterActive || currentState == AIState.Dead || currentState == AIState.Hit && Time.time < stunUntil;

    public bool CombatActionsActive => isActiveAndEnabled && encounterActive && currentState != AIState.Dead;

    public bool ArchetypeMove(Vector3 point)
    {
        if (squad != null && !IsBossCombat && HasTargetMemory && (archetype == null || !archetype.OwnsMovement) && (elite == null || elite.Phase == 0))
        {
            point = squad.Formation(this, lastSeenPoint, point, health != null && health.CurrentHealth < health.MaxHealth * retreatHealthFraction, Time.time);
        }
        currentState = AIState.Pursue;
        bool moved = Navigate(point);
        UpdateMovementAnimation();
        return moved;
    }

    public void ArchetypeStop()
    {
        if (CanSpread && (GetSeparation().sqrMagnitude > 0.04f || CrowdPressure(transform.position) > 0.25f))
        {
            currentState = AIState.Reposition;
            Navigate(transform.position);
            UpdateMovementAnimation();
            return;
        }

        Stop();
        UpdateMovementAnimation();
    }

    public void BossActionStop()
    {
        CancelPendingShot();
        Stop();
    }

    public void ArchetypeRecover()
    {
        CancelPendingShot();
        Stop();
        Play(hitHash);
    }

    public void EndSpecialAttack()
    {
        EnemySquadPressure.Release(this);
        if (squad != null)
        {
            squad.ReleaseSpecial(this);
        }
    }

    public Vector3 PredictTargetPosition(float seconds)
    {
        Vector3 known;
        return squad != null && squad.TryKnown(playerTarget, Time.time, out known) ? squad.Predict(playerTarget, Time.time, seconds) : lastSeenPoint;
    }

    public Vector3 PursuitDestination(float range)
    {
        Vector3 observed = PredictTargetPosition(0.2f);
        if (role == EnemyTactics.Role.Flanker && squad != null && squad.Coordinated(Time.time))
        {
            return EnemyTactics.FlankPoint(observed, observed - transform.position, flankSide, range);
        }

        Vector3 outward = transform.position - observed;
        outward.y = 0f;
        return observed + outward.normalized * range;
    }

    public bool TryChargeDestination(Vector3 direction, float distance, out Vector3 destination)
    {
        destination = transform.position;
        if (!CanNavigate) return false;
        return EnemyTactics.TryChargeDestination(
            agent.nextPosition,
            direction,
            distance,
            NavigationFilter,
            habitat,
            waterZone,
            arena,
            navigationPath,
            out destination
        );
    }

    public bool HasChargeEscape(Vector3 direction, float distance)
    {
        if (playerTarget == null || agent == null) return false;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.01f) return false;
        NavMeshHit start;
        NavMeshHit end;
        NavMeshHit edge;
        if (!NavMesh.SamplePosition(playerTarget.position, out start, 1.5f, NavigationFilter) || Mathf.Abs(start.position.y - playerTarget.position.y) > 1.5f)
        {
            return false;
        }

        Vector3 side = Vector3.Cross(Vector3.up, direction.normalized);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector3 desired = start.position + side * distance * sign;
            if (!NavMesh.SamplePosition(desired, out end, 0.2f, NavigationFilter) || (end.position - desired).sqrMagnitude > 0.04f)
            {
                continue;
            }

            if (!NavMesh.Raycast(start.position, end.position, out edge, NavigationFilter)) return true;
        }

        return false;
    }

    public bool TryChargeRepositionDestination(float preferredRange, float minimumRange, out Vector3 destination)
    {
        destination = transform.position;
        if (agent == null || navigationPath == null || playerTarget == null) return false;
        Vector3 observed = PredictTargetPosition(0.2f);
        Vector3 outward = transform.position - observed;
        outward.y = 0f;
        if (outward.sqrMagnitude < 0.01f)
        {
            outward = transform.forward;
        }

        outward.Normalize();
        for (int i = 0; i < 9; i++)
        {
            float angle = i == 0 ? 0f : (i + 1) / 2 * 45f * (i % 2 == 0 ? -1f : 1f) * flankSide;
            Vector3 desired = observed + Quaternion.Euler(0f, angle, 0f) * outward * preferredRange;
            if (!EnemyTactics.TryNavigationPath(
                transform.position,
                desired,
                identity,
                NavigationFilter,
                habitat,
                waterZone,
                arena,
                navigationPath
            ))
            {
                continue;
            }

            int count = navigationPath.GetCornersNonAlloc(chargeCorners);
            if (count == 0 || count == chargeCorners.Length) continue;
            Vector3 ground = chargeCorners[count - 1];
            Vector3 offset = ground - observed;
            offset.y = 0f;
            NavMeshHit edge;
            if (offset.magnitude < minimumRange || offset.magnitude > preferredRange + 1f || NavMesh.Raycast(ground, observed, out edge, NavigationFilter))
            {
                continue;
            }

            destination = ground;
            return true;
        }

        return false;
    }

    public bool ArchetypeChargeReposition(float preferredRange, float minimumRange)
    {
        if (!CanNavigate) return false;
        Vector3 known = PredictTargetPosition(0.2f);
        Vector3 offset = chargeRepositionGoal - known;
        offset.y = 0f;
        if (Time.time >= nextChargeReposition || chargeRepositionValid && offset.magnitude < minimumRange)
        {
            nextChargeReposition = Time.time + 0.35f;
            chargeRepositionValid = TryChargeRepositionDestination(preferredRange, minimumRange, out chargeRepositionGoal);
        }

        return ArchetypeMove(chargeRepositionValid ? chargeRepositionGoal : PursuitDestination(preferredRange));
    }

    private NavMeshQueryFilter NavigationFilter => new NavMeshQueryFilter {
        agentTypeID = agent.agentTypeID,
        areaMask = agent.areaMask
    };

    public void BeginSkillTell()
    {
        if (currentState == AIState.Dead) return;
        CancelPendingShot();
        Stop();
        Play(attackHash);
    }

    public void ArchetypeFace(Vector3 direction)
    {
        if (bossController != null && bossController.OwnsCombat) return;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.LookRotation(direction);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRegistry()
    {
        activeEnemies.Clear();
        nextIdentity = 0;
    }

    private void Awake()
    {
        baseDecisionInterval = decisionInterval;
        agent = GetComponent<NavMeshAgent>();
        navigationPath = new NavMeshPath();
        animator = animatedRig != null ? animatedRig : GetComponent<Animator>();
        health = GetComponent<Health>();
        habitat = GetComponent<EnemyHabitat>();
        archetype = GetComponent<BeachEnemyArchetype>();
        bossController = GetComponent<BeachBossController>();
        if (shotFeedback == null)
        {
            shotFeedback = GetComponent<ShotFeedback>();
        }

        baseSpeed = agent.speed > 0.1f ? agent.speed : 3.6f;
        idleHash = Animator.StringToHash(idleAnimation);
        moveHash = Animator.StringToHash(moveAnimation);
        backwardMoveHash = Animator.StringToHash(backwardMoveAnimation);
        attackHash = Animator.StringToHash(attackAnimation);
        hitHash = Animator.StringToHash(hitAnimation);
        deathHash = Animator.StringToHash(deathAnimation);
        bool moveX = false;
        bool moveZ = false;
        foreach (var parameter in animator.runtimeAnimatorController != null ? animator.parameters : System.Array.Empty<AnimatorControllerParameter>())
        {
            if (parameter.type != AnimatorControllerParameterType.Float) continue;
            moveX |= parameter.nameHash == MoveXHash;
            moveZ |= parameter.nameHash == MoveZHash;
        }

        directionalAnimation = moveX && moveZ;
        animator.applyRootMotion = false;
    }

    private void OnEnable()
    {
        ResetReusedBody();
        if (soundscape == null)
        {
            soundscape = BeachAudio.FindInScene(this);
        }

        encounterActive = true;
        identity = nextIdentity++;
        if (!activeEnemies.Contains(this))
        {
            activeEnemies.Add(this);
        }

        health.OnDeath += HandleDeath;
        health.OnTakeDamageEvent += HandleTakeDamage;
        squad = null;
        role = EnemyTactics.Role.Skirmisher;
        personalHeight = Mathf.Max(0.4f, flightHeight + Random.Range(-heightVariation, heightVariation));
        if (habitat != null)
        {
            personalHeight = Random.Range(habitat.FlightHeightRange.x, habitat.FlightHeightRange.y);
        }

        waterHeightOffset = 0f;
        bobPhase = Random.Range(0f, Mathf.PI * 2f);
        preferredRange = Mathf.Clamp(maintainDistance + (role == EnemyTactics.Role.Sentinel ? 1.3f : 0f), 3f, attackRange - 1f);
        cadence = Mathf.Max(0.5f, roleIntervalMultipliers[(int)role]) * (1f + (identity % 5) * 0.025f);
        encounterChapter = encounterWave = 1;
        configuredBossTier = 0;
        bossEnraged = false;
        nextHitReaction = shieldFacingUntil = 0f;
        decisionInterval = EnemyTactics.DecisionInterval(baseDecisionInterval, encounterChapter);
        UpdateMovementProfile();
        nextPathRefresh = nextChargeReposition = 0f;
        chargeRepositionValid = false;
        hasCrowdChoice = hasNavigationGoal = false;
        crowdChoiceUntil = 0f;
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
        if (player != null)
        {
            ConfigureTarget(player.transform, player.GetComponent<PlayerWaterRefuge>());
        }
    }

    public void ConfigureBossCombat(int tier, bool enraged)
    {
        configuredBossTier = Mathf.Clamp(tier, 1, 3);
        bossEnraged = enraged;
        shotDamage = bossDamage[configuredBossTier - 1] * (enraged ? enrageDamageMultiplier : 1f);
        if (agent != null)
        {
            var status = GetComponent<BeachEnemyStatus>();
            float speed = baseSpeed * (enraged ? 1.18f : 1f);
            if (status != null)
            {
                status.SetBaseMovementSpeed(speed);
            }
            else
            {
                agent.speed = speed;
            }
        }
    }

    public void ConfigureTarget(Transform target, PlayerWaterRefuge playerRefuge)
    {
        if (playerTarget != target)
        {
            EndSpecialAttack();
            CancelPendingShot();
            visible = false;
            lastSeenAt = float.NegativeInfinity;
            nextThink = nextChargeReposition = 0f;
            chargeRepositionValid = false;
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
        ClearHitLean();
        if (poseHeld && Time.time >= poseHoldUntil) ReleaseImpactPose();
        if (TrainingDummy)
        {
            if (currentState == AIState.Hit && Time.time >= stunUntil)
            {
                currentState = AIState.Patrol;
            }

            return;
        }

        if (!encounterActive || currentState == AIState.Dead) return;
        if (bossController != null && bossController.OwnsCombat) return;
        if (decoyOriginal != null && (Time.time >= decoyUntil || playerTarget == null))
        {
            var original = decoyOriginal;
            var originalRefuge = decoyRefuge;
            decoyOriginal = null;
            decoyRefuge = null;
            ConfigureTarget(original, originalRefuge);
        }

        if (CanNavigate)
        {
            if (!hasHome)
            {
                NavMeshHit homeGround;
                home = NavMesh.SamplePosition(agent.nextPosition, out homeGround, 4f, agent.areaMask) ? homeGround.position : agent.nextPosition;
                hasHome = true;
            }

            UpdateHoverHeight(Time.time, Time.deltaTime);
        }

        if (TargetConcealedByWater)
        {
            visible = false;
            CancelPendingShot();
        }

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
            if (elite != null && elite.OwnsMovement || archetype != null && archetype.OwnsMovement)
            {
                visible = CanSeePlayer(true);
                if (visible)
                {
                    lastSeenPoint = playerTarget.position;
                    lastSeenAt = Time.time;
                    if (squad != null)
                    {
                        squad.ReportSight(this, playerTarget, lastSeenPoint, Time.time);
                    }
                }
            }
            else
            {
                Think();
            }
        }

        if (elite != null && elite.Tick(Time.deltaTime, TargetConcealedByWater)) return;
        if (archetype != null && archetype.Tick(Time.time, Time.deltaTime, TargetConcealedByWater)) return;
        if (visible && playerTarget != null)
        {
            Face(playerTarget.position - transform.position);
        }
        else if (CanNavigate && agent.velocity.sqrMagnitude > 0.05f)
        {
            Face(agent.velocity);
        }

        if (!attackSchedule.IsPending)
        {
            UpdateMovementAnimation();
        }

        if (bossController != null && bossController.UsesDragonRig) return;
        if (attackSchedule.IsPending)
        {
            Vector3 lockedAim;
            if (attackSchedule.TryRelease(Time.time, out lockedAim))
            {
                if (CanSeePlayer(false) && !AllyBlocksFire())
                {
                    FireAtLockedPoint(lockedAim);
                }
                else
                {
                    CancelPendingShot();
                }
            }
        }
        else if (visible && currentState == AIState.Engage && CanNavigate && !agent.pathPending)
        {
            Vector3 aim = playerCollider != null ? playerCollider.bounds.center : playerTarget.position + Vector3.up;
            if (Time.time >= attackSchedule.NextAttackTime && (squad != null ? squad.TryFire(this, Time.time) : EnemySquadPressure.TryFire(this, Time.time, encounterChapter)) && attackSchedule.TryBegin(Time.time, EffectiveFireInterval, EffectiveWindup, aim, EffectiveBurstCount, burstInterval))
            {
                Stop();
                Play(attackHash);
                LockShieldFacing(aim);
                if (shotFeedback != null)
                {
                    shotFeedback.BeginCharge(firePoint, aim, EffectiveWindup);
                }
            }
        }
    }

    private bool CanSeePlayer(bool useFieldOfView)
    {
        if (playerTarget == null || firePoint == null || (playerHealth != null && playerHealth.IsDead) || TargetConcealedByWater)
        {
            return false;
        }

        Vector3 aim = playerCollider != null ? playerCollider.bounds.center : playerTarget.position + Vector3.up;
        Vector3 direction = aim - firePoint.position;
        if (direction.sqrMagnitude > detectionRange * detectionRange) return false;
        Vector3 planar = direction;
        planar.y = 0f;
        if (useFieldOfView && Time.time - lastSeenAt > memoryDuration && planar.sqrMagnitude > 16f && Vector3.Angle(transform.forward, planar) > fieldOfView * 0.5f)
        {
            return false;
        }

        RaycastHit hit;
        return hitscan.TryGetHit(
            new Ray(firePoint.position, direction.normalized),
            direction.magnitude + 0.1f,
            hitMask,
            transform,
            out hit,
            IgnoreAllyForVision
        ) && hit.collider.transform.IsChildOf(playerTarget);
    }

    private bool AllyBlocksFire()
    {
        if (playerTarget == null || firePoint == null) return false;
        Vector3 aim = playerCollider != null ? playerCollider.bounds.center : playerTarget.position + Vector3.up;
        Vector3 delta = aim - firePoint.position;
        RaycastHit hit;
        return hitscan.TryGetHit(
            new Ray(firePoint.position, delta.normalized),
            delta.magnitude + 0.1f,
            hitMask,
            transform,
            out hit
        ) && IsEnemyCollider(hit.collider);
    }

    private void Think()
    {
        if (ShieldFacingLocked)
        {
            currentState = AIState.Engage;
            Stop();
            return;
        }
        // Agent avoidance can nudge even a valid path beyond the shore. Repair only this
        // agent's runtime position, never terrain or the baked mesh.
        NavMeshHit habitatGround;
        // Test the navigation surface, not the hovering agent's baseOffset-adjusted height.
        if (habitat != null && CanNavigate && NavMesh.SamplePosition(agent.nextPosition, out habitatGround, Mathf.Max(4f, agent.baseOffset + 1f), agent.areaMask) && !habitat.Allows(habitatGround.position, waterZone, arena))
        {
            Vector3 safeGround;
            if (habitat.TryProject(habitatGround.position, waterZone, arena, agent.areaMask, out safeGround, 12f))
            {
                CancelPendingShot();
                if (!agent.Warp(safeGround))
                {
                    Stop();
                    return;
                }

                agent.ResetPath();
            }
            else
            {
                CancelPendingShot();
                Stop();
                return;
            }
        }

        if (habitat != null && !habitat.GroundedMovement && habitat.IsWater && waterZone != null && CanNavigate)
        {
            Vector3 surface;
            NavMeshHit ground;
            if (waterZone.TryGetSurfacePoint(transform.position, out surface) && NavMesh.SamplePosition(agent.nextPosition, out ground, 12f, agent.areaMask))
            {
                waterHeightOffset = Mathf.Max(0f, surface.y - ground.position.y);
            }
        }

        visible = CanSeePlayer(true);
        if (!visible)
        {
            CancelPendingShot();
            if (squad != null && health.CurrentHealth < health.MaxHealth * retreatHealthFraction)
            {
                Vector3 regroup = squad.Formation(this, lastSeenPoint, home, true, Time.time);
                if ((regroup - home).sqrMagnitude > 1f)
                {
                    currentState = AIState.Retreat;
                    Navigate(regroup);
                    return;
                }
            }

            Vector3 shared;
            if (!TargetConcealedByWater && squad != null && squad.TryKnown(playerTarget, Time.time, out shared))
            {
                lastSeenPoint = shared;
                lastSeenAt = Time.time - memoryDuration + 0.5f;
            }

            if (!TargetConcealedByWater && Time.time - lastSeenAt <= memoryDuration)
            {
                currentState = AIState.Search;
                // Last known position still respects the enemy's own habitat.
                Navigate(lastSeenPoint);
            }
            else
            {
                if (squad != null && squad.TryObjective(out shared))
                {
                    currentState = AIState.Pursue;
                    Navigate(shared);
                    return;
                }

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
        if (squad != null)
        {
            squad.ReportSight(this, playerTarget, lastSeenPoint, Time.time);
        }

        Vector3 delta = playerTarget.position - transform.position;
        delta.y = 0f;
        float distance = delta.magnitude;
        float radius = preferredRange;
        float angle = 0f;
        bool retreat = health.CurrentHealth < health.MaxHealth * retreatHealthFraction;
        bool allyBlocking = distance <= attackRange && AllyBlocksFire();
        if (retreat)
        {
            radius = attackRange + 3f;
        }

        if (allyBlocking)
        {
            angle += identity % 2 == 0 ? 45f : -45f;
        }

        Vector3 separation = GetSeparation();
        Vector3 outward = -delta.normalized;
        if (outward.sqrMagnitude < 0.1f)
        {
            outward = transform.forward;
        }

        Vector3 goal = PredictTargetPosition(0.2f) + Quaternion.Euler(0, angle, 0) * outward * radius;
        if (!retreat && !allyBlocking && role == EnemyTactics.Role.Flanker && squad != null && squad.Coordinated(Time.time) && distance < attackRange + 5f)
        {
            goal = PursuitDestination(radius);
        }

        Vector3 ordinaryGoal = goal;
        if (squad != null)
        {
            goal = squad.Formation(this, lastSeenPoint, goal, retreat, Time.time);
        }

        Vector3 toGoal = transform.position - goal;
        toGoal.y = 0f;
        bool formationMove = (goal - ordinaryGoal).sqrMagnitude > 1f && toGoal.sqrMagnitude > 2.25f;
        bool flankMove = role == EnemyTactics.Role.Flanker && toGoal.sqrMagnitude > 4f && !attackSchedule.IsPending;
        currentState = retreat ? AIState.Retreat : distance > attackRange ? AIState.Pursue : allyBlocking || formationMove || separation.sqrMagnitude > 0.5f || distance < 3f || flankMove ? AIState.Reposition : AIState.Engage;
        if (archetype != null && archetype.Kind == BeachEnemyKind.Shield && squad != null && (goal - transform.position).sqrMagnitude > 9f)
        {
            currentState = AIState.Reposition;
        }

        if (currentState != AIState.Engage)
        {
            CancelPendingShot();
        }

        if (!attackSchedule.IsPending)
        {
            if (currentState == AIState.Engage && distance >= preferredRange - 1f)
            {
                Stop();
            }
            else
            {
                Navigate(goal);
            }
        }
    }

    private Vector3 GetSeparation()
    {
        Vector3 offset = Vector3.zero;
        for (int i = 0; i < activeEnemies.Count; i++)
        {
            EnemyAI other = activeEnemies[i];
            if (!CrowdPeer(other)) continue;
            offset += EnemyTactics.Separation(transform.position, other.transform.position, identity, other.identity, Clearance(other));
        }

        return Vector3.ClampMagnitude(offset * 2.2f, 3f);
    }

    private bool Navigate(Vector3 desired)
    {
        if (!CanNavigate) return false;
        if (CanSpread)
        {
            desired = SpaceDestination(desired, Time.time);
        }

        if (arena != null)
        {
            desired = arena.Clamp(desired, 2f);
        }

        if (agent.hasPath && !agent.pathPending && !agent.isPathStale && agent.pathStatus == NavMeshPathStatus.PathComplete && (desired - lastNavigationGoal).sqrMagnitude < 0.64f && Time.time < nextPathRefresh)
        {
            agent.isStopped = false;
            return true;
        }

        if (!EnemyTactics.TryNavigationPath(
            agent.nextPosition,
            desired,
            identity,
            NavigationFilter,
            habitat,
            waterZone,
            arena,
            navigationPath
        ))
        {
            if (squad != null && !IsBossCombat)
            {
                squad.GoalBlocked(this, Time.time);
            }
            Stop();
            return false;
        }

        agent.isStopped = false;
        if (!agent.SetPath(navigationPath))
        {
            Stop();
            return false;
        }

        lastNavigationGoal = reservedNavigationPoint = desired;
        hasNavigationGoal = true;
        nextPathRefresh = Time.time + 0.25f;
        return true;
    }

    private bool CrowdMovementLocked => IsBossCombat || ShieldFacingLocked || attackSchedule.IsPending || currentState == AIState.Hit || elite != null && elite.OwnsMovement || archetype != null && archetype.OwnsMovement;

    private bool CanSpread => CanNavigate && !CrowdMovementLocked;

    private bool CrowdPeer(EnemyAI other) => other != null && other != this && other.gameObject.activeInHierarchy && other.gameObject.scene == gameObject.scene && other.currentState != AIState.Dead && Mathf.Abs(other.transform.position.y - transform.position.y) < 2.5f && (habitat == null || !habitat.IsWater) == (other.habitat == null || !other.habitat.IsWater);

    private float Clearance(EnemyAI other) => Mathf.Max(
        separationRadius,
        (agent != null ? agent.radius : 0.65f) + (other.agent != null ? other.agent.radius : 0.65f) + 0.5f
    );

    private float CrowdPressure(Vector3 point)
    {
        float pressure = 0;
        foreach (var other in activeEnemies)
        {
            if (!CrowdPeer(other)) continue;
            float radius = Clearance(other);
            Vector3 delta = point - other.transform.position;
            delta.y = 0;
            pressure += Mathf.Pow(Mathf.Max(0, radius - delta.magnitude), 2) * 2f;
            if (other.hasNavigationGoal)
            {
                delta = point - other.reservedNavigationPoint;
                delta.y = 0;
                pressure += Mathf.Pow(Mathf.Max(0, radius - delta.magnitude), 2);
            }
        }

        return pressure;
    }

    private Vector3 SpaceDestination(Vector3 desired, float now)
    {
        if (CrowdMovementLocked) return desired;
        // Keep a chosen side long enough to avoid frame-to-frame weaving around neighbours.
        Vector3 movement = desired - crowdBase;
        movement.y = 0;
        if (hasCrowdChoice && now < crowdChoiceUntil && movement.sqrMagnitude < 1f) return crowdDestination + movement;
        Vector3 basis = desired + GetSeparation();
        float best = CrowdPressure(basis);
        Vector3 result = basis;
        if (best > 0.1f)
        {
            float radius = Mathf.Clamp(separationRadius * 1.5f, 2f, 3.6f);
            for (int i = 0; i < 8; i++)
            {
                Vector3 candidate = EnemyTactics.Slot(basis, identity, radius, i * 45f);
                if (arena != null)
                {
                    candidate = arena.Clamp(candidate, 2f);
                }

                NavMeshHit ground;
                if (!NavMesh.SamplePosition(candidate, out ground, 0.75f, NavigationFilter)) continue;
                if (habitat != null && !habitat.Allows(ground.position, waterZone, arena)) continue;
                float score = CrowdPressure(ground.position) + radius * 0.08f;
                if (score < best)
                {
                    best = score;
                    result = ground.position;
                }
            }
        }

        crowdBase = desired;
        crowdDestination = result;
        crowdChoiceUntil = now + 0.55f;
        hasCrowdChoice = true;
        return result;
    }

    private void Stop()
    {
        hasNavigationGoal = false;
        if (CanNavigate)
        {
            agent.isStopped = true;
        }
    }

    private void UpdateHoverHeight(float now, float deltaTime)
    {
        if (!CanNavigate) return;
        if (habitat != null && habitat.GroundedMovement)
        {
            agent.baseOffset = 0f;
            return;
        }

        float height = personalHeight + waterHeightOffset + Mathf.Sin(now * hoverBobSpeed + bobPhase) * hoverBobAmplitude;
        agent.baseOffset = Mathf.Lerp(agent.baseOffset, height, deltaTime * 3f);
    }

    private void UpdateMovementAnimation()
    {
        if (bossController != null && bossController.OwnsTacticalMovement) return;
        Vector3 velocity = CanNavigate && !agent.isStopped ? agent.velocity : Vector3.zero;
        velocity.y = 0f;
        bool moving = velocity.sqrMagnitude > 0.02f;
        if (directionalAnimation)
        {
            Vector3 local = moving ? transform.InverseTransformDirection(velocity) / Mathf.Max(0.1f, agent.speed) : Vector3.zero;
            Vector2 direction = Vector2.ClampMagnitude(new Vector2(local.x, local.z), 1f);
            animator.SetFloat(MoveXHash, direction.x);
            animator.SetFloat(MoveZHash, direction.y);
        }

        bool backing = moving && bossController != null && bossController.UsesDragonRig && IsBackingUp(transform.InverseTransformDirection(velocity)) && animator.HasState(0, backwardMoveHash);
        Play(moving ? backing ? backwardMoveHash : moveHash : idleHash);
    }

    public static bool IsBackingUp(Vector3 localVelocity) => localVelocity.z < -0.1f && -localVelocity.z > Mathf.Abs(localVelocity.x) * 0.35f;

    private void Play(int hash)
    {
        if (currentState == AIState.Dead && hash != deathHash) return;
        if (!animator.HasState(0, hash)) return;
        bool currentMatches = animator.GetCurrentAnimatorStateInfo(0).shortNameHash == hash;
        bool nextMatches = animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).shortNameHash == hash;
        if (playedHash == hash && (currentMatches || nextMatches)) return;
        playedHash = hash;
        animator.CrossFadeInFixedTime(hash, 0.12f, 0);
    }

    private void Face(Vector3 direction)
    {
        if (bossController != null && bossController.OwnsCombat) return;
        if (ShieldFacingLocked)
        {
            transform.rotation = shieldAttackFacing;
            archetype.RefreshShieldVisual();
            return;
        }

        direction.y = 0f;
        if (direction.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), Time.deltaTime * 10f);
        }
    }

    private void LockShieldFacing(Vector3 aim)
    {
        if (archetype == null || archetype.Kind != BeachEnemyKind.Shield || IsBossCombat) return;
        Vector3 direction = aim - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.01f) return;
        shieldAttackFacing = Quaternion.LookRotation(direction);
        shieldFacingUntil = Time.time + Mathf.Max(0.6f, EffectiveWindup + (EffectiveBurstCount - 1) * burstInterval + 0.1f);
        transform.rotation = shieldAttackFacing;
        archetype.RefreshShieldVisual();
    }

    private void HandleTakeDamage(float amount)
    {
        if (health.ActiveImpact.Present)
        {
            if (!health.IsDead) PresentCombatImpact(health.ActiveImpact);
            return;
        }
        if (TrainingDummy) return;
        if (soundscape != null)
        {
            soundscape.Play(BeachAudioCue.Hit, transform.position);
        }

        if (health.IsDead || currentState == AIState.Dead) return;
        if (bossController != null && bossController.OwnsCombat) return;
        // A held automatic weapon must not indefinitely reset every enemy's windup.
        if (Time.time < nextHitReaction) return;
        nextHitReaction = Time.time + hitReactionCooldown;
        currentState = AIState.Hit;
        stunUntil = Time.time + Mathf.Min(hitStunDuration, 0.3f);
        CancelPendingShot();
        if (archetype != null)
        {
            archetype.Cancel();
        }

        attackSchedule.DelayUntil(stunUntil + 0.15f);
        if (elite != null) elite.Cancel();
        Stop();
        Play(hitHash);
    }

    private void HandleDeath()
    {
        EnemySquadPressure.Release(this);
        if (squad != null)
        {
            squad.MemberDied(this, Time.time);
        }

        if (soundscape != null && !health.ActiveImpact.Present)
        {
            soundscape.Play(BeachAudioCue.EnemyDeath, transform.position);
        }

        currentState = AIState.Dead;
        if (elite != null) elite.Cancel();
        if (archetype != null) archetype.Cancel();
        CancelPendingShot();
        Stop();
        ClearHitLean();
        ReleaseImpactPose();
        hitCombo.Clear();
        corpseGroundClearance = 0.14f;
        var body = GetComponent<Collider>();
        if (body != null && body.enabled)
            corpseGroundClearance = Mathf.Clamp(transform.position.y - body.bounds.min.y, 0.12f, 0.5f);
        agent.enabled = false;
        DisableCorpseColliders();

        Play(deathHash);
        if (Application.isPlaying && !IsBossCombat && elite == null && !TrainingDummy)
        {
            BeginCorpseMotion(health.ActiveImpact);
            return;
        }
        StartCoroutine(FallToGroundRoutine());
        Destroy(gameObject, 3f);
    }

    private IEnumerator FallToGroundRoutine()
    {
        float speed = 0f;
        float ground = transform.position.y - personalHeight;
        RaycastHit hit;
        if (Physics.Raycast(transform.position, Vector3.down, out hit, 50f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            ground = hit.point.y + 0.2f;
        }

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
        if (soundscape != null)
        {
            soundscape.Play(BeachAudioCue.EnemyAttack, firePoint.position);
        }

        Vector3 direction = (aimPoint - firePoint.position).normalized;
        if (shotFeedback != null)
        {
            shotFeedback.CancelCharge();
        }

        BeachEnemyBolt.Launch(transform, playerTarget, firePoint.position, aimPoint, shotDamage, hitMask, shotRange, waterZone);
        BeachVfx.Play(BeachVfx.Cue.Muzzle, firePoint.position, direction);
    }

    private void CancelPendingShot()
    {
        attackSchedule.CancelPending();
        shieldFacingUntil = 0f;
        if (shotFeedback != null)
        {
            shotFeedback.CancelCharge();
        }
    }

    public void SetEncounterActive(bool active)
    {
        encounterActive = active;
        if (squad != null)
        {
            if (active)
            {
                squad.Register(this);
            }
            else
            {
                squad.Unregister(this);
            }
        }
        if (!active)
        {
            EndSpecialAttack();
            CancelPendingShot();
            if (archetype != null)
            {
                archetype.Cancel();
            }

            Stop();
            if (elite != null) elite.Cancel();
        }
    }

    private void OnDisable()
    {
        ClearCombatPresentation();
        EnemySquadPressure.Release(this);
        if (decoyOriginal != null)
        {
            var original = decoyOriginal;
            var originalRefuge = decoyRefuge;
            decoyOriginal = null;
            decoyRefuge = null;
            ConfigureTarget(original, originalRefuge);
        }

        activeEnemies.Remove(this);
        if (squad != null)
        {
            squad.Unregister(this);
        }

        if (health != null)
        {
            health.OnDeath -= HandleDeath;
            health.OnTakeDamageEvent -= HandleTakeDamage;
        }

        CancelPendingShot();
        if (elite != null) elite.Cancel();
    }
}
