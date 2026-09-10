using UnityEngine;
using UnityEngine.Pool; // 引入官方对象池

public class TankShooting : MonoBehaviour
{
    [Header("开火设置")]
    [SerializeField, Tooltip("注意：这里拖入的是挂载了 TankShell 的预制体")]
    private TankShell shellPrefab;
    [SerializeField, Tooltip("炮管前端的空物体")]
    private Transform firePoint;
    [SerializeField] private float launchForce = 35f;
    [SerializeField] private float reloadTime = 1.5f;

    [Header("对象池设置")]
    [SerializeField, Tooltip("池子的默认容量")] private int defaultCapacity = 10;
    [SerializeField, Tooltip("池子的最大容量，超过这个数量会被直接Destroy")] private int maxSize = 20;

    [Header("视觉与听觉反馈")]
    [SerializeField] private ParticleSystem muzzleFlash;
    [SerializeField] private AudioSource fireAudioSource;
    [SerializeField] private AudioClip fireClip;

    private float currentReloadTime;

    // 声明官方对象池
    private IObjectPool<TankShell> shellPool;

    private void Awake()
    {
        // 初始化对象池
        shellPool = new ObjectPool<TankShell>(
            createFunc: CreateShell,               // 1. 当池子空了，如何创建新炮弹
            actionOnGet: OnTakeShellFromPool,      // 2. 当从池子拿炮弹时，做什么操作
            actionOnRelease: OnReturnShellToPool,  // 3. 当炮弹被收回池子时，做什么操作
            actionOnDestroy: OnDestroyShell,       // 4. 当池子满了，多余的炮弹怎么销毁
            collectionCheck: false,                // 是否检查重复回收（生产环境建议关掉以节省性能）
            defaultCapacity: defaultCapacity,
            maxSize: maxSize
        );
    }

    private void Update()
    {
        if (currentReloadTime > 0f)
            currentReloadTime -= Time.deltaTime;

        if (Input.GetButtonDown("Fire1") && currentReloadTime <= 0f)
        {
            Fire();
        }
    }

    private void Fire()
    {
        currentReloadTime = reloadTime;

        if (muzzleFlash != null) muzzleFlash.Play();
        if (fireAudioSource != null && fireClip != null) fireAudioSource.PlayOneShot(fireClip);

        if (shellPrefab != null && firePoint != null)
        {
            // 从对象池中获取炮弹，而不是 Instantiate
            TankShell shell = shellPool.Get();

            // 设置初始位置和方向
            shell.transform.SetPositionAndRotation(firePoint.position, firePoint.rotation);

            // 让炮弹自己处理发射逻辑（符合面向对象封装）
            shell.Launch(firePoint.forward * launchForce);
        }
    }

    #region 对象池的回调方法

    private TankShell CreateShell()
    {
        TankShell shell = Instantiate(shellPrefab);
        // 将池子的引用传给炮弹，这样炮弹才知道自己该回哪个池子
        shell.SetPool(shellPool);
        return shell;
    }

    private void OnTakeShellFromPool(TankShell shell)
    {
        shell.gameObject.SetActive(true);
    }

    private void OnReturnShellToPool(TankShell shell)
    {
        shell.gameObject.SetActive(false);
    }

    private void OnDestroyShell(TankShell shell)
    {
        Destroy(shell.gameObject);
    }

    #endregion
}