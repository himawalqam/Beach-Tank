using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[DefaultExecutionOrder(300)]
public class EnemyDirector : MonoBehaviour
{
    [Header("核心引用")]
    [SerializeField] private Transform playerTransform;
    [SerializeField] private GameObject[] enemyPrefabs; // 可以放多种虫子
    [SerializeField] private GameObject[] bossPrefabs; // Tier 1 / 2 / 3, independent visuals and animation rigs.

    [Header("动态刷怪圈 (甜甜圈区域)")]
    [SerializeField] private float minSpawnRadius = 15f; // 视野外，不穿帮
    [SerializeField] private float maxSpawnRadius = 25f;

    [Header("刷怪节奏")]
    [SerializeField] private float spawnInterval = 3f;   // 每隔几秒刷一次
    [SerializeField] private int enemiesPerWave = 3;     // 每次刷几只
    [SerializeField] private int maxEnemiesAlive = 20;   // 同屏最多几只（防手机卡顿）

    private int currentEnemiesAlive = 0;
    private PlayerWaterRefuge refuge;
    private EnemyHabitat[] habitatSettings;
    private readonly List<GameObject> ownedEnemies = new List<GameObject>();
    private bool encounterControlled, encounterRunning, encounterSuspended;
    private int pendingLand, pendingWater;
    private int bossTier;
    private bool pendingBoss;
    private int chapter = 1;
    public void SetChapter(int value) => chapter = Mathf.Clamp(value, 1, BeachChapterCatalog.ChapterCount);
    public BeachBossController ActiveBoss { get; private set; }
    private float nextEncounterSpawn;
    public event System.Action EncounterCleared;
    public int LivingCount => currentEnemiesAlive;
    public int PendingCount => pendingLand + pendingWater + (pendingBoss ? 1 : 0);
    public int PendingLand => pendingLand + (pendingBoss ? 1 : 0);
    public bool EncounterRunning => encounterRunning;
    public bool TryAddBossGuards(int count)
    {
        if (!encounterControlled || !encounterRunning || encounterSuspended || ActiveBoss == null || ActiveBoss.Health.IsDead) return false;
        pendingLand += Mathf.Clamp(count, 0, 2);
        return count > 0;
    }
    public void BindPlayer(Transform avatar) { playerTransform = avatar; InitializeReferences(); }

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
            distance = squared; nearest = enemy.transform;
        }
        return nearest;
    }

    private void Start()
    {
        InitializeReferences();
        if (!encounterControlled) StartCoroutine(SpawnRoutine());
    }

    private void InitializeReferences()
    {
        if (playerTransform == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) playerTransform = p.transform;
        }

        if (playerTransform != null) refuge = playerTransform.GetComponent<PlayerWaterRefuge>();
        habitatSettings = new EnemyHabitat[enemyPrefabs != null ? enemyPrefabs.Length : 0];
        for (int i = 0; i < habitatSettings.Length; i++)
            if (enemyPrefabs[i] != null) habitatSettings[i] = enemyPrefabs[i].GetComponent<EnemyHabitat>();
        EnemyHabitat.Prime(refuge != null ? refuge.WaterZone : null);
    }

    public void UseEncounterControl()
    {
        encounterControlled = true;
        StopAllCoroutines();
    }

    public void BeginEncounter(int landCount, int waterCount, int tier = 0)
    {
        UseEncounterControl();
        ClearEncounter();
        InitializeReferences();
        pendingLand = Mathf.Max(0, landCount);
        pendingWater = Mathf.Max(0, waterCount);
        bossTier = Mathf.Clamp(tier, 0, 3); pendingBoss = bossTier > 0;
        encounterRunning = true;
        encounterSuspended = false;
        nextEncounterSpawn = Time.time;
    }

    private void Update()
    {
        TickEncounter(Time.time, Time.deltaTime);
    }

    public void TickEncounter(float now, float deltaTime)
    {
        if (!encounterControlled || !encounterRunning || encounterSuspended || deltaTime <= 0f) return;
        if (now >= nextEncounterSpawn && PendingCount > 0)
        {
            nextEncounterSpawn = now + Mathf.Max(0.2f, spawnInterval);
            for (int i = 0; i < Mathf.Max(1, enemiesPerWave) && currentEnemiesAlive < maxEnemiesAlive && PendingCount > 0; i++)
                SpawnSingleEnemy();
        }
        if (PendingCount == 0 && currentEnemiesAlive == 0)
        {
            encounterRunning = false;
            EncounterCleared?.Invoke();
        }
    }

    public void ClearEncounter()
    {
        encounterRunning = false;
        StopAllCoroutines();
        pendingLand = pendingWater = currentEnemiesAlive = 0;
        pendingBoss = false; ActiveBoss = null;
        // Only runtime objects spawned by this director; never touch scene Geometry or manually placed enemies.
        for (int i = 0; i < ownedEnemies.Count; i++)
        {
            GameObject enemy = ownedEnemies[i];
            if (enemy == null) continue;
            Health hp = enemy.GetComponent<Health>();
            if (hp != null) hp.OnDeath -= OnEnemyDied;
            enemy.SetActive(false);
            if (Application.isPlaying) Destroy(enemy);
            else DestroyImmediate(enemy);
        }
        ownedEnemies.Clear();
    }

    public void SetEncounterActive(bool active)
    {
        encounterSuspended = !active;
        foreach (GameObject enemy in ownedEnemies)
        {
            if (enemy == null) continue;
            var ai = enemy.GetComponent<EnemyAI>();
            if (ai != null) ai.SetEncounterActive(active);
            var boss = enemy.GetComponent<BeachBossController>();
            if (boss != null) boss.SetEncounterActive(active);
        }
    }

    private IEnumerator SpawnRoutine()
    {
        var interval = new WaitForSeconds(spawnInterval);
        while (true)
        {
            yield return interval;

            if (playerTransform == null || currentEnemiesAlive >= maxEnemiesAlive)
                continue;

            for (int i = 0; i < enemiesPerWave; i++)
            {
                if (currentEnemiesAlive >= maxEnemiesAlive) break;
                SpawnSingleEnemy();
            }
        }
    }

    private void SpawnSingleEnemy()
    {
        if (playerTransform == null || enemyPrefabs == null || enemyPrefabs.Length == 0 || ObjectPoolManager.Instance == null)
            return;

        bool dedicatedBoss = pendingBoss && bossPrefabs != null && bossTier <= bossPrefabs.Length && bossPrefabs[bossTier - 1] != null;
        if (dedicatedBoss && refuge != null && refuge.IsInWater) return;
        int chosen = dedicatedBoss ? -1 : ChoosePrefab();
        if (!dedicatedBoss && chosen < 0) return;
        GameObject prefabToSpawn = dedicatedBoss ? bossPrefabs[bossTier - 1] : enemyPrefabs[chosen];
        EnemyHabitat habitat = dedicatedBoss ? prefabToSpawn.GetComponent<EnemyHabitat>() : habitatSettings[chosen];
        Vector2 distances = habitat != null ? habitat.SpawnDistance : new Vector2(minSpawnRadius, maxSpawnRadius);
        Vector3 spawnCenter = playerTransform.position;
        Vector2 samplingDistances = distances;
        float maxActualDistance = distances.y;
        if (habitat != null && habitat.IsWater)
        {
            Vector3 nearestSea;
            if (!habitat.TryProject(playerTransform.position, refuge != null ? refuge.WaterZone : null,
                refuge != null ? refuge.Arena : null, NavMesh.AllAreas, out nearestSea, 80f)) return;
            // Sampling is 3D: use sea NavMesh height instead of the player's potentially elevated land height.
            spawnCenter.y = nearestSea.y;
            Vector3 toSea = nearestSea - playerTransform.position; toSea.y = 0f;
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
            float randomAngle = Random.Range(0f, Mathf.PI * 2f);
            Vector3 direction = new Vector3(Mathf.Sin(randomAngle), 0f, Mathf.Cos(randomAngle));
            float randomDistance = Random.Range(samplingDistances.x, samplingDistances.y);
            Vector3 randomPos = spawnCenter + direction * randomDistance;
            if (refuge != null && refuge.Arena != null && !refuge.Arena.Contains(randomPos, 2f)) continue;

            if (!NavMesh.SamplePosition(randomPos, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                continue;
            if (habitat != null ? !habitat.Allows(hit.position, refuge != null ? refuge.WaterZone : null,
                refuge != null ? refuge.Arena : null)
                : refuge != null && refuge.WaterZone != null && !refuge.WaterZone.IsDryGround(hit.position)) continue;
            Vector3 actualDistance = hit.position - playerTransform.position; actualDistance.y = 0f;
            if (actualDistance.magnitude < distances.x || actualDistance.magnitude > maxActualDistance) continue;
            if (refuge != null && refuge.Arena != null && !refuge.Arena.Contains(hit.position, 2f)) continue;
            bool crowded = false;
            foreach (EnemyAI existing in EnemyAI.ActiveEnemies)
            {
                if (existing == null || existing.State == EnemyAI.AIState.Dead) continue;
                Vector3 delta = existing.transform.position - hit.position; delta.y = 0f;
                if (delta.sqrMagnitude < 2.2f * 2.2f) { crowded = true; break; }
            }
            if (crowded) continue;

            GameObject enemy = ObjectPoolManager.Instance.Spawn(prefabToSpawn, hit.position, Quaternion.identity);
            if (enemy == null)
                return;
            EnemyAI ai = enemy.GetComponent<EnemyAI>();
            if (ai != null) ai.ConfigureTarget(playerTransform, refuge);
            bool isBoss = pendingBoss && (habitat == null || !habitat.IsWater);
            if (isBoss)
            {
                pendingBoss = false;
                ActiveBoss = enemy.GetComponent<BeachBossController>();
                if (ActiveBoss == null) ActiveBoss = enemy.AddComponent<BeachBossController>();
                ActiveBoss.Configure(bossTier, playerTransform, refuge, this);
                enemy.name = ActiveBoss.Title;
            }

            Health hp = enemy.GetComponent<Health>();
            if (hp != null)
            {
                hp.OnDeath -= OnEnemyDied;
                hp.OnDeath += OnEnemyDied;
            }

            currentEnemiesAlive++;
            ownedEnemies.Add(enemy);
            if (encounterControlled)
            {
                if (habitat != null && habitat.IsWater) pendingWater--;
                else if (!isBoss) pendingLand--;
            }
            return;
        }
    }

    private void OnEnemyDied()
    {
        currentEnemiesAlive = Mathf.Max(0, currentEnemiesAlive - 1);

    }

    private int ChoosePrefab()
    {
        float total = 0f;
        for (int i = 0; i < enemyPrefabs.Length; i++) if (CanSpawn(i)) total += habitatSettings[i] != null ? habitatSettings[i].SpawnWeight : 1f;
        if (total <= 0f) return -1;
        float pick = Random.value * total;
        for (int i = 0; i < enemyPrefabs.Length; i++)
        {
            if (!CanSpawn(i)) continue;
            pick -= habitatSettings[i] != null ? habitatSettings[i].SpawnWeight : 1f;
            if (pick <= 0f) return i;
        }
        return -1;
    }

    private bool CanSpawn(int index)
    {
        if (enemyPrefabs[index] == null) return false;
        var settings = habitatSettings[index];
        if (encounterControlled && settings != null && settings.UnlockChapter > chapter) return false;
        if (encounterControlled && (!encounterRunning || (settings != null && settings.IsWater ? pendingWater <= 0 : pendingLand <= 0 && !pendingBoss))) return false;
        // Water remains a refuge from land enemies, not an invulnerability / spawn-pause exploit.
        if (refuge != null && refuge.IsInWater && (settings == null || !settings.IsWater)) return false;
        if (settings == null) return true;
        int population = 0;
        foreach (EnemyAI enemy in EnemyAI.ActiveEnemies)
            if (enemy != null && enemy.State != EnemyAI.AIState.Dead && enemy.HabitatSettings != null
                && enemy.HabitatSettings.Habitat == settings.Habitat) population++;
        return population < settings.PopulationLimit;
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        foreach (GameObject enemy in ownedEnemies)
        {
            if (enemy == null) continue;
            var hp = enemy.GetComponent<Health>();
            if (hp != null) hp.OnDeath -= OnEnemyDied;
        }
    }
}
