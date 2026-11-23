using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Runtime mission props and hazards for one phase of the selected campaign chapter.
/// </summary>
public sealed partial class BeachChapterMission : MonoBehaviour
{
    [SerializeField]
    private GameObject ammoBoxPrefab;
    [SerializeField]
    private GameObject medicalBoxPrefab;
    [SerializeField]
    private BeachEscortRoutes escortRoutes;
    [SerializeField]
    private bool preserveSceneLighting;
    [SerializeField]
    private BeachTownLayout townLayout;
    [SerializeField]
    private Material escortMarkerMaterial;
    [SerializeField]
    private Material objectiveMarkerMaterial;
    [SerializeField]
    private TMPro.TMP_FontAsset objectiveFont;
    [Header("空中连击：每次释放锁定一次区域")]
    [SerializeField, Range(6, 12)]
    private int barrageStrikes = 8;
    [SerializeField, Range(0.1f, 0.3f)]
    private float barrageInterval = 0.22f;
    [SerializeField, Min(0.65f)]
    private float barrageWarning = 1.1f;
    [SerializeField, Min(1f)]
    private float barrageSpread = 6f;
    [SerializeField, Min(0.5f)]
    private float barrageHitRadius = 1.6f;
    [SerializeField, Min(0f)]
    private float barrageDamage = 10f;
    private readonly BeachBarrageSchedule barrage = new BeachBarrageSchedule();
    private readonly GameObject[] barrageMarkers = new GameObject[BeachBarrageSchedule.Capacity];
    private BeachObjectiveBeacon beacon;
    private BeachChapterDefinition chapter;
    private BeachMissionType missionType;
    private BeachStageDefinition stage;
    private Vector3 stageOrigin;
    private Vector3 depotPosition;
    private Vector3 heatPosition;
    private GameObject depot;
    private GameObject heatMarker;
    private Health defenseHealth;
    private bool cargoCarried;
    private bool contested;
    private float defenderScan;
    private float heatClock;
    private float heatWarning;
    private int defenseBand = -1;
    private int stageWave;

    private int RouteRegion => townLayout != null ? townLayout.RegionFor(chapter.Id, stageWave) : stageWave;
    public BeachTownLayout Layout => townLayout;

    private readonly List<EnemyAI> defenders = new List<EnemyAI>();
    private Light sun;
    private Color originalSun;
    private Color originalAmbient;
    private Color originalFog;
    private float originalIntensity;
    private float originalFogDensity;
    private bool originalFogEnabled;
    private bool atmosphereApplied;
    private EnemyDirector enemies;
    private Transform player;
    private Health playerHealth;
    private PlayerCombat combat;
    private PlayerWaterRefuge refuge;
    private GameObject missionRoot;
    private static BeachChapterMission current;
    private static readonly HitscanWeapon blastQuery = new HitscanWeapon();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCurrent() => current = null;

    public static void BlastObjectives(Vector3 point, float radius, float damage, System.Func<float, float> falloff = null)
    {
        if (current == null || !current.active || current.ObjectiveComplete || current.pressureRelieved) return;
        for (int i = current.objectiveObjects.Count - 1; i >= 0; i--)
        {
            var target = current.objectiveObjects[i];
            if (target == null || !target.activeInHierarchy) continue;
            var facility = target.GetComponent<BeachOperationTarget>();
            var hp = target.GetComponent<Health>();
            var combatTarget = target.GetComponent<BeachCombatTarget>();
            if (facility == null && (hp == null || (combatTarget == null || combatTarget.Friendly) && current.missionType != BeachMissionType.Demolish && (!current.TaskActive || current.stage.Task != BeachTaskKind.BeamCircuit)))
            {
                continue;
            }

            var body = target.GetComponent<Collider>();
            Vector3 nearest = body != null ? body.ClosestPoint(point) : target.transform.position;
            if ((nearest - point).sqrMagnitude > radius * radius) continue;
            Vector3 origin = point + Vector3.up * 0.5f;
            Vector3 destination = body != null ? body.bounds.center : target.transform.position + Vector3.up;
            Vector3 delta = destination - origin;
            RaycastHit obstruction;
            if (delta.sqrMagnitude > 0.01f && blastQuery.TryGetHit(
                new Ray(origin, delta.normalized),
                Mathf.Max(0f, delta.magnitude - 0.1f),
                Physics.DefaultRaycastLayers,
                current.player,
                out obstruction,
                collider => collider.transform.IsChildOf(target.transform) || collider.GetComponentInParent<EnemyAI>() != null
            ))
            {
                continue;
            }

            if (facility != null)
            {
                facility.TakeDamage(damage * (falloff != null ? falloff(Vector3.Distance(nearest, point)) : 1f));
            }
            else
            {
                hp.TakeDamage(damage * (falloff != null ? falloff(Vector3.Distance(nearest, point)) : 1f));
            }
        }
    }

    public BeachEscortMission Escort { get; private set; }
    public string FailureReason { get; private set; }

    private readonly List<GameObject> objectiveObjects = new List<GameObject>();
    private readonly List<BeachInteractiveProp> props = new List<BeachInteractiveProp>();

    public BeachInteractiveProp NearbyProp
    {
        get
        {
            BeachInteractiveProp closest = null;
            float distance = float.PositiveInfinity;
            foreach (var prop in props)
            {
                if (prop == null || !prop.gameObject.activeInHierarchy || !prop.CanUse) continue;
                float squared = (prop.transform.position - player.position).sqrMagnitude;
                if (squared >= distance) continue;
                closest = prop;
                distance = squared;
            }

            return closest;
        }
    }

    public bool TryInteract()
    {
        if (active && combatScenario != null && combatScenario.TryInteract()) return true;
        if (active && TaskActive && TryTaskInteract()) return true;
        if (operation != null && active && TryOperationInteract()) return true;
        if (active && Escort != null && Escort.CanRepair)
        {
            var owner = GetComponent<BeachRunController>();
            return owner != null && owner.TryRepairBoat(Escort);
        }

        var prop = NearbyProp;
        return active && prop != null && prop.TryUse();
    }

    private int objectiveGoal;
    private int objectiveCount;
    private float objectiveClock;
    private float zoneClock;
    private float hazardClock;
    private bool active;

    private bool TimedHold => missionType == BeachMissionType.Survive || missionType == BeachMissionType.Defend;

    public bool ObjectiveComplete { get; private set; }
    public string ObjectiveStatus { get; private set; } = "";

    public string CompactStatus => combatScenario != null ? CombatPrompt.Action : TaskActive ? TaskCompactStatus : operation != null && operation.Kind == BeachOperationKind.Courier && !ObjectiveComplete ? operation.CommanderDown ? "回收掉落情报" : "追击通信官" : ObjectiveStatus;

    public Vector3 ObjectivePosition { get; private set; }

    public bool HasEnemySpawnFocus => active;

    public bool EnemySpawningAllowed => active && (combatScenario == null || combatObjectiveArmed) && string.IsNullOrEmpty(FailureReason) && playerHealth != null && !playerHealth.IsDead;

    public bool AwaitingObjective => EnemySpawningAllowed && !ObjectiveComplete;

    public Vector3 EnemySpawnFocus => missionType == BeachMissionType.Eliminate ? stageOrigin : ObjectivePosition;

    public bool HazardTelegraphing => barrage.Active || operationStrike.Phase == BeachStrikePhase.Tracking || operationStrike.Phase == BeachStrikePhase.Locked;

    public bool IsExplosiveCargo => active && cargoCarried && chapter != null && chapter.Id == 4;

    public bool IsObjectiveMission => missionType != BeachMissionType.Eliminate;

    public bool RequiresRegionVisit => townLayout != null && missionType == BeachMissionType.Eliminate;

    public int ProgressStamp => combatScenario != null ? combatScenario.DestroyedTargets : TaskActive ? taskIndex * 8 + (taskStarted ? 4 : 0) + (taskWorking ? 2 : 0) : operation != null ? operation.CampaignMask * 128 + operation.NodeMask * 32 + operation.Interceptions * 4 + (operation.Carrying ? 2 : 0) + (operation.Dodged ? 1 : 0) + (operation.BossDown ? 8192 : 0) + (operation.CommanderDown ? 16384 : 0) : objectiveCount + (Escort != null ? Escort.CompletedStops * 8 : 0) + (cargoCarried ? 64 : 0);

    public bool HasObjectiveMarker => !ObjectiveComplete && (RequiresRegionVisit || townLayout != null && missionType == BeachMissionType.Survive || missionType == BeachMissionType.Recover || missionType == BeachMissionType.Demolish || missionType == BeachMissionType.Secure || missionType == BeachMissionType.Escort || missionType == BeachMissionType.Deliver || missionType == BeachMissionType.Defend || missionType == BeachMissionType.Sprint);

    public void Configure(
        EnemyDirector director,
        Transform playerTransform,
        Health health,
        PlayerWaterRefuge water,
        PlayerCombat weapon = null
    )
    {
        enemies = director;
        player = playerTransform;
        playerHealth = health;
        refuge = water;
        combat = weapon;
        if (enemies != null)
        {
            enemies.BindMission(this);
        }
    }

    public void Begin(int chapterId, int wave) => BeginMission(chapterId, wave, false);

    public void BeginTacticalPrototype()
    {
        End();
        ResetOperationCampaign(6, null);
        BeginMission(6, 1, true);
    }

    private void BeginMission(int chapterId, int wave, bool tacticalPrototype)
    {
        Cleanup();
        pressureRelieved = false;
        playerHealth.SetStageSafe(false);
        operation = null;
        current = this;
        chapter = BeachChapterCatalog.Get(chapterId);
        stage = tacticalPrototype ? BeachTacticalPlan.Stage : BeachStageCatalog.Get(chapterId, wave);
        stageWave = wave;
        missionType = stage.Mission;
        stageOrigin = townLayout != null ? townLayout.Route(chapterId, wave).center : player.position;
        facilityPositions.Clear();
        objectiveGoal = Mathf.Max(1, stage.Count);
        if (missionType == BeachMissionType.Survive || missionType == BeachMissionType.Defend)
        {
            objectiveGoal = Mathf.CeilToInt(stage.Seconds);
        }

        if (missionType == BeachMissionType.Eliminate)
        {
            objectiveGoal = 0;
        }

        objectiveCount = 0;
        FailureReason = null;
        objectiveClock = zoneClock = hazardClock = 0f;
        defenderScan = heatClock = heatWarning = 0f;
        defenseBand = -1;
        cargoCarried = contested = false;
        ObjectiveComplete = missionType == BeachMissionType.Eliminate && (townLayout == null || townLayout.Reached(player.position, RouteRegion));
        ObjectiveStatus = "";
        ObjectivePosition = player != null ? player.position : Vector3.zero;
        missionRoot = new GameObject("Chapter " + chapter.Id + " · " + chapter.Title);
        active = true;
        if (tacticalPrototype)
        {
            enemies.SetTacticalPrototypeStage();
        }

        ApplyAtmosphere();
        if (stage.CombatObjective != BeachCombatObjectiveKind.None)
        {
            BeginCombatObjective();
            return;
        }
        if (TaskActive)
        {
            BeginTask();
            return;
        }

        if (stage.Operation != BeachOperationKind.None)
        {
            BeginOperation();
            RefreshOperation();
            return;
        }

        SpawnSetpiece(chapter.Setpiece);
        SpawnInteractiveProps(wave);
        if (chapterId == 24 && wave == 3)
        {
            BeginBossRescue();
        }

        if (missionType == BeachMissionType.Recover || missionType == BeachMissionType.Deliver)
        {
            SpawnCollectibles(chapter.ObjectiveProp);
        }
        else if (missionType == BeachMissionType.Demolish)
        {
            SpawnTargets(chapter.ObjectiveProp);
        }
        else if (missionType == BeachMissionType.Secure)
        {
            SpawnControlPoints("relay-terminal");
        }
        else if (missionType == BeachMissionType.Escort)
        {
            BeginEscort(chapter.ObjectiveProp, wave);
        }
        else if (missionType == BeachMissionType.Sprint)
        {
            SpawnControlPoints("route-beacon");
        }
        else if (missionType == BeachMissionType.Defend)
        {
            SpawnDefense();
        }

        if (missionType == BeachMissionType.Deliver)
        {
            SpawnDepot();
        }

        if (!active) return;
        SpawnCoverPocket();
        SpawnPreparedRouteCover();
        if (HasObjectiveMarker && objectiveMarkerMaterial != null)
        {
            var marker = new GameObject("Current mission target · blue");
            marker.transform.SetParent(missionRoot.transform, false);
            beacon = marker.AddComponent<BeachObjectiveBeacon>();
            beacon.Initialize(objectiveMarkerMaterial, objectiveFont, missionType == BeachMissionType.Secure ? stage.Radius : 2f);
        }

        RefreshStatus();
    }

    public void Tick(float deltaTime)
    {
        if (!active || deltaTime <= 0f || player == null || playerHealth == null || playerHealth.IsDead) return;
        TickBossSupplies();
        if (combatScenario != null)
        {
            TickCombatObjective(deltaTime);
            return;
        }
        if (ObjectiveComplete && IsObjectiveMission)
        {
            RelievePressure();
            return;
        }

        if (TaskActive)
        {
            TickTask(deltaTime);
            return;
        }

        if (operation != null)
        {
            TickOperation(deltaTime);
            if (ObjectiveComplete)
            {
                RelievePressure();
            }

            return;
        }

        if (RequiresRegionVisit && !ObjectiveComplete && townLayout.Reached(player.position, RouteRegion))
        {
            ObjectiveComplete = true;
        }

        if (InTimedMissionArea())
        {
            objectiveClock += deltaTime;
        }

        if (missionType == BeachMissionType.Recover || missionType == BeachMissionType.Deliver)
        {
            // CharacterController overlap callbacks vary when warping/restoring. Proximity owns pickup truth.
            foreach (var item in objectiveObjects)
            {
                if (item == null || !item.activeSelf) continue;
                Vector3 delta = player.position - item.transform.position;
                if (delta.x * delta.x + delta.z * delta.z < 3.24f && Mathf.Abs(delta.y) < 2.5f)
                {
                    RegisterPickup(item.GetComponent<BeachMissionPickup>());
                }
            }
        }

        if (stage.Deadline > 0f && objectiveClock >= stage.Deadline && !ObjectiveComplete)
        {
            FailureReason = "行动超时 · 停火跑向蓝标，先处理挡路的关键敌人";
            return;
        }

        if (missionType == BeachMissionType.Survive && objectiveClock >= objectiveGoal)
        {
            ObjectiveComplete = true;
        }
        else if (missionType == BeachMissionType.Secure)
        {
            TickControlPoint(deltaTime);
        }
        else if (missionType == BeachMissionType.Escort)
        {
            TickEscort(deltaTime);
        }
        else if (missionType == BeachMissionType.Deliver)
        {
            TickDelivery();
        }
        else if (missionType == BeachMissionType.Sprint)
        {
            TickRoute();
        }
        else if (missionType == BeachMissionType.Defend)
        {
            TickDefense(deltaTime);
        }

        if (ObjectiveComplete && IsObjectiveMission)
        {
            RelievePressure();
            RefreshStatus();
            return;
        }

        if (stage.Has(BeachStageRule.Barrage))
        {
            TickHazard(deltaTime);
        }

        if (stage.Has(BeachStageRule.HotGround))
        {
            TickHeat(deltaTime);
        }

        RefreshStatus();
    }

    private bool InTimedMissionArea()
    {
        if (townLayout == null || !TimedHold) return true;
        if (missionType != BeachMissionType.Defend || defenseHealth == null) return townLayout.Reached(player.position, RouteRegion);
        // The relay marker and timer share the actual protected object's position.
        Vector3 delta = player.position - defenseHealth.transform.position;
        float radius = townLayout.Stage(RouteRegion).arrivalRadius;
        return delta.x * delta.x + delta.z * delta.z <= radius * radius && Mathf.Abs(delta.y) < 5f;
    }

    public void End()
    {
        active = false;
        Cleanup();
    }

    private void SpawnSetpiece(string model)
    {
        if (townLayout != null) return;
        // The authored town already owns its major landmarks.
        Vector3 desired = stageOrigin + player.forward * 18f + player.right * (chapter.Id % 2 == 0 ? 6f : -6f);
        Vector3 position = ProjectGround(desired);
        GameObject visual = SpawnModel(model, position, Quaternion.Euler(0f, chapter.Id * 37f % 360f, 0f));
        if (visual != null)
        {
            var rs = visual.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            Bounds b = rs[0].bounds;
            foreach (var r in rs)
            {
                b.Encapsulate(r.bounds);
            }

            visual.transform.localScale *= 9f / Mathf.Max(0.1f, Mathf.Max(b.size.x, b.size.z));
            b = rs[0].bounds;
            foreach (var r in rs)
            {
                b.Encapsulate(r.bounds);
            }

            visual.transform.position += Vector3.up * (position.y - b.min.y);
        }
    }

    private void SpawnCollectibles(string model)
    {
        for (int i = 0; i < objectiveGoal; i++)
        {
            Vector3 position = chapter.Id == 1 && stageWave == 2 ? PreparedCargoPoint : ProjectObjective(i);
            GameObject item = SpawnModel("mission-cargo", position, Quaternion.Euler(0f, i * 83f, 0f));
            if (item == null)
            {
                item = GameObject.CreatePrimitive(PrimitiveType.Cube);
                item.transform.position = position;
            }

            item.name = "Recovered cargo " + (i + 1);
            item.transform.SetParent(missionRoot.transform, true);
            item.transform.localScale *= 0.8f;
            Collider collider = item.GetComponent<Collider>();
            if (collider != null)
            {
                RemoveObject(collider);
            }

            var trigger = item.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 1.8f;
            item.AddComponent<BeachMissionPickup>().Initialize(this);
            objectiveObjects.Add(item);
        }
    }

    private void SpawnInteractiveProps(int wave)
    {
        int count = Mathf.Min(9, 4 + chapter.Id / 4);
        int ammoCount = 0;
        int medicineCount = 0;
        var path = new NavMeshPath();
        NavMeshHit origin;
        if (!NavMesh.SamplePosition(player.position, out origin, 8f, NavMesh.AllAreas)) return;
        for (int i = 0; i < count; i++)
        {
            Vector3 position = Vector3.zero;
            bool placed = false;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                float angle = (i * 137.5f + attempt * 29f + chapter.Id * 17f + wave * 31f) * Mathf.Deg2Rad;
                float radius = 5f + i * 2.8f + attempt * 0.3f;
                if (stage.Has(BeachStageRule.ChainReaction) && i < 3)
                {
                    angle = (chapter.Id * 17f + wave * 31f + i * 32f + attempt * 29f) * Mathf.Deg2Rad;
                    radius = 8f + i * 0.5f + attempt * 0.3f;
                }

                Vector3 desired = (townLayout != null ? stageOrigin : player.position) + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                if (refuge != null && refuge.Arena != null)
                {
                    desired = refuge.Arena.Clamp(desired, 3f);
                }

                NavMeshHit hit;
                if (!NavMesh.SamplePosition(desired, out hit, 5f, NavMesh.AllAreas) || (refuge != null && refuge.WaterZone != null && !refuge.WaterZone.IsDryGround(hit.position, 2f)) || !NavMesh.CalculatePath(origin.position, hit.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
                {
                    continue;
                }

                bool crowded = false;
                foreach (var target in objectiveObjects)
                {
                    if (target != null && (target.transform.position - hit.position).sqrMagnitude < 16f)
                    {
                        crowded = true;
                        break;
                    }
                }

                foreach (var prop in props)
                {
                    if ((prop.transform.position - hit.position).sqrMagnitude < 4f * 4f)
                    {
                        crowded = true;
                        break;
                    }
                }

                if (crowded || TooCloseToFacility(hit.position)) continue;
                position = hit.position;
                placed = true;
                break;
            }

            if (!placed) continue;
            int kinds = chapter.Id >= 7 ? 4 : chapter.Id >= 3 ? 3 : 2;
            var kind = (BeachInteractiveProp.Kind)(i % kinds);
            if (stage.Has(BeachStageRule.ChainReaction) && i < 3)
            {
                kind = BeachInteractiveProp.Kind.PowderBarrel;
            }

            if (FixedBossSupplies && kind == BeachInteractiveProp.Kind.AmmoCrate) continue;
            if (kind == BeachInteractiveProp.Kind.AmmoCrate && (ammoCount >= 1 || Random.value >= 0.35f)) continue;
            if (kind == BeachInteractiveProp.Kind.MedicineChest && (medicineCount >= 1 || Random.value >= 0.25f)) continue;
            string model = kind == BeachInteractiveProp.Kind.PowderBarrel ? "barrel" : "cannon-mobile";
            GameObject supplyPrefab = kind == BeachInteractiveProp.Kind.AmmoCrate ? ammoBoxPrefab : kind == BeachInteractiveProp.Kind.MedicineChest ? medicalBoxPrefab : null;
            var item = kind == BeachInteractiveProp.Kind.AmmoCrate || kind == BeachInteractiveProp.Kind.MedicineChest ? (supplyPrefab != null ? Instantiate(supplyPrefab, position, Quaternion.Euler(0f, i * 83f, 0f), missionRoot.transform) : null) : SpawnModel(model, position, Quaternion.Euler(0f, i * 83f, 0f));
            if (item == null) continue;
            if (kind == BeachInteractiveProp.Kind.MedicineChest)
            {
                Vector3 direction = player.position - position;
                direction.y = 0f;
                if (direction.sqrMagnitude > 0.01f)
                {
                    item.transform.rotation = Quaternion.LookRotation(direction);
                }
            }

            var renderers = item.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                RemoveObject(item);
                continue;
            }

            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
            }
            // Supply prefabs already have deliberately authored dimensions and root colliders.
            if (supplyPrefab == null)
            {
                float height = kind == BeachInteractiveProp.Kind.Cannon ? 1.3f : 1f;
                item.transform.localScale *= height / Mathf.Max(0.1f, bounds.size.y);
            }

            bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
            }

            item.transform.position += Vector3.up * (position.y - bounds.min.y);
            var collider = item.GetComponent<BoxCollider>();
            if (collider == null)
            {
                collider = item.AddComponent<BoxCollider>();
                BeachCollisionGeometry.FitBox(item, collider);
            }

            var obstacle = item.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = collider.center;
            obstacle.size = collider.size;
            obstacle.carving = true;
            var interaction = item.AddComponent<BeachInteractiveProp>();
            interaction.Initialize(kind, player, combat, playerHealth, enemies);
            interaction.ChainEnabled = stage.Has(BeachStageRule.ChainReaction);
            props.Add(interaction);
            if (kind == BeachInteractiveProp.Kind.AmmoCrate)
            {
                ammoCount++;
            }
            else if (kind == BeachInteractiveProp.Kind.MedicineChest)
            {
                medicineCount++;
            }
        }
    }

    private void SpawnTargets(string model)
    {
        for (int i = 0; i < objectiveGoal; i++)
        {
            Vector3 position = ProjectObjective(i);
            GameObject target = SpawnModel("enemy-generator", position, Quaternion.Euler(0f, i * 97f, 0f));
            if (target == null)
            {
                target = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                target.transform.position = position;
            }

            target.name = "Enemy installation " + (i + 1);
            target.transform.SetParent(missionRoot.transform, true);
            if (target.GetComponent<Collider>() == null)
            {
                var collider = target.AddComponent<BoxCollider>();
                BeachCollisionGeometry.FitBox(target, collider);
                var obstacle = target.AddComponent<NavMeshObstacle>();
                obstacle.shape = NavMeshObstacleShape.Box;
                obstacle.center = collider.center;
                obstacle.size = collider.size;
                obstacle.carving = true;
            }

            var health = target.AddComponent<Health>();
            health.SetEncounterMaxHealth(chapter.Id == 3 && stageWave == 1 ? 100f : 45f + chapter.Id * 1.5f + i * 6f);
            health.OnTakeDamageEvent += amount => BeachVfx.Play(BeachVfx.Cue.Impact, target.transform.position + Vector3.up);
            health.OnDeath += () =>
            {
                BeachVfx.Play(BeachVfx.Cue.Blast, target.transform.position + Vector3.up * 0.4f);
                RegisterObjective(target);
            };
            objectiveObjects.Add(target);
            if ((chapter.Id == 3 || chapter.Id == 4) && stageWave == 1)
            {
                Vector3 barrelPoint = ProjectGround(target.transform.position + player.right * 2.5f);
                var barrel = SpawnModel("barrel", barrelPoint, Quaternion.identity);
                if (barrel != null)
                {
                    var box = barrel.GetComponent<BoxCollider>();
                    if (box == null)
                    {
                        box = barrel.AddComponent<BoxCollider>();
                    }

                    BeachCollisionGeometry.FitBox(barrel, box);
                    var interaction = barrel.AddComponent<BeachInteractiveProp>();
                    interaction.Initialize(BeachInteractiveProp.Kind.PowderBarrel, player, combat, playerHealth, enemies);
                    interaction.ChainEnabled = true;
                    props.Add(interaction);
                }
            }
        }
    }

    private void SpawnControlPoints(string model)
    {
        for (int i = 0; i < objectiveGoal; i++)
        {
            Vector3 position = ProjectObjective(i);
            GameObject point = SpawnModel(model, position, Quaternion.Euler(0f, i * 61f, 0f));
            if (point == null)
            {
                point = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                point.transform.position = position;
            }

            point.name = "Shore control point " + (i + 1);
            point.transform.SetParent(missionRoot.transform, true);
            point.transform.localScale *= 0.65f;
            var glow = point.AddComponent<SphereCollider>();
            glow.isTrigger = true;
            glow.radius = 7.5f;
            point.SetActive(i == 0);
            objectiveObjects.Add(point);
        }

        ObjectivePosition = objectiveObjects.Count > 0 ? objectiveObjects[0].transform.position : player.position;
    }

    private void BeginEscort(string model, int wave)
    {
        var path = escortRoutes != null ? escortRoutes.Find(chapter.Id, wave) ?? escortRoutes.Find(chapter.Id <= 12 ? 9 : 13, 1) : null;
        if (chapter.Id == 7 || chapter.Id == 19 || chapter.Id == 21 || chapter.Id == 22) model = "ship-pirate-medium";
        var prefab = Resources.Load<GameObject>("BeachCampaign/Models/" + model);
        if (path == null || path.waterPoints == null || path.waterPoints.Length < 2 || prefab == null)
        {
            FailureReason = "护送航线或船只资源缺失";
            Debug.LogError(FailureReason, this);
            return;
        }

        var ship = new GameObject("Coastal rescue vessel");
        ship.transform.SetParent(missionRoot.transform, false);
        ship.transform.position = path.waterPoints[0];
        var visual = Instantiate(prefab, ship.transform);
        visual.name = "VesselModel";
        var renderers = visual.GetComponentsInChildren<MeshRenderer>();
        Bounds bounds = renderers[0].bounds;
        foreach (var renderer in renderers)
        {
            bounds.Encapsulate(renderer.bounds);
        }

        visual.transform.localScale *= 5f / Mathf.Max(bounds.size.x, bounds.size.z);
        if (bounds.size.x > bounds.size.z)
        {
            visual.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        }

        bounds = renderers[0].bounds;
        foreach (var renderer in renderers)
        {
            bounds.Encapsulate(renderer.bounds);
        }

        visual.transform.position += Vector3.up * (ship.transform.position.y - bounds.min.y - 0.25f);
        foreach (var oldCollider in visual.GetComponentsInChildren<Collider>())
        {
            RemoveObject(oldCollider);
        }

        var collider = ship.AddComponent<BoxCollider>();
        collider.center = new Vector3(0f, 0.65f, 0f);
        collider.size = new Vector3(2f, 1.6f, 5f);
        ship.AddComponent<Health>();
        Escort = ship.AddComponent<BeachEscortMission>();
        Escort.Initialize(path, chapter.Id, player, refuge, visual.transform, escortMarkerMaterial);
        ObjectivePosition = Escort.GuidePosition;
    }

    private void TickControlPoint(float deltaTime)
    {
        if (objectiveCount >= objectiveGoal || objectiveObjects.Count == 0) return;
        GameObject point = objectiveObjects[objectiveCount];
        ObjectivePosition = point.transform.position;
        float distance = Vector3.Distance(player.position, ObjectivePosition);
        contested = false;
        if (stage.Has(BeachStageRule.Contested))
        {
            foreach (var enemy in EnemyAI.ActiveEnemies)
            {
                if (enemy != null && enemy.State != EnemyAI.AIState.Dead && (enemy.transform.position - ObjectivePosition).sqrMagnitude < stage.Radius * stage.Radius)
                {
                    contested = true;
                    break;
                }
            }
        }

        zoneClock = distance <= stage.Radius && !contested ? zoneClock + deltaTime : Mathf.Max(0f, zoneClock - deltaTime * 0.35f);
        if (zoneClock < stage.Seconds) return;
        zoneClock = 0f;
        point.SetActive(false);
        BeachVfx.Play(BeachVfx.Cue.Collect, point.transform.position + Vector3.up);
        objectiveCount++;
        var adventure = GetComponent<BeachAdventure>();
        if (adventure != null && Application.isPlaying)
        {
            adventure.AwardObjectiveExperience(15);
        }

        if (objectiveCount < objectiveGoal)
        {
            objectiveObjects[objectiveCount].SetActive(true);
        }
        else
        {
            ObjectiveComplete = true;
        }
    }

    private void TickEscort(float deltaTime)
    {
        if (Escort == null) return;
        Escort.Tick(deltaTime);
        ObjectivePosition = Escort.GuidePosition;
        ObjectiveComplete = Escort.Complete;
        if (Escort.Failed)
        {
            FailureReason = "护送船已沉没 · 请保护船体并及时维修";
        }
    }

    private void TickHazard(float deltaTime)
    {
        if (!barrage.Active)
        {
            hazardClock += deltaTime;
            float interval = chapter.HazardInterval > 0 ? chapter.HazardInterval : 9f;
            if (TimedHold)
            {
                interval = BeachMissionPacing.BarrageInterval(interval, objectiveClock, objectiveGoal);
            }

            if (hazardClock < interval) return;
            hazardClock = 0f;
            int strikes = chapter.Id <= 5 ? 6 : chapter.Id < 15 ? barrageStrikes : Mathf.Min(12, barrageStrikes + 2);
            // Capture exactly once. All later strikes belong to this fixed footprint.
            barrage.Begin(ProjectGround(player.position), strikes, barrageInterval, barrageWarning, barrageSpread, chapter.Id * 0.7f);
        }

        barrage.Advance(deltaTime);
        int index;
        Vector3 point;
        while (barrage.TryIssue(out index, out point))
        {
            if (barrageMarkers[index] == null)
            {
                barrageMarkers[index] = SpawnModel("danger-ring", point, Quaternion.identity);
            }

            var marker = barrageMarkers[index];
            if (marker == null) continue;
            marker.name = "Locked storm strike " + index;
            marker.transform.position = point + Vector3.up * 0.08f;
            marker.transform.localScale = Vector3.one * (barrageHitRadius * 2f / 7f);
            marker.SetActive(true);
        }

        while (barrage.TryRelease(out index, out point))
        {
            if (barrageMarkers[index] != null)
            {
                barrageMarkers[index].SetActive(false);
            }

            if (BeachBossController.PulseHits(player.position, point, barrageHitRadius))
            {
                playerHealth.TakeDamage(barrageDamage);
            }

            BeachVfx.Play(BeachVfx.Cue.ArtilleryBurst, point);
        }
    }

    private Vector3 ProjectAroundPlayer(float minRadius, float maxRadius, float angleOffset = 0f)
    {
        float angle = (chapter.Id * 47f + objectiveCount * 63f + angleOffset) * Mathf.Deg2Rad;
        float distance = Mathf.Lerp(minRadius, maxRadius, ((chapter.Id * 13 + objectiveCount * 7) % 100) / 100f);
        Vector3 desired = player.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
        if (refuge != null && refuge.Arena != null)
        {
            desired = refuge.Arena.Clamp(desired, 3f);
        }

        if (NavMesh.SamplePosition(desired, out NavMeshHit hit, 12f, NavMesh.AllAreas)) return hit.position;
        return player.position + (desired - player.position).normalized * Mathf.Min(8f, maxRadius);
    }

    private Vector3 ProjectObjective(int index)
    {
        NavMeshHit origin;
        if (!NavMesh.SamplePosition(player.position, out origin, 8f, NavMesh.AllAreas)) return player.position;
        var path = new NavMeshPath();
        for (int attempt = 0; attempt < 20; attempt++)
        {
            float angle = (chapter.Id * 47 + index * 137.5f + attempt * 31) * Mathf.Deg2Rad;
            Vector3 desired = townLayout != null ? townLayout.ObjectivePoint(RouteRegion, ObjectiveIndex(index + attempt)) : stageOrigin + new Vector3(Mathf.Cos(angle + stageWave * 0.7f), 0, Mathf.Sin(angle + stageWave * 0.7f)) * (10 + index * 2 + attempt % 4);
            if (refuge != null && refuge.Arena != null)
            {
                desired = refuge.Arena.Clamp(desired, 3f);
            }

            NavMeshHit hit;
            if (!NavMesh.SamplePosition(desired, out hit, 5f, NavMesh.AllAreas) || refuge != null && refuge.WaterZone != null && !refuge.WaterZone.IsDryGround(hit.position, 1f) || !NavMesh.CalculatePath(origin.position, hit.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
            {
                continue;
            }

            bool overlaps = false;
            foreach (var other in objectiveObjects)
            {
                if (other != null && (other.transform.position - hit.position).sqrMagnitude < 36)
                {
                    overlaps = true;
                    break;
                }
            }

            if (townLayout != null)
            {
                foreach (var prop in props)
                {
                    if (prop != null && (prop.transform.position - hit.position).sqrMagnitude < 9)
                    {
                        overlaps = true;
                        break;
                    }
                }
            }

            if (!overlaps) return hit.position;
        }

        return origin.position;
    }

    private int ObjectiveIndex(int index)
    {
        var points = townLayout.Stage(RouteRegion).objectivePoints;
        int start = (chapter.Id * 3 + stageWave * 2) % points.Length;
        int step = chapter.Id % 2 == 0 ? 1 : -1;
        return (start + step * index % points.Length + points.Length) % points.Length;
    }

    public void CaptureProgress(BeachChapterCheckpoint checkpoint)
    {
        checkpoint.operationCampaign = operationCampaign;
        checkpoint.taskRewardStage = checkpoint.taskRewardChoice = 0;
        if (TaskActive && stage.Task == BeachTaskKind.SupportChoice && taskStarted)
        {
            checkpoint.taskRewardStage = chapter.Id * 10 + stageWave;
            checkpoint.taskRewardChoice = taskIndex + 1;
        }

        if (operation != null)
        {
            CaptureOperation(checkpoint);
            return;
        }

        checkpoint.objectiveDone = objectiveCount;
        checkpoint.objectiveSeconds = objectiveClock;
        checkpoint.holdSeconds = zoneClock;
        checkpoint.cargoCarried = cargoCarried;
        checkpoint.defenseHealth = defenseHealth != null ? defenseHealth.CurrentHealth : 0f;
        checkpoint.escortStop = Escort != null ? Escort.CompletedStops : 0;
        for (int i = 0; i < objectiveObjects.Count; i++)
        {
            if (objectiveObjects[i] != null && !objectiveObjects[i].activeSelf && (missionType != BeachMissionType.Secure || i < objectiveCount))
            {
                checkpoint.objectiveMask |= 1 << i;
            }
        }
    }

    public void RestoreProgress(BeachChapterCheckpoint checkpoint)
    {
        if (TaskActive)
        {
            if (stage.Task == BeachTaskKind.SupportChoice && checkpoint != null && checkpoint.taskRewardStage == chapter.Id * 10 + stageWave && checkpoint.taskRewardChoice > 0)
            {
                taskStarted = true;
                taskIndex = checkpoint.taskRewardChoice - 1;
                taskPoints[0].gameObject.SetActive(false);
                taskPoints[1].gameObject.SetActive(false);
                taskPoints[2].gameObject.SetActive(true);
                RefreshTask();
            }

            return;
            // Other world tasks restart; chapter resources and already granted support remain intact.
        }

        if (operation != null)
        {
            RestoreOperation(checkpoint);
            return;
        }

        if (!IsObjectiveMission || checkpoint == null) return;
        objectiveCount = Mathf.Clamp(checkpoint.objectiveDone, 0, objectiveGoal);
        objectiveClock = checkpoint.objectiveSeconds;
        zoneClock = Mathf.Min(checkpoint.holdSeconds, stage.Seconds);
        cargoCarried = checkpoint.cargoCarried;
        if (defenseHealth != null && checkpoint.defenseHealth > 0f)
        {
            defenseHealth.TakeDamage(Mathf.Max(0f, defenseHealth.MaxHealth - checkpoint.defenseHealth));
        }

        for (int i = 0; i < objectiveObjects.Count; i++)
        {
            bool completed = checkpoint.objectiveMask != 0 ? (checkpoint.objectiveMask & 1 << i) != 0 : i < objectiveCount;
            objectiveObjects[i].SetActive(missionType == BeachMissionType.Secure || missionType == BeachMissionType.Sprint ? i == objectiveCount : !completed);
        }

        if (Escort != null)
        {
            Escort.RestoreStops(checkpoint.escortStop);
        }

        ObjectiveComplete = missionType == BeachMissionType.Survive || missionType == BeachMissionType.Defend ? objectiveClock >= objectiveGoal : missionType == BeachMissionType.Escort ? Escort != null && Escort.Complete : objectiveCount >= objectiveGoal;
        if (RequiresRegionVisit)
        {
            ObjectiveComplete = townLayout.Reached(player.position, RouteRegion);
        }

        RefreshStatus();
    }

    private GameObject SpawnModel(string name, Vector3 position, Quaternion rotation)
    {
        if (string.IsNullOrEmpty(name)) return null;
        GameObject prefab = Resources.Load<GameObject>("BeachOverhaul/" + name);
        if (prefab == null)
        {
            prefab = Resources.Load<GameObject>("BeachCampaign/Models/" + name);
        }

        if (prefab == null) return null;
        GameObject instance = Instantiate(prefab, position, rotation, missionRoot.transform);
        instance.name = name;
        return instance;
    }

    private void RegisterObjective(GameObject completedObject)
    {
        if (!active || ObjectiveComplete) return;
        objectiveCount++;
        if (completedObject != null)
        {
            completedObject.SetActive(false);
        }

        if (objectiveCount >= objectiveGoal)
        {
            ObjectiveComplete = true;
            RelievePressure();
        }
    }

    internal void RegisterPickup(BeachMissionPickup pickup)
    {
        if (!active || ObjectiveComplete || pickup == null || !pickup.gameObject.activeSelf) return;
        if (missionType == BeachMissionType.Deliver)
        {
            if (cargoCarried) return;
            cargoCarried = true;
            pickup.gameObject.SetActive(false);
            var adventure = GetComponent<BeachAdventure>();
            if (adventure != null && Application.isPlaying)
            {
                adventure.AwardObjectiveExperience(15);
            }

            BeachVfx.Play(BeachVfx.Cue.Collect, pickup.transform.position + Vector3.up);
            RefreshStatus();
            return;
        }

        BeachVfx.Play(BeachVfx.Cue.Collect, pickup.transform.position + Vector3.up);
        RegisterObjective(pickup.gameObject);
    }

    private void RefreshStatus()
    {
        if (missionType == BeachMissionType.Eliminate)
        {
            ObjectiveStatus = chapter.BossTier > 0 ? "击败首领 · 护卫无需全部击杀" : townLayout != null ? townLayout.Stage(RouteRegion).title + (ObjectiveComplete ? " · 清除本区全部敌人" : " · 前往蓝色路标并清敌") : "清除本阶段全部敌人";
            if (ProtectedFacility != null)
            {
                ObjectiveStatus += " · 救援船耐久 " + Mathf.CeilToInt(ProtectedFacility.CurrentHealth);
            }

            if (RequiresRegionVisit && !ObjectiveComplete)
            {
                ObjectivePosition = stageOrigin;
                if (beacon != null)
                {
                    beacon.Show(stageOrigin, "前往" + townLayout.Stage(RouteRegion).title + "\n清理这片区域");
                }
            }
            else if (beacon != null)
            {
                beacon.gameObject.SetActive(false);
            }

            return;
        }

        if (ObjectiveComplete)
        {
            ObjectiveStatus = "目标完成 · 选择强化后进入下一阶段";
            if (beacon != null)
            {
                beacon.gameObject.SetActive(false);
            }

            return;
        }

        if (missionType == BeachMissionType.Recover || missionType == BeachMissionType.Demolish)
        {
            for (int i = 0; i < objectiveObjects.Count; i++)
            {
                if (objectiveObjects[i] != null && objectiveObjects[i].activeInHierarchy)
                {
                    ObjectivePosition = objectiveObjects[i].transform.position;
                    break;
                }
            }

            ObjectiveStatus = (missionType == BeachMissionType.Recover ? "走近蓝箱回收补给 " : "射击摧毁敌方设施 ") + objectiveCount + " / " + objectiveGoal;
        }
        else if (missionType == BeachMissionType.Secure)
        {
            if (objectiveCount < objectiveObjects.Count)
            {
                ObjectivePosition = objectiveObjects[objectiveCount].transform.position;
            }

            ObjectiveStatus = "占领信标 " + objectiveCount + "/" + objectiveGoal + " · " + (contested ? "先清除圈内敌人" : "蓝圈内守住 " + Mathf.CeilToInt(Mathf.Max(0f, stage.Seconds - zoneClock)) + " 秒");
        }
        else if (missionType == BeachMissionType.Escort)
        {
            ObjectiveStatus = Escort == null ? "护送资源未就绪"
                : (Escort.RequiresCloseEscort ? "跟随蓝色岸线 · " : "保护补给船 · ") + Escort.Status;
        }
        else if (missionType == BeachMissionType.Survive)
        {
            if (townLayout != null)
            {
                ObjectivePosition = stageOrigin;
            }

            ObjectiveStatus = "在区域内生存 " + Mathf.Min(objectiveGoal, Mathf.FloorToInt(objectiveClock)) + " / " + objectiveGoal + " 秒";
            if (townLayout != null && !townLayout.Reached(player.position, RouteRegion))
            {
                ObjectiveStatus = "前往" + townLayout.Stage(RouteRegion).title + " · " + ObjectiveStatus;
            }
        }
        else if (missionType == BeachMissionType.Deliver)
        {
            ObjectivePosition = depotPosition;
            if (!cargoCarried)
            {
                foreach (var item in objectiveObjects)
                {
                    if (item != null && item.activeSelf)
                    {
                        ObjectivePosition = item.transform.position;
                        break;
                    }
                }
            }

            ObjectiveStatus = (cargoCarried ? "送回蓝色仓库 " : "走近蓝箱搬运物资 ") + objectiveCount + "/" + objectiveGoal;
            if (IsExplosiveCargo)
            {
                ObjectiveStatus += " · 携带炸药时无法 Dash";
            }
        }
        else if (missionType == BeachMissionType.Sprint)
        {
            if (objectiveCount < objectiveObjects.Count)
            {
                ObjectivePosition = objectiveObjects[objectiveCount].transform.position;
            }

            ObjectiveStatus = "前往蓝圈撤离点 " + objectiveCount + "/" + objectiveGoal;
        }
        else if (missionType == BeachMissionType.Defend)
        {
            ObjectivePosition = depotPosition;
            ObjectiveStatus = "保护中继 " + Mathf.CeilToInt(Mathf.Max(0, objectiveGoal - objectiveClock)) + " 秒 · 耐久 " + Mathf.CeilToInt(defenseHealth.CurrentHealth);
            if (!InTimedMissionArea())
            {
                ObjectiveStatus = "前往中继 · " + ObjectiveStatus;
            }
        }

        if (stage.Deadline > 0f)
        {
            ObjectiveStatus += " · 限时 " + Mathf.CeilToInt(Mathf.Max(0f, stage.Deadline - objectiveClock)) + "s";
        }

        if (beacon != null)
        {
            beacon.Show(
                ObjectivePosition,
                missionType == BeachMissionType.Secure ? "当前信标 " + (objectiveCount + 1) + "/" + objectiveGoal + "\n清敌后守圈 " + stage.Seconds + " 秒" : missionType == BeachMissionType.Recover ? "任务补给箱\n走近自动回收" : missionType == BeachMissionType.Demolish ? "干扰发生器\n射击摧毁" : missionType == BeachMissionType.Deliver ? cargoCarried ? "转运仓库\n将物资送到这里" : "任务货箱\n走近搬运一箱" : missionType == BeachMissionType.Defend ? "保护中继\n别让敌人摧毁它" : missionType == BeachMissionType.Sprint ? "撤离路标\n依次穿过蓝圈" : missionType == BeachMissionType.Survive && townLayout != null ? "前往" + townLayout.Stage(RouteRegion).title + "\n区域内开始生存计时" : "护送岸线\n在岸边跟随船只"
            );
        }
    }

    private static void RemoveObject(UnityEngine.Object value)
    {
        if (Application.isPlaying)
        {
            Destroy(value);
        }
        else
        {
            DestroyImmediate(value);
        }
    }

    private void Cleanup()
    {
        if (combatScenario != null)
        {
            combatScenario.Dispose();
            combatScenario = null;
        }
        CleanupTask();
        pilotRouteGate = null;
        pilotCargoDropped = false;
        CleanupOperation();
        if (current == this)
        {
            current = null;
        }

        barrage.Cancel();
        System.Array.Clear(barrageMarkers, 0, barrageMarkers.Length);
        foreach (var enemy in defenders)
        {
            if (enemy != null && enemy.State != EnemyAI.AIState.Dead)
            {
                enemy.ConfigureTarget(player, refuge);
            }
        }

        defenders.Clear();
        defenseHealth = null;
        depot = heatMarker = null;
        if (atmosphereApplied)
        {
            if (sun != null)
            {
                sun.color = originalSun;
                sun.intensity = originalIntensity;
            }

            RenderSettings.ambientLight = originalAmbient;
            RenderSettings.fog = originalFogEnabled;
            RenderSettings.fogColor = originalFog;
            RenderSettings.fogDensity = originalFogDensity;
            atmosphereApplied = false;
        }

        if (Escort != null)
        {
            Escort.RestoreTargets();
        }

        if (missionRoot != null)
        {
            if (Application.isPlaying)
            {
                Destroy(missionRoot);
            }
            else
            {
                DestroyImmediate(missionRoot);
            }
        }

        missionRoot = null;
        Escort = null;
        beacon = null;
        objectiveObjects.Clear();
        props.Clear();
        bossAmmoSpawned = 0;
        nextBossAmmoAttempt = 0f;
        active = false;
    }

    private void SpawnDepot()
    {
        depotPosition = stageOrigin;
        depot = SpawnModel("supply-depot", depotPosition, Quaternion.identity);
    }

    private void SpawnDefense()
    {
        if (!TryFacilityPoint(0, out depotPosition)) return;
        depot = SpawnModel("relay-terminal", depotPosition, Quaternion.identity);
        if (depot == null)
        {
            FailureReason = "中继资源缺失";
            return;
        }

        var box = depot.AddComponent<BoxCollider>();
        BeachCollisionGeometry.FitBox(depot, box);
        defenseHealth = depot.AddComponent<Health>();
        defenseHealth.SetEncounterMaxHealth(stage.DefenseHealth > 0f ? stage.DefenseHealth : 240f + chapter.Id * 5f);
        defenseHealth.OnDeath += () => FailureReason = "中继被摧毁 · 优先拦截攻击中继的敌人";
    }

    private void TickDelivery()
    {
        if (!cargoCarried || (player.position - depotPosition).sqrMagnitude > 9f) return;
        cargoCarried = false;
        objectiveCount++;
        BeachVfx.Play(BeachVfx.Cue.Collect, depotPosition + Vector3.up);
        if (objectiveCount >= objectiveGoal)
        {
            ObjectiveComplete = true;
        }
    }

    private void TickRoute()
    {
        if (objectiveCount >= objectiveObjects.Count) return;
        var point = objectiveObjects[objectiveCount];
        if ((player.position - point.transform.position).sqrMagnitude > stage.Radius * stage.Radius) return;
        point.SetActive(false);
        BeachVfx.Play(BeachVfx.Cue.Collect, point.transform.position + Vector3.up);
        objectiveCount++;
        if (objectiveCount < objectiveObjects.Count)
        {
            objectiveObjects[objectiveCount].SetActive(true);
        }
        else
        {
            ObjectiveComplete = true;
        }
    }

    private void TickDefense(float deltaTime)
    {
        if (defenseHealth == null || defenseHealth.IsDead) return;
        if (objectiveClock >= objectiveGoal)
        {
            ObjectiveComplete = true;
            return;
        }

        defenderScan += deltaTime;
        if (defenderScan < 0.75f) return;
        defenderScan = 0f;
        int band = BeachMissionPacing.Band(objectiveClock, objectiveGoal);
        foreach (var enemy in EnemyAI.ActiveEnemies)
        {
            if (enemy != null && enemy.State != EnemyAI.AIState.Dead && !defenders.Contains(enemy))
            {
                defenders.Add(enemy);
            }
        }

        defenders.RemoveAll(enemy => enemy == null || enemy.State == EnemyAI.AIState.Dead);
        defenders.Sort((a, b) => DefensePriority(b).CompareTo(DefensePriority(a)));
        defenseBand = band;
        for (int i = 0; i < defenders.Count; i++)
        {
            if (!defenders[i].IsDecoyed)
            {
                defenders[i].ConfigureTarget(i < 2 + band ? depot.transform : player, refuge);
            }
        }
    }

    private float DefensePriority(EnemyAI enemy)
    {
        var kind = enemy.GetComponent<BeachEnemyArchetype>();
        float roleScore = kind == null ? 20f : kind.Kind == BeachEnemyKind.Explosive ? 55f : kind.Kind == BeachEnemyKind.Artillery ? 45f : kind.Kind == BeachEnemyKind.Shooter || kind.Kind == BeachEnemyKind.Scout ? 35f : kind.Kind == BeachEnemyKind.Healer ? 5f : 20f;
        return roleScore - Vector3.Distance(enemy.transform.position, depotPosition) * 0.3f;
    }

    private void TickHeat(float deltaTime)
    {
        if (heatWarning > 0f)
        {
            heatWarning -= deltaTime;
            if (heatWarning <= 0f)
            {
                if ((player.position - heatPosition).sqrMagnitude < 12.25f)
                {
                    playerHealth.TakeDamage(TimedHold ? BeachMissionPacing.HeatDamage(chapter.Id, objectiveClock, objectiveGoal) : 14f);
                }

                BeachVfx.Play(BeachVfx.Cue.Blast, heatPosition);
                heatMarker.SetActive(false);
            }

            return;
        }

        heatClock += deltaTime;
        float interval = TimedHold ? BeachMissionPacing.HeatInterval(chapter.Id, objectiveClock, objectiveGoal) : 5f;
        if (heatClock < interval) return;
        heatClock = 0f;
        heatPosition = player.position;
        if (heatMarker == null)
        {
            heatMarker = SpawnModel("danger-ring", heatPosition, Quaternion.identity);
            if (heatMarker == null) return;
        }

        heatMarker.transform.position = heatPosition + Vector3.up * 0.08f;
        heatMarker.SetActive(true);
        heatWarning = TimedHold ? BeachMissionPacing.Warning(chapter.Id, objectiveClock, objectiveGoal) : 1.9f;
    }

    private void ApplyAtmosphere()
    {
        if (!Application.isPlaying || preserveSceneLighting) return;
        foreach (var root in player.gameObject.scene.GetRootGameObjects())
        {
            foreach (var light in root.GetComponentsInChildren<Light>())
            {
                if (light.type == LightType.Directional)
                {
                    sun = light;
                    break;
                }
            }
        }

        originalAmbient = RenderSettings.ambientLight;
        originalFogEnabled = RenderSettings.fog;
        originalFog = RenderSettings.fogColor;
        originalFogDensity = RenderSettings.fogDensity;
        if (sun != null)
        {
            originalSun = sun.color;
            originalIntensity = sun.intensity;
        }

        bool storm = stage.Has(BeachStageRule.Barrage);
        bool dusk = chapter.Id % 4 == 0;
        if (sun != null)
        {
            sun.color = storm ? new Color(0.66f, 0.8f, 1f) : dusk ? new Color(1f, 0.72f, 0.48f) : new Color(1f, 0.95f, 0.84f);
            sun.intensity = originalIntensity * (storm ? 0.7f : dusk ? 0.85f : 1f);
        }

        RenderSettings.fog = true;
        RenderSettings.fogColor = storm ? new Color(0.42f, 0.59f, 0.65f) : dusk ? new Color(0.76f, 0.65f, 0.55f) : new Color(0.65f, 0.85f, 0.88f);
        RenderSettings.fogDensity = townLayout != null ? storm ? 0.006f : originalFogDensity : storm ? 0.012f : 0.004f;
        atmosphereApplied = true;
    }

    private Vector3 ProjectGround(Vector3 point)
    {
        if (refuge != null && refuge.Arena != null)
        {
            point = refuge.Arena.Clamp(point, 3f);
        }

        NavMeshHit hit;
        if (NavMesh.SamplePosition(point, out hit, 8f, NavMesh.AllAreas)) return hit.position;
        return stageOrigin;
    }

    private void SpawnCoverPocket()
    {
        if (townLayout != null) return;
        // Permanent cover is collision-tested and baked with this map.
        // Small authored combat pockets give a route and foreground landmarks on the shared beach.
        int layout = chapter.Id % 5;
        for (int i = 0; i < 5; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f;
            Vector3 offset = layout == 0 ? new Vector3(side * 4f, 0, 5 + i * 2f) : layout == 1 ? new Vector3(-6 + i * 3f, 0, 11f) : layout == 2 ? new Vector3(side * (4 + i * 0.6f), 0, 5 + i * 2f) : layout == 3 ? new Vector3(-7 + i * 3.5f, 0, 7 + i % 2 * 4f) : new Vector3(side * 6f, 0, 4 + i * 2.5f);
            Vector3 position = ProjectGround(stageOrigin + player.right * offset.x + player.forward * offset.z);
            if (refuge != null && refuge.WaterZone != null && !refuge.WaterZone.IsDryGround(position, 1f)) continue;
            bool overlaps = false;
            foreach (var item in objectiveObjects)
            {
                if (item != null && (item.transform.position - position).sqrMagnitude < 16f)
                {
                    overlaps = true;
                    break;
                }
            }

            foreach (var prop in props)
            {
                if (prop != null && (prop.transform.position - position).sqrMagnitude < 9f)
                {
                    overlaps = true;
                    break;
                }
            }

            if (overlaps) continue;
            var cover = SpawnModel("mission-cargo", position, Quaternion.Euler(0, chapter.Id * 29 + i * 47, 0));
            if (cover == null) continue;
            cover.name = "Destructible cargo cover";
            cover.transform.localScale *= 1.3f;
            var collider = cover.AddComponent<BoxCollider>();
            BeachCollisionGeometry.FitBox(cover, collider);
            var obstacle = cover.AddComponent<NavMeshObstacle>();
            obstacle.carving = true;
            obstacle.center = collider.center;
            obstacle.size = collider.size;
            var hp = cover.AddComponent<Health>();
            hp.SetEncounterMaxHealth(40);
            hp.OnDeath += () =>
            {
                BeachVfx.Play(BeachVfx.Cue.Blast, cover.transform.position + Vector3.up * 0.3f);
                cover.SetActive(false);
            };
        }

        for (int i = 0; i < 2; i++)
        {
            Vector3 position = ProjectGround(stageOrigin + player.forward * (14 + i * 3) + player.right * (i == 0 ? -11 : 11));
            if (refuge != null && refuge.WaterZone != null && !refuge.WaterZone.IsDryGround(position, 1f)) continue;
            SpawnModel("coastal-palm-" + (i + 1), position, Quaternion.Euler(0, chapter.Id * 57, 0));
        }
    }

    private void OnDestroy()
    {
        Cleanup();
    }
}

public sealed class BeachMissionPickup : MonoBehaviour
{
    private BeachChapterMission mission;

    public void Initialize(BeachChapterMission owner) => mission = owner;

    private void OnTriggerEnter(Collider other)
    {
        var player = other.GetComponentInParent<PlayerController>();
        if (player != null && mission != null)
        {
            mission.RegisterPickup(this);
        }
    }
}
