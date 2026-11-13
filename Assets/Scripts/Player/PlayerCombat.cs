using System.Collections;
using UnityEngine;

public enum FireMode
{
    Single,
    Burst,
    Auto
}

[RequireComponent(typeof(PlayerAnimation), typeof(Animator))]
public partial class PlayerCombat : MonoBehaviour
{
    public void BindInput(PlayerInputRouter source) => inputSource = source;

    private BeachAudio soundscape;

    public void BindAudio(BeachAudio source) => soundscape = source;

    public void BindCrosshair(RectTransform target)
    {
        crosshairUI = target;
        crosshairCanvas = target != null ? target.GetComponentInParent<Canvas>() : null;
    }

    public RectTransform Crosshair => crosshairUI;

    [Header("武器设置")]
    [SerializeField]
    private Transform firePoint;
    [SerializeField, Min(0f)]
    private float shotDamage = 10f;
    [SerializeField, Min(1f)]
    private float shotRange = 1000f;
    [SerializeField]
    private LayerMask hitMask = Physics.DefaultRaycastLayers;
    [SerializeField]
    private FireMode currentFireMode = FireMode.Auto;
    [SerializeField]
    private ShotFeedback shotFeedback;
    [Header("射击参数")]
    [SerializeField]
    private float fireRateAuto = 0.1f;
    [SerializeField]
    private float fireRateSingle = 0.3f;
    [SerializeField]
    private int maxAmmo = 30;
    [SerializeField, Min(0)]
    private int initialReserveAmmo = 150;
    [SerializeField]
    private float reloadTime = 2f;
    [SerializeField]
    private float aimDamageBonus = 1.5f;
    [SerializeField, Range(0f, 1f)]
    private float aimRecoilMultiplier = 0.45f;

    public int CurrentAmmo => ammo.Loaded;

    public int ReserveAmmo => ammo.Reserve;

    public int TotalAmmo => ammo.Total;

    public bool CanReload => !HasUnlimitedAmmo && ammo.CanReload;

    public bool HasUnlimitedAmmo => overclockUnlimitedAmmo && OverclockRemaining > 0f;

    private bool HasShotAmmo => HasUnlimitedAmmo || CurrentAmmo > 0;

    public int MaxAmmo => maxAmmo;

    public string WeaponTitle => BeachWeaponCatalog.Title(equippedWeapon);

    public FireMode CurrentFireMode => currentFireMode;

    public float ReloadDuration => reloadTime * (Time.time < precisionBuffUntil ? 0.7f : 1f) * (OverclockRemaining > 0f ? 0.75f : 1f);

    public float ReloadProgress => IsReloading ? Mathf.Clamp01((Time.time - reloadStartedAt) / Mathf.Max(0.01f, ReloadDuration)) : 0f;

    [Header("Burst (三连发) 参数")]
    [SerializeField]
    private int burstCount = 3;
    [SerializeField]
    private float burstInterval = 0.2f;
    [Header("瞄准系统 (骨骼同步)")]
    [SerializeField]
    private Transform spineBone;

    // 【新增】：用于解决手臂和脊椎脱节的额外骨骼槽位
    [SerializeField]
    private Transform rightArmBone;
    [SerializeField]
    private Transform leftArmBone;
    [Tooltip("Optional rigid weapon for replacement characters. Original rig keeps its arm-based alignment.")]
    [SerializeField]
    private Transform weaponVisual;
    private Quaternion weaponRestLocalRotation;
    private PlayerWeaponPose weaponPose;
    private BeachRecoilSpring nativeWeaponRecoil;

    public bool HasEquippedWeapon => firePoint != null && firePoint.gameObject.activeInHierarchy;

    public Vector3 WeaponAimTarget => GetAimTarget();

    public Camera AimCamera => aimCamera != null ? aimCamera : Camera.main;

    [SerializeField]
    private RectTransform crosshairUI;
    [Header("按键输入")]
    [SerializeField]
    private PlayerInputRouter inputSource;
    [SerializeField]
    private KeyCode fireKey = KeyCode.Mouse0;
    [SerializeField]
    private KeyCode reloadKey = KeyCode.R;
    private PlayerAnimation playerAnimation;
    private PlayerController playerController;
    private Animator animator;
    private readonly WeaponAmmo ammo = new WeaponAmmo();
    private float nextFireTime;
    private float shootActionTimer;
    private CameraFollow cameraFollow;
    private Coroutine activeFireCoroutine;
    private float originalShotDamage;
    private float originalFireRateAuto;
    private int originalMaxAmmo;
    private float originalReloadTime;
    private float originalFireRateSingle;
    private float originalBurstInterval;
    private float runDamage;
    private float runFireRate;
    private float runRecoilMultiplier = 1f;
    private int equippedWeapon;
    private float experienceDamage = 1f;
    private int mastery;
    private int consecutiveHits;
    private int aimedHits;
    private float precisionBuffUntil;
    private Health streakTarget;
    [Header("电击传导")]
    [SerializeField, Min(0.1f)]
    private float electricRadius = 6f;
    [SerializeField, Range(0f, 1f)]
    private float electricDamageFactor = 0.45f;
    private readonly HitscanWeapon electricSight = new HitscanWeapon();
    private readonly System.Collections.Generic.HashSet<Health> electricVictims = new System.Collections.Generic.HashSet<Health>();
    private static readonly System.Predicate<Collider> IgnoreElectricBodies = c => c.GetComponentInParent<EnemyAI>() != null || c.GetComponentInParent<PlayerController>() != null;
    private readonly BeachWeaponBallistics ballistics = new BeachWeaponBallistics();
    private System.Action<RaycastHit> resolveHit;
    private bool shotAiming;
    private bool pelletDamaged;
    private Health pelletTarget;
    private int pelletHits;
    private Vector3 shotOrigin;

    public int EquippedWeapon => equippedWeapon;

    public BeachWeaponDefinition Definition => BeachWeaponCatalog.Get(equippedWeapon);

    private BeachBuildCombat build;
    private BeachLoadoutRuntime loadout;
    private bool fanShot;
    private bool reflectedShot;
    private float patternDamage = 1f;
    private RaycastHit lastImpact;
    private readonly System.Collections.Generic.HashSet<Health> shotVictims = new System.Collections.Generic.HashSet<Health>();

    public float PickupRadius => loadout != null ? loadout.PickupRadius : 2.5f;

    private FireMode EquippedMode => loadout != null && loadout.Module(2) ? FireMode.Single : BeachWeaponCatalog.Mode(equippedWeapon);

    public void BindLoadout(BeachLoadoutRuntime value) => loadout = value;

    public void BindBuild(BeachBuildCombat effects) => build = effects;

    public int TacticalReload() => HasUnlimitedAmmo ? 0 : ammo.Reload(Mathf.CeilToInt(maxAmmo * 0.3f));
    public int FeedMagazine() => HasUnlimitedAmmo ? 0 : ammo.Reload(1);

    private float characterReload = 1f;
    private float characterRecoil = 1f;
    private float overclockUntil;
    private bool overclockUnlimitedAmmo;
    private Health markedTarget;
    private float markUntil;

    public float OverclockRemaining => Mathf.Max(0f, overclockUntil - Time.time);

    public float SkillIntervalFactor => OverclockRemaining > 0f ? 1f / 1.35f : 1f;

    public void Overclock(float seconds, bool unlimitedAmmo = false)
    {
        overclockUntil = Time.time + Mathf.Clamp(seconds, 0f, 8f);
        overclockUnlimitedAmmo = unlimitedAmmo;
        if (!HasUnlimitedAmmo || !IsReloading) return;
        CancelInvoke(nameof(FinishReload));
        IsReloading = false;
        playerAnimation.StopLayer(1);
    }

    public void Mark(Health target, float seconds)
    {
        markedTarget = target;
        markUntil = Time.time + seconds;
    }

    public void ClearCharacterSkills()
    {
        overclockUntil = markUntil = 0f;
        overclockUnlimitedAmmo = false;
        markedTarget = null;
    }

    public void RestoreAmmo(int loaded, int reserve) => ammo.Restore(loaded, reserve);

    public void SetCharacterTraits(float reload, float recoil)
    {
        characterReload = Mathf.Clamp(reload, 0.6f, 1.2f);
        characterRecoil = Mathf.Clamp(recoil, 0.5f, 1.2f);
    }

    public void ConfigureAdventure(int weapon, int level)
    {
        CancelCharge();
        CancelExoticProjectiles();
        var animation = playerAnimation != null ? playerAnimation : GetComponent<PlayerAnimation>();
        weapon = BeachWeaponCatalog.ForCharacter(animation != null && animation.UsesNativeWeaponAnimations ? "polyart" : "", weapon);
        if (equippedWeapon != weapon)
        {
            consecutiveHits = aimedHits = 0;
            streakTarget = null;
        }

        equippedWeapon = Mathf.Clamp(weapon, 0, BeachWeaponCatalog.Count - 1);
        currentFireMode = EquippedMode;
        var visuals = GetComponent<BeachWeaponVisuals>();
        if (visuals != null)
        {
            visuals.Select(equippedWeapon);
        }

        experienceDamage = 1f;
        shotDamage = runDamage * experienceDamage;
    }

    private Coroutine buffCoroutine;
    private float spineBendWeight = 0f;
    private Health health;
    private PlayerWaterRefuge waterRefuge;
    private Camera aimCamera;
    private Canvas crosshairCanvas;
    private readonly HitscanWeapon hitscan = new HitscanWeapon();
    private float reloadStartedAt;

    public bool IsReloading { get; private set; }
    public bool IsShooting { get; private set; }
    // Single shots finish their coroutine immediately; facing follows the whole shot action.
    public bool IsFiringAction => IsShooting || shootActionTimer > 0f || IsChargingWeapon;
    public int ShotsFired { get; private set; }

    private void Awake()
    {
        playerAnimation = GetComponent<PlayerAnimation>();
        playerController = GetComponent<PlayerController>();
        animator = GetComponent<Animator>();
        weaponPose = GetComponent<PlayerWeaponPose>();
        health = GetComponent<Health>();
        waterRefuge = GetComponent<PlayerWaterRefuge>();
        if (shotFeedback == null)
        {
            shotFeedback = GetComponent<ShotFeedback>();
        }

        weaponRestLocalRotation = weaponVisual != null ? weaponVisual.localRotation : Quaternion.identity;
        ammo.Reset(maxAmmo, initialReserveAmmo);
        originalShotDamage = shotDamage;
        originalFireRateAuto = fireRateAuto;
        originalMaxAmmo = maxAmmo;
        originalReloadTime = reloadTime;
        originalFireRateSingle = fireRateSingle;
        originalBurstInterval = burstInterval;
        runDamage = shotDamage;
        runFireRate = fireRateAuto;
        resolveHit = ResolveWeaponHit;
    }

    private void Start()
    {
        aimCamera = Camera.main;
        if (Application.isPlaying && highlightRun != null) PrepareHighlightView();
        if (aimCamera != null)
        {
            cameraFollow = aimCamera.GetComponent<CameraFollow>();
        }

        if (crosshairUI != null)
        {
            crosshairCanvas = crosshairUI.GetComponentInParent<Canvas>();
        }
    }

    private void Update()
    {
        TickExoticState();
        TickPulseRicochets(Time.deltaTime);
        if (Time.deltaTime <= 0f || (inputSource != null && !inputSource.GameplayEnabled)) return;
        if (playerAnimation != null && playerAnimation.IsGettingHit) return;
        if (health != null && health.CurrentHealth <= 0)
        {
            if (IsReloading)
            {
                CancelInvoke(nameof(FinishReload));
                IsReloading = false;
                playerAnimation.StopLayer(1);
            }

            if (IsShooting)
            {
                InterruptShooting();
            }

            return;
        }

        if (IsReloading || inputSource != null && inputSource.SkillTargeting) return;
        if (shootActionTimer > 0f && shootActionTimer != 999f)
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
        TickHighlights();
        LockCrosshairToScreenCenter();
        if (Time.deltaTime <= 0f || (inputSource != null && !inputSource.GameplayEnabled) || playerAnimation != null && playerAnimation.IsGettingHit)
        {
            return;
        }

        HandleSpineBending();
    }

    private void HandleSpineBending()
    {
        if (playerAnimation != null && playerAnimation.UsesNativeWeaponAnimations)
        {
            HandleNativeWeaponAim();
            return;
        }
        // Humanoid weapons are aimed and gripped in the Animator IK pass, before solving both arms.
        // Rotating the gun here afterwards would detach the solved left hand from its grip.
        if (weaponPose != null && weaponPose.HasGrip) return;
        if (weaponVisual != null)
        {
            weaponVisual.localRotation = weaponRestLocalRotation;
        }

        if (aimCamera == null)
        {
            aimCamera = Camera.main;
        }

        if (spineBone == null || aimCamera == null) return;
        bool shouldBend = IsShooting || (playerController != null && playerController.IsAiming);
        spineBendWeight = Mathf.Lerp(spineBendWeight, shouldBend ? 1f : 0f, Time.deltaTime * 15f);
        if (spineBendWeight > 0.01f)
        {
            float pitchAngle = aimCamera.transform.eulerAngles.x;
            if (pitchAngle > 180f)
            {
                pitchAngle -= 360f;
            }
            // 计算出最终需要旋转的实际角度
            float finalAngle = pitchAngle * spineBendWeight;
            // 1. 旋转脊椎
            spineBone.Rotate(transform.right, finalAngle, Space.World);
            // 2. 【核心修复】：同步旋转不隶属于脊椎的手臂骨骼
            // 只要你把右大臂和左大臂拖进来，它们就会像长在脊椎上一样，跟着摄像机完美抬起！
            if (rightArmBone != null)
            {
                rightArmBone.Rotate(transform.right, finalAngle, Space.World);
            }

            if (leftArmBone != null)
            {
                leftArmBone.Rotate(transform.right, finalAngle, Space.World);
            }

            AlignWeaponToAim(spineBendWeight);
        }
    }

    private void HandleNativeWeaponAim()
    {
        playerAnimation.AlignNativeIdleUpperBody(rightArmBone, leftArmBone);
        if (aimCamera == null)
        {
            aimCamera = Camera.main;
        }

        if (aimCamera == null || spineBone == null) return;
        bool aiming = IsShooting || playerController != null && playerController.IsAiming;
        spineBendWeight = Mathf.Lerp(spineBendWeight, aiming ? 1f : 0f, Time.deltaTime * 15f);
        float pitch = Mathf.DeltaAngle(0f, aimCamera.transform.eulerAngles.x) * spineBendWeight;
        // Native weapon helpers are siblings of the chest, not children of its animated hand bones.
        Vector3 pivot = spineBone.position;
        spineBone.Rotate(transform.right, pitch, Space.World);
        if (rightArmBone != null)
        {
            rightArmBone.RotateAround(pivot, transform.right, pitch);
        }

        if (leftArmBone != null)
        {
            leftArmBone.RotateAround(pivot, transform.right, pitch);
        }

        // Native hands follow the chest while gun bones use separate helpers. Move all three
        // by the same recoil transform; Humanoid weapons use PlayerWeaponPose before IK instead.
        if (!HasEquippedWeapon || IsReloading || health != null && health.IsDead)
        {
            nativeWeaponRecoil.Reset();
        }
        else
        {
            nativeWeaponRecoil.Step(Time.deltaTime, 18f);
        }
        Quaternion recoilFrame = Quaternion.Euler(pitch, transform.eulerAngles.y, 0f);
        Quaternion recoilRotation = recoilFrame * Quaternion.Euler(-nativeWeaponRecoil.Offset.x, nativeWeaponRecoil.Offset.y, -nativeWeaponRecoil.Offset.y * 0.3f) * Quaternion.Inverse(recoilFrame);
        Vector3 recoilOffset = recoilFrame * Vector3.back * nativeWeaponRecoil.Offset.z;
        ApplyNativeRecoil(spineBone, pivot, recoilRotation, recoilOffset);
        ApplyNativeRecoil(rightArmBone, pivot, recoilRotation, recoilOffset);
        ApplyNativeRecoil(leftArmBone, pivot, recoilRotation, recoilOffset);
    }

    private static void ApplyNativeRecoil(Transform arm, Vector3 pivot, Quaternion rotation, Vector3 offset)
    {
        if (arm == null) return;
        arm.position = pivot + rotation * (arm.position - pivot) + offset;
        arm.rotation = rotation * arm.rotation;
    }

    private void ResetRecoil()
    {
        nativeWeaponRecoil.Reset();
        if (weaponPose != null) weaponPose.ResetRecoil();
        if (cameraFollow != null) cameraFollow.ResetRecoil();
    }

    private void AlignWeaponToAim(float weight)
    {
        Transform alignment = weaponVisual != null ? weaponVisual : rightArmBone;
        if (firePoint == null || alignment == null) return;
        float correctionWeight = 1f - Mathf.Sqrt(1f - Mathf.Clamp01(weight));
        Vector3 aimTarget = GetAimTarget();
        for (int i = 0; i < 2; i++)
        {
            Vector3 aimDirection = aimTarget - firePoint.position;
            if (aimDirection.sqrMagnitude <= 0.001f) return;
            Quaternion correction = Quaternion.FromToRotation(firePoint.forward, aimDirection.normalized);
            correction = Quaternion.Slerp(Quaternion.identity, correction, correctionWeight);
            alignment.rotation = correction * alignment.rotation;
            if (weaponVisual == null && leftArmBone != null)
            {
                leftArmBone.rotation = correction * leftArmBone.rotation;
            }
        }
    }

    private void HandleFireModeSwitch()
    {
        if (currentFireMode == EquippedMode) return;
        InterruptShooting();
        currentFireMode = EquippedMode;
    }

    private void HandleReloading()
    {
        if ((inputSource != null ? inputSource.ReloadPressed : Input.GetKeyDown(reloadKey)) && CanReload)
        {
            StartReload();
        }

        if (inputSource != null && CurrentAmmo <= 0 && CanReload && !IsReloading)
        {
            StartReload();
        }
    }

    private void StartReload()
    {
        if (IsReloading || !CanReload || (health != null && health.IsDead)) return;
        InterruptShooting();
        IsReloading = true;
        if (soundscape != null)
        {
            soundscape.Play(BeachAudioCue.Reload);
        }

        reloadStartedAt = Time.time;
        shootActionTimer = 0f;
        playerAnimation.PlayForce("Reload", 1);
        Invoke(nameof(FinishReload), ReloadDuration);
    }

    private void FinishReload()
    {
        if (!IsReloading) return;
        ammo.Reload();
        IsReloading = false;
        playerAnimation.StopLayer(1);
    }

    private void HandleShooting()
    {
        if (IsReloading) return;
        if (health != null && health.CurrentHealth <= 0) return;
        bool fireDown = inputSource != null ? inputSource.FirePressed : Input.GetKeyDown(fireKey);
        bool fireUp = inputSource != null ? inputSource.FireReleased : Input.GetKeyUp(fireKey);
        if (equippedWeapon == 3)
        {
            HandleChargeWeapon(fireDown, inputSource != null ? inputSource.FireHeld : Input.GetKey(fireKey), fireUp);
            return;
        }
        if (currentFireMode == FireMode.Auto && fireUp)
        {
            InterruptShooting();
            return;
        }

        bool autoHeld = currentFireMode == FireMode.Auto && inputSource != null && inputSource.FireHeld && !IsShooting;
        if ((fireDown || autoHeld) && Time.time >= nextFireTime && HasShotAmmo)
        {
            Shoot();
        }
    }

    private void Shoot()
    {
        if (activeFireCoroutine != null)
        {
            StopCoroutine(activeFireCoroutine);
        }

        int shotsToFire = 1;
        float interval = 0f;
        playerAnimation.PlayShot(currentFireMode);
        if (weaponPose != null)
        {
            weaponPose.ReleaseShotPose();
        }

        switch (currentFireMode)
        {
            case FireMode.Single:
                shootActionTimer = 0.25f;
                shotsToFire = 1;
                interval = 0f;
                nextFireTime = Time.time + fireRateSingle * SkillIntervalFactor;
                break;
            case FireMode.Burst:
                shootActionTimer = (burstCount * burstInterval) + 0.3f;
                shotsToFire = burstCount;
                interval = burstInterval;
                nextFireTime = Time.time + ((burstCount * burstInterval) + fireRateSingle) * SkillIntervalFactor;
                break;
            case FireMode.Auto:
                shootActionTimer = 999f;
                shotsToFire = int.MaxValue;
                interval = fireRateAuto;
                break;
        }
        // StartCoroutine runs through the first shot before its first yield.
        activeFireCoroutine = StartCoroutine(FireHitscanRoutine(shotsToFire, interval));
        if (!IsShooting)
        {
            activeFireCoroutine = null;
        }
    }

    private void InterruptShooting()
    {
        CancelCharge();
        if (activeFireCoroutine != null)
        {
            StopCoroutine(activeFireCoroutine);
            activeFireCoroutine = null;
        }

        playerAnimation.StopLayer(1);
        shootActionTimer = 0f;
        IsShooting = false;
    }

    private void LockCrosshairToScreenCenter()
    {
        if (crosshairUI == null) return;
        var parent = crosshairUI.parent as RectTransform;
        Camera uiCamera = crosshairCanvas != null && crosshairCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? crosshairCanvas.worldCamera : null;
        if (parent != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), uiCamera, out Vector2 point))
        {
            crosshairUI.anchoredPosition = point - parent.rect.center;
        }
    }

    private Vector3 GetAimTarget()
    {
        if (aimCamera == null)
        {
            aimCamera = Camera.main;
        }

        if (aimCamera == null)
        {
            Transform origin = firePoint != null ? firePoint : transform;
            return origin.position + origin.forward * shotRange;
        }

        Ray camRay = aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        // Ignore camera-side foreground and extreme close-range parallax; muzzle traces still block nearby cover.
        Vector3 aimOrigin = firePoint != null ? firePoint.position : transform.position + Vector3.up;
        float startDistance = Mathf.Max(0f, Vector3.Dot(aimOrigin - camRay.origin, camRay.direction));
        startDistance += Mathf.Max(1f, Vector3.Distance(aimOrigin, camRay.GetPoint(startDistance)));
        camRay.origin = camRay.GetPoint(startDistance);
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
            if (shotFeedback != null)
            {
                shotFeedback.ShowShot(firePoint, firePoint.position, false, false);
            }

            return;
        }
        // Prevent a gun pushed through a wall from shooting from its far side.
        Vector3 bodyOrigin = transform.position + Vector3.up;
        Vector3 muzzleOffset = firePoint.position - bodyOrigin;
        if (hitscan.TryGetHit(
            new Ray(bodyOrigin, muzzleOffset.normalized),
            muzzleOffset.magnitude,
            hitMask,
            transform,
            out RaycastHit obstruction
        ))
        {
            if (shotFeedback != null)
            {
                shotFeedback.ShowShot(firePoint, obstruction.point, true, false, obstruction.normal);
            }

            return;
        }

        FirePattern(firePoint.position, direction.normalized, isAiming, playerController != null && playerController.PlanarSpeed > 0.5f);
    }

    private int impactShot;
    private Vector3 impactDirection;
    private bool lastImpactPresented;
    private float hitMarkerUntil;
    private int hitMarkerStyle;

    // 1 = hit, 2 = kill, 3 = critical, 4 = critical kill.
    public int HitMarkerStyle => Time.time < hitMarkerUntil ? hitMarkerStyle : 0;

    private void ConfirmImpact(Health target, float loss, BeachCombatImpact impact, bool fullChargeFromFullHealth = false)
    {
        if (loss <= 0f || target == null) return;
        var objective = target.GetComponent<BeachCombatTarget>();
        bool enemy = target.GetComponent<EnemyAI>() != null || target.GetComponent<BeachBossController>() != null
            || target.GetComponentInParent<BeachEliteController>() != null;
        if (!enemy && (objective == null || objective.Friendly)) return;
        if (enemy)
        {
            RecordHighlight(target, impact, fullChargeFromFullHealth && target.IsDead);
            if (Application.isPlaying && cameraFollow != null && !impact.ShieldContact
                && (impact.Critical || impact.Ricochet || impact.Kind == BeachImpactKind.Heavy || impact.Kind == BeachImpactKind.Blast))
            {
                float side = Vector3.Dot(cameraFollow.transform.right, impact.Direction);
                cameraFollow.ApplyHitPulse(Mathf.Abs(side) > 0.12f ? side : (impact.Shot % 2 == 0 ? 1f : -1f),
                    impact.Critical || target.IsDead ? 1f : 0.7f);
            }
        }
        int style = (impact.Critical ? 3 : 1) + (target.IsDead ? 1 : 0);
        if (style < HitMarkerStyle) return;
        hitMarkerStyle = style;
        hitMarkerUntil = Time.time + (style > 1 ? 0.2f : 0.12f);
    }

    public void FirePattern(Vector3 origin, Vector3 direction, bool aiming, bool moving)
    {
        var weapon = Definition;
        impactShot = BeachCombatImpact.NextShot();
        shotAiming = aiming;
        pelletTarget = null;
        pelletHits = 0;
        shotOrigin = origin;
        electricVictims.Clear();
        if (loadout != null)
        {
            loadout.BeginPattern(direction);
        }

        if (equippedWeapon == 2)
        {
            if (build != null) build.BeginShot();
            LaunchStickyRound(origin, direction, shotDamage * (aiming ? 1f + weapon.AimBonus : 1f));
            return;
        }

        patternDamage = (loadout != null && loadout.Module(0) ? 0.9f : 1f) * (fanShot ? 1.45f : 1f);
        if (equippedWeapon == 3) patternDamage *= BeachExoticWeaponRules.ChargeDamage(LastShotCharge);
        int pellets = weapon.PelletCount;
        float spread = weapon.Spread * (aiming ? 0.3f : 1f) * (moving ? equippedWeapon == 1 && mastery >= 2 ? 1f : weapon.MoveAccuracy : 1f);
        if (SteadyWeapon) spread *= 0.85f;
        if (Time.time < precisionBuffUntil)
        {
            spread *= 0.6f;
        }

        if (build != null)
        {
            spread *= build.BeginShot();
        }

        float rotation = Random.Range(0f, Mathf.PI * 2f);
        bool anyHit = false;
        if (shotFeedback != null)
        {
            shotFeedback.PreparePattern(pellets);
        }

        for (int i = 0; i < pellets; i++)
        {
            pelletDamaged = false;
            reflectedShot = false;
            shotVictims.Clear();
            lastImpact = default;
            lastImpactPresented = false;
            pulseShieldImpact = false;
            Vector3 shot = BeachWeaponBallistics.PelletDirection(direction, i, pellets, spread, rotation);
            impactDirection = shot;
            int pierce = equippedWeapon == 3 ? BeachExoticWeaponRules.ChargePierce(LastShotCharge, mastery) : weapon.Pierce;
            if (build != null)
            {
                pierce += build.ExtraPierce;
            }


            Vector3 end;
            Vector3 normal;
            bool surface;
            bool waterSurface;
            ballistics.Cast(
                new Ray(origin, shot),
                weapon.Range,
                pierce,
                hitMask,
                transform,
                resolveHit ?? (resolveHit = ResolveWeaponHit),
                out end,
                out normal,
                out surface,
                waterRefuge != null ? waterRefuge.WaterZone : null,
                out waterSurface,
                equippedWeapon == 1 ? (stopAtPulseShield ?? (stopAtPulseShield = () => pulseShieldImpact)) : null
            );
            anyHit |= pelletDamaged;
            if (equippedWeapon == 4)
            {
                BeachCombatBeam.Electric(origin, end);
            }
            else if (equippedWeapon == 1 || equippedWeapon == 3)
            {
                BeachCombatBeam.Pulse(origin, end, equippedWeapon == 1 ? Color.cyan : new Color(1f, 0.65f, 0.2f));
            }

            bool pulseBounced = equippedWeapon == 1 && surface && !waterSurface && lastImpact.collider != null
                && (lastImpact.point - end).sqrMagnitude < 0.001f && (pulseShieldImpact || IsPulseWall(lastImpact.collider, normal))
                && TryLaunchPulseRicochet(lastImpact, weapon.Range - Vector3.Distance(origin, end));
            anyHit |= pulseBounced;
            if (shotFeedback != null && firePoint != null)
            {
                shotFeedback.ShowShot(firePoint, end, surface, pelletDamaged, normal, i == 0, waterSurface,
                    pulseBounced || lastImpactPresented && (lastImpact.point - end).sqrMagnitude < 0.001f);
            }

            if (surface && !waterSurface && !pelletDamaged && !pulseBounced && soundscape != null && i == 0)
            {
                soundscape.Play(BeachAudioCue.WorldHit, end);
            }

            if (loadout != null && loadout.Module(0) && surface && !waterSurface
                && lastImpact.collider != null && lastImpact.collider.GetComponentInParent<BeachReflectiveSurface>() != null)
            {
                float remaining = weapon.Range - Vector3.Distance(origin, end);
                if (remaining > 0.1f)
                {
                    Vector3 reflected = Vector3.Reflect(shot, normal);
                    impactDirection = reflected;
                    Vector3 bounce = end + reflected * 0.03f;
                    float previousDamage = patternDamage;
                    patternDamage *= 0.65f;
                    reflectedShot = true;
                    Vector3 bounceEnd;
                    Vector3 bounceNormal;
                    bool bounceSurface;
                    ballistics.Cast(
                        new Ray(bounce, reflected),
                        remaining,
                        pierce,
                        hitMask,
                        transform,
                        resolveHit,
                        out bounceEnd,
                        out bounceNormal,
                        out bounceSurface
                    );
                    patternDamage = previousDamage;
                    reflectedShot = false;
                    anyHit |= pelletDamaged;
                    if (Application.isPlaying)
                    {
                        BeachCombatBeam.Pulse(end, bounceEnd, new Color(0.25f, 0.85f, 1f));
                    }
                }
            }
        }

        if (!anyHit) MissPattern();
    }

    private void MissPattern()
    {
        consecutiveHits = aimedHits = 0;
        streakTarget = null;
        build?.Miss();
    }

    private static bool IsPulseWall(Collider collider, Vector3 normal)
    {
        return !collider.isTrigger && !(collider is TerrainCollider) && Mathf.Abs(normal.y) < 0.7f
            && collider.GetComponentInParent<Health>() == null && collider.GetComponentInParent<WaterRefugeZone>() == null
            && collider.GetComponentInParent<PlayerController>() == null;
    }

    private void ResolveWeaponHit(RaycastHit hit)
    {
        lastImpact = hit;
        lastImpactPresented = false;
        var hp = hit.collider.GetComponentInParent<Health>();
        if (hp != null && shotVictims.Contains(hp)) return;
        bool alive = hp != null && !hp.IsDead;
        bool fullChargeFromFullHealth = releasingFullCharge && alive && hp.CurrentHealth >= hp.MaxHealth;
        float damage = shotDamage * patternDamage * (shotAiming ? 1f + Definition.AimBonus + (equippedWeapon == 0 && mastery >= 2 ? 0.15f : 0f) : 1f);
        if (equippedWeapon == 3) damage *= BeachExoticWeaponRules.PenetrationDamage(shotVictims.Count, mastery);
        float electricPower = damage;
        bool critical = equippedWeapon == 3 && mastery >= 2 && shotAiming && hit.point.y > hit.collider.bounds.center.y;
        if (critical)
        {
            damage *= 1.35f;
        }

        var archetype = hp != null ? hp.GetComponent<BeachEnemyArchetype>() : null;
        pulseShieldImpact = equippedWeapon == 1 && alive && IsPulseShieldContact(hit.collider, hp, archetype, shotOrigin);
        if (archetype != null)
        {
            damage *= archetype.DirectDamageFactor(equippedWeapon == 1 ? shotOrigin : transform.position);
        }

        var boss = hp != null ? hp.GetComponent<BeachBossController>() : null;
        if (boss != null)
        {
            damage *= boss.DamageFactorFrom(transform.position);
        }

        if (hp != null && hp == markedTarget && Time.time < markUntil)
        {
            damage *= 1.45f;
        }

        if (build != null)
        {
            damage = build.Damage(damage, hp, (hit.point - transform.position).magnitude);
            var prop = hit.collider.GetComponentInParent<BeachInteractiveProp>();
            if (prop != null && prop.PropKind == BeachInteractiveProp.Kind.PowderBarrel && build.ChainPowder)
            {
                damage *= 2f;
            }
        }

        var weapon = Definition;
        float force = weapon.ImpactKind == BeachImpactKind.Heavy ? Mathf.Lerp(0.4f, 1f, LastShotCharge) : 1f;
        var impact = new BeachCombatImpact(hit.point, hit.normal, impactDirection, weapon.ImpactKind,
            weapon.HitPush * force, weapon.HitSparkScale * Mathf.Lerp(0.75f, 1f, force), impactShot, critical,
            shieldContact: pulseShieldImpact);
        if (!HitscanWeapon.ApplyDamage(hit, damage, impact, out float loss)) return;
        lastImpactPresented = loss > 0f && hp != null && hp.GetComponent<EnemyAI>() != null;
        if (pulseShieldImpact && !lastImpactPresented)
        {
            PresentPulseContact(hit, true);
            lastImpactPresented = true;
        }
        ConfirmImpact(hp, loss, impact, fullChargeFromFullHealth);
        if (hp != null)
        {
            shotVictims.Add(hp);
        }

        if (build != null)
        {
            build.Hit(hp, damage, alive, loss > 0f);
        }

        pelletDamaged = true;
        if (!alive || hp == null || hit.collider.GetComponentInParent<EnemyAI>() == null) return;
        if (loadout != null)
        {
            loadout.DirectHit(hp, reflectedShot);
        }

        if (equippedWeapon == 4)
        {
            DischargeElectric(hp, hit.point, electricPower);
        }

        if (streakTarget == hp)
        {
            consecutiveHits++;
        }
        else
        {
            streakTarget = hp;
            consecutiveHits = 1;
            aimedHits = 0;
        }

        if (equippedWeapon == BeachWeaponCatalog.IronGuard && consecutiveHits % (mastery >= 3 ? 2 : 3) == 0 && !hp.IsDead)
        {
            ConfirmImpact(hp, hp.TakeDamage(damage, impact), impact);
            if (!hp.IsDead && boss == null)
            {
                hp.GetComponent<EnemyAI>().InterruptAttack(0.6f);
            }

        }

        if (pelletTarget == hp)
        {
            pelletHits++;
        }
        else if (pelletTarget == null)
        {
            pelletTarget = hp;
            pelletHits = 1;
        }

        if (equippedWeapon == 0 && mastery >= 3 && shotAiming)
        {
            aimedHits++;
            if (aimedHits >= 4)
            {
                precisionBuffUntil = Time.time + 4f;
            }
        }

        if (equippedWeapon == 3 && mastery >= 3 && hp.IsDead)
        {
            precisionBuffUntil = Time.time + 4f;
        }

        if (hp.IsDead)
        {
            streakTarget = null;
            consecutiveHits = aimedHits = 0;
        }
    }

    private void DischargeElectric(Health primary, Vector3 point, float power)
    {
        if (electricVictims.Add(primary) && !primary.IsDead)
        {
            ChargeElectric(primary);
        }
        // One discharge around the direct hit. No recursive procs, habitat filter or collider duplicates.
        for (int i = EnemyAI.ActiveEnemies.Count - 1; i >= 0; i--)
        {
            if (i >= EnemyAI.ActiveEnemies.Count) continue;
            var enemy = EnemyAI.ActiveEnemies[i];
            if (enemy == null || !enemy.gameObject.activeInHierarchy || enemy.State == EnemyAI.AIState.Dead || enemy.gameObject.scene != gameObject.scene)
            {
                continue;
            }

            var hp = enemy.GetComponent<Health>();
            if (hp == null || hp == primary || hp.IsDead || electricVictims.Contains(hp) || (enemy.transform.position - primary.transform.position).sqrMagnitude > electricRadius * electricRadius)
            {
                continue;
            }

            var body = enemy.GetComponent<Collider>();
            Vector3 target = body != null ? body.bounds.center : enemy.transform.position + Vector3.up;
            Vector3 delta = target - point;
            RaycastHit wall;
            if (delta.sqrMagnitude > 0.01f && electricSight.TryGetHit(
                new Ray(point, delta.normalized),
                Mathf.Max(0, delta.magnitude - 0.05f),
                hitMask,
                transform,
                out wall,
                IgnoreElectricBodies
            ))
            {
                continue;
            }

            float amount = power * electricDamageFactor;
            var kind = hp.GetComponent<BeachEnemyArchetype>();
            if (kind != null)
            {
                amount *= kind.DirectDamageFactor(transform.position);
            }

            var boss = hp.GetComponent<BeachBossController>();
            if (boss != null)
            {
                amount *= boss.DamageFactorFrom(transform.position);
            }

            if (hp == markedTarget && Time.time < markUntil)
            {
                amount *= 1.45f;
            }

            if (build != null)
            {
                amount = build.Damage(amount, hp, (target - transform.position).magnitude);
            }

            electricVictims.Add(hp);
            BeachCombatBeam.Electric(point, target);
            var impact = new BeachCombatImpact(target, -delta.normalized, delta.normalized, BeachImpactKind.Electric, 0f, 0.85f, impactShot);
            ConfirmImpact(hp, hp.TakeDamage(amount, impact), impact);
            if (!hp.IsDead)
            {
                ChargeElectric(hp);
            }
        }
    }

    private void ChargeElectric(Health hp)
    {
        var status = hp.GetComponent<BeachEnemyStatus>();
        if (status == null)
        {
            status = hp.gameObject.AddComponent<BeachEnemyStatus>();
        }

        status.ElectricHit(mastery >= 3);
    }

    private IEnumerator FireHitscanRoutine(int shotsToFire, float interval)
    {
        IsShooting = true;
        for (int i = 0; i < shotsToFire; i++)
        {
            if (!HasShotAmmo || IsReloading || (health != null && health.CurrentHealth <= 0f)) break;
            if (currentFireMode == FireMode.Auto && !(inputSource != null ? inputSource.FireHeld : Input.GetKey(fireKey)))
            {
                break;
            }

            fanShot = loadout != null && loadout.TryFan(HasUnlimitedAmmo ? int.MaxValue : CurrentAmmo);
            if (!TrySpendShotAmmo()) break;
            ShotsFired++;
            if (currentFireMode == FireMode.Auto)
            {
                nextFireTime = Time.time + interval * (build != null ? build.IntervalFactor : 1f) * SkillIntervalFactor;
            }

            if (soundscape != null)
            {
                soundscape.Play((BeachAudioCue)((int)BeachAudioCue.Shot0 + BeachWeaponCatalog.SoundIndex(equippedWeapon)));
            }

            bool isAiming = playerController != null && playerController.IsAiming;
            float recoilMultiplier = (isAiming ? aimRecoilMultiplier : 1f) * runRecoilMultiplier * (OverclockRemaining > 0f ? 0.6f : 1f);
            bool steady = SteadyWeapon;
            var recoilProfile = BeachRecoil.ForWeapon(equippedWeapon);
            if (cameraFollow != null)
            {
                Vector3 cameraImpulse = recoilProfile.Camera * (recoilMultiplier * (steady ? 0.72f : 1f));
                cameraFollow.ApplyRecoil(cameraImpulse.x, cameraImpulse.y, cameraImpulse.z);
            }

            // A deterministic side alternation adds no random draws to the authoritative shot path.
            Vector3 weaponImpulse = recoilProfile.Weapon * (recoilMultiplier * (steady ? 0.88f : 1f));
            weaponImpulse.y *= ShotsFired % 2 == 0 ? -1f : 1f;
            if (playerAnimation != null && playerAnimation.UsesNativeWeaponAnimations)
            {
                nativeWeaponRecoil.Kick(weaponImpulse, BeachRecoil.WeaponLimit);
            }
            else if (weaponPose != null)
            {
                weaponPose.ApplyRecoil(weaponImpulse);
            }

            FireHitscan(isAiming);
            fanShot = false;
            if (i < shotsToFire - 1 && HasShotAmmo)
            {
                float ready = Time.time + interval * (build != null ? build.IntervalFactor : 1f) * SkillIntervalFactor;
                // A zero interval must still yield instead of firing an unbounded loop in one frame.
                do
                {
                    yield return null;
                }
                while (Time.time < ready);
            }
        }

        if (currentFireMode == FireMode.Auto)
        {
            InterruptShooting();
        }
        else
        {
            IsShooting = false;
            activeFireCoroutine = null;
        }
    }

    private bool TrySpendShotAmmo()
    {
        if (equippedWeapon == 2 && !HasStickyCapacity) return false;
        if (HasUnlimitedAmmo) return true;
        if (!ammo.SpendRound()) return false;

        return true;
    }

    /// <summary>
        /// 吃到强化道具，或者看完激励视频广告后调用此方法
        /// </summary>
        /// <param name = "newDamage">强化后的射线伤害</param>
        /// <param name = "newFireRate">新的射速</param>
        /// <param name = "duration">持续时间，例如 30 秒</param>
        public void ApplyWeaponBuff(float newDamage, float newFireRate, float duration)
    {
        shotDamage = Mathf.Max(0f, newDamage);
        fireRateAuto = Mathf.Max(0.01f, newFireRate);
        currentFireMode = EquippedMode;
        // 重置倒计时
        if (buffCoroutine != null)
        {
            StopCoroutine(buffCoroutine);
        }

        buffCoroutine = StartCoroutine(WeaponBuffRoutine(duration));
    }

    private IEnumerator WeaponBuffRoutine(float duration)
    {
        yield return new WaitForSeconds(duration);
        // 时间到，火力打回原形
        shotDamage = runDamage * experienceDamage;
        fireRateAuto = runFireRate;
        buffCoroutine = null;
    }

    private void OnDisable()
    {
        if (health != null) health.OnTakeDamageEvent -= RegisterHighlightPressure;
        ResetHighlights();
        hitMarkerUntil = 0f;
        DisposeExoticProjectiles();
        ResetRecoil();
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

    public void SuspendShooting()
    {
        CancelCharge();
        if (IsShooting)
        {
            InterruptShooting();
        }
    }

    public void CancelActions()
    {
        CancelPulseRicochets();
        ResetHighlights();
        hitMarkerUntil = 0f;
        ResetRecoil();
        fanShot = false;
        CancelInvoke(nameof(FinishReload));
        IsReloading = false;
        InterruptShooting();
    }

    public void ResetFireMode() => currentFireMode = EquippedMode;

    public void ApplyRunStats(BeachRunModel run, int permanentLevel)
    {
        CancelActions();
        if (buffCoroutine != null)
        {
            StopCoroutine(buffCoroutine);
        }

        buffCoroutine = null;
        mastery = Mathf.Clamp(permanentLevel, 0, BeachProgress.MaxMastery);
        var weapon = Definition;
        currentFireMode = EquippedMode;
        runDamage = weapon.Damage * (1f + run.Level(BeachUpgrade.Damage) * 0.10f);
        runFireRate = weapon.FireInterval / (1f + run.Level(BeachUpgrade.FireRate) * 0.15f);
        if (loadout != null && loadout.Module(2))
        {
            runFireRate *= 1.15f;
        }

        shotDamage = runDamage * experienceDamage;
        fireRateAuto = runFireRate;
        fireRateSingle = runFireRate;
        burstInterval = runFireRate;
        maxAmmo = Mathf.Max(
            1,
            weapon.Magazine + (equippedWeapon == 2 && mastery >= 1 ? 1 : 0) + (equippedWeapon == 1 && mastery >= 1 ? 8 : 0) + (equippedWeapon == 4 && mastery >= 1 ? 4 : 0) + (equippedWeapon == BeachWeaponCatalog.IronGuard && mastery >= 1 ? 12 : 0) + run.Level(BeachUpgrade.Magazine) * 6 - (loadout != null && loadout.Module(1) ? 6 : 0)
        );
        reloadTime = weapon.Reload * (1f - run.Level(BeachUpgrade.Reload) * 0.15f) * characterReload * (equippedWeapon == 2 && mastery >= 2 ? 0.8f : 1f) * ((equippedWeapon == 4 || equippedWeapon == BeachWeaponCatalog.IronGuard) && mastery >= 2 ? 0.85f : 1f);
        runRecoilMultiplier = (1f - run.Level(BeachUpgrade.Recoil) * 0.2f) * characterRecoil * (equippedWeapon == 0 && mastery >= 1 ? 0.75f : 1f);
        ammo.SetCapacity(maxAmmo);
        // No free wave-end refill; finite supply persists throughout this run.
        nextFireTime = Time.time;
        spineBendWeight = 0f;
    }

    public void ResetAmmoForRun()
    {
        CancelCharge();
        CancelExoticProjectiles();
        ammo.Reset(maxAmmo, initialReserveAmmo);
        consecutiveHits = aimedHits = 0;
        streakTarget = null;
        precisionBuffUntil = 0f;
    }

    public int AddReserveAmmo(int amount) => ammo.AddReserve(amount);
}
