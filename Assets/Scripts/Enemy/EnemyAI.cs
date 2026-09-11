using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent), typeof(Animator), typeof(Health))]
public class EnemyAI : MonoBehaviour
{
    public enum AIState { Idle, ChaseAndAttack, Dead }

    [Header("状态")]
    [SerializeField] private AIState currentState = AIState.Idle;

    [Header("范围参数")]
    [SerializeField] private float alertRange = 15f;
    [SerializeField] private float attackRange = 10f;

    // 【新增】：保持距离。昆虫会停在这个距离，不会贴脸
    [SerializeField] private float maintainDistance = 6f;

    [Header("射击参数")]
    [SerializeField] private Transform firePoint;
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private float fireRate = 1.5f;

    private NavMeshAgent agent;
    private Animator animator;
    private Health health;
    private Transform playerTarget;
    private float nextFireTime;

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
        health.OnDeath += HandleDeath;
    }

    private void OnDestroy()
    {
        if (health != null) health.OnDeath -= HandleDeath;
    }

    private void HandleDeath()
    {
        currentState = AIState.Dead;
        if (agent.isOnNavMesh) agent.isStopped = true;
        agent.enabled = false;

        Collider col = GetComponent<Collider>();
        if (col != null) col.enabled = false;

        animator.Play("Die");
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
            // 【核心修改】：距离拉扯逻辑
            if (distance > maintainDistance)
            {
                // 距离大于保持距离时，继续往前飞
                agent.isStopped = false;
                agent.SetDestination(playerTarget.position);
            }
            else
            {
                // 距离足够近（小于等于保持距离）时，悬停在空中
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
            // 锁定玩家身体中心 (假设向上偏移1米)，彻底无视嘴部的 115° 错误夹角
            Vector3 targetPos = playerTarget.position + Vector3.up * 1.0f;
            Vector3 aimDirection = (targetPos - firePoint.position).normalized;

            Instantiate(bulletPrefab, firePoint.position, Quaternion.LookRotation(aimDirection));
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, alertRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);

        // 画出保持距离的蓝圈
        Gizmos.color = Color.blue;
        Gizmos.DrawWireSphere(transform.position, maintainDistance);
    }
}