using UnityEngine;

[DefaultExecutionOrder(-50)]
public class CameraFollow : MonoBehaviour
{
    [Header("跟随目标")]
    [SerializeField]
    private Transform target;
    [SerializeField]
    private PlayerInputRouter inputSource;
    [Header("摄像机距离与偏移")]
    [SerializeField]
    private float distance = 6f;
    [SerializeField]
    private float minDistance = 2f;
    [SerializeField]
    private float maxDistance = 8f;
    [SerializeField]
    private float sideOffset = 0.8f;
    [Header("摄像机高度")]
    [SerializeField]
    private float targetHeight = 1.5f;
    [SerializeField]
    private float cameraHeight = 1.2f;
    [Header("瞄准镜头")]
    [SerializeField]
    private float aimDistance = 2.4f;
    [SerializeField]
    private float aimSideOffset = 0.85f;
    [SerializeField]
    private float aimTargetHeight = 1.5f;
    [SerializeField]
    private float aimCameraHeight = 0.25f;
    [SerializeField]
    private float aimMinPitch = -50f;
    [SerializeField]
    private float aimMaxPitch = 55f;
    [SerializeField]
    private float aimTransitionSpeed = 8f;
    [Header("鼠标控制")]
    [SerializeField]
    private float mouseSensitivity = 3f;
    [SerializeField]
    private float minPitch = -30f;
    [SerializeField]
    private float maxPitch = 60f;
    [Header("跟随平滑")]
    [SerializeField]
    private float positionSmoothTime = 0.08f;
    [SerializeField]
    private float rotationSmoothTime = 0.05f;
    [Header("摄像机碰撞")]
    [SerializeField]
    private LayerMask collisionLayers = ~0;
    [SerializeField]
    private float collisionRadius = 0.2f;
    [SerializeField]
    private float collisionOffset = 0.1f;
    [Header("绝地求生 - 后坐力反馈模型")]
    [SerializeField]
    private float recoilSnappiness = 15f;

    // 枪口上跳的爆发力速度（越大越干脆）
    [SerializeField]
    private float kickBackSmoothTime = 0.05f;

    // 镜头向后撞击的回弹速度（弹簧感）
    [Header("鼠标")]
    [SerializeField]
    private bool lockCursor = true;
    private float yaw;
    private float pitch;
    private float currentDistance;
    private float currentSideOffset;
    private float currentTargetHeight;
    private float currentCameraHeight;
    private Vector3 positionVelocity;
    private Vector3 currentCameraPosition;
    private PlayerController playerController;

    public Quaternion PlanarRotation => Quaternion.Euler(0f, yaw, 0f);

    private float CameraDelta => inputSource != null && inputSource.SkillTargeting ? Time.unscaledDeltaTime : Time.deltaTime;

    public void BindPlayer(Transform avatar, PlayerInputRouter source)
    {
        target = avatar;
        inputSource = source;
        playerController = avatar.GetComponent<PlayerController>();
    }

    // --- 真实后坐力状态 ---
    private float recoilPitchVelocity;

    // 动态上跳速度
    private float recoilYawVelocity;

    // 动态左右跳速度
    private float kickOffset;

    // 镜头向后砸的位移
    private float kickVelocity;

    // 镜头向后砸的速度引用
    private float impactRemaining;
    private Quaternion impactRotation = Quaternion.identity;

    public void ApplyImpact() => impactRemaining = 0.18f;

    public void CancelImpact() => impactRemaining = 0f;

    private void Start()
    {
        if (target == null) return;
        yaw = target.eulerAngles.y;
        pitch = 15f;
        currentDistance = distance;
        currentSideOffset = sideOffset;
        currentTargetHeight = targetHeight;
        currentCameraHeight = cameraHeight;
        currentCameraPosition = transform.position;
        playerController = target.GetComponent<PlayerController>();
        collisionLayers &= ~LayerMask.GetMask("Player");
        if (lockCursor && inputSource == null)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void Update()
    {
        if (target == null || Time.deltaTime <= 0f || (inputSource != null && !inputSource.GameplayEnabled)) return;
        HandleMouseInput();
    }

    private void LateUpdate()
    {
        if (target == null || Time.deltaTime <= 0f) return;
        FollowTarget();
    }

    // 【新增】：工业级后坐力触发接口
    public void ApplyRecoil(float upRecoil, float sideRecoil, float kickBackForce)
    {
        // 赋予枪口向上和左右的初速度，而不是瞬间僵硬地改变角度
        recoilPitchVelocity -= upRecoil;
        recoilYawVelocity += Random.Range(-sideRecoil, sideRecoil);
        // 赋予镜头向后猛砸的力（模拟后坐力撞击肩膀）
        kickVelocity += kickBackForce;
    }

    private void HandleMouseInput()
    {
        float deltaTime = CameraDelta;
        bool mouseAllowed = inputSource == null || (!inputSource.UsesTouch && Cursor.lockState == CursorLockMode.Locked);
        float mouseX = mouseAllowed ? Input.GetAxis("Mouse X") : 0f;
        float mouseY = mouseAllowed ? Input.GetAxis("Mouse Y") : 0f;
        bool isAiming = playerController != null && playerController.IsAiming;
        float aimedSensitivity = inputSource != null ? inputSource.AimSensitivity : 1f;
        bool invert = inputSource != null && inputSource.InvertLookY;
        Vector2 look = BeachLookSettings.Scale(
            new Vector2(mouseX, mouseY) * mouseSensitivity,
            inputSource != null ? inputSource.MouseSensitivity : 1f,
            aimedSensitivity,
            isAiming,
            invert
        );
        if (inputSource != null)
        {
            look += BeachLookSettings.Scale(inputSource.LookDegrees, inputSource.TouchSensitivity, aimedSensitivity, isAiming, invert);
        }

        yaw += look.x;
        pitch -= look.y;
        // 【核心打击感】：将后坐力速度平滑地注入真实的视角中
        // 这会让准星真实地“飘高”，玩家必须手动下拉鼠标来压枪
        pitch += recoilPitchVelocity * deltaTime * recoilSnappiness;
        yaw += recoilYawVelocity * deltaTime * recoilSnappiness;
        // 后坐力势能快速衰减，形成爆发后的顿挫感
        recoilPitchVelocity = Mathf.Lerp(recoilPitchVelocity, 0f, deltaTime * recoilSnappiness);
        recoilYawVelocity = Mathf.Lerp(recoilYawVelocity, 0f, deltaTime * recoilSnappiness);
        pitch = Mathf.Clamp(pitch, isAiming ? aimMinPitch : minPitch, isAiming ? aimMaxPitch : maxPitch);
    }

    private void FollowTarget()
    {
        float deltaTime = CameraDelta;
        bool isAiming = playerController != null && playerController.IsAiming;
        float transitionT = 1f - Mathf.Exp(-aimTransitionSpeed * deltaTime);
        currentDistance = Mathf.Lerp(currentDistance, isAiming ? aimDistance : distance, transitionT);
        currentSideOffset = Mathf.Lerp(currentSideOffset, isAiming ? aimSideOffset : sideOffset, transitionT);
        currentTargetHeight = Mathf.Lerp(currentTargetHeight, isAiming ? aimTargetHeight : targetHeight, transitionT);
        currentCameraHeight = Mathf.Lerp(currentCameraHeight, isAiming ? aimCameraHeight : cameraHeight, transitionT);
        Vector3 targetPosition = target.position + Vector3.up * currentTargetHeight;
        Quaternion cameraRotation = Quaternion.Euler(pitch, yaw, 0f);
        float safeDistance = Mathf.Clamp(currentDistance, minDistance, maxDistance);
        float safeSideOffset = Mathf.Clamp(currentSideOffset, -safeDistance + 0.01f, safeDistance - 0.01f);
        float backwardDistance = Mathf.Sqrt(safeDistance * safeDistance - safeSideOffset * safeSideOffset);
        Vector3 backwardOffset = cameraRotation * Vector3.back * backwardDistance;
        Vector3 shoulderOffset = cameraRotation * Vector3.right * safeSideOffset;
        Vector3 heightOffset = Vector3.up * currentCameraHeight;
        Vector3 desiredCameraPosition = targetPosition + backwardOffset + shoulderOffset + heightOffset;
        desiredCameraPosition = CheckCameraCollision(targetPosition, desiredCameraPosition);
        currentCameraPosition = Vector3.SmoothDamp(
            currentCameraPosition,
            desiredCameraPosition,
            ref positionVelocity,
            positionSmoothTime,
            Mathf.Infinity,
            deltaTime
        );
        // 【核心打击感】：摄像机向后的弹簧缓冲反馈（模拟枪托撞击肩膀再恢复的过程）
        kickOffset = Mathf.SmoothDamp(kickOffset, 0f, ref kickVelocity, kickBackSmoothTime, Mathf.Infinity, deltaTime);
        Vector3 kickPositionOffset = cameraRotation * Vector3.back * kickOffset;
        // 将后撞位移叠加到摄像机最终位置上
        float impact = impactRemaining > 0f ? Mathf.Sin((0.18f - impactRemaining) * 95f) * (impactRemaining / 0.18f) : 0f;
        impactRemaining = Mathf.Max(0f, impactRemaining - deltaTime);
        transform.position = currentCameraPosition + kickPositionOffset + cameraRotation * new Vector3(impact * 0.045f, impact * 0.025f, 0f);
        Quaternion baseRotation = Quaternion.Slerp(
            transform.rotation * Quaternion.Inverse(impactRotation),
            cameraRotation,
            1f - Mathf.Exp(-deltaTime / Mathf.Max(0.001f, rotationSmoothTime))
        );
        impactRotation = Quaternion.Euler(0f, 0f, impact * 1.2f);
        transform.rotation = baseRotation * impactRotation;
    }

    private Vector3 CheckCameraCollision(Vector3 targetPosition, Vector3 desiredPosition)
    {
        Vector3 direction = desiredPosition - targetPosition;
        float targetDistance = direction.magnitude;
        if (targetDistance <= 0.001f) return desiredPosition;
        direction.Normalize();
        if (Physics.SphereCast(
            targetPosition,
            collisionRadius,
            direction,
            out RaycastHit hit,
            targetDistance,
            collisionLayers,
            QueryTriggerInteraction.Ignore
        ))
        {
            float safeDistance = Mathf.Clamp(hit.distance - collisionOffset, minDistance, maxDistance);
            return targetPosition + direction * safeDistance;
        }

        return desiredPosition;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!lockCursor || inputSource != null) return;
        if (hasFocus)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void OnDisable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void ResetForRun()
    {
        if (target == null) return;
        yaw = target.eulerAngles.y;
        pitch = 15f;
        recoilPitchVelocity = recoilYawVelocity = kickOffset = kickVelocity = 0f;
        impactRemaining = 0f;
        impactRotation = Quaternion.identity;
        positionVelocity = Vector3.zero;
        currentDistance = distance;
        currentSideOffset = sideOffset;
        currentTargetHeight = targetHeight;
        currentCameraHeight = cameraHeight;
        currentCameraPosition = target.position + Vector3.up * (targetHeight + cameraHeight) + Quaternion.Euler(pitch, yaw, 0f) * (Vector3.back * distance + Vector3.right * sideOffset);
        transform.SetPositionAndRotation(currentCameraPosition, Quaternion.Euler(pitch, yaw, 0f));
    }
}
