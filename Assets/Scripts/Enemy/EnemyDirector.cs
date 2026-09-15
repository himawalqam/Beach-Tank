using System.Collections;
using UnityEngine;
using UnityEngine.AI;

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

    private void Start()
    {
        if (playerTransform == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) playerTransform = p.transform;
        }

        StartCoroutine(SpawnRoutine());
    }

    private IEnumerator SpawnRoutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(spawnInterval);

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
        // 1. 在玩家周围 360 度随机找一个方向
        float randomAngle = Random.Range(0f, 360f);
        Vector3 direction = new Vector3(Mathf.Sin(randomAngle), 0f, Mathf.Cos(randomAngle));

        // 2. 在甜甜圈范围内随机一个距离
        float randomDistance = Random.Range(minSpawnRadius, maxSpawnRadius);
        Vector3 randomPos = playerTransform.position + direction * randomDistance;

        // 3. 询问 NavMesh 这个点能不能站人（比如沙滩上的合法区域）
        if (NavMesh.SamplePosition(randomPos, out NavMeshHit hit, 5f, NavMesh.AllAreas))
        {
            // 随机抽选一种虫子
            GameObject prefabToSpawn = enemyPrefabs[Random.Range(0, enemyPrefabs.Length)];

            // 使用我们之前写好的对象池生成！
            GameObject enemy = ObjectPoolManager.Instance.Spawn(prefabToSpawn, hit.position, Quaternion.identity);

            // 监听死亡事件，扣减同屏怪物数量
            Health hp = enemy.GetComponent<Health>();
            if (hp != null)
            {
                hp.OnDeath += OnEnemyDied;
            }

            currentEnemiesAlive++;
        }
    }

    private void OnEnemyDied()
    {
        currentEnemiesAlive--;

        // 【抖音小游戏广告挂钩点】：
        // 以后可以在这里写：如果打死了特殊怪，或者 Combo 达到 50，
        // 就在怪物尸体位置生成一个“看广告解锁神器”的光柱。
    }
}