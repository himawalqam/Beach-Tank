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
    [SerializeField] private float aimDamageBonus = 3f;
    [SerializeField, Range(0f, 1f)] private float aimRecoilMultiplier = 0.45f;
    public int CurrentAmmo => currentAmmo;
    public int MaxAmmo => maxAmmo;
    public FireMode CurrentFireMode => currentFireMode;
    [Header("Burst (三连发) 参数")]
    [SerializeField] private int burstCount = 3;
    [SerializeField] private float burstInterval = 0.2f;

    [Header("瞄准系统 (骨骼同步)")]
    [SerializeField] private Transform spineBone;
    // 【新增】：用于解决手臂和脊椎脱节的额外骨骼槽位
    [SerializeField] private Transform rightArmBone;
    [SerializeField] private Transform leftArmBone;
    [SerializeField] private RectTransform crosshairUI;

    [Header("按键输入")]
    [SerializeField] private KeyCode fireKey = KeyCode.Mouse0;
    [SerializeField] private KeyCode reloadKey = KeyCode.R;
    [SerializeField] private KeyCode switchModeKey = KeyCode.B;

    private PlayerAnimation playerAnimation;
    private PlayerController playerController;
    private Animator animator;
    private int currentAmmo;
    private float nextFireTime;
    private float shootActionTimer;
    private CameraFollow cameraFollow;
    private Coroutine activeFireCoroutine;

    private GameObject originalBulletPrefab;
    private float originalFireRateAuto;
    private Coroutine buffCoroutine;
    private float spineBendWeight = 0f;
    private Health health;

    public bool IsReloading { get; private set; }
    public bool IsShooting { get; private set; }

    private void Awake()
    {
        playerAnimation = GetComponent<PlayerAnimation>();
        playerController = GetComponent<PlayerController>();
        animator = GetComponent<Animator>();
        health = GetComponent<Health>();
        currentAmmo = maxAmmo;
        originalBulletPrefab = bulletPrefab;
        originalFireRateAuto = fireRateAuto;
    }

    private void Start()
    {
        if (Camera.main != null) cameraFollow = Camera.main.GetComponent<CameraFollow>();
    }

    private void Update()
    {
        if (health != null && health.CurrentHealth <= 0)
        {
            if (IsReloading)
            {
                CancelInvoke(nameof(FinishReload)); 
                IsReloading = false;
                playerAnimation.StopLayer(1);      
            }
            if (IsShooting) InterruptShooting();    
            return;                                 
        }

        if (IsReloading) return;
        if (shootActionTimer > 0f && shootActionTimer != 999f)
        {
            shootActionTimer -= Time.deltaTime;
            if (shootActionTimer <= 0f) playerAnimation.StopLayer(1);
        }
        HandleFireModeSwitch();
        HandleReloading();
        HandleShooting();
    }

    private void LateUpdate()
    {
        LockCrosshairToScreenCenter();
        HandleSpineBending();
    }

    private void HandleSpineBending()
    {
        if (spineBone == null || Camera.main == null) return;

        bool shouldBend = IsShooting || (playerController != null && playerController.IsAiming);
        spineBendWeight = Mathf.Lerp(spineBendWeight, shouldBend ? 1f : 0f, Time.deltaTime * 15f);

        if (spineBendWeight > 0.01f)
        {
            float pitchAngle = Camera.main.transform.eulerAngles.x;
            if (pitchAngle > 180f) pitchAngle -= 360f;

            // 计算出最终需要旋转的实际角度
            float finalAngle = pitchAngle * spineBendWeight;

            // 1. 旋转脊椎
            spineBone.Rotate(transform.right, finalAngle, Space.World);

            // 2. 【核心修复】：同步旋转不隶属于脊椎的手臂骨骼
            // 只要你把右大臂和左大臂拖进来，它们就会像长在脊椎上一样，跟着摄像机完美抬起！
            if (rightArmBone != null) rightArmBone.Rotate(transform.right, finalAngle, Space.World);
            if (leftArmBone != null) leftArmBone.Rotate(transform.right, finalAngle, Space.World);

            AlignWeaponToAim(spineBendWeight);
        }
    }

    private void AlignWeaponToAim(float weight)
    {
        if (firePoint == null || rightArmBone == null) return;

        float correctionWeight = 1f - Mathf.Sqrt(1f - Mathf.Clamp01(weight));
        for (int i = 0; i < 2; i++)
        {
            Vector3 aimDirection = GetAimTarget() - firePoint.position;
            if (aimDirection.sqrMagnitude <= 0.001f) return;

            Quaternion correction = Quaternion.FromToRotation(firePoint.forward, aimDirection.normalized);
            correction = Quaternion.Slerp(Quaternion.identity, correction, correctionWeight);
            rightArmBone.rotation = correction * rightArmBone.rotation;
            if (leftArmBone != null) leftArmBone.rotation = correction * leftArmBone.rotation;
        }
    }

    private void HandleFireModeSwitch()
    {
        if (Input.GetKeyDown(switchModeKey))
        {
            InterruptShooting();
            currentFireMode = (FireMode)(((int)currentFireMode + 1) % 3);
        }
    }

    private void HandleReloading()
    {
        if (Input.GetKeyDown(reloadKey) && currentAmmo < maxAmmo) StartReload();
    }

    private void StartReload()
    {
        InterruptShooting();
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
        if (IsReloading) return;
        Health playerHealth = GetComponent<Health>();
        if (playerHealth != null && playerHealth.CurrentHealth <= 0) return;

        bool fireDown = Input.GetKeyDown(fireKey);
        bool fireUp = Input.GetKeyUp(fireKey);

        if (currentFireMode == FireMode.Auto && fireUp)
        {
            InterruptShooting();
            return;
        }

        if (fireDown && Time.time >= nextFireTime && currentAmmo > 0) Shoot();
    }

    private void Shoot()
    {
        if (activeFireCoroutine != null) StopCoroutine(activeFireCoroutine);
        float spawnDelay = shootActionTimer <= 0f ? firstShotDelay : 0f;
        int shotsToFire = 1;
        float interval = 0f;

        switch (currentFireMode)
        {
            case FireMode.Single:
                playerAnimation.PlayForce("Shoot_SingleShot_AR", 1, 0.1f);
                shootActionTimer = spawnDelay + 0.5f;
                shotsToFire = 1;
                interval = 0f;
                nextFireTime = Time.time + spawnDelay + fireRateSingle;
                break;
            case FireMode.Burst:
                playerAnimation.PlayForce("Shoot_BurstShot_AR", 1, 0.1f);
                shootActionTimer = spawnDelay + (burstCount * burstInterval) + 0.3f;
                shotsToFire = burstCount;
                interval = burstInterval;
                nextFireTime = Time.time + spawnDelay + (burstCount * burstInterval) + fireRateSingle;
                break;
            case FireMode.Auto:
                playerAnimation.Play("Shoot_Autoshot_AR", 1, 0.1f);
                shootActionTimer = 999f;
                shotsToFire = currentAmmo;
                interval = fireRateAuto;
                break;
        }
        activeFireCoroutine = StartCoroutine(SpawnBulletRoutine(spawnDelay, shotsToFire, interval));
    }

    private void InterruptShooting()
    {
        if (activeFireCoroutine != null)
        {
            StopCoroutine(activeFireCoroutine);
            activeFireCoroutine = null;
        }
        playerAnimation.StopLayer(1);
        shootActionTimer = 0f;
        IsShooting = false;
        if (currentFireMode == FireMode.Auto) nextFireTime = Time.time + fireRateAuto;
    }

    private void LockCrosshairToScreenCenter()
    {
        if (crosshairUI == null) return;
        crosshairUI.anchoredPosition = Vector2.zero;
    }

    private Vector3 GetAimTarget()
    {
        if (Camera.main == null) return firePoint.position + firePoint.forward * 1000f;
        Ray camRay = Camera.main.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        int layerMask = ~LayerMask.GetMask("Player");
        if (Physics.Raycast(camRay, out RaycastHit hit, 1000f, layerMask, QueryTriggerInteraction.Ignore)) return hit.point;
        return camRay.GetPoint(1000f);
    }

    private IEnumerator SpawnBulletRoutine(float delay, int shotsToFire, float interval)
    {
        IsShooting = true;
        if (delay > 0f) yield return new WaitForSeconds(delay);

        for (int i = 0; i < shotsToFire; i++)
        {
            if (currentAmmo <= 0 || IsReloading) break;

            
            if (currentFireMode == FireMode.Auto && !Input.GetKey(fireKey))
            {
                break;
            }

            currentAmmo--;
            bool isAiming = playerController != null && playerController.IsAiming;
            float recoilMultiplier = isAiming ? aimRecoilMultiplier : 1f;
            if (cameraFollow != null) cameraFollow.ApplyRecoil(1.0f * recoilMultiplier, 0.25f * recoilMultiplier, 0.05f * recoilMultiplier);

            if (bulletPrefab != null && firePoint != null)
            {
                Vector3 aimTarget = GetAimTarget();
                Vector3 aimDirection = (aimTarget - firePoint.position).normalized;
                if (aimDirection.sqrMagnitude <= 0.001f) aimDirection = firePoint.forward;
                GameObject bulletObject = ObjectPoolManager.Instance.Spawn(bulletPrefab, firePoint.position, Quaternion.LookRotation(aimDirection));
                Bullet bullet = bulletObject.GetComponent<Bullet>();
                if (bullet != null) bullet.SetDamageBonus(isAiming ? aimDamageBonus : 0f);
            }
            if (i < shotsToFire - 1) yield return new WaitForSeconds(interval);
        }

        if (currentFireMode == FireMode.Auto) InterruptShooting();
        else
        {
            IsShooting = false;
            activeFireCoroutine = null;
        }
    }
    /// <summary>
    /// 吃到强化道具，或者看完激励视频广告后调用此方法
    /// </summary>
    /// <param name="newBullet">高级子弹（比如散弹、爆炸弹）</param>
    /// <param name="newFireRate">新的射速</param>
    /// <param name="duration">持续时间，例如 30 秒</param>
    public void ApplyWeaponBuff(GameObject newBullet, float newFireRate, float duration)
    {
        // 记录原始数据（如果还没记的话）
        if (originalBulletPrefab == null)
        {
            originalBulletPrefab = bulletPrefab;
            originalFireRateAuto = fireRateAuto;
        }

        // 替换为变异火力
        bulletPrefab = newBullet;
        fireRateAuto = newFireRate;
        currentFireMode = FireMode.Auto; // 强制切成全自动爽快模式

        // 重置倒计时
        if (buffCoroutine != null) StopCoroutine(buffCoroutine);
        buffCoroutine = StartCoroutine(WeaponBuffRoutine(duration));
    }

    private IEnumerator WeaponBuffRoutine(float duration)
    {
        yield return new WaitForSeconds(duration);

        // 时间到，火力打回原形
        bulletPrefab = originalBulletPrefab;
        fireRateAuto = originalFireRateAuto;
    }
}
