using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent), typeof(Animator), typeof(Health))]
public class EnemyAI : MonoBehaviour
{
    public enum AIState { ChaseAndAttack, Hit, Dead }

    [Header("状态")]
    [SerializeField] private AIState currentState = AIState.ChaseAndAttack;

    [Header("追击与范围参数")]
    [SerializeField] private float attackRange = 10f;
    [SerializeField] private float maintainDistance = 6f;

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

    private float nextFireTime;
    private float stunTimer;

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
            case AIState.ChaseAndAttack:
                UpdateChaseAndAttack(distanceToPlayer);
                break;
            case AIState.Hit:
                UpdateHit();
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

    private void UpdateChaseAndAttack(float distance)
    {
        if (playerTarget == null)
        {
            if (agent.isOnNavMesh) agent.isStopped = true;
            animator.Play("Idle");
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

    private void UpdateHit()
    {
        stunTimer -= Time.deltaTime;
        nextFireTime = Time.time + fireRate * 0.5f;

        if (stunTimer <= 0f)
        {
            currentState = AIState.ChaseAndAttack;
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
