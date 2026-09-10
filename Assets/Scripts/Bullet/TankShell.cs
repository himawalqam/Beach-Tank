using UnityEngine;
using UnityEngine.Pool; // 引入官方对象池

[RequireComponent(typeof(Rigidbody))]
public class TankShell : MonoBehaviour
{
    [Header("炮弹属性")]
    [SerializeField] private float maxLifetime = 5f;
    [SerializeField] private GameObject explosionParticles; // 注：更深度的优化是把特效也做成对象池


    private Rigidbody rb;
    private IObjectPool<TankShell> objectPool;
    private float currentLifeTime;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    // 由 TankShooting 注入对象池的引用
    public void SetPool(IObjectPool<TankShell> pool)
    {
        objectPool = pool;
    }

    // 每次从对象池拿出来并 Activate 时调用
    private void OnEnable()
    {
        currentLifeTime = 0f;

        // 【对象池最容易踩的坑：重置物理状态】
        // 如果不归零，炮弹从池子拿出来时会保留上一次爆炸乱飞的速度
        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
    }

    // 供外部调用的发射接口，取代频繁的 GetComponent
    public void Launch(Vector3 initialVelocity)
    {
        rb.velocity = initialVelocity;
    }

    private void Update()
    {
        // 自己计时，不依赖 Instantiate 时的 Destroy 延时
        currentLifeTime += Time.deltaTime;
        if (currentLifeTime >= maxLifetime)
        {
            ReleaseToPool();
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        
    }

   
    private void ReleaseToPool()
    {
        // 确保物体还激活着，防止重复回收报错
        if (gameObject.activeSelf)
        {
            objectPool?.Release(this);
        }
    }
}