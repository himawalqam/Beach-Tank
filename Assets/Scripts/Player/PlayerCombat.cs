using System.Collections;
using UnityEngine;

public enum FireMode { Single, Burst, Auto }

[RequireComponent(typeof(PlayerAnimation), typeof(Animator))]
public class PlayerCombat : MonoBehaviour
{
    [Header("武器设置")]
    [SerializeField] private Transform firePoint;
    [SerializeField, Min(0f)] private float shotDamage = 20f;
    [SerializeField, Min(1f)] private float shotRange = 1000f;
    [SerializeField] private LayerMask hitMask = Physics.DefaultRaycastLayers;
    [SerializeField] private FireMode currentFireMode = FireMode.Auto;
    [SerializeField] private ShotFeedback shotFeedback;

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
    public float ReloadProgress => IsReloading ? Mathf.Clamp01((Time.time - reloadStartedAt) / Mathf.Max(0.01f, reloadTime)) : 0f;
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

    private float originalShotDamage;
    private float originalFireRateAuto;
    private Coroutine buffCoroutine;
    private float spineBendWeight = 0f;
    private Health health;
    private Camera aimCamera;
    private readonly HitscanWeapon hitscan = new HitscanWeapon();
    private float reloadStartedAt;

    public bool IsReloading { get; private set; }
    public bool IsShooting { get; private set; }

    private void Awake()
    {
        playerAnimation = GetComponent<PlayerAnimation>();
        playerController = GetComponent<PlayerController>();
        animator = GetComponent<Animator>();
        health = GetComponent<Health>();
        if (shotFeedback == null) shotFeedback = GetComponent<ShotFeedback>();
        currentAmmo = maxAmmo;
        originalShotDamage = shotDamage;
        originalFireRateAuto = fireRateAuto;
    }

    private void Start()
    {
        aimCamera = Camera.main;
        if (aimCamera != null) cameraFollow = aimCamera.GetComponent<CameraFollow>();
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
        if (aimCamera == null) aimCamera = Camera.main;
        if (spineBone == null || aimCamera == null) return;

        bool shouldBend = IsShooting || (playerController != null && playerController.IsAiming);
        spineBendWeight = Mathf.Lerp(spineBendWeight, shouldBend ? 1f : 0f, Time.deltaTime * 15f);

        if (spineBendWeight > 0.01f)
        {
            float pitchAngle = aimCamera.transform.eulerAngles.x;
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
        Vector3 aimTarget = GetAimTarget();
        for (int i = 0; i < 2; i++)
        {
            Vector3 aimDirection = aimTarget - firePoint.position;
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
        reloadStartedAt = Time.time;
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
        if (health != null && health.CurrentHealth <= 0) return;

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
        activeFireCoroutine = StartCoroutine(FireHitscanRoutine(spawnDelay, shotsToFire, interval));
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
        if (aimCamera == null) aimCamera = Camera.main;
        if (aimCamera == null)
        {
            Transform origin = firePoint != null ? firePoint : transform;
            return origin.position + origin.forward * shotRange;
        }
        Ray camRay = aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        if (hitscan.TryGetHit(camRay, shotRange, hitMask, transform, out RaycastHit hit)) return hit.point;
        return camRay.GetPoint(shotRange);
    }

    private void FireHitscan(bool isAiming)
    {
        if (firePoint == null) return;
        Vector3 aimTarget = GetAimTarget();
        Vector3 direction = aimTarget - firePoint.position;
        if (direction.sqrMagnitude < 0.0001f) return;
        // A close obstruction behind the muzzle must not turn a shot backwards.
        if (aimCamera != null && Vector3.Dot(direction, aimCamera.transform.forward) <= 0f)
        {
            if (shotFeedback != null) shotFeedback.ShowShot(firePoint, firePoint.position, false, false);
            return;
        }

        // Prevent a gun pushed through a wall from shooting from its far side.
        Vector3 bodyOrigin = transform.position + Vector3.up;
        Vector3 muzzleOffset = firePoint.position - bodyOrigin;
        if (hitscan.TryGetHit(new Ray(bodyOrigin, muzzleOffset.normalized), muzzleOffset.magnitude,
            hitMask, transform, out RaycastHit obstruction))
        {
            if (shotFeedback != null) shotFeedback.ShowShot(firePoint, obstruction.point, true, false, obstruction.normal);
            return;
        }

        float range = Mathf.Min(shotRange, direction.magnitude + 0.02f);
        bool hasHit = hitscan.TryGetHit(new Ray(firePoint.position, direction.normalized), range,
            hitMask, transform, out RaycastHit hit);
        bool damaged = hasHit && HitscanWeapon.ApplyDamage(hit, shotDamage + (isAiming ? aimDamageBonus : 0f));
        Vector3 endPoint = hasHit ? hit.point : firePoint.position + direction.normalized * range;
        if (shotFeedback != null) shotFeedback.ShowShot(firePoint, endPoint, hasHit, damaged, hasHit ? hit.normal : Vector3.zero);
    }

    private IEnumerator FireHitscanRoutine(float delay, int shotsToFire, float interval)
    {
        IsShooting = true;
        if (delay > 0f) yield return new WaitForSeconds(delay);
        WaitForSeconds shotInterval = interval > 0f ? new WaitForSeconds(interval) : null;

        for (int i = 0; i < shotsToFire; i++)
        {
            if (currentAmmo <= 0 || IsReloading || (health != null && health.CurrentHealth <= 0f)) break;

            
            if (currentFireMode == FireMode.Auto && !Input.GetKey(fireKey))
            {
                break;
            }

            currentAmmo--;
            bool isAiming = playerController != null && playerController.IsAiming;
            float recoilMultiplier = isAiming ? aimRecoilMultiplier : 1f;
            if (cameraFollow != null) cameraFollow.ApplyRecoil(1.0f * recoilMultiplier, 0.25f * recoilMultiplier, 0.05f * recoilMultiplier);

            FireHitscan(isAiming);
            if (i < shotsToFire - 1) yield return shotInterval;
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
    /// <param name="newDamage">强化后的射线伤害</param>
    /// <param name="newFireRate">新的射速</param>
    /// <param name="duration">持续时间，例如 30 秒</param>
    public void ApplyWeaponBuff(float newDamage, float newFireRate, float duration)
    {
        shotDamage = Mathf.Max(0f, newDamage);
        fireRateAuto = Mathf.Max(0.01f, newFireRate);
        currentFireMode = FireMode.Auto; // 强制切成全自动爽快模式

        // 重置倒计时
        if (buffCoroutine != null) StopCoroutine(buffCoroutine);
        buffCoroutine = StartCoroutine(WeaponBuffRoutine(duration));
    }

    private IEnumerator WeaponBuffRoutine(float duration)
    {
        yield return new WaitForSeconds(duration);

        // 时间到，火力打回原形
        shotDamage = originalShotDamage;
        fireRateAuto = originalFireRateAuto;
        buffCoroutine = null;
    }

    private void OnDisable()
    {
        CancelInvoke(nameof(FinishReload));
        StopAllCoroutines();
        activeFireCoroutine = null;
        buffCoroutine = null;
        IsReloading = false;
        IsShooting = false;
        shootActionTimer = 0f;
        shotDamage = originalShotDamage;
        fireRateAuto = originalFireRateAuto;
    }
}
