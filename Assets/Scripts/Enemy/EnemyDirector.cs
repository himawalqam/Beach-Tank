using System.Collections;
using UnityEngine;
using UnityEngine.AI;

[DefaultExecutionOrder(300)]
public class EnemyDirector : MonoBehaviour
{
    [Header("核心引用")]
    [SerializeField] private Transform playerTransform;
    [SerializeField] private GameObject[] enemyPrefabs; // 可以放多种虫子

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

    private void Start()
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
        StartCoroutine(SpawnRoutine());
    }

    private IEnumerator SpawnRoutine()
    {
        var interval = new WaitForSeconds(spawnInterval);
        while (true)
        {
            yield return interval;

            if (playerTransform == null || currentEnemiesAlive >= maxEnemiesAlive
                || (refuge != null && refuge.IsHidden))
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

        int chosen = ChoosePrefab();
        if (chosen < 0) return;
        GameObject prefabToSpawn = enemyPrefabs[chosen];
        EnemyHabitat habitat = habitatSettings[chosen];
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
                : refuge != null && refuge.WaterZone != null && refuge.WaterZone.ContainsFeet(hit.position)) continue;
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

            Health hp = enemy.GetComponent<Health>();
            if (hp != null)
            {
                hp.OnDeath -= OnEnemyDied;
                hp.OnDeath += OnEnemyDied;
            }

            currentEnemiesAlive++;
            return;
        }
    }

    private void OnEnemyDied()
    {
        currentEnemiesAlive = Mathf.Max(0, currentEnemiesAlive - 1);

        // 【抖音小游戏广告挂钩点】：
        // 以后可以在这里写：如果打死了特殊怪，或者 Combo 达到 50，
        // 就在怪物尸体位置生成一个“看广告解锁神器”的光柱。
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
        if (settings == null) return true;
        int population = 0;
        foreach (EnemyAI enemy in EnemyAI.ActiveEnemies)
            if (enemy != null && enemy.State != EnemyAI.AIState.Dead && enemy.HabitatSettings != null
                && enemy.HabitatSettings.Habitat == settings.Habitat) population++;
        return population < settings.PopulationLimit;
    }
}
