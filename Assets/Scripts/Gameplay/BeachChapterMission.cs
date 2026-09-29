using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Runtime mission props and hazards for one phase of the selected campaign chapter.</summary>
public sealed class BeachChapterMission : MonoBehaviour
{
    private BeachChapterDefinition chapter;
    private BeachMissionType missionType;
    private EnemyDirector enemies;
    private Transform player;
    private Health playerHealth;
    private PlayerCombat combat;
    private PlayerWaterRefuge refuge;
    private GameObject missionRoot, hazardMarker, escort;
    private readonly List<GameObject> objectiveObjects = new List<GameObject>();
    private readonly List<Vector3> route = new List<Vector3>();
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
                closest = prop; distance = squared;
            }
            return closest;
        }
    }
    public bool TryInteract()
    {
        var prop = NearbyProp;
        return active && prop != null && prop.TryUse();
    }
    private int objectiveGoal, objectiveCount, routeIndex;
    private float objectiveClock, zoneClock, hazardClock, hazardWarning;
    private bool active;
    private Material hazardMaterial;

    public bool ObjectiveComplete { get; private set; }
    public string ObjectiveStatus { get; private set; } = "";
    public Vector3 ObjectivePosition { get; private set; }
    public bool HazardTelegraphing => hazardWarning > 0f;
    public bool HasObjectiveMarker => missionType == BeachMissionType.Recover || missionType == BeachMissionType.Demolish
        || missionType == BeachMissionType.Secure || missionType == BeachMissionType.Escort;

    public void Configure(EnemyDirector director, Transform playerTransform, Health health, PlayerWaterRefuge water, PlayerCombat weapon = null)
    {
        enemies = director; player = playerTransform; playerHealth = health; refuge = water; combat = weapon;
    }

    public void Begin(int chapterId, int wave)
    {
        Cleanup();
        chapter = BeachChapterCatalog.Get(chapterId);
        missionType = wave == BeachRunModel.WaveCount && chapter.BossTier > 0 ? BeachMissionType.Eliminate : chapter.Mission;
        objectiveGoal = Mathf.Max(1, chapter.ObjectiveCount + wave - 1);
        if (missionType == BeachMissionType.Survive) objectiveGoal = Mathf.CeilToInt(chapter.ObjectiveSeconds + (wave - 1) * 12f);
        if (missionType == BeachMissionType.Eliminate) objectiveGoal = 0;
        objectiveCount = routeIndex = 0;
        objectiveClock = zoneClock = hazardClock = hazardWarning = 0f;
        ObjectiveComplete = missionType == BeachMissionType.Eliminate;
        ObjectiveStatus = "";
        ObjectivePosition = player != null ? player.position : Vector3.zero;
        missionRoot = new GameObject("Chapter " + chapter.Id + " · " + chapter.Title);
        active = true;
        SpawnSetpiece(chapter.Setpiece);
        SpawnInteractiveProps(wave);
        if (missionType == BeachMissionType.Recover) SpawnCollectibles(chapter.ObjectiveProp);
        else if (missionType == BeachMissionType.Demolish) SpawnTargets(chapter.ObjectiveProp);
        else if (missionType == BeachMissionType.Secure) SpawnControlPoints(chapter.ObjectiveProp);
        else if (missionType == BeachMissionType.Escort) BeginEscort(chapter.ObjectiveProp);
        RefreshStatus();
    }

    public void Tick(float deltaTime)
    {
        if (!active || deltaTime <= 0f || player == null || playerHealth == null || playerHealth.IsDead) return;
        objectiveClock += deltaTime;
        if (missionType == BeachMissionType.Survive && objectiveClock >= objectiveGoal)
            ObjectiveComplete = true;
        else if (missionType == BeachMissionType.Secure)
            TickControlPoint(deltaTime);
        else if (missionType == BeachMissionType.Escort)
            TickEscort(deltaTime);
        if (chapter.HazardInterval > 0f) TickHazard(deltaTime);
        RefreshStatus();
    }

    public void End()
    {
        active = false;
        Cleanup();
    }

    private void SpawnSetpiece(string model)
    {
        Vector3 position = ProjectAroundPlayer(13f, 25f);
        GameObject visual = SpawnModel(model, position, Quaternion.Euler(0f, chapter.Id * 37f % 360f, 0f));
        if (visual != null) visual.transform.localScale *= 1.8f;
    }

    private void SpawnCollectibles(string model)
    {
        for (int i = 0; i < objectiveGoal; i++)
        {
            Vector3 position = ProjectAroundPlayer(6f + i * 1.7f, 20f + i * 2f);
            GameObject item = SpawnModel(model, position, Quaternion.Euler(0f, i * 83f, 0f));
            if (item == null) item = GameObject.CreatePrimitive(PrimitiveType.Cube);
            item.name = "Recovered cargo " + (i + 1);
            item.transform.SetParent(missionRoot.transform, true);
            item.transform.localScale *= 0.8f;
            Collider collider = item.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            var trigger = item.AddComponent<SphereCollider>();
            trigger.isTrigger = true; trigger.radius = 1.8f;
            item.AddComponent<BeachMissionPickup>().Initialize(this);
            objectiveObjects.Add(item);
        }
    }
    private void SpawnInteractiveProps(int wave)
    {
        int count = Mathf.Min(9, 4 + chapter.Id / 4);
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
                Vector3 desired = player.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (5f + i * 2.8f + attempt * 0.3f);
                if (refuge != null && refuge.Arena != null) desired = refuge.Arena.Clamp(desired, 3f);
                NavMeshHit hit;
                if (!NavMesh.SamplePosition(desired, out hit, 5f, NavMesh.AllAreas)
                    || (refuge != null && refuge.WaterZone != null && !refuge.WaterZone.IsDryGround(hit.position, 2f))
                    || !NavMesh.CalculatePath(origin.position, hit.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                bool crowded = false;
                foreach (var prop in props) if ((prop.transform.position - hit.position).sqrMagnitude < 4f * 4f) { crowded = true; break; }
                if (crowded) continue;
                position = hit.position; placed = true; break;
            }
            if (!placed) continue;
            int kinds = chapter.Id >= 7 ? 4 : chapter.Id >= 3 ? 3 : 2;
            var kind = (BeachInteractiveProp.Kind)(i % kinds);
            string model = kind == BeachInteractiveProp.Kind.AmmoCrate ? "crate" : kind == BeachInteractiveProp.Kind.MedicineChest ? "chest"
                : kind == BeachInteractiveProp.Kind.PowderBarrel ? "barrel" : "cannon-mobile";
            var item = SpawnModel(model, position, Quaternion.Euler(0f, i * 83f, 0f));
            if (item == null) continue;
            var renderers = item.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) { Destroy(item); continue; }
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            float height = kind == BeachInteractiveProp.Kind.Cannon ? 1.3f : 1f;
            item.transform.localScale *= height / Mathf.Max(0.1f, bounds.size.y);
            bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            item.transform.position += Vector3.up * (position.y - bounds.min.y);
            var collider = item.AddComponent<BoxCollider>();
            collider.center = item.transform.InverseTransformPoint(bounds.center + Vector3.up * (position.y - bounds.min.y));
            Vector3 scale = item.transform.lossyScale;
            collider.size = new Vector3(bounds.size.x / scale.x, bounds.size.y / scale.y, bounds.size.z / scale.z);
            var obstacle = item.AddComponent<NavMeshObstacle>(); obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = collider.center; obstacle.size = collider.size; obstacle.carving = true;
            var interaction = item.AddComponent<BeachInteractiveProp>();
            interaction.Initialize(kind, player, combat, playerHealth, enemies);
            props.Add(interaction);
        }
    }

    private void SpawnTargets(string model)
    {
        for (int i = 0; i < objectiveGoal; i++)
        {
            Vector3 position = ProjectAroundPlayer(9f + i * 1.2f, 18f + i * 2.5f);
            GameObject target = SpawnModel(model, position, Quaternion.Euler(0f, i * 97f, 0f));
            if (target == null) target = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            target.name = "Enemy installation " + (i + 1);
            target.transform.SetParent(missionRoot.transform, true);
            if (target.GetComponent<Collider>() == null)
            {
                var collider = target.AddComponent<SphereCollider>();
                collider.radius = 1.7f;
            }
            var health = target.AddComponent<Health>();
            health.SetEncounterMaxHealth(65f + chapter.Id * 2f + i * 12f);
            health.OnDeath += () => RegisterObjective(target);
            objectiveObjects.Add(target);
        }
    }

    private void SpawnControlPoints(string model)
    {
        for (int i = 0; i < objectiveGoal; i++)
        {
            Vector3 position = ProjectAroundPlayer(8f + (i % 2) * 6f, 16f + i * 2.5f);
            GameObject point = SpawnModel(model, position, Quaternion.Euler(0f, i * 61f, 0f));
            if (point == null) point = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            point.name = "Shore control point " + (i + 1);
            point.transform.SetParent(missionRoot.transform, true);
            point.transform.localScale *= 0.65f;
            var glow = point.AddComponent<SphereCollider>();
            glow.isTrigger = true; glow.radius = 7.5f;
            point.SetActive(i == 0);
            objectiveObjects.Add(point);
        }
        ObjectivePosition = objectiveObjects.Count > 0 ? objectiveObjects[0].transform.position : player.position;
    }

    private void BeginEscort(string model)
    {
        Vector3 start = ProjectAroundPlayer(8f, 16f);
        escort = SpawnModel(model, start, Quaternion.identity);
        if (escort == null) escort = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        escort.name = "Coastal rescue vessel";
        escort.transform.SetParent(missionRoot.transform, true);
        escort.transform.localScale *= 1.15f;
        route.Clear();
        for (int i = 1; i <= objectiveGoal; i++) route.Add(ProjectAroundPlayer(13f, 15f + i * 7f, i * 70f));
        ObjectivePosition = start;
    }

    private void TickControlPoint(float deltaTime)
    {
        if (objectiveCount >= objectiveGoal || objectiveObjects.Count == 0) return;
        GameObject point = objectiveObjects[objectiveCount];
        ObjectivePosition = point.transform.position;
        float distance = Vector3.Distance(player.position, ObjectivePosition);
        zoneClock = distance <= 8f ? zoneClock + deltaTime : Mathf.Max(0f, zoneClock - deltaTime * 0.65f);
        if (zoneClock < chapter.ObjectiveSeconds) return;
        zoneClock = 0f;
        point.SetActive(false);
        objectiveCount++;
        if (objectiveCount < objectiveGoal) objectiveObjects[objectiveCount].SetActive(true);
        else ObjectiveComplete = true;
    }

    private void TickEscort(float deltaTime)
    {
        if (escort == null || routeIndex >= route.Count) { ObjectiveComplete = true; return; }
        Vector3 destination = route[routeIndex];
        ObjectivePosition = escort.transform.position;
        if (Vector3.Distance(player.position, escort.transform.position) <= 12f)
            escort.transform.position = Vector3.MoveTowards(escort.transform.position, destination, (2.2f + chapter.Id * 0.035f) * deltaTime);
        if (Vector3.Distance(escort.transform.position, destination) > 0.8f) return;
        routeIndex++;
        if (routeIndex >= route.Count) ObjectiveComplete = true;
    }

    private void TickHazard(float deltaTime)
    {
        if (hazardWarning > 0f)
        {
            hazardWarning -= deltaTime;
            if (hazardMarker != null) hazardMarker.SetActive(true);
            if (hazardWarning <= 0f)
            {
                Vector3 delta = player.position - hazardMarker.transform.position;
                delta.y = 0f;
                if (delta.sqrMagnitude < 4f * 4f) playerHealth.TakeDamage(18f);
                if (hazardMarker != null) hazardMarker.SetActive(false);
                hazardClock = 0f;
            }
            return;
        }
        hazardClock += deltaTime;
        if (hazardClock < chapter.HazardInterval) return;
        if (hazardMarker == null)
        {
            hazardMarker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            hazardMarker.name = "Storm impact warning · leave the ring";
            var collider = hazardMarker.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            var renderer = hazardMarker.GetComponent<Renderer>();
            if (hazardMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) shader = Shader.Find("Unlit/Color");
                if (shader != null) hazardMaterial = new Material(shader) { color = new Color(1f, 0.14f, 0.04f, 0.72f) };
            }
            if (hazardMaterial != null) renderer.sharedMaterial = hazardMaterial;
            hazardMarker.transform.localScale = new Vector3(8f, 0.035f, 8f);
            hazardMarker.transform.SetParent(missionRoot.transform, true);
        }
        hazardMarker.transform.position = ProjectAroundPlayer(3f, 10f, chapter.Id * 79f + objectiveClock * 13f);
        hazardMarker.SetActive(true);
        hazardWarning = 1.8f;
    }

    private Vector3 ProjectAroundPlayer(float minRadius, float maxRadius, float angleOffset = 0f)
    {
        float angle = (chapter.Id * 47f + objectiveCount * 63f + angleOffset) * Mathf.Deg2Rad;
        float distance = Mathf.Lerp(minRadius, maxRadius, ((chapter.Id * 13 + objectiveCount * 7) % 100) / 100f);
        Vector3 desired = player.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
        if (refuge != null && refuge.Arena != null) desired = refuge.Arena.Clamp(desired, 3f);
        if (NavMesh.SamplePosition(desired, out NavMeshHit hit, 12f, NavMesh.AllAreas)) return hit.position;
        return player.position + (desired - player.position).normalized * Mathf.Min(8f, maxRadius);
    }

    private GameObject SpawnModel(string name, Vector3 position, Quaternion rotation)
    {
        if (string.IsNullOrEmpty(name)) return null;
        GameObject prefab = Resources.Load<GameObject>("BeachCampaign/Models/" + name);
        if (prefab == null) return null;
        GameObject instance = Instantiate(prefab, position, rotation, missionRoot.transform);
        instance.name = name;
        return instance;
    }

    private void RegisterObjective(GameObject completedObject)
    {
        if (!active || ObjectiveComplete) return;
        objectiveCount++;
        if (completedObject != null) completedObject.SetActive(false);
        if (objectiveCount >= objectiveGoal) ObjectiveComplete = true;
    }

    internal void RegisterPickup(BeachMissionPickup pickup)
    {
        if (!active || ObjectiveComplete) return;
        RegisterObjective(pickup.gameObject);
    }

    private void RefreshStatus()
    {
        if (ObjectiveComplete) { ObjectiveStatus = "目标完成 · 清理剩余敌人"; return; }
        if (missionType == BeachMissionType.Eliminate) { ObjectiveStatus = "清除本阶段全部敌人"; return; }
        if (missionType == BeachMissionType.Recover || missionType == BeachMissionType.Demolish)
        {
            for (int i = 0; i < objectiveObjects.Count; i++)
                if (objectiveObjects[i] != null && objectiveObjects[i].activeInHierarchy) { ObjectivePosition = objectiveObjects[i].transform.position; break; }
            ObjectiveStatus = (missionType == BeachMissionType.Recover ? "回收物资 " : "摧毁目标 ") + objectiveCount + " / " + objectiveGoal;
        }
        else if (missionType == BeachMissionType.Secure)
            ObjectiveStatus = "稳住信标 " + (objectiveCount + 1) + " / " + objectiveGoal + " · " + Mathf.CeilToInt(Mathf.Max(0f, chapter.ObjectiveSeconds - zoneClock)) + " 秒";
        else if (missionType == BeachMissionType.Escort)
            ObjectiveStatus = "护送进度 " + Mathf.Min(routeIndex + 1, objectiveGoal) + " / " + objectiveGoal + " · 留在船边";
        else if (missionType == BeachMissionType.Survive)
            ObjectiveStatus = "坚守 " + Mathf.Min(objectiveGoal, Mathf.FloorToInt(objectiveClock)) + " / " + objectiveGoal + " 秒";
        if (HazardTelegraphing) ObjectiveStatus += " · 离开红色落点";
    }

    private void Cleanup()
    {
        if (missionRoot != null)
        {
            if (Application.isPlaying) Destroy(missionRoot);
            else DestroyImmediate(missionRoot);
        }
        missionRoot = hazardMarker = escort = null;
        objectiveObjects.Clear(); route.Clear(); props.Clear();
        active = false;
    }
}

public sealed class BeachMissionPickup : MonoBehaviour
{
    private BeachChapterMission mission;
    public void Initialize(BeachChapterMission owner) => mission = owner;
    private void OnTriggerEnter(Collider other)
    {
        var player = other.GetComponentInParent<PlayerController>();
        if (player != null && mission != null) mission.RegisterPickup(this);
    }
}
