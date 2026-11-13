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
    [Header("后坐力回弹")]
    [SerializeField]
    private float recoilSnappiness = 15f;

    [SerializeField]
    private float kickBackSmoothTime = 0.05f;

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

    private BeachRecoilSpring recoil;
    private BeachRecoilSpring kick;
    private Quaternion recoilRotation = Quaternion.identity;
    private float impactRemaining;
    private float hitPulseRemaining;
    private float hitPulseStrength;
    private float nextHitPulse;
    private Quaternion impactRotation = Quaternion.identity;

    public void ApplyImpact() => impactRemaining = 0.18f;

    public void CancelImpact()
    {
        impactRemaining = hitPulseRemaining = 0f;
    }

    public void ApplyHitPulse(float direction, float strength)
    {
        if (Time.time < nextHitPulse || impactRemaining > 0f) return;
        nextHitPulse = Time.time + 0.16f;
        hitPulseRemaining = 0.105f;
        hitPulseStrength = Mathf.Sign(direction) * Mathf.Clamp01(strength) * 0.35f;
    }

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

    public void ApplyRecoil(float upRecoil, float sideRecoil, float kickBackForce)
    {
        recoil.Kick(new Vector3(upRecoil, Random.Range(-sideRecoil, sideRecoil), 0f), BeachRecoil.CameraLimit);
        kick.Kick(new Vector3(0f, 0f, kickBackForce), BeachRecoil.CameraLimit);
    }

    public void ResetRecoil()
    {
        recoil.Reset();
        kick.Reset();
    }

    private void HandleMouseInput()
    {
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
        recoil.Step(deltaTime, recoilSnappiness);
        kick.Step(deltaTime, 1f / Mathf.Max(0.01f, kickBackSmoothTime));
        Vector3 kickPositionOffset = cameraRotation * Vector3.back * kick.Offset.z;
        float impact = impactRemaining > 0f ? Mathf.Sin((0.18f - impactRemaining) * 95f) * (impactRemaining / 0.18f) : 0f;
        impactRemaining = Mathf.Max(0f, impactRemaining - deltaTime);
        hitPulseRemaining = Mathf.Max(0f, hitPulseRemaining - deltaTime);
        float hitPhase = hitPulseRemaining / 0.105f;
        float hitPulse = Mathf.Sin((1f - hitPhase) * Mathf.PI * 2f) * hitPhase * hitPulseStrength;
        // Recheck the final offset too: recoil must not push a collision-safe camera through a wall.
        transform.position = CheckCameraCollision(targetPosition, currentCameraPosition + kickPositionOffset + cameraRotation * new Vector3(impact * 0.025f, impact * 0.015f, 0f));
        Quaternion baseRotation = Quaternion.Slerp(
            transform.rotation * Quaternion.Inverse(impactRotation) * Quaternion.Inverse(recoilRotation),
            cameraRotation,
            1f - Mathf.Exp(-deltaTime / Mathf.Max(0.001f, rotationSmoothTime))
        );
        float recoilPitch = Mathf.Clamp(pitch - recoil.Offset.x, isAiming ? aimMinPitch : minPitch, isAiming ? aimMaxPitch : maxPitch) - pitch;
        recoilRotation = Quaternion.Euler(recoilPitch, recoil.Offset.y, 0f);
        impactRotation = Quaternion.Euler(0f, 0f, impact * 0.65f + (isAiming ? hitPulse * 0.5f : hitPulse));
        transform.rotation = baseRotation * recoilRotation * impactRotation;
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
            float safeDistance = Mathf.Clamp(hit.distance - collisionOffset, 0f, maxDistance);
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
        ResetRecoil();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void ResetForRun()
    {
        ResetRecoil();
        recoilRotation = Quaternion.identity;
        if (target == null) return;
        yaw = target.eulerAngles.y;
        pitch = 15f;
        CancelImpact();
        nextHitPulse = 0f;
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
