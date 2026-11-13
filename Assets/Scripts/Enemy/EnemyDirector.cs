using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[DefaultExecutionOrder(300)]
public class EnemyDirector : MonoBehaviour
{
    [Header("核心引用")]
    [SerializeField]
    private Transform playerTransform;
    [SerializeField]
    private GameObject[] enemyPrefabs;

    // 可以放多种虫子
    [SerializeField]
    private GameObject[] bossPrefabs;

    // Nightmare / SoulEater / TerrorBringer / Usurper; older three-tier configurations still work.
    [SerializeField]
    private GameObject[] tacticalEnemyPrefabs;
    private BeachEnemyKind[] threatPlan;
    private BeachEncounterEntry[] operationPlan;
    private BeachOperationEnemy criticalEnemy;
    private bool missionReinforcementsStopped;
    private int objectiveReinforcementBatches;
    private BeachChapterMission mission;
    private BeachSpawnGate objectiveGate;
    private float nextMissionPressure;
    private bool groundedArrivalDeferred;
    private static readonly Collider[] GroundedSpawnBodies = new Collider[64];

    private bool NightmareSupport => chapter == 4 && stageWave == 3 && bossTier > 0;

    private bool HasMissionFocus => mission != null && mission.HasEnemySpawnFocus;

    private int EncounterLimit => Mathf.Min(maxEnemiesAlive, chapter == 1 ? 4 : 6);

    public void BindMission(BeachChapterMission value) => mission = value;

    private BeachStageDefinition stageDefinition;
    private EnemySquadCoordinator squad;
    private BeachReinforcementCrowd crowd;

    private bool HasTacticalPrefabs => tacticalEnemyPrefabs != null && tacticalEnemyPrefabs.Length > 0;

    private bool AllowsSpecialists => gameObject.scene.name == BeachSceneFlow.KingdomScene;

    private BeachEnemyKind DeploymentKind(BeachEnemyKind kind)
    {
        if (AllowsSpecialists || !BeachThreatPlan.IsSpecialist(kind)) return kind;
        return kind == BeachEnemyKind.ConduitWarden ? BeachEnemyKind.Healer
            : kind == BeachEnemyKind.SiegeBomber ? BeachEnemyKind.Artillery : BeachEnemyKind.Leaper;
    }

    private GameObject TacticalPrefab(BeachEnemyKind kind)
    {
        if (!HasTacticalPrefabs) return null;
        if (BeachThreatPlan.IsSpecialist(kind) && !AllowsSpecialists) return null;
        if ((int)kind < tacticalEnemyPrefabs.Length && tacticalEnemyPrefabs[(int)kind] != null) return tacticalEnemyPrefabs[(int)kind];
        // Existing authored arrays retain eight entries. Clone a compatible model, then
        // explicitly configure the requested specialist on the spawned runtime instance.
        var modelKind = kind == BeachEnemyKind.ConduitWarden ? BeachEnemyKind.Healer : kind == BeachEnemyKind.SiegeBomber ? BeachEnemyKind.Artillery : kind == BeachEnemyKind.BurrowHunter ? BeachEnemyKind.Leaper : kind;
        return BeachThreatPlan.IsSpecialist(kind) && (int)modelKind < tacticalEnemyPrefabs.Length ? tacticalEnemyPrefabs[(int)modelKind] : null;
    }

    private bool CanDeploySpecialist(BeachEnemyKind kind)
    {
        if (!AllowsSpecialists || BeachThreatPlan.Unlock(kind) > chapter) return false;
        foreach (var enemy in ownedEnemies)
        {
            if (enemy == null || !enemy.activeInHierarchy) continue;
            var hp = enemy.GetComponent<Health>();
            var archetype = enemy.GetComponent<BeachEnemyArchetype>();
            if (hp != null && !hp.IsDead && archetype != null && archetype.Kind == kind) return false;
        }

        return true;
    }

    public bool CanDeployPrefab(GameObject prefab)
    {
        if (prefab == null) return false;
        var habitat = prefab.GetComponent<EnemyHabitat>();
        var archetype = prefab.GetComponent<BeachEnemyArchetype>();
        if (archetype != null && BeachThreatPlan.IsSpecialist(archetype.Kind) && !AllowsSpecialists) return false;
        if (habitat != null && habitat.UnlockChapter > chapter || archetype != null && BeachThreatPlan.Unlock(archetype.Kind) > chapter)
        {
            return false;
        }

        int population = 0;
        foreach (var enemy in ownedEnemies)
        {
            if (enemy == null || !enemy.activeInHierarchy || enemy.GetComponent<Health>().IsDead) continue;
            var other = enemy.GetComponent<BeachEnemyArchetype>();
            if (archetype != null ? other != null && other.Kind == archetype.Kind : enemy.GetComponent<EnemyHabitat>() != null && habitat != null && enemy.GetComponent<EnemyHabitat>().Habitat == habitat.Habitat)
            {
                population++;
            }
        }

        return habitat == null || population < habitat.PopulationLimit;
    }

    private int RouteRegion => townLayout != null ? townLayout.RegionFor(chapter, stageWave)
        : stageDefinition != null && stageDefinition.Region > 0 ? stageDefinition.Region : stageWave;

    public event System.Action<EnemyAI, BeachEncounterRole> MissionEnemySpawned;

    public bool OperationReinforcementsStopped => missionReinforcementsStopped;

    public Health ProtectedFacility => mission != null ? mission.ProtectedFacility : null;

    public Health CombatPlayerHealth => playerTransform != null ? playerTransform.GetComponent<Health>() : null;

    public bool HasPendingMissionRole => operationPlan != null && threatCursor < operationPlan.Length;

    public void CancelAnnouncedArrival()
    {
        arrivalAnnounced = false;
        if (announcedGate != null)
        {
            announcedGate.CancelTelegraph();
        }

        announcedGate = null;
    }

    public void ResolveStagePressure(bool keepBoss)
    {
        CancelAnnouncedArrival();
        if (entryGates != null)
        {
            foreach (var gate in entryGates)
            {
                if (gate != null)
                {
                    gate.CancelTelegraph();
                }
            }
        }

        SetEncounterActive(false);
        if (keepBoss) return;
        missionReinforcementsStopped = true;
        pendingLand = pendingWater = 0;
        pendingBoss = false;
        encounterRunning = false;
        if (operationPlan != null)
        {
            threatCursor = operationPlan.Length;
        }
    }

    public void StopMissionReinforcements(bool cancelOrdinaryQueue = true)
    {
        missionReinforcementsStopped = true;
        CancelAnnouncedArrival();
        if (!cancelOrdinaryQueue) return;
        var required = new List<BeachEncounterEntry>();
        if (operationPlan != null)
        {
            for (int i = threatCursor; i < operationPlan.Length; i++)
            {
                if (operationPlan[i].Role != BeachEncounterRole.None)
                {
                    required.Add(operationPlan[i]);
                }
            }
        }

        operationPlan = required.ToArray();
        threatCursor = 0;
        threatPlan = new BeachEnemyKind[operationPlan.Length];
        for (int i = 0; i < operationPlan.Length; i++)
        {
            threatPlan[i] = operationPlan[i].Kind;
        }

        pendingLand = operationPlan.Length;
        pendingWater = 0;
        arrivalAnnounced = false;
    }

    public bool RemoveMissionEnemy(GameObject enemy, BeachEnemyExitReason reason)
    {
        if (enemy == null || !ownedEnemies.Remove(enemy)) return false;
        var hp = enemy.GetComponent<Health>();
        if (hp != null)
        {
            hp.OnDeath -= OnEnemyDied;
            if (!hp.IsDead)
            {
                currentEnemiesAlive = Mathf.Max(0, currentEnemiesAlive - 1);
            }
        }

        var reward = enemy.GetComponent<BeachEnemyReward>();
        if (reward != null)
        {
            reward.Suppress();
        }

        var role = enemy.GetComponent<BeachOperationEnemy>();
        if (role != null)
        {
            role.Detach();
        }

        if (criticalEnemy == role)
        {
            criticalEnemy = null;
        }

        enemy.SetActive(false);
        if (Application.isPlaying)
        {
            Destroy(enemy);
        }
        else
        {
            DestroyImmediate(enemy);
        }

        return true;
    }

    public void CancelMissionBossArrival()
    {
        pendingBoss = false;
    }

    public void CancelPendingMissionRole(BeachEncounterRole role)
    {
        if (operationPlan == null) return;
        var retained = new List<BeachEncounterEntry>();
        int removed = 0;
        for (int i = threatCursor; i < operationPlan.Length; i++)
        {
            if (operationPlan[i].Role == role)
            {
                removed++;
            }
            else
            {
                retained.Add(operationPlan[i]);
            }
        }

        operationPlan = retained.ToArray();
        threatCursor = 0;
        threatPlan = new BeachEnemyKind[operationPlan.Length];
        for (int i = 0; i < operationPlan.Length; i++)
        {
            threatPlan[i] = operationPlan[i].Kind;
        }

        pendingLand = Mathf.Max(0, pendingLand - removed);
    }

    private int threatCursor;
    private bool healerGuards;

    public int ThreatLimit => NightmareSupport ? 11 : chapter == 1 ? 6 : chapter <= 5 ? 9 : 12;

    public int LivingThreat
    {
        get
        {
            int threat = 0;
            foreach (var enemy in ownedEnemies)
            {
                if (enemy == null || !enemy.activeInHierarchy) continue;
                var hp = enemy.GetComponent<Health>();
                if (hp == null || hp.IsDead) continue;
                var kind = enemy.GetComponent<BeachEnemyArchetype>();
                threat += enemy.GetComponent<BeachBossController>() != null ? 5 : kind != null ? kind.ThreatCost : 1;
            }

            return threat;
        }
    }

    [SerializeField]
    private BeachTownLayout townLayout;
    [Header("动态刷怪圈 (甜甜圈区域)")]
    [SerializeField]
    private float minSpawnRadius = 15f;

    // 视野外，不穿帮
    [SerializeField]
    private float maxSpawnRadius = 25f;
    [Header("刷怪节奏")]
    [SerializeField]
    private float spawnInterval = 3f;

    // 每隔几秒刷一次
    [SerializeField]
    private int enemiesPerWave = 3;

    // 每次刷几只
    [SerializeField]
    private int maxEnemiesAlive = 20;

    // 同屏最多几只（防手机卡顿）
    private int currentEnemiesAlive = 0;
    private PlayerWaterRefuge refuge;
    private EnemyHabitat[] habitatSettings;
    private readonly List<GameObject> ownedEnemies = new List<GameObject>();
    private NavMeshPath spawnRoute;
    private bool encounterControlled;
    private bool encounterRunning;
    private bool encounterSuspended;
    private int pendingLand;
    private int pendingWater;
    private int bossTier;
    private bool pendingBoss;
    private int chapter = 1;
    private BeachAdventure adventure;

    public void BindAdventure(BeachAdventure value) => adventure = value;

    public void SetChapter(int value) => chapter = Mathf.Clamp(value, 1, BeachChapterCatalog.ChapterCount);

    public BeachBossController ActiveBoss { get; private set; }

    public bool BossMissionTelegraphing => mission != null && mission.HazardTelegraphing;

    public static int DragonModelIndex(int chapter, int tier) => chapter == 25 ? 3 : chapter == 4 || chapter == 10 || chapter == 18 ? 0 : chapter == 12 || chapter == 20 ? 1 : chapter == 15 || chapter == 23 || chapter == 24 ? 2 : Mathf.Clamp(tier - 1, 0, 2);

    private float nextEncounterSpawn;
    private BeachSpawnGate[] entryGates;
    private BeachSpawnGate announcedGate;
    private bool arrivalAnnounced;
    private int batchIndex;
    private int spawnOrdinal;
    private int stageWave = 1;
    private float arrivalAt;
    private float clockNow;

    public string LastMissionSpawnDecision { get; private set; }
    public BeachStageContract StageContract { get; private set; }
    public int ContractKills { get; private set; }
    private readonly List<Health> contractEnemies = new List<Health>(2);

    public bool SupportsStageContract(BeachStageContract contract) => HasTacticalPrefabs
        && (contract == BeachStageContract.Intercept && TacticalPrefab(BeachEnemyKind.Charge) != null
            || contract == BeachStageContract.BreakArmor && TacticalPrefab(BeachEnemyKind.Shield) != null && TacticalPrefab(BeachEnemyKind.Shooter) != null);

    public string ReinforcementStatus => arrivalAnnounced && announcedGate != null ? announcedGate.title + "增援 · " + Mathf.CeilToInt(Mathf.Max(0, arrivalAt - clockNow)) + "秒" : "";

    public void SetStage(int value, int wave)
    {
        SetChapter(value);
        stageWave = Mathf.Clamp(wave, 1, 3);
        stageDefinition = BeachStageCatalog.Get(chapter, stageWave);
    }

    public void SetTacticalPrototypeStage()
    {
        SetStage(6, 1);
        stageDefinition = BeachTacticalPlan.Stage;
    }

    public void SuppressTacticalEliteArrivals()
    {
        if (mission == null || !mission.UsesTacticalMedicine || operationPlan == null) return;
        for (int i = threatCursor; i < operationPlan.Length; i++)
        {
            if (BeachTacticalPlan.IsElite(operationPlan[i].Kind))
            {
                operationPlan[i] = new BeachEncounterEntry(BeachEnemyKind.Shooter);
                threatPlan[i] = BeachEnemyKind.Shooter;
            }
        }
    }

    public event System.Action EncounterCleared;
    public event System.Action<BeachStageContract> StageContractCleared;

    public int LivingCount => currentEnemiesAlive;

    public int PendingCount => pendingLand + pendingWater + (pendingBoss ? 1 : 0);

    public int PendingLand => pendingLand + (pendingBoss ? 1 : 0);

    public bool EncounterRunning => encounterRunning;

    public bool TryAddMissionPressure(int count)
    {
        if (!encounterControlled || encounterSuspended || missionReinforcementsStopped || currentEnemiesAlive + PendingCount >= 10)
        {
            return false;
        }

        pendingLand += Mathf.Clamp(count, 1, Mathf.Min(2, 10 - currentEnemiesAlive - PendingCount));
        encounterRunning = true;
        return true;
    }

    public bool TryAddBossGuards(int count)
    {
        if (!encounterControlled || !encounterRunning || encounterSuspended || missionReinforcementsStopped || ActiveBoss == null || ActiveBoss.Health.IsDead)
        {
            return false;
        }

        pendingLand += Mathf.Clamp(count, 0, 3);
        healerGuards = (ActiveBoss.UsesDragonRig ? ActiveBoss.DragonKind == BeachDragonKind.SoulEater : ActiveBoss.Tier == 2) && (mission == null || !mission.HealingSupplyDisabled);
        return count > 0;
    }

    public void BindPlayer(Transform avatar)
    {
        playerTransform = avatar;
        InitializeReferences();
    }

    public Transform GetNearestLivingEnemy()
    {
        if (playerTransform == null) return null;
        Transform nearest = null;
        float distance = float.PositiveInfinity;
        foreach (GameObject enemy in ownedEnemies)
        {
            if (enemy == null || !enemy.activeInHierarchy) continue;
            var hp = enemy.GetComponent<Health>();
            if (hp == null || hp.IsDead) continue;
            float squared = (enemy.transform.position - playerTransform.position).sqrMagnitude;
            if (squared >= distance) continue;
            distance = squared;
            nearest = enemy.transform;
        }

        return nearest;
    }

    private void Start()
    {
        InitializeReferences();
        if (!encounterControlled)
        {
            StartCoroutine(SpawnRoutine());
        }
    }

    private void InitializeReferences()
    {
        if (playerTransform == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null)
            {
                playerTransform = p.transform;
            }
        }

        if (playerTransform != null)
        {
            refuge = playerTransform.GetComponent<PlayerWaterRefuge>();
        }

        habitatSettings = new EnemyHabitat[enemyPrefabs != null ? enemyPrefabs.Length : 0];
        for (int i = 0; i < habitatSettings.Length; i++)
        {
            if (enemyPrefabs[i] != null)
            {
                habitatSettings[i] = enemyPrefabs[i].GetComponent<EnemyHabitat>();
            }
        }

        EnemyHabitat.Prime(refuge != null ? refuge.WaterZone : null);
    }

    public void UseEncounterControl()
    {
        encounterControlled = true;
        StopAllCoroutines();
    }

    public void BeginEncounter(int landCount, int waterCount, int tier = 0, BeachStageContract contract = BeachStageContract.Standard)
    {
        UseEncounterControl();
        ClearEncounter();
        InitializeReferences();
        pendingLand = Mathf.Max(0, landCount);
        squad = new EnemySquadCoordinator(chapter);
        pendingWater = Mathf.Max(0, waterCount);
        bool operation = stageDefinition != null && stageDefinition.Operation != BeachOperationKind.None;
        bossTier = operation && chapter == 25 ? 3 : Mathf.Clamp(tier, 0, 3);
        pendingBoss = bossTier > 0;
        missionReinforcementsStopped = false;
        objectiveReinforcementBatches = 0;
        criticalEnemy = null;
        threatCursor = 0;
        healerGuards = false;
        threatPlan = null;
        if (HasTacticalPrefabs)
        {
            threatPlan = BeachThreatPlan.Create(chapter, stageWave);
            if (!operation && !pendingBoss && BeachStageContracts.Available(chapter, stageWave) && SupportsStageContract(contract)
                && (contract != BeachStageContract.BreakArmor || chapter >= BeachThreatPlan.Unlock(BeachEnemyKind.Shield)))
            {
                StageContract = contract;
                threatPlan = BeachStageContracts.AddSquad(threatPlan, contract);
            }
            pendingLand = bossTier > 0 ? 0 : threatPlan.Length;
            pendingWater = Mathf.Min(pendingWater, 2);
            if (NightmareSupport)
            {
                threatPlan = new[] { BeachEnemyKind.Shooter, BeachEnemyKind.Charge };
                pendingLand = threatPlan.Length;
                pendingWater = 0;
            }
        }

        operationPlan = operation ? BeachOperationPlan.Encounter(
            stageDefinition.Operation,
            mission != null && mission.IsTacticalPrototype,
            mission != null && mission.Operation != null ? mission.Operation.CampaignMask : 0
        ) : null;
        if (operationPlan != null)
        {
            threatPlan = new BeachEnemyKind[operationPlan.Length];
            for (int i = 0; i < operationPlan.Length; i++)
            {
                threatPlan[i] = operationPlan[i].Kind;
            }

            pendingLand = operationPlan.Length;
            pendingWater = 0;
        }

        encounterRunning = true;
        encounterSuspended = false;
        var sceneGates = new List<BeachSpawnGate>();
        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            sceneGates.AddRange(root.GetComponentsInChildren<BeachSpawnGate>());
        }
        entryGates = sceneGates.ToArray();

        System.Array.Sort(entryGates, (a, b) => string.CompareOrdinal(a.title, b.title));
        if (chapter >= 19 && mission != null && mission.UsesAuthoredEntries && townLayout != null)
        {
            var root = new GameObject("远处增援队列");
            root.transform.SetParent(transform, false);
            crowd = root.AddComponent<BeachReinforcementCrowd>();
            crowd.Initialize(
                TacticalPrefab(BeachEnemyKind.Shooter),
                townLayout.Stage(RouteRegion).gates,
                mission.EnemySpawnFocus,
                playerTransform
            );
        }

        batchIndex = spawnOrdinal = 0;
        arrivalAnnounced = false;
        nextEncounterSpawn = Time.time + 1f;
        nextMissionPressure = Time.time + MissionPressureInterval;
    }

    private void Update()
    {
        TickEncounter(Time.time, Time.deltaTime);
    }

    public void TickEncounter(float now, float deltaTime)
    {
        if (!encounterControlled || !encounterRunning || encounterSuspended || deltaTime <= 0f) return;
        for (int i = ownedEnemies.Count - 1; i >= 0; i--)
        {
            if (ownedEnemies[i] == null)
            {
                ownedEnemies.RemoveAt(i);
            }
        }

        clockNow = now;
        if (squad != null && mission != null)
        {
            squad.SetObjective(mission.EnemySpawnFocus);
        }

        if (mission != null && !mission.EnemySpawningAllowed) return;
        MaintainNightmareSupport();
        if (HasMissionFocus && mission.ObjectiveComplete && mission.IsObjectiveMission)
        {
            pendingLand = pendingWater = 0;
            pendingBoss = false;
            arrivalAnnounced = false;
        }

        bool repeatAllowed = BeachEncounterRhythm.AllowsRepeat(stageDefinition, objectiveReinforcementBatches, mission != null && mission.IsTacticalPrototype);
        if (repeatAllowed && !NightmareSupport && !missionReinforcementsStopped && HasMissionFocus && mission.AwaitingObjective && now >= nextMissionPressure && PendingCount == 0 && currentEnemiesAlive < EncounterLimit && LivingThreat < ThreatLimit)
        {
            QueueObjectiveReinforcements(Mathf.Min(2, EncounterLimit - currentEnemiesAlive));
            objectiveReinforcementBatches++;
            nextMissionPressure = now + MissionPressureInterval;
        }

        if (now >= nextEncounterSpawn && PendingCount > 0)
        {
            // A stable lane is announced before every group. No arrivals inside the player's moving circle.
            if (currentEnemiesAlive >= EncounterLimit || LivingThreat >= ThreatLimit) return;
            if (!arrivalAnnounced)
            {
                announcedGate = SelectGate(!(pendingBoss || pendingLand > 0) || !HasMissionFocus && refuge != null && refuge.IsInWater && pendingWater > 0);
                if (HasMissionFocus && announcedGate == null)
                {
                    nextEncounterSpawn = now + 1f;
                    return;
                }

                arrivalAnnounced = true;
                arrivalAt = now + (chapter == 1 ? 2.6f : 1.8f);
                if (announcedGate != null)
                {
                    announcedGate.Telegraph(arrivalAt - now);
                }

                return;
            }

            if (now < arrivalAt) return;
            for (int i = 0; i < Mathf.Min(operationPlan != null ? 1 : chapter == 1 ? 2 : 3, Mathf.Max(1, enemiesPerWave)) && currentEnemiesAlive < EncounterLimit && PendingCount > 0; i++)
            {
                SpawnSingleEnemy();
                if (groundedArrivalDeferred) break;
            }

            batchIndex++;
            arrivalAnnounced = false;
            nextEncounterSpawn = now + (operationPlan != null ? 2.5f : Mathf.Max(chapter == 1 ? 6f : 4.5f, spawnInterval));
        }

        if (PendingCount == 0 && currentEnemiesAlive == 0)
        {
            if (HasMissionFocus && mission.AwaitingObjective) return;
            encounterRunning = false;
            EncounterCleared?.Invoke();
        }
    }

    private float MissionPressureInterval => BeachEncounterRhythm.Interval(stageDefinition);

    private void MaintainNightmareSupport()
    {
        if (!NightmareSupport || !HasTacticalPrefabs || missionReinforcementsStopped || PendingCount > 0 || ActiveBoss == null || ActiveBoss.Health.IsDead) return;
        bool shooter = false;
        bool charge = false;
        foreach (var enemy in ownedEnemies)
        {
            if (enemy == null || !enemy.activeInHierarchy || enemy.GetComponent<Health>().IsDead || enemy == ActiveBoss.gameObject) continue;
            var archetype = enemy.GetComponent<BeachEnemyArchetype>();
            if (archetype == null) continue;
            shooter |= archetype.Kind == BeachEnemyKind.Shooter;
            charge |= archetype.Kind == BeachEnemyKind.Charge;
        }

        if (shooter && charge) return;
        var arrivals = new List<BeachEnemyKind>(2);
        if (!shooter) arrivals.Add(BeachEnemyKind.Shooter);
        if (!charge) arrivals.Add(BeachEnemyKind.Charge);
        if (arrivals.Count == 0) return;
        threatPlan = arrivals.ToArray();
        threatCursor = 0;
        healerGuards = false;
        pendingLand = threatPlan.Length;
    }

    private void QueueObjectiveReinforcements(int count)
    {
        var composition = mission != null && mission.UsesTacticalMedicine ? BeachTacticalPlan.Reinforcements(batchIndex, mission.TacticalCommandDisabled) : BeachThreatPlan.Create(chapter, stageWave);
        threatPlan = new BeachEnemyKind[count];
        if (operationPlan != null)
        {
            operationPlan = new BeachEncounterEntry[count];
        }

        bool chargeQueued = HasLivingCharge();
        for (int i = 0; i < count; i++)
        {
            var kind = composition[(batchIndex + i) % composition.Length];
            bool prototype = mission != null && mission.IsTacticalPrototype;
            if (!prototype)
            {
                // Special support appears in finite authored encounters; objective pressure repeats ordinary defenders.
                if (kind == BeachEnemyKind.Leaper || kind == BeachEnemyKind.Explosive)
                {
                    kind = BeachEnemyKind.Charge;
                }
                else if (kind != BeachEnemyKind.Charge && kind != BeachEnemyKind.Shield)
                {
                    kind = BeachEnemyKind.Shooter;
                }

                if (kind == BeachEnemyKind.Shield && mission != null && (mission.TacticalCommandDisabled || mission.MainGridReinforcementsStopped || mission.LocalGridReinforcementsStopped))
                {
                    kind = BeachEnemyKind.Shooter;
                }

                if (chapter <= 3 && kind == BeachEnemyKind.Charge && chargeQueued)
                {
                    kind = BeachEnemyKind.Shooter;
                }
            }

            if (kind == BeachEnemyKind.Charge)
            {
                chargeQueued = true;
            }

            threatPlan[i] = kind;
            if (operationPlan != null)
            {
                operationPlan[i] = new BeachEncounterEntry(threatPlan[i]);
            }
        }
        // Only ordinary objective defenders repeat; scripted commanders, saboteurs and bosses do not.
        threatCursor = 0;
        healerGuards = false;
        pendingLand = count;
        encounterRunning = true;
        ownedEnemies.RemoveAll(enemy => enemy == null);
    }

    private bool HasLivingCharge()
    {
        foreach (var enemy in ownedEnemies)
        {
            if (enemy == null || !enemy.activeInHierarchy) continue;
            var hp = enemy.GetComponent<Health>();
            var kind = enemy.GetComponent<BeachEnemyArchetype>();
            if (hp != null && !hp.IsDead && kind != null && kind.Kind == BeachEnemyKind.Charge) return true;
        }

        return false;
    }

    public void ClearEncounter()
    {
        if (crowd != null)
        {
            crowd.gameObject.SetActive(false);
            if (Application.isPlaying)
            {
                Destroy(crowd.gameObject);
            }
            else
            {
                DestroyImmediate(crowd.gameObject);
            }

            crowd = null;
        }

        if (squad != null)
        {
            squad.Clear();
        }

        squad = null;
        encounterRunning = false;
        StopAllCoroutines();
        pendingLand = pendingWater = currentEnemiesAlive = 0;
        pendingBoss = false;
        ActiveBoss = null;
        criticalEnemy = null;
        operationPlan = null;
        StageContract = BeachStageContract.Standard;
        ContractKills = 0;
        contractEnemies.Clear();
        arrivalAnnounced = false;
        announcedGate = null;
        if (objectiveGate != null)
        {
            objectiveGate.gameObject.SetActive(false);
            if (Application.isPlaying)
            {
                Destroy(objectiveGate.gameObject);
            }
            else
            {
                DestroyImmediate(objectiveGate.gameObject);
            }

            objectiveGate = null;
        }
        // Only runtime objects spawned by this director; never touch scene Geometry or manually placed enemies.
        for (int i = 0; i < ownedEnemies.Count; i++)
        {
            GameObject enemy = ownedEnemies[i];
            if (enemy == null) continue;
            SetContractMarker(enemy, false);
            Health hp = enemy.GetComponent<Health>();
            if (hp != null)
            {
                hp.OnDeath -= OnEnemyDied;
            }

            enemy.SetActive(false);
            if (Application.isPlaying)
            {
                Destroy(enemy);
            }
            else
            {
                DestroyImmediate(enemy);
            }
        }

        ownedEnemies.Clear();
    }

    public void SetEncounterActive(bool active)
    {
        if (crowd != null)
        {
            crowd.SetAdvancing(active);
        }

        encounterSuspended = !active;
        foreach (GameObject enemy in ownedEnemies)
        {
            if (enemy == null) continue;
            var ai = enemy.GetComponent<EnemyAI>();
            if (ai != null)
            {
                ai.SetEncounterActive(active);
            }

            var boss = enemy.GetComponent<BeachBossController>();
            if (boss != null)
            {
                boss.SetEncounterActive(active);
            }
        }
    }

    private IEnumerator SpawnRoutine()
    {
        var interval = new WaitForSeconds(spawnInterval);
        while (true)
        {
            yield return interval;
            if (playerTransform == null || currentEnemiesAlive >= maxEnemiesAlive) continue;
            for (int i = 0; i < enemiesPerWave; i++)
            {
                if (currentEnemiesAlive >= maxEnemiesAlive) break;
                SpawnSingleEnemy();
            }
        }
    }

    private void SpawnSingleEnemy()
    {
        groundedArrivalDeferred = false;
        if (playerTransform == null || enemyPrefabs == null || enemyPrefabs.Length == 0 || ObjectPoolManager.Instance == null) return;
        if (spawnRoute == null)
        {
            spawnRoute = new NavMeshPath();
        }

        BeachEncounterEntry operationEntry = operationPlan != null && threatCursor < operationPlan.Length ? operationPlan[threatCursor] : null;
        if (!pendingBoss && operationEntry != null && operationEntry.Role != BeachEncounterRole.None && criticalEnemy != null && !criticalEnemy.Resolved)
        {
            return;
        }

        int bossIndex = bossPrefabs != null && bossPrefabs.Length >= 4 ? DragonModelIndex(chapter, bossTier) : bossTier - 1;
        bool dedicatedBoss = pendingBoss && bossPrefabs != null && bossIndex >= 0 && bossIndex < bossPrefabs.Length && bossPrefabs[bossIndex] != null;
        if (dedicatedBoss && !HasMissionFocus && refuge != null && refuge.IsInWater) return;
        bool plannedLand = !dedicatedBoss && !pendingBoss && threatPlan != null && HasTacticalPrefabs && pendingLand > 0 && (announcedGate == null || !announcedGate.water);
        int chosen = dedicatedBoss || plannedLand ? -1 : ChoosePrefab();
        if (!dedicatedBoss && !plannedLand && chosen < 0) return;
        GameObject prefabToSpawn = dedicatedBoss ? bossPrefabs[bossIndex] : chosen >= 0 ? enemyPrefabs[chosen] : null;
        BeachEnemyKind requestedKind = BeachEnemyKind.Shooter;
        bool specialist = false;
        if (plannedLand)
        {
            var kind = healerGuards ? BeachEnemyKind.Healer : threatCursor < threatPlan.Length ? threatPlan[threatCursor] : BeachEnemyKind.Shooter;
            kind = DeploymentKind(kind);
            requestedKind = kind;
            specialist = BeachThreatPlan.IsSpecialist(kind);
            prefabToSpawn = TacticalPrefab(kind);
            if (specialist && (prefabToSpawn == null || !CanDeploySpecialist(kind))) return;
            if (prefabToSpawn == null || !CanDeployPrefab(prefabToSpawn))
            {
                if (specialist) return;
                prefabToSpawn = TacticalPrefab(BeachEnemyKind.Shooter);
                requestedKind = BeachEnemyKind.Shooter;
            }
        }

        if (prefabToSpawn == null || !dedicatedBoss && !CanDeployPrefab(prefabToSpawn)) return;
        var finalKind = prefabToSpawn.GetComponent<BeachEnemyArchetype>();
        int finalThreat = dedicatedBoss ? 5 : specialist ? BeachThreatPlan.Cost(requestedKind) : finalKind != null ? finalKind.ThreatCost : 1;
        if (encounterControlled && LivingThreat + finalThreat > ThreatLimit) return;
        EnemyHabitat habitat = prefabToSpawn.GetComponent<EnemyHabitat>();
        bool groundedSpecialist = IsGroundedSpecialist(prefabToSpawn);
        Vector2 distances = habitat != null ? habitat.SpawnDistance : new Vector2(minSpawnRadius, maxSpawnRadius);
        Vector3 spawnCenter = playerTransform.position;
        Vector2 samplingDistances = distances;
        float maxActualDistance = distances.y;
        bool focused = HasMissionFocus;
        bool hasGates = focused || entryGates != null && entryGates.Length > 0;
        BeachSpawnGate gate = hasGates ? (announcedGate != null && announcedGate.water == (habitat != null && habitat.IsWater) ? announcedGate : SelectGate(habitat != null && habitat.IsWater)) : null;
        if (gate != null)
        {
            spawnCenter = gate.transform.position;
        }

        bool missionLand = (focused || operationPlan != null) && (habitat == null || !habitat.IsWater);
        Vector3 missionPoint = spawnCenter;
        if (focused && (gate == null || (mission.UsesAuthoredEntries ? !TryMissionGatePoint(gate, out missionPoint) : !TryObjectiveSpawnPoint(gate, habitat != null && habitat.IsWater, out missionPoint, habitat))) || !focused && missionLand && !TryMissionGatePoint(gate, out missionPoint))
        {
            MissionSpawnDecision("Rejected occupied/unreachable entry: " + (gate != null ? gate.title : "none") + "; quota retained, reannounce");
            arrivalAnnounced = false;
            nextEncounterSpawn = clockNow + 1f;
            return;
        }

        if (gate == null && habitat != null && habitat.IsWater)
        {
            Vector3 nearestSea;
            if (!habitat.TryProject(
                playerTransform.position,
                refuge != null ? refuge.WaterZone : null,
                refuge != null ? refuge.Arena : null,
                NavMesh.AllAreas,
                out nearestSea,
                80f
            ))
            {
                return;
            }
            // Sampling is 3D: use sea NavMesh height instead of the player's potentially elevated land height.
            spawnCenter.y = nearestSea.y;
            Vector3 toSea = nearestSea - playerTransform.position;
            toSea.y = 0f;
            if (toSea.magnitude > distances.y)
            {
                // Inland players may have no ocean in the preferred ring: use the nearest coast,
                // never substitute a dry point or quietly stop spawning this enemy type.
                spawnCenter = nearestSea;
                samplingDistances = new Vector2(0.5f, 8f);
                maxActualDistance = toSea.magnitude + 8f;
            }
        }

        for (int attempt = 0; attempt < 40; attempt++)
        {
            float randomAngle = gate != null ? (spawnOrdinal * 137.5f + attempt * 41f) * Mathf.Deg2Rad : Random.Range(0f, Mathf.PI * 2f);
            Vector3 direction = new Vector3(Mathf.Sin(randomAngle), 0f, Mathf.Cos(randomAngle));
            float randomDistance = gate != null ? Mathf.Min(gate.spread, 1.5f + attempt * 0.4f) : Random.Range(samplingDistances.x, samplingDistances.y);
            Vector3 randomPos = focused || missionLand ? missionPoint : spawnCenter + direction * randomDistance;
            if (refuge != null && refuge.Arena != null && !refuge.Arena.Contains(randomPos, 2f)) continue;
            if (!NavMesh.SamplePosition(randomPos, out NavMeshHit hit, groundedSpecialist ? 0.75f : 5f, NavMesh.AllAreas))
            {
                if (groundedSpecialist && (focused || missionLand))
                {
                    DeferGroundedArrival("No ground surface at the announced entry");
                    return;
                }
                continue;
            }
            if (groundedSpecialist && !GroundedSpawnFits(prefabToSpawn, hit.position, gate != null ? gate.transform.position : spawnCenter))
            {
                DeferGroundedArrival("Grounded body is blocked or above the announced entry");
                return;
            }
            if (habitat != null ? !habitat.Allows(hit.position, refuge != null ? refuge.WaterZone : null, refuge != null ? refuge.Arena : null) : refuge != null && refuge.WaterZone != null && !refuge.WaterZone.IsDryGround(hit.position))
            {
                continue;
            }

            Vector3 actualDistance = hit.position - playerTransform.position;
            actualDistance.y = 0f;
            if (actualDistance.magnitude < (gate != null ? 9f : distances.x) || gate == null && actualDistance.magnitude > maxActualDistance)
            {
                continue;
            }

            if (refuge != null && refuge.Arena != null && !refuge.Arena.Contains(hit.position, 2f)) continue;
            bool crowded = false;
            foreach (EnemyAI existing in EnemyAI.ActiveEnemies)
            {
                if (existing == null || existing.State == EnemyAI.AIState.Dead) continue;
                Vector3 delta = existing.transform.position - hit.position;
                delta.y = 0f;
                if (delta.sqrMagnitude < 2.2f * 2.2f)
                {
                    crowded = true;
                    break;
                }
            }

            if (crowded) continue;
            if (habitat == null || !habitat.IsWater)
            {
                NavMeshHit playerGround;
                if (!NavMesh.SamplePosition(playerTransform.position, out playerGround, 6f, NavMesh.AllAreas) || !NavMesh.CalculatePath(hit.position, playerGround.position, NavMesh.AllAreas, spawnRoute) || spawnRoute.status != NavMeshPathStatus.PathComplete)
                {
                    continue;
                }
            }

            GameObject enemy = ObjectPoolManager.Instance.Spawn(prefabToSpawn, hit.position, Quaternion.identity);
            if (enemy == null) return;
            EnemyAI ai = enemy.GetComponent<EnemyAI>();
            if (plannedLand)
            {
                var archetype = enemy.GetComponent<BeachEnemyArchetype>();
                if (archetype != null) archetype.ConfigureRuntimeKind(requestedKind);
                var elite = enemy.GetComponent<BeachEliteController>();
                if (specialist && elite == null) elite = enemy.AddComponent<BeachEliteController>();
                if (elite != null) elite.Configure(requestedKind, this, refuge);
            }

            if (ai != null)
            {
                ai.ConfigureTarget(playerTransform, refuge);
                ai.ConfigureStagePressure(chapter, stageWave);
                if (plannedLand && !specialist && spawnOrdinal % 3 != 2 && (operationEntry == null || operationEntry.Role == BeachEncounterRole.None))
                {
                    // Two ordinary arrivals pressure alternating real relays; every third
                    // retains player pressure. Other missions return no facility target.
                    Health facilityTarget = mission != null ? mission.FacilityTargetFor(spawnOrdinal) : null;
                    if (facilityTarget != null && !facilityTarget.IsDead)
                    {
                        ai.ConfigureTarget(facilityTarget.transform, refuge);
                    }
                }
            }

            if (enemy.GetComponent<BeachEnemyStatus>() == null)
            {
                enemy.AddComponent<BeachEnemyStatus>();
            }

            bool isBoss = pendingBoss && (habitat == null || !habitat.IsWater);
            if (isBoss)
            {
                pendingBoss = false;
                ActiveBoss = enemy.GetComponent<BeachBossController>();
                if (ActiveBoss == null)
                {
                    ActiveBoss = enemy.AddComponent<BeachBossController>();
                }

                ActiveBoss.Configure(bossTier, playerTransform, refuge, this, chapter);
                enemy.name = ActiveBoss.Title;
            }

            bool contractEnemy = StageContract != BeachStageContract.Standard && plannedLand && threatCursor < 2;
            SetContractMarker(enemy, contractEnemy);
            Health hp = enemy.GetComponent<Health>();
            if (hp != null)
            {
                hp.OnDeath -= OnEnemyDied;
                hp.OnDeath += OnEnemyDied;
                if (contractEnemy)
                {
                    contractEnemies.Add(hp);
                }
            }

            if (ai != null && !isBoss && !specialist && (operationEntry == null || operationEntry.Role == BeachEncounterRole.None))
            {
                ai.SetCorpseRelease(RecycleDefeatedEnemy);
            }

            currentEnemiesAlive++;
            if (hp != null && adventure != null)
            {
                var reward = enemy.GetComponent<BeachEnemyReward>();
                if (reward == null)
                {
                    reward = enemy.AddComponent<BeachEnemyReward>();
                }

                reward.Configure(adventure, isBoss);
            }

            ownedEnemies.Add(enemy);
            if (ai != null && squad != null)
            {
                squad.Register(ai);
            }

            if (ai != null)
            {
                var role = !isBoss && operationEntry != null ? operationEntry.Role : BeachEncounterRole.None;
                MissionEnemySpawned?.Invoke(ai, role);
                if (role == BeachEncounterRole.Commander && squad != null)
                {
                    squad.SetLeader(ai);
                }

                if (role != BeachEncounterRole.None)
                {
                    criticalEnemy = enemy.GetComponent<BeachOperationEnemy>();
                }
            }

            spawnOrdinal++;
            if (plannedLand)
            {
                threatCursor++;
            }

            if (missionLand)
            {
                MissionSpawnDecision("Arrived via " + gate.title + " at " + hit.position + "; role " + (operationEntry != null ? operationEntry.Role.ToString() : "guard"));
            }

            if (encounterControlled)
            {
                if (habitat != null && habitat.IsWater)
                {
                    pendingWater--;
                }
                else if (!isBoss)
                {
                    pendingLand--;
                }
            }

            return;
        }
    }

    private void RecycleDefeatedEnemy(EnemyAI enemy)
    {
        if (enemy == null) return;
        if (!ownedEnemies.Remove(enemy.gameObject) || ObjectPoolManager.Instance == null)
        {
            Destroy(enemy.gameObject);
            return;
        }

        var hp = enemy.GetComponent<Health>();
        if (hp != null) hp.OnDeath -= OnEnemyDied;
        ObjectPoolManager.Instance.Despawn(enemy.gameObject, 8);
    }

    private void OnEnemyDied()
    {
        currentEnemiesAlive = Mathf.Max(0, currentEnemiesAlive - 1);
        int previousContractKills = ContractKills;
        for (int i = contractEnemies.Count - 1; i >= 0; i--)
        {
            var target = contractEnemies[i];
            if (target == null)
            {
                contractEnemies.RemoveAt(i);
                continue;
            }
            if (!target.IsDead) continue;
            SetContractMarker(target.gameObject, false);
            ContractKills++;
            contractEnemies.RemoveAt(i);
        }
        if (previousContractKills < 2 && ContractKills == 2)
            StageContractCleared?.Invoke(StageContract);
        if (ActiveBoss != null && ActiveBoss.Health.IsDead && mission != null)
        {
            mission.RegisterBossDefeat();
        }
    }

    private static void SetContractMarker(GameObject enemy, bool visible)
    {
        const string markerName = "Stage contract marker";
        var marker = enemy.transform.Find(markerName);
        if (marker != null)
        {
            marker.gameObject.SetActive(visible);
            return;
        }
        if (!visible || !Application.isPlaying) return;
        var material = Resources.Load<Material>("BeachAdventure/AbilityGlow");
        if (material == null) return;
        var visual = new GameObject(markerName);
        visual.transform.SetParent(enemy.transform, false);
        var body = enemy.GetComponent<Collider>();
        float top = body != null ? body.bounds.max.y : enemy.transform.position.y + 1.6f;
        visual.transform.position = new Vector3(enemy.transform.position.x, top + 0.32f, enemy.transform.position.z);
        var line = visual.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.sharedMaterial = material;
        line.startColor = line.endColor = new Color(1f, 0.72f, 0.17f);
        line.widthMultiplier = 0.065f;
        line.loop = true;
        line.positionCount = 6;
        line.SetPosition(0, Vector3.up * 0.18f);
        line.SetPosition(1, Vector3.right * 0.18f);
        line.SetPosition(2, Vector3.down * 0.18f);
        line.SetPosition(3, Vector3.left * 0.18f);
        line.SetPosition(4, Vector3.up * 0.18f);
        line.SetPosition(5, Vector3.back * 0.18f);
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private int ChoosePrefab()
    {
        float total = 0f;
        for (int i = 0; i < enemyPrefabs.Length; i++)
        {
            if (CanSpawn(i))
            {
                total += habitatSettings[i] != null ? habitatSettings[i].SpawnWeight : 1f;
            }
        }

        if (total <= 0f) return -1;
        float pick = Mathf.Repeat((chapter * 17 + stageWave * 11 + spawnOrdinal * 7) * 0.61803398875f, 1f) * total;
        for (int i = 0; i < enemyPrefabs.Length; i++)
        {
            if (!CanSpawn(i)) continue;
            pick -= habitatSettings[i] != null ? habitatSettings[i].SpawnWeight : 1f;
            if (pick <= 0f) return i;
        }

        return -1;
    }

    private static bool IsGroundedSpecialist(GameObject prefab)
    {
        var habitat = prefab.GetComponent<EnemyHabitat>();
        var archetype = prefab.GetComponent<BeachEnemyArchetype>();
        return habitat != null && habitat.GroundedMovement && archetype != null
            && (archetype.Kind == BeachEnemyKind.SiegeBomber || archetype.Kind == BeachEnemyKind.BurrowHunter);
    }

    private bool GroundedSpawnFits(GameObject prefab, Vector3 ground, Vector3 entry)
    {
        if (!IsGroundedSpecialist(prefab)) return true;
        // Compare against the announced ground entry, not a sample that may already be on a roof.
        if (Mathf.Abs(ground.y - entry.y) > 1f) return false;
        var capsule = prefab.GetComponent<CapsuleCollider>();
        var agent = prefab.GetComponent<NavMeshAgent>();
        if (capsule == null || agent == null) return false;
        Vector3 scale = prefab.transform.lossyScale;
        float halfX = capsule.direction == 0 ? Mathf.Max(capsule.height * 0.5f, capsule.radius) : capsule.radius;
        float halfZ = capsule.direction == 2 ? Mathf.Max(capsule.height * 0.5f, capsule.radius) : capsule.radius;
        float clearanceX = (Mathf.Abs(capsule.center.x) + halfX) * Mathf.Abs(scale.x);
        float clearanceZ = (Mathf.Abs(capsule.center.z) + halfZ) * Mathf.Abs(scale.z);
        float clearance = Mathf.Max(1f, agent.radius, clearanceX, clearanceZ) + 0.15f;
        if (!BeachMissionPlacement.IsClear(ground, gameObject.scene, clearance)) return false;

        // Fixed-device placement ignores actors; enemy arrivals must also fit beside living bodies.
        float halfY = capsule.direction == 1 ? Mathf.Max(capsule.height * 0.5f, capsule.radius) : capsule.radius;
        Vector3 center = ground + Vector3.Scale(capsule.center, scale);
        Vector3 extents = new Vector3(halfX * Mathf.Abs(scale.x), halfY * Mathf.Abs(scale.y), halfZ * Mathf.Abs(scale.z));
        extents += Vector3.one * 0.15f;
        int count = Physics.OverlapBoxNonAlloc(center, extents, GroundedSpawnBodies, Quaternion.identity,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (count == GroundedSpawnBodies.Length) return false;
        for (int i = 0; i < count; i++)
        {
            Collider body = GroundedSpawnBodies[i];
            if (body.gameObject.scene != gameObject.scene) continue;
            var enemy = body.GetComponentInParent<EnemyAI>();
            if (enemy == null || !enemy.gameObject.activeInHierarchy) continue;
            var health = enemy.GetComponent<Health>();
            if (health != null && !health.IsDead && health.CurrentHealth > 0f) return false;
        }
        return true;
    }

    private void DeferGroundedArrival(string reason)
    {
        MissionSpawnDecision(reason + "; quota retained, announce another entry");
        CancelAnnouncedArrival();
        groundedArrivalDeferred = true;
        nextEncounterSpawn = clockNow + 1f;
    }

    private bool CanSpawn(int index)
    {
        if (enemyPrefabs[index] == null) return false;
        var settings = habitatSettings[index];
        if (arrivalAnnounced && announcedGate != null && (settings != null && settings.IsWater) != announcedGate.water) return false;
        if (encounterControlled && settings != null && settings.UnlockChapter > chapter) return false;
        if (encounterControlled && (!encounterRunning || (settings != null && settings.IsWater ? pendingWater <= 0 : pendingLand <= 0 && !pendingBoss)))
        {
            return false;
        }
        // Water remains a refuge from land enemies, not an invulnerability / spawn-pause exploit.
        if (!HasMissionFocus && refuge != null && refuge.IsInWater && (settings == null || !settings.IsWater)) return false;
        if (settings == null) return true;
        int population = 0;
        foreach (EnemyAI enemy in EnemyAI.ActiveEnemies)
        {
            if (enemy != null && enemy.State != EnemyAI.AIState.Dead && enemy.HabitatSettings != null && enemy.HabitatSettings.Habitat == settings.Habitat)
            {
                population++;
            }
        }

        return population < settings.PopulationLimit;
    }

    public void ContinueOperationEncounter()
    {
        // Retain the same boss, health, ordinary survivors and world objects across final-battle phases.
        operationPlan = BeachOperationPlan.Encounter(
            stageDefinition.Operation,
            mission != null && mission.IsTacticalPrototype,
            mission != null && mission.Operation != null ? mission.Operation.CampaignMask : 0
        );
        threatCursor = 0;
        threatPlan = new BeachEnemyKind[operationPlan.Length];
        for (int i = 0; i < operationPlan.Length; i++)
        {
            threatPlan[i] = operationPlan[i].Kind;
        }

        pendingLand = missionReinforcementsStopped ? 0 : operationPlan.Length;
        pendingWater = 0;
        pendingBoss = false;
        encounterRunning = true;
        encounterSuspended = false;
        arrivalAnnounced = false;
        nextEncounterSpawn = Time.time + 1f;
        nextMissionPressure = Time.time + MissionPressureInterval;
    }

    private BeachSpawnGate SelectGate(bool water)
    {
        if (HasMissionFocus && mission.UsesAuthoredEntries && !water && townLayout != null)
        {
            var gates = townLayout.Stage(RouteRegion).gates;
            for (int i = 0; i < gates.Length; i++)
            {
                int lane = (batchIndex + i) % gates.Length;
                if (lane == mission.ClosedEntryLane) continue;
                Vector3 point;
                if (TryMissionGatePoint(gates[lane], out point)) return gates[lane];
            }

            return null;
        }

        if (HasMissionFocus)
        {
            Vector3 point;
            if (!TryObjectiveSpawnPoint(null, water, out point))
            {
                if (!water) return null;
                // Inland objectives must not leave an unspawnable sea quota blocking completion.
                pendingLand += pendingWater;
                pendingWater = 0;
                if (!TryObjectiveSpawnPoint(null, false, out point)) return null;
                water = false;
            }

            if (objectiveGate == null)
            {
                var host = new GameObject("Current objective reinforcement entry");
                host.transform.SetParent(transform, false);
                objectiveGate = host.AddComponent<BeachSpawnGate>();
                objectiveGate.title = "任务区增援";
                objectiveGate.spread = 3f;
                if (entryGates != null && entryGates.Length > 0)
                {
                    objectiveGate.labelFont = entryGates[0].labelFont;
                }
            }

            objectiveGate.water = water;
            objectiveGate.transform.position = point;
            return objectiveGate;
        }

        if (entryGates == null || entryGates.Length == 0 || playerTransform == null) return null;
        if (!water && !pendingBoss && operationPlan != null && threatCursor < operationPlan.Length && operationPlan[threatCursor].Lane >= 0 && townLayout != null)
        {
            var gates = townLayout.Stage(RouteRegion).gates;
            if (gates != null && gates.Length > 0)
            {
                BeachSpawnGate selected;
                Vector3 point;
                if (TryResolveMissionEntry(gates[operationPlan[threatCursor].Lane % gates.Length], out selected, out point)) return selected;
                return null;
            }
        }

        BeachSpawnGate fallback = null;
        float best = -1;
        int offset = (chapter + stageWave + batchIndex) % entryGates.Length;
        for (int i = 0; i < entryGates.Length; i++)
        {
            var gate = entryGates[(i + offset) % entryGates.Length];
            if (gate == null || gate.water != water || townLayout != null && !townLayout.AllowsGate(gate, RouteRegion, pendingBoss))
            {
                continue;
            }

            float d = Vector3.Distance(gate.transform.position, playerTransform.position);
            if (d > best)
            {
                best = d;
                fallback = gate;
            }

            Vector3 point;
            if (d >= 14f && d < 90f && (operationPlan == null || water || TryMissionGatePoint(gate, out point))) return gate;
        }

        if (operationPlan != null && !water)
        {
            BeachSpawnGate selected;
            Vector3 point;
            return TryResolveMissionEntry(fallback, out selected, out point) ? selected : null;
        }

        return fallback;
    }

    public bool TryObjectiveSpawnPoint(BeachSpawnGate gate, bool water, out Vector3 point, EnemyHabitat habitat = null)
    {
        point = default(Vector3);
        if (!HasMissionFocus || playerTransform == null) return false;
        Vector3 focus = mission.EnemySpawnFocus;
        NavMeshHit focusGround;
        if (!water && !NavMesh.SamplePosition(focus, out focusGround, 8f, NavMesh.AllAreas)) return false;
        if (spawnRoute == null)
        {
            spawnRoute = new NavMeshPath();
        }

        int lane = operationPlan != null && threatCursor < operationPlan.Length ? Mathf.Max(0, operationPlan[threatCursor].Lane) : 0;
        for (int attempt = 0; attempt < 40; attempt++)
        {
            float angle = (lane * 120f + spawnOrdinal * 137.5f + attempt * 137.5f) * Mathf.Deg2Rad;
            float radius = gate != null ? Mathf.Min(3f, attempt * 0.25f) : 10f + attempt % 7 * 2f;
            Vector3 desired = (gate != null ? gate.transform.position : focus) + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
            NavMeshHit hit;
            if (!NavMesh.SamplePosition(desired, out hit, 3f, NavMesh.AllAreas)) continue;
            Vector3 toFocus = hit.position - focus;
            toFocus.y = 0f;
            Vector3 toPlayer = hit.position - playerTransform.position;
            toPlayer.y = 0f;
            if (toFocus.sqrMagnitude < 64f || toFocus.sqrMagnitude > 576f || toPlayer.sqrMagnitude < 81f) continue;
            var zone = refuge != null ? refuge.WaterZone : null;
            if (water ? zone == null || !zone.IsWaterGround(hit.position) : zone != null && !zone.IsDryGround(hit.position, 1.25f))
            {
                continue;
            }

            if (habitat != null && !habitat.Allows(hit.position, zone, refuge != null ? refuge.Arena : null)) continue;
            if (refuge != null && refuge.Arena != null && !refuge.Arena.Contains(hit.position, 2f)) continue;
            if (Physics.CheckCapsule(
                hit.position + Vector3.up * 0.6f,
                hit.position + Vector3.up * 1.6f,
                0.45f,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore
            ))
            {
                continue;
            }

            bool crowded = false;
            foreach (var enemy in ownedEnemies)
            {
                if (enemy != null && enemy.activeInHierarchy && !enemy.GetComponent<Health>().IsDead && (enemy.transform.position - hit.position).sqrMagnitude < 4.84f)
                {
                    crowded = true;
                    break;
                }
            }

            if (crowded) continue;
            if (!water && (!NavMesh.SamplePosition(focus, out focusGround, 8f, NavMesh.AllAreas) || !NavMesh.CalculatePath(hit.position, focusGround.position, NavMesh.AllAreas, spawnRoute) || spawnRoute.status != NavMeshPathStatus.PathComplete))
            {
                continue;
            }

            if (!water && habitat != null && !habitat.AllowsPath(spawnRoute, zone, refuge != null ? refuge.Arena : null)) continue;
            point = hit.position;
            return true;
        }

        MissionSpawnDecision("No legal point near current objective; retain quota and retry");
        return false;
    }

    private void MissionSpawnDecision(string message)
    {
        if (LastMissionSpawnDecision == message) return;
        LastMissionSpawnDecision = message;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log("[Operation arrival] " + message, this);
#endif
    }

    public bool TryResolveMissionEntry(BeachSpawnGate requested, out BeachSpawnGate selected, out Vector3 point)
    {
        selected = requested;
        if (TryMissionGatePoint(requested, out point))
        {
            MissionSpawnDecision("Announce " + requested.title + "; legal entry behind gate");
            return true;
        }

        var gates = townLayout != null ? townLayout.Stage(RouteRegion).gates : entryGates;
        if (gates != null)
        {
            foreach (var candidate in gates)
            {
                if (candidate == requested || candidate == null || candidate.water) continue;
                if (!TryMissionGatePoint(candidate, out point)) continue;
                selected = candidate;
                MissionSpawnDecision("Occupied " + (requested != null ? requested.title : "entry") + "; announce alternate " + candidate.title);
                return true;
            }
        }

        selected = null;
        point = default(Vector3);
        MissionSpawnDecision("No legal mission entry; retain quota and retry after telegraph");
        return false;
    }

    public bool TryMissionGatePoint(BeachSpawnGate gate, out Vector3 point)
    {
        point = default(Vector3);
        if (gate == null || gate.water || playerTransform == null) return false;
        Vector3 center = townLayout != null ? townLayout.Stage(RouteRegion).center : playerTransform.position;
        Vector3 back = gate.transform.position - center;
        back.y = 0f;
        back = back.sqrMagnitude > 0.01f ? back.normalized : Vector3.forward;
        NavMeshHit playerGround;
        if (!NavMesh.SamplePosition(playerTransform.position, out playerGround, 6f, NavMesh.AllAreas)) return false;
        var path = new NavMeshPath();
        for (int attempt = 0; attempt < 40; attempt++)
        {
            float a = attempt * 137.5f * Mathf.Deg2Rad;
            float depth = attempt < 12 ? 0f : attempt < 24 ? 10f : attempt < 32 ? 14f : 18f;
            Vector3 desired = gate.transform.position + back * depth + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * Mathf.Min(gate.spread, 1f + attempt % 6 * 0.4f);
            NavMeshHit ground;
            if (!NavMesh.SamplePosition(desired, out ground, 3f, NavMesh.AllAreas)) continue;
            Vector3 distance = ground.position - playerTransform.position;
            distance.y = 0f;
            if (distance.sqrMagnitude < 81f || refuge != null && (refuge.Arena != null && !refuge.Arena.Contains(ground.position, 2f) || refuge.WaterZone != null && !refuge.WaterZone.IsDryGround(ground.position)))
            {
                continue;
            }

            if (Physics.CheckCapsule(
                ground.position + Vector3.up * 0.6f,
                ground.position + Vector3.up * 1.6f,
                0.45f,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore
            ))
            {
                continue;
            }

            bool crowded = false;
            foreach (var enemy in ownedEnemies)
            {
                if (enemy != null && enemy.activeInHierarchy && !enemy.GetComponent<Health>().IsDead && (enemy.transform.position - ground.position).sqrMagnitude < 4.84f)
                {
                    crowded = true;
                    break;
                }
            }

            if (crowded || !NavMesh.CalculatePath(ground.position, playerGround.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
            {
                continue;
            }

            point = ground.position;
            return true;
        }

        return false;
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        foreach (GameObject enemy in ownedEnemies)
        {
            if (enemy == null) continue;
            var hp = enemy.GetComponent<Health>();
            if (hp != null)
            {
                hp.OnDeath -= OnEnemyDied;
            }
        }
    }
}
