using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent), typeof(Animator), typeof(Health))]
public class EnemyAI : MonoBehaviour
{
    // 【新增】：将 Idle 升级为 Patrol (巡逻)
    public enum AIState { Patrol, ChaseAndAttack, Hit, Dead }

    [Header("状态")]
    [SerializeField] private AIState currentState = AIState.Patrol;

    [Header("巡逻与范围参数")]
    [SerializeField] private float alertRange = 15f;
    [SerializeField] private float attackRange = 10f;
    [SerializeField] private float maintainDistance = 6f;
    [SerializeField] private float patrolRadius = 10f;    // 巡逻半径
    [SerializeField] private float patrolWaitTime = 2f;   // 到达目标后的发呆时间

    [Header("射击参数")]
    [SerializeField] private Transform firePoint;
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private float fireRate = 1.5f;

    [Header("受击参数")]
    [SerializeField] private float hitStunDuration = 0.5f;

    [Header("飞行与悬浮")]
    [SerializeField] private float flightHeight = 2.5f;      // 基础飞行高度（嫌低就改大）
    [SerializeField] private float hoverBobAmplitude = 0.3f; // 上下浮动的幅度
    [SerializeField] private float hoverBobSpeed = 3f;       // 浮动的速度

    private NavMeshAgent agent;
    private Animator animator;
    private Health health;
    private Transform playerTarget;

    private Vector3 startPosition; // 出生点，防止怪物全图乱跑
    private float nextFireTime;
    private float stunTimer;
    private float patrolTimer;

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

        startPosition = transform.position; // 记录初始位置作为巡逻中心
        patrolTimer = patrolWaitTime;

        health.OnDeath += HandleDeath;
        health.OnTakeDamageEvent += HandleTakeDamage;
    }



    private void Update()
    {
        if (currentState == AIState.Dead) return;

        if (agent.isOnNavMesh)
        {
            agent.baseOffset = flightHeight + Mathf.Sin(Time.time * hoverBobSpeed) * hoverBobAmplitude;
        }

        float distanceToPlayer = playerTarget != null ? Vector3.Distance(transform.position, playerTarget.position) : float.MaxValue;

        switch (currentState)
        {
            case AIState.Patrol:
                UpdatePatrol(distanceToPlayer);
                break;
            case AIState.ChaseAndAttack:
                UpdateChaseAndAttack(distanceToPlayer);
                break;
            case AIState.Hit:
                UpdateHit(distanceToPlayer);
                break;
        }
    }



    private void OnDestroy()
    {
        if (health != null)
        {
            health.OnDeath -= HandleDeath;
            health.OnTakeDamageEvent -= HandleTakeDamage;
        }
    }

    private void HandleTakeDamage(float damage)
    {
        if (currentState == AIState.Dead) return;

        currentState = AIState.Hit;
        stunTimer = hitStunDuration;

        if (agent.isOnNavMesh) agent.isStopped = true;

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

        StartCoroutine(FallToGroundRoutine());

        // （注意：如果以后完全改用对象池，这里的 Destroy 要换成 Despawn）
        Destroy(gameObject, 3f);
    }
    private System.Collections.IEnumerator FallToGroundRoutine()
    {
        float fallSpeed = 0f;
        float gravity = 25f; 

        float targetY = transform.position.y - flightHeight; // 兜底高度

        if (Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit, 50f))
        {
            targetY = hit.point.y + 0.2f;
        }

        while (transform.position.y > targetY)
        {
            fallSpeed += gravity * Time.deltaTime;
            transform.position += Vector3.down * fallSpeed * Time.deltaTime;

            if (transform.position.y <= targetY)
            {
                transform.position = new Vector3(transform.position.x, targetY, transform.position.z);
                break;
            }

            yield return null; // 等待下一帧
        }
    }

    private void UpdatePatrol(float distance)
    {
        // 发现玩家，立刻打断巡逻
        if (distance <= alertRange)
        {
            currentState = AIState.ChaseAndAttack;
            return;
        }

        if (!agent.isOnNavMesh) return;

        agent.isStopped = false; // 允许移动

        // 如果到达了巡逻目标点
        if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance)
        {
            animator.Play("Idle");
            patrolTimer -= Time.deltaTime;

            // 发呆结束，寻找下一个巡逻点
            if (patrolTimer <= 0f)
            {
                // 以出生点为圆心，随机找一个点，防止越跑越远
                Vector3 randomPos = startPosition + Random.insideUnitSphere * patrolRadius;

                // 确保这个随机点在 NavMesh 烘焙的网格上
                if (NavMesh.SamplePosition(randomPos, out NavMeshHit hit, patrolRadius, NavMesh.AllAreas))
                {
                    agent.SetDestination(hit.position);
                    patrolTimer = patrolWaitTime; // 重置发呆时间
                }
            }
        }
        else
        {
            // 正在前往巡逻点的路上
            animator.Play("Swarm09_MoveBWD");
        }
    }

    private void UpdateChaseAndAttack(float distance)
    {
        // 如果玩家跑太远，丢失仇恨，回到出生点附近巡逻
        if (distance > alertRange * 1.5f)
        {
            currentState = AIState.Patrol;
            return;
        }

        if (agent.isOnNavMesh)
        {
            if (distance > maintainDistance)
            {
                agent.isStopped = false;
                agent.SetDestination(playerTarget.position);
                animator.Play("Swarm09_MoveBWD");
            }
            else
            {
                agent.isStopped = true;
                animator.Play("Idle");
            }
        }

        if (distance <= attackRange)
        {
            FaceTarget();
            if (Time.time >= nextFireTime) Shoot();
        }
    }

    private void UpdateHit(float distance)
    {
        stunTimer -= Time.deltaTime;
        nextFireTime = Time.time + fireRate * 0.5f;

        if (stunTimer <= 0f)
        {
            currentState = distance <= alertRange ? AIState.ChaseAndAttack : AIState.Patrol;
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