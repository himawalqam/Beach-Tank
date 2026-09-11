using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class Bullet : MonoBehaviour
{
    [Header("子弹属性")]
    [SerializeField] private float speed = 50f;
    [SerializeField] private float damage = 20f;
    [SerializeField] private float lifeTime = 3f;

    // 增加一个阵营标签，防止怪物打自己，玩家打自己
    [SerializeField] private string ignoreTag = "Player";

    private Rigidbody rb;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    private void Start()
    {
        rb.velocity = transform.forward * speed;
        Destroy(gameObject, lifeTime);
    }

    private void Update()
    {
        Debug.DrawRay(transform.position, rb.velocity * Time.deltaTime, Color.red);
    }

    private void OnTriggerEnter(Collider other)
    {
        // 如果打到的是发射者自己（比如玩家发出的打到玩家），直接忽略穿透
        if (other.CompareTag(ignoreTag)) return;

        IDamageable damageable = other.GetComponent<IDamageable>();
        if (damageable != null)
        {
            damageable.TakeDamage(damage);
            // 【核心新增】：打印名字和剩余血量
            Debug.Log($"<color=orange>命中目标: {other.name}, 造成伤害: {damage}, 该目标剩余血量: {damageable.CurrentHealth}</color>");
        }
        else
        {
            Debug.Log($"击中障碍物: {other.name}，子弹销毁");
        }

        // 碰到任何有效层级（不是自己）的东西，立刻销毁子弹
        Destroy(gameObject);
    }
}