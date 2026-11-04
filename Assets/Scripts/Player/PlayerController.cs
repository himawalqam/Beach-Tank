using UnityEngine;

[RequireComponent(typeof(CharacterController), typeof(PlayerCombat), typeof(Health))]
public class PlayerController : MonoBehaviour
{
    [Header("移动")]
    [SerializeField]
    private float walkSpeed = 2f;
    [SerializeField]
    private float runSpeed = 5f;
    [SerializeField]
    private float rotationSpeed = 15f;
    [SerializeField, Min(1f)]
    private float acceleration = 16f;
    [SerializeField, Min(1f)]
    private float deceleration = 22f;
    [SerializeField, Range(0f, 1f)]
    private float airControl = 0.35f;
    [SerializeField, Min(0f)]
    private float groundProbeDistance = 0.22f;
    [SerializeField, Min(0f)]
    private float groundedStepOffset = 0.18f;
    [Header("跳跃")]
    [SerializeField]
    private float jumpHeight = 1.2f;
    [SerializeField]
    private float gravity = -20f;
    [SerializeField]
    private float groundedVerticalVelocity = -2f;
    [Header("输入")]
    [SerializeField]
    private PlayerInputRouter inputSource;
    [SerializeField]
    private KeyCode runKey = KeyCode.LeftShift;
    [SerializeField]
    private KeyCode jumpKey = KeyCode.Space;
    [SerializeField]
    private KeyCode duckKey = KeyCode.LeftControl;
    [SerializeField]
    private KeyCode aimKey = KeyCode.Mouse1;
    private CharacterController controller;
    private PlayerAnimation playerAnimation;
    private PlayerCombat playerCombat;
    private Health health;
    private Camera mainCamera;
    private CameraFollow cameraFollow;
    private Vector3 planarVelocity;
    private Vector3 groundNormal = Vector3.up;
    private float yawVelocity;
    private readonly RaycastHit[] groundHits = new RaycastHit[16];
    private float verticalVelocity;
    private Vector3 moveDirection;
    private bool isAiming;
    private bool isDucking;
    private bool isJumping;
    private bool jumpConsumed;
    private bool isRunning;
    private bool isDead;
    private float runSpeedMultiplier = 1f;
    private float characterMovement = 1f;
    private float loadoutJump = 1f;
    private float loadoutRun = 1f;

    public bool IsGrounded => movementState == MovementState.Grounded;

    public float EffectiveJumpHeight => jumpHeight * loadoutJump;

    public void SetLoadoutMovement(float jump, float run)
    {
        loadoutJump = Mathf.Clamp(jump, 0.7f, 1.1f);
        loadoutRun = Mathf.Clamp(run, 0.92f, 1.08f);
    }

    public bool ApplyAerialRecoil(Vector3 direction)
    {
        if (!IsAirborne || IsStaggered || health == null || health.IsDead) return false;
        direction.y = 0f;
        chargeImpulse = direction.normalized * 4f;
        chargeImpulseRemaining = ChargeImpulseDuration;
        return true;
    }

    public void SetCharacterMovement(float multiplier) => characterMovement = Mathf.Clamp(multiplier, 0.75f, 1.3f);

    private float dashRemaining;
    private Vector3 dashDirection;
    private Vector3 chargeImpulse;
    private float chargeImpulseRemaining;
    private const float ChargeImpulseDuration = 0.22f;

    public bool IsStaggered => playerAnimation != null && playerAnimation.IsGettingHit;

    public bool ApplyChargeImpact(Vector3 direction)
    {
        direction.y = 0f;
        if (isDead || health == null || health.IsDead || health.CurrentHealth <= 0f || controller == null || !controller.enabled || direction.sqrMagnitude < 0.001f || float.IsNaN(direction.sqrMagnitude) || float.IsInfinity(direction.sqrMagnitude))
        {
            return false;
        }

        chargeImpulse = direction.normalized * 9f;
        chargeImpulseRemaining = ChargeImpulseDuration;
        dashRemaining = 0f;
        planarVelocity = Vector3.zero;
        playerCombat.CancelActions();
        if (playerAnimation != null)
        {
            playerAnimation.PlayGetHit();
        }

        if (cameraFollow != null)
        {
            cameraFollow.ApplyImpact();
        }

        return true;
    }

    public bool BeginDash(float duration = 0.25f)
    {
        if (isDead || IsStaggered || !controller.enabled || inputSource == null || !inputSource.GameplayEnabled || dashRemaining > 0f)
        {
            return false;
        }

        dashDirection = moveDirection.sqrMagnitude > 0.01f ? moveDirection.normalized : transform.forward;
        dashRemaining = Mathf.Max(0f, duration);
        health.Protect(duration + 0.15f);
        return dashRemaining > 0f;
    }

    public bool IsAiming => isAiming;

    public float PlanarSpeed => planarVelocity.magnitude;

    public bool IsAirborne => movementState != MovementState.Grounded;

    public bool IsStandingIdle => !IsAirborne && !isDucking && planarVelocity.sqrMagnitude <= 0.01f;

    public void BindInput(PlayerInputRouter source) => inputSource = source;

    private BeachAudio soundscape;
    private float nextStep;
    private bool alternateStep;

    public void BindAudio(BeachAudio source) => soundscape = source;

    private MovementState movementState = MovementState.Falling;

    private enum MovementState
    {
        Grounded,
        Jumping,
        Falling
    }

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        playerAnimation = GetComponent<PlayerAnimation>();
        playerCombat = GetComponent<PlayerCombat>();
        health = GetComponent<Health>();
        controller.stepOffset = 0f;
        controller.minMoveDistance = 0f;
        GetComponent<Animator>().applyRootMotion = false;
    }

    private void Start()
    {
        mainCamera = Camera.main;
        if (mainCamera != null)
        {
            cameraFollow = mainCamera.GetComponent<CameraFollow>();
        }

        health.OnDeath += HandleDeath;
        health.OnTakeDamageEvent += HurtSound;
    }

    private void OnDestroy()
    {
        if (health != null)
        {
            health.OnDeath -= HandleDeath;
        }

        if (health != null)
        {
            health.OnTakeDamageEvent -= HurtSound;
        }
    }

    private void HurtSound(float damage)
    {
        if (soundscape != null)
        {
            soundscape.Play(BeachAudioCue.PlayerHurt);
        }
    }

    private void HandleDeath()
    {
        isDead = true;
        chargeImpulseRemaining = 0f;
        if (cameraFollow != null)
        {
            cameraFollow.CancelImpact();
        }

        playerAnimation.PlayForce("Die", 0);
        controller.enabled = false;
    }

    private void Update()
    {
        if (isDead || !controller.enabled || Time.deltaTime <= 0f || (inputSource != null && !inputSource.GameplayEnabled)) return;
        CalculateMovement();
        HandleRotation();
        ProbeGround();
        CalculateGravityAndJump(!IsStaggered && (inputSource != null ? inputSource.JumpPressed : Input.GetKeyDown(jumpKey)));
        controller.stepOffset = movementState == MovementState.Grounded ? groundedStepOffset : 0f;
        float currentSpeed = (isRunning ? runSpeed * loadoutRun : walkSpeed) * runSpeedMultiplier * characterMovement;
        if (playerCombat != null) currentSpeed *= playerCombat.ChargeMovementFactor;
        float response = moveDirection.sqrMagnitude > 0.001f ? acceleration : deceleration;
        if (movementState != MovementState.Grounded)
        {
            response *= airControl;
        }

        planarVelocity = PlayerMovementMath.Accelerate(planarVelocity, moveDirection * currentSpeed, response, Time.deltaTime);
        Vector3 displacementVelocity = movementState == MovementState.Grounded ? PlayerMovementMath.AlongGround(planarVelocity, groundNormal) : planarVelocity;
        if (dashRemaining > 0f)
        {
            // Integrate the part of this frame occupied by the dash, even at very low frame rates.
            float dashFraction = Mathf.Min(dashRemaining, Time.deltaTime) / Time.deltaTime;
            displacementVelocity = Vector3.Lerp(displacementVelocity, dashDirection * 16f, dashFraction);
            dashRemaining = Mathf.Max(0f, dashRemaining - Time.deltaTime);
        }

        MoveCharacter(displacementVelocity);
        if (soundscape != null && movementState == MovementState.Grounded && dashRemaining <= 0f && controller.velocity.sqrMagnitude > 1f && Time.time >= nextStep)
        {
            nextStep = Time.time + (isRunning ? 0.28f : 0.42f);
            alternateStep = !alternateStep;
            soundscape.Play(alternateStep ? BeachAudioCue.Step0 : BeachAudioCue.Step1);
        }

        UpdateAnimation();
    }

    private void MoveCharacter(Vector3 horizontalMovement)
    {
        horizontalMovement.y += verticalVelocity;
        CollisionFlags collisionFlags = controller.Move(horizontalMovement * Time.deltaTime + ConsumeChargeImpulse(Time.deltaTime));
        UpdateMovementState(collisionFlags);
    }

    private Vector3 ConsumeChargeImpulse(float deltaTime)
    {
        if (deltaTime <= 0f || chargeImpulseRemaining <= 0f) return Vector3.zero;
        float step = Mathf.Min(deltaTime, chargeImpulseRemaining);
        float next = chargeImpulseRemaining - step;
        Vector3 displacement = chargeImpulse * ((chargeImpulseRemaining + next) * 0.5f / ChargeImpulseDuration) * step;
        chargeImpulseRemaining = next;
        return displacement;
    }

    private void OnDisable()
    {
        chargeImpulse = Vector3.zero;
        chargeImpulseRemaining = 0f;
        if (cameraFollow != null)
        {
            cameraFollow.CancelImpact();
        }
    }

    private void CalculateMovement()
    {
        if (IsStaggered)
        {
            moveDirection = Vector3.zero;
            isAiming = isDucking = isRunning = false;
            return;
        }

        isDucking = inputSource != null ? inputSource.Crouch : Input.GetKey(duckKey);
        isAiming = inputSource != null ? inputSource.Aim : Input.GetKey(aimKey);
        if (isDucking)
        {
            moveDirection = Vector3.zero;
            isRunning = false;
            return;
        }

        float horizontal = inputSource != null ? inputSource.Move.x : Input.GetAxisRaw("Horizontal");
        float vertical = inputSource != null ? inputSource.Move.y : Input.GetAxisRaw("Vertical");
        if (mainCamera != null)
        {
            Quaternion basis = cameraFollow != null ? cameraFollow.PlanarRotation : Quaternion.Euler(0f, mainCamera.transform.eulerAngles.y, 0f);
            moveDirection = PlayerMovementMath.CameraRelative(new Vector2(horizontal, vertical), basis);
        }
        else
        {
            moveDirection = PlayerMovementMath.CameraRelative(new Vector2(horizontal, vertical), transform.rotation);
        }

        bool isShooting = playerCombat != null && playerCombat.IsShooting;
        isRunning = (inputSource != null ? inputSource.Run : Input.GetKey(runKey)) && moveDirection.sqrMagnitude > 0.01f && !isDucking && !isAiming && !isShooting;
        // 【核心修复】：如果正在换弹，强制打断奔跑，降级为走路状态
        if (playerCombat != null && playerCombat.IsReloading)
        {
            isRunning = false;
        }
    }

    private void HandleRotation()
    {
        if (mainCamera == null) return;
        // 【PUBG核心逻辑 1】：瞄准或开火时，身体必须强行对齐摄像机的正前方
        bool shouldFaceCamera = isAiming || (playerCombat != null && playerCombat.IsFiringAction);
        if (isDucking && !shouldFaceCamera) return;
        Vector3 lookDirection = shouldFaceCamera ? (cameraFollow != null ? cameraFollow.PlanarRotation * Vector3.forward : mainCamera.transform.forward) : moveDirection;
        lookDirection.y = 0;
        if (lookDirection.sqrMagnitude > 0.01f)
        {
            float targetYaw = Mathf.Atan2(lookDirection.x, lookDirection.z) * Mathf.Rad2Deg;
            float turnTime = 1f / Mathf.Max(1f, rotationSpeed * (shouldFaceCamera ? 2f : 1f));
            float yaw = Mathf.SmoothDampAngle(transform.eulerAngles.y, targetYaw, ref yawVelocity, turnTime, Mathf.Infinity, Time.deltaTime);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }
    }

    private void ProbeGround()
    {
        groundNormal = Vector3.up;
        if (verticalVelocity > 0f) return;
        Bounds bounds = controller.bounds;
        float radius = controller.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.z) * 0.9f;
        Vector3 origin = new Vector3(bounds.center.x, bounds.min.y + radius + 0.1f, bounds.center.z);
        int count = Physics.SphereCastNonAlloc(
            origin,
            radius,
            Vector3.down,
            groundHits,
            groundProbeDistance + 0.1f,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore
        );
        float nearest = float.PositiveInfinity;
        bool supported = false;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = groundHits[i];
            if (hit.collider == null || hit.collider.transform.IsChildOf(transform) || Vector3.Angle(hit.normal, Vector3.up) > controller.slopeLimit || hit.distance >= nearest)
            {
                continue;
            }

            nearest = hit.distance;
            groundNormal = hit.normal;
            supported = true;
        }

        if (supported || controller.isGrounded)
        {
            movementState = MovementState.Grounded;
            jumpConsumed = false;
            isJumping = false;
        }
    }

    private void CalculateGravityAndJump(bool jumpPressed)
    {
        if (jumpPressed)
        {
            TryStartJump();
        }

        if (movementState == MovementState.Grounded)
        {
            verticalVelocity = groundedVerticalVelocity;
        }
        else
        {
            verticalVelocity += gravity * Time.deltaTime;
        }

        if (movementState == MovementState.Jumping && verticalVelocity <= 0f)
        {
            SetMovementState(MovementState.Falling, "Reached jump apex");
        }
    }

    private void TryStartJump()
    {
        if (movementState != MovementState.Grounded || jumpConsumed)
        {
            return;
        }

        jumpConsumed = true;
        isJumping = true;
        verticalVelocity = Mathf.Sqrt(EffectiveJumpHeight * -2f * gravity);
        SetMovementState(MovementState.Jumping, "Jump key pressed");
        playerAnimation.PlayMovement(PlayerMovementAnimation.Jump, true);
        if (soundscape != null)
        {
            soundscape.Play(BeachAudioCue.Jump);
        }
    }

    private void UpdateMovementState(CollisionFlags collisionFlags)
    {
        if ((collisionFlags & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
        {
            verticalVelocity = 0f;
            SetMovementState(MovementState.Falling, "Ceiling collision");
        }

        if ((collisionFlags & CollisionFlags.Below) != 0 && verticalVelocity <= 0f)
        {
            if (movementState != MovementState.Grounded && verticalVelocity < -4f && soundscape != null)
            {
                soundscape.Play(BeachAudioCue.Landing);
            }

            verticalVelocity = groundedVerticalVelocity;
            jumpConsumed = false;
            isJumping = false;
            SetMovementState(MovementState.Grounded, "CollisionFlags.Below");
            return;
        }

        if (movementState == MovementState.Grounded)
        {
            SetMovementState(MovementState.Falling, "No lower collision");
        }
    }

    private void SetMovementState(MovementState nextState, string reason)
    {
        if (movementState == nextState) return;
        movementState = nextState;
    }

    private void UpdateAnimation()
    {
        if (isDead) return;
        // Uneven ground can briefly lose contact; only an accepted jump owns airborne animations.
        if (isJumping && movementState != MovementState.Grounded)
        {
            playerAnimation.PlayMovement(movementState == MovementState.Jumping ? PlayerMovementAnimation.Jump : PlayerMovementAnimation.Fall);
            return;
        }

        if (isDucking)
        {
            playerAnimation.PlayMovement(PlayerMovementAnimation.Crouch);
            return;
        }

        bool isMoving = planarVelocity.sqrMagnitude > 0.01f;
        if (isMoving)
        {
            if (isRunning)
            {
                playerAnimation.PlayMovement(PlayerMovementAnimation.Run);
                return;
            }

            Vector3 localDirection = transform.InverseTransformDirection(planarVelocity / Mathf.Max(0.1f, walkSpeed));
            playerAnimation.PlayLocomotion(Vector2.ClampMagnitude(new Vector2(localDirection.x, localDirection.z), 1f));
            return;
        }

        playerAnimation.PlayMovement(PlayerMovementAnimation.Idle);
    }

    public void SetRunMovementBonus(int level) => runSpeedMultiplier = 1f + Mathf.Clamp(level, 0, 2) * 0.12f;

    public void ResetForRun(Vector3 position, Quaternion rotation)
    {
        controller.enabled = false;
        transform.SetPositionAndRotation(position, rotation);
        controller.enabled = true;
        isDead = isAiming = isDucking = isJumping = jumpConsumed = isRunning = false;
        planarVelocity = moveDirection = Vector3.zero;
        verticalVelocity = yawVelocity = 0f;
        groundNormal = Vector3.up;
        movementState = MovementState.Falling;
        runSpeedMultiplier = 1f;
        dashRemaining = 0f;
        chargeImpulse = Vector3.zero;
        chargeImpulseRemaining = 0f;
        if (playerAnimation != null)
        {
            playerAnimation.ResetForRun();
        }
    }
}
