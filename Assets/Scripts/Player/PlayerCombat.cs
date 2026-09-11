using System.Collections;
using UnityEngine;

public enum FireMode { Single, Burst, Auto }

[RequireComponent(typeof(PlayerAnimation), typeof(Animator))]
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
    [SerializeField] private float firstShotDelay = 0.25f;

    [Header("瞄准系统")]
    [SerializeField] private Transform spineBone;
    [SerializeField] private Vector3 spineOffset;
    [SerializeField] private RectTransform crosshairUI;

    [Header("按键输入")]
    [SerializeField] private KeyCode fireKey = KeyCode.Mouse0;
    [SerializeField] private KeyCode reloadKey = KeyCode.R;
    [SerializeField] private KeyCode switchModeKey = KeyCode.B;
    [SerializeField] private KeyCode aimKey = KeyCode.Mouse1;

    private PlayerAnimation playerAnimation;
    private Animator animator;
    private int currentAmmo;
    private float nextFireTime;
    private float shootActionTimer;

    public bool IsReloading { get; private set; }
    public bool IsShooting { get; private set; }

    private void Awake()
    {
        playerAnimation = GetComponent<PlayerAnimation>();
        animator = GetComponent<Animator>();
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

    private void LateUpdate()
    {
        LockCrosshairToScreenCenter();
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

        // 【新增】：如果正在换弹，或者玩家已经死了（可以通过检查 Health 组件或者加个全局死标记），直接拦截
        if (IsReloading) return;

        // 如果你有一个获取死亡状态的接口或者可以通过 GetComponent<Health>() 判断
        Health playerHealth = GetComponent<Health>();
        if (playerHealth != null && playerHealth.CurrentHealth <= 0) return;

        if (Time.time < nextFireTime) return;
        if (currentAmmo <= 0) return;

        bool fireInput = currentFireMode == FireMode.Auto
            ? Input.GetKey(fireKey)
            : Input.GetKeyDown(fireKey);

        if (fireInput)
        {
            Shoot();
        }
    }

    private void Shoot()
    {
        IsShooting = true;
        currentAmmo--;

        float spawnDelay = shootActionTimer <= 0f ? firstShotDelay : 0f;
        float baseNextFireTime = Time.time + spawnDelay;

        switch (currentFireMode)
        {
            case FireMode.Single:
                playerAnimation.PlayForce("Shoot_SingleShot_AR", 1, 0.1f);
                nextFireTime = baseNextFireTime + fireRateSingle;
                shootActionTimer = spawnDelay + 0.5f;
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

    private void LockCrosshairToScreenCenter()
    {
        if (crosshairUI == null) return;

        crosshairUI.anchoredPosition = Vector2.zero;
    }

    private Vector3 GetAimTarget()
    {
        if (Camera.main == null)
        {
            return firePoint.position + firePoint.forward * 1000f;
        }

        Ray camRay = Camera.main.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        int layerMask = ~LayerMask.GetMask("Player");

        if (Physics.Raycast(camRay, out RaycastHit hit, 1000f, layerMask, QueryTriggerInteraction.Ignore))
        {
            return hit.point;
        }

        return camRay.GetPoint(1000f);
    }

    private IEnumerator SpawnBulletRoutine(float delay)
    {
        if (delay > 0f)
        {
            yield return new WaitForSeconds(delay);
        }

        if (bulletPrefab == null || firePoint == null || Camera.main == null)
        {
            yield break;
        }

        Vector3 aimTarget = GetAimTarget();
        Vector3 aimDirection = (aimTarget - firePoint.position).normalized;

        if (aimDirection.sqrMagnitude <= 0.001f)
        {
            aimDirection = firePoint.forward;
        }

        Instantiate(
            bulletPrefab,
            firePoint.position,
            Quaternion.LookRotation(aimDirection)
        );
    }
}