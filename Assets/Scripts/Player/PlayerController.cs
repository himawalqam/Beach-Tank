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
    [SerializeField] private float stickToGroundForce = -10f; // 【新增】：强大的斜坡吸附力，防止乱跳起飞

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
    private float defaultStepOffset;
    private Vector3 moveDirection;

    private bool isAiming;
    private bool isDucking;
    private bool isJumping;
    private bool isRunning;
    private bool isDead;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        playerAnimation = GetComponent<PlayerAnimation>();
        playerCombat = GetComponent<PlayerCombat>();
        health = GetComponent<Health>();
        defaultStepOffset = controller.stepOffset;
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

        CalculateMovement();
        HandleRotation();
        CalculateGravityAndJump();
        controller.stepOffset = controller.isGrounded && !isRunning ? defaultStepOffset : 0f;

        float currentSpeed = isRunning ? runSpeed : walkSpeed;
        Vector3 finalMovement = moveDirection * currentSpeed;
        finalMovement.y = verticalVelocity;

        controller.Move(finalMovement * Time.deltaTime);

        UpdateAnimation();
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
    private void CalculateGravityAndJump()
    {
        if (controller.isGrounded)
        {
            if (verticalVelocity < 0f)
            {
                // 【核心修复】：加大向下的力，遇到小坡时死死吸在地上，防止起飞
                verticalVelocity = stickToGroundForce;
                isJumping = false;
            }

            // 【细节优化】：只有在没有换弹的时候才允许起跳，防止换弹动画穿模
            if (Input.GetKeyDown(jumpKey) && !isDucking && !isAiming && !playerCombat.IsReloading)
            {
                verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                isJumping = true;
                playerAnimation.PlayForce("Jump", 0);
            }
        }

        verticalVelocity += gravity * Time.deltaTime;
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
