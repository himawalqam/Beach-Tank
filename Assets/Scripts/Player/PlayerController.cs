using UnityEngine;

[RequireComponent(typeof(CharacterController), typeof(PlayerCombat), typeof(Health))]
public class PlayerController : MonoBehaviour
{
    [Header("移动")]
    [SerializeField] private float walkSpeed = 2f;
    [SerializeField] private float runSpeed = 5f;
    [SerializeField] private float rotationSpeed = 15f;

    [Header("跳跃")]
    [SerializeField] private float jumpHeight = 1.2f;
    [SerializeField] private float gravity = -20f;
    [SerializeField] private float groundedVerticalVelocity = -2f;

    [Header("状态")]
    [SerializeField] private bool logMovementStateTransitions = true;
    [SerializeField] private bool logJumpDiagnostics = true;
    [SerializeField] private float unexpectedRiseLogThreshold = 0.003f;

    [Header("输入")]
    [SerializeField] private KeyCode runKey = KeyCode.LeftShift;
    [SerializeField] private KeyCode jumpKey = KeyCode.Space;
    [SerializeField] private KeyCode duckKey = KeyCode.LeftControl;
    [SerializeField] private KeyCode aimKey = KeyCode.Mouse1;

    private CharacterController controller;
    private PlayerAnimation playerAnimation;
    private PlayerCombat playerCombat;
    private Health health;
    private Camera mainCamera;

    private float verticalVelocity;
    private Vector3 moveDirection;
    private Vector3 frameStartPosition;
    private Vector3 positionAfterControllerMove;
    private float controllerMoveDeltaY;
    private CollisionFlags lastCollisionFlags;

    private bool isAiming;
    private bool isDucking;
    private bool isJumping;
    private bool jumpConsumed;
    private bool jumpPressedThisFrame;
    private bool jumpHeldThisFrame;
    private bool isRunning;
    private bool isDead;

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
    }

    private void Start()
    {
        mainCamera = Camera.main;
        health.OnDeath += HandleDeath;
    }

    private void OnDestroy()
    {
        if (health != null) health.OnDeath -= HandleDeath;
    }

    private void HandleDeath()
    {
        isDead = true;
        playerAnimation.PlayForce("Die", 0);
        controller.enabled = false;
    }

    private void Update()
    {
        if (isDead) return;

        frameStartPosition = transform.position;
        jumpPressedThisFrame = Input.GetKeyDown(jumpKey);
        jumpHeldThisFrame = Input.GetKey(jumpKey);
        if (jumpPressedThisFrame) LogJumpDiagnostic("SPACE_DOWN", "Space key was detected this frame");

        CalculateMovement();
        HandleRotation();
        CalculateGravityAndJump(jumpPressedThisFrame);
        controller.stepOffset = 0f;

        float currentSpeed = isRunning ? runSpeed : walkSpeed;
        MoveCharacter(moveDirection * currentSpeed);

        UpdateAnimation();
    }

    private void MoveCharacter(Vector3 horizontalMovement)
    {
        Vector3 positionBeforeMove = transform.position;
        float requestedDeltaY = verticalVelocity * Time.deltaTime;
        horizontalMovement.y = verticalVelocity;
        CollisionFlags collisionFlags = controller.Move(horizontalMovement * Time.deltaTime);
        positionAfterControllerMove = transform.position;
        controllerMoveDeltaY = positionAfterControllerMove.y - positionBeforeMove.y;

        CollisionFlags previousCollisionFlags = lastCollisionFlags;
        lastCollisionFlags = collisionFlags;
        if (collisionFlags != previousCollisionFlags)
            LogJumpDiagnostic("COLLISION_FLAGS_CHANGED", $"previous={previousCollisionFlags}, current={collisionFlags}");

        if (controllerMoveDeltaY > unexpectedRiseLogThreshold && !jumpPressedThisFrame && !isJumping)
            LogJumpDiagnostic("UPWARD_WITHOUT_SPACE", $"requestedDeltaY={requestedDeltaY:F4}, actualDeltaY={controllerMoveDeltaY:F4}, horizontalSpeed={new Vector2(horizontalMovement.x, horizontalMovement.z).magnitude:F3}, flags={collisionFlags}");
        else if (jumpPressedThisFrame)
            LogJumpDiagnostic("MOVE_AFTER_SPACE", $"requestedDeltaY={requestedDeltaY:F4}, actualDeltaY={controllerMoveDeltaY:F4}, flags={collisionFlags}");
        else if (isJumping && Time.frameCount % 10 == 0)
            LogJumpDiagnostic("JUMP_FLIGHT_SAMPLE", $"requestedDeltaY={requestedDeltaY:F4}, actualDeltaY={controllerMoveDeltaY:F4}, flags={collisionFlags}");

        UpdateMovementState(collisionFlags);
    }

    private void CalculateMovement()
    {
        isDucking = Input.GetKey(duckKey);
        isAiming = Input.GetKey(aimKey);

        if (isDucking)
        {
            moveDirection = Vector3.zero;
            isRunning = false;
            return;
        }

        float horizontal = Input.GetAxisRaw("Horizontal");
        float vertical = Input.GetAxisRaw("Vertical");

        if (mainCamera != null)
        {
            Vector3 camForward = mainCamera.transform.forward;
            camForward.y = 0;
            camForward.Normalize();

            Vector3 camRight = mainCamera.transform.right;
            camRight.y = 0;
            camRight.Normalize();

            Vector3 inputDirection = camForward * vertical + camRight * horizontal;
            if (inputDirection.sqrMagnitude > 1f) inputDirection.Normalize();

            moveDirection = inputDirection;
        }

        isRunning = Input.GetKey(runKey) && moveDirection.sqrMagnitude > 0.01f && !isDucking && !isAiming;

        // 【核心修复】：如果正在换弹，强制打断奔跑，降级为走路状态
        if (playerCombat != null && playerCombat.IsReloading)
        {
            isRunning = false;
        }
    }

    private void HandleRotation()
    {
        if (isDucking || mainCamera == null) return;

        // 【PUBG核心逻辑 1】：瞄准或开火时，身体必须强行对齐摄像机的正前方
        bool shouldFaceCamera = isAiming || (playerCombat != null && playerCombat.IsShooting);

        Vector3 lookDirection = shouldFaceCamera ? mainCamera.transform.forward : moveDirection;
        lookDirection.y = 0;

        if (lookDirection.sqrMagnitude > 0.01f)
        {
            Quaternion targetRot = Quaternion.LookRotation(lookDirection);
            // 开火时，转身速度翻倍，保证准星跟手
            float currentRotSpeed = shouldFaceCamera ? rotationSpeed * 3f : rotationSpeed;
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, currentRotSpeed * Time.deltaTime);
        }
    }
    private void LateUpdate()
    {
        if (isDead || !logJumpDiagnostics) return;

        float externalDeltaY = transform.position.y - positionAfterControllerMove.y;
        if (Mathf.Abs(externalDeltaY) > unexpectedRiseLogThreshold)
            LogJumpDiagnostic("Y_CHANGED_AFTER_CONTROLLER_MOVE", $"externalDeltaY={externalDeltaY:F4}, controllerDeltaY={controllerMoveDeltaY:F4}");

        float frameDeltaY = transform.position.y - frameStartPosition.y;
        if (isRunning && Time.frameCount % 30 == 0)
            LogJumpDiagnostic("RUN_SAMPLE", $"frameDeltaY={frameDeltaY:F4}, controllerDeltaY={controllerMoveDeltaY:F4}, spaceDown={jumpPressedThisFrame}, spaceHeld={jumpHeldThisFrame}");
    }

    private void CalculateGravityAndJump(bool jumpPressed)
    {
        if (jumpPressed) TryStartJump();

        if (movementState == MovementState.Grounded)
            verticalVelocity = groundedVerticalVelocity;
        else
            verticalVelocity += gravity * Time.deltaTime;

        if (movementState == MovementState.Jumping && verticalVelocity <= 0f) SetMovementState(MovementState.Falling, "Reached jump apex");
    }

    private void TryStartJump()
    {
        if (movementState != MovementState.Grounded || jumpConsumed)
        {
            LogJumpDiagnostic("JUMP_REJECTED", $"state={movementState}, consumed={jumpConsumed}");
            return;
        }

        jumpConsumed = true;
        isJumping = true;
        verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
        LogJumpDiagnostic("JUMP_ACCEPTED", $"launchVelocity={verticalVelocity:F3}");
        SetMovementState(MovementState.Jumping, "Jump key pressed");
        LogJumpDiagnostic("JUMP_ANIMATION_REQUEST", "animation=Jump, layer=0");
        playerAnimation.PlayForce("Jump", 0);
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
            verticalVelocity = groundedVerticalVelocity;
            jumpConsumed = false;
            isJumping = false;
            SetMovementState(MovementState.Grounded, "CollisionFlags.Below");
            return;
        }

        if (movementState == MovementState.Grounded) SetMovementState(MovementState.Falling, "No lower collision");
    }

    private void SetMovementState(MovementState nextState, string reason)
    {
        if (movementState == nextState) return;
        if (logMovementStateTransitions) LogJumpDiagnostic("STATE_CHANGE", $"{movementState} -> {nextState}, reason={reason}");
        movementState = nextState;
    }

    private void LogJumpDiagnostic(string eventName, string details)
    {
        if (!logJumpDiagnostics) return;
        Debug.Log($"[JumpDiag] event={eventName} frame={Time.frameCount} time={Time.time:F3} state={movementState} spaceDown={jumpPressedThisFrame} spaceHeld={jumpHeldThisFrame} consumed={jumpConsumed} isJumping={isJumping} vv={verticalVelocity:F3} pos={transform.position.ToString("F3")} flags={lastCollisionFlags} | {details}", this);
    }

    private void UpdateAnimation()
    {
        if (isDead || isJumping) return;

        if (isDucking)
        {
            playerAnimation.Play("Idle_Ducking_AR", 0);
            return;
        }

        bool isMoving = moveDirection.sqrMagnitude > 0.01f;

        if (isMoving)
        {
            if (isRunning)
            {
                playerAnimation.Play("Run_guard_AR", 0);
                return;
            }

            Vector3 localDirection = transform.InverseTransformDirection(moveDirection);

            if (localDirection.z > 0.1f)
                playerAnimation.Play("WalkFront_Shoot_AR", 0);
            else if (localDirection.z < -0.1f)
                playerAnimation.Play("WalkBack_Shoot_AR", 0);
            else if (localDirection.x < -0.1f)
                playerAnimation.Play("WalkLeft_Shoot_AR", 0);
            else if (localDirection.x > 0.1f)
                playerAnimation.Play("WalkRight_Shoot_AR", 0);

            return;
        }

        playerAnimation.Play(isAiming ? "Idle_gunMiddle_AR" : "Idle_Guard_AR", 0);
    }
}
