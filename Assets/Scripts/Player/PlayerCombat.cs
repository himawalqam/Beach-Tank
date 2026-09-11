using System.Collections;
using UnityEngine;

public enum FireMode { Single, Burst, Auto }

[RequireComponent(typeof(PlayerAnimation))]
public class PlayerCombat : MonoBehaviour
{
    [Header("武器设置")]
    [SerializeField] private Transform firePoint;
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private FireMode currentFireMode = FireMode.Auto;

    [Header("射击参数")]
    [SerializeField] private float fireRateAuto = 0.1f;
    [SerializeField] private float fireRateSingle = 0.3f;
    [SerializeField] private int maxAmmo = 30;
    [SerializeField] private float reloadTime = 2f;

    // 【新增】：将首发延迟暴露到面板，默认给 0.25 秒，你可以根据动画手感自由微调
    [SerializeField] private float firstShotDelay = 0.25f;

    [Header("按键输入")]
    [SerializeField] private KeyCode fireKey = KeyCode.Mouse0;
    [SerializeField] private KeyCode reloadKey = KeyCode.R;
    [SerializeField] private KeyCode switchModeKey = KeyCode.B;

    private PlayerAnimation playerAnimation;
    private int currentAmmo;
    private float nextFireTime;

    private float shootActionTimer;

    public bool IsReloading { get; private set; }
    public bool IsShooting { get; private set; }

    private void Awake()
    {
        playerAnimation = GetComponent<PlayerAnimation>();
        currentAmmo = maxAmmo;
    }

    private void Update()
    {
        if (IsReloading) return;

        if (shootActionTimer > 0f)
        {
            shootActionTimer -= Time.deltaTime;
            if (shootActionTimer <= 0f)
            {
                playerAnimation.StopLayer(1);
            }
        }

        HandleFireModeSwitch();
        HandleReloading();
        HandleShooting();
    }

    private void HandleFireModeSwitch()
    {
        if (Input.GetKeyDown(switchModeKey))
        {
            currentFireMode = (FireMode)(((int)currentFireMode + 1) % 3);
        }
    }

    private void HandleReloading()
    {
        if (Input.GetKeyDown(reloadKey) && currentAmmo < maxAmmo)
        {
            StartReload();
        }
    }

    private void StartReload()
    {
        IsReloading = true;
        shootActionTimer = 0f;
        playerAnimation.PlayForce("Reload", 1);
        Invoke(nameof(FinishReload), reloadTime);
    }

    private void FinishReload()
    {
        currentAmmo = maxAmmo;
        IsReloading = false;
        playerAnimation.StopLayer(1);
    }

    private void HandleShooting()
    {
        IsShooting = false;
        if (Time.time < nextFireTime) return;
        if (currentAmmo <= 0) return;

        bool fireInput = currentFireMode == FireMode.Auto ? Input.GetKey(fireKey) : Input.GetKeyDown(fireKey);

        if (fireInput)
        {
            Shoot();
        }
    }

    private void Shoot()
    {
        IsShooting = true;
        currentAmmo--;

        // 获取首发延迟
        float spawnDelay = (shootActionTimer <= 0f) ? firstShotDelay : 0f;

        // 【核心修复】：下一次允许开火的时间，必须等当前的延迟（抬枪）执行完，再加上枪械本身的射速
        float baseNextFireTime = Time.time + spawnDelay;

        switch (currentFireMode)
        {
            case FireMode.Single:
                playerAnimation.PlayForce("Shoot_SingleShot_AR", 1, 0.1f);
                nextFireTime = baseNextFireTime + fireRateSingle;
                shootActionTimer = spawnDelay + 0.5f; // 动画保持时间也要加上延迟
                break;
            case FireMode.Burst:
                playerAnimation.PlayForce("Shoot_BurstShot_AR", 1, 0.1f);
                nextFireTime = baseNextFireTime + fireRateSingle * 1.5f;
                shootActionTimer = spawnDelay + 0.8f;
                break;
            case FireMode.Auto:
                playerAnimation.Play("Shoot_Autoshot_AR", 1, 0.1f);
                nextFireTime = baseNextFireTime + fireRateAuto;
                shootActionTimer = spawnDelay + 0.15f;
                break;
        }

        StartCoroutine(SpawnBulletRoutine(spawnDelay));
    }
    private IEnumerator SpawnBulletRoutine(float delay)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);

        if (bulletPrefab != null && firePoint != null)
        {
            Ray ray = Camera.main.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f, 0));
            Vector3 targetPoint = Physics.Raycast(ray, out RaycastHit hit, 100f) ? hit.point : ray.GetPoint(100f);

            Vector3 aimDirection = (targetPoint - firePoint.position).normalized;

            Instantiate(bulletPrefab, firePoint.position, Quaternion.LookRotation(aimDirection));
        }
    }
}