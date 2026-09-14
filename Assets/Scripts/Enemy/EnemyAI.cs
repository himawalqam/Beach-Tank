using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent), typeof(Animator), typeof(Health))]
public class EnemyAI : MonoBehaviour
{
    // 【新增 Hit 状态】：挨打时进入硬直
    public enum AIState { Idle, ChaseAndAttack, Hit, Dead }

    [Header("状态")]
    [SerializeField] private AIState currentState = AIState.Idle;

    [Header("范围参数")]
    [SerializeField] private float alertRange = 15f;
    [SerializeField] private float attackRange = 10f;
    [SerializeField] private float maintainDistance = 6f;

    [Header("射击参数")]
    [SerializeField] private Transform firePoint;
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private float fireRate = 1.5f;

    [Header("受击参数")]
    [SerializeField] private float hitStunDuration = 0.5f; // 受击硬直时间

    private NavMeshAgent agent;
    private Animator animator;
    private Health health;
    private Transform playerTarget;

    private float nextFireTime;
    private float stunTimer; // 硬直计时器

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponent<Animator>();
        health = GetComponent<Health>();
    }

    private void Start()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null) playerTarget = player.transform;

        // 订阅死亡和受击事件
        health.OnDeath += HandleDeath;
        health.OnTakeDamageEvent += HandleTakeDamage;
    }

    private void OnDestroy()
    {
        if (health != null)
        {
            health.OnDeath -= HandleDeath;
            health.OnTakeDamageEvent -= HandleTakeDamage;
        }
    }

    // 【核心新增】：受击处理逻辑
    private void HandleTakeDamage(float damage)
    {
        if (currentState == AIState.Dead) return;

        // 无论敌人在干嘛，只要挨打，立刻切入硬直状态并刷新硬直时间
        currentState = AIState.Hit;
        stunTimer = hitStunDuration;

        if (agent.isOnNavMesh) agent.isStopped = true;

        // 播放受击动画 (确保你的 Animator 里有叫 "Hit" 的动画，或者改成你现有的受伤动画名)
        animator.Play("Swarm09_GetHit", 0, 0f);
    }

    private void HandleDeath()
    {
        currentState = AIState.Dead;
        if (agent.isOnNavMesh) agent.isStopped = true;
        agent.enabled = false;

        Collider col = GetComponent<Collider>();
        if (col != null) col.enabled = false;

        animator.Play("Die");

        // 【注意】：因为接入了对象池，敌人死亡不能直接 Destroy。如果有需要请改成 Despawn。
        Destroy(gameObject, 3f);
    }

    private void Update()
    {
        if (currentState == AIState.Dead || playerTarget == null) return;

        float distanceToPlayer = Vector3.Distance(transform.position, playerTarget.position);

        switch (currentState)
        {
            case AIState.Idle:
                UpdateIdle(distanceToPlayer);
                break;
            case AIState.ChaseAndAttack:
                UpdateChaseAndAttack(distanceToPlayer);
                break;
            case AIState.Hit:
                UpdateHit(distanceToPlayer);
                break;
        }
    }

    private void UpdateIdle(float distance)
    {
        if (agent.isOnNavMesh) agent.isStopped = true;

        animator.Play("Idle");

        if (distance <= alertRange)
        {
            currentState = AIState.ChaseAndAttack;
        }
    }

    private void UpdateChaseAndAttack(float distance)
    {
        if (agent.isOnNavMesh)
        {
            if (distance > maintainDistance)
            {
                agent.isStopped = false;
                agent.SetDestination(playerTarget.position);
            }
            else
            {
                agent.isStopped = true;
            }
        }

        if (agent.velocity.sqrMagnitude > 0.1f)
            animator.Play("Swarm09_MoveBWD");
        else
            animator.Play("Idle");

        if (distance <= attackRange)
        {
            FaceTarget();

            if (Time.time >= nextFireTime)
            {
                Shoot();
            }
        }
    }

    // 【新增】：硬直状态更新
    private void UpdateHit(float distance)
    {
        // 硬直期间倒计时
        stunTimer -= Time.deltaTime;

        // 打断开火节奏（让它重新蓄力）
        nextFireTime = Time.time + fireRate * 0.5f;

        if (stunTimer <= 0f)
        {
            // 硬直结束，判断距离恢复状态
            currentState = distance <= alertRange ? AIState.ChaseAndAttack : AIState.Idle;
        }
    }

    private void FaceTarget()
    {
        Vector3 direction = (playerTarget.position - transform.position).normalized;
        direction.y = 0;
        if (direction.sqrMagnitude > 0.01f)
        {
            Quaternion lookRotation = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.Slerp(transform.rotation, lookRotation, Time.deltaTime * 10f);
        }
    }

    private void Shoot()
    {
        nextFireTime = Time.time + fireRate;

        if (bulletPrefab != null && firePoint != null)
        {
            Vector3 targetPos = playerTarget.position + Vector3.up * 1.0f;
            Vector3 aimDirection = (targetPos - firePoint.position).normalized;

            ObjectPoolManager.Instance.Spawn(bulletPrefab, firePoint.position, Quaternion.LookRotation(aimDirection));
        }
    }
}