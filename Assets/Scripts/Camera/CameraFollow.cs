using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    [Header("跟随目标")]
    [SerializeField] private Transform target;

    [Header("摄像机距离与偏移")]
    [SerializeField] private float distance = 6f;
    [SerializeField] private float minDistance = 2f;
    [SerializeField] private float maxDistance = 8f;
    [SerializeField] private float sideOffset = 0.8f;

    [Header("摄像机高度")]
    [SerializeField] private float targetHeight = 1.5f;
    [SerializeField] private float cameraHeight = 1.2f;

    [Header("鼠标控制")]
    [SerializeField] private float mouseSensitivity = 3f;
    [SerializeField] private float minPitch = -30f;
    [SerializeField] private float maxPitch = 60f;

    [Header("跟随平滑")]
    [SerializeField] private float positionSmoothTime = 0.08f;
    [SerializeField] private float rotationSmoothTime = 0.05f;

    [Header("摄像机碰撞")]
    [SerializeField] private LayerMask collisionLayers = ~0;
    [SerializeField] private float collisionRadius = 0.2f;
    [SerializeField] private float collisionOffset = 0.1f;

    [Header("鼠标")]
    [SerializeField] private bool lockCursor = true;

    private float yaw;
    private float pitch;

    private Vector3 positionVelocity;
    private Vector3 currentCameraPosition;

    private void Start()
    {
        if (target == null) return;

        yaw = target.eulerAngles.y;
        pitch = 15f;
        currentCameraPosition = transform.position;

        collisionLayers &= ~LayerMask.GetMask("Player");

        if (lockCursor)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void Update()
    {
        if (target == null) return;

        HandleMouseInput();
    }

    private void LateUpdate()
    {
        if (target == null) return;

        FollowTarget();
    }

    private void HandleMouseInput()
    {
        float mouseX = Input.GetAxis("Mouse X");
        float mouseY = Input.GetAxis("Mouse Y");

        yaw += mouseX * mouseSensitivity;
        pitch -= mouseY * mouseSensitivity;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
    }

    private void FollowTarget()
    {
        Vector3 targetPosition = target.position + Vector3.up * targetHeight;

        Quaternion cameraRotation = Quaternion.Euler(pitch, yaw, 0f);

        float safeDistance = Mathf.Clamp(distance, minDistance, maxDistance);

        // 保证 sideOffset 不会超过摄像机实际距离
        float safeSideOffset = Mathf.Clamp(sideOffset, -safeDistance + 0.01f, safeDistance - 0.01f);

        // 使用勾股定理计算真正的后方距离
        float backwardDistance = Mathf.Sqrt(
            safeDistance * safeDistance -
            safeSideOffset * safeSideOffset
        );

        Vector3 backwardOffset = cameraRotation * Vector3.back * backwardDistance;
        Vector3 shoulderOffset = cameraRotation * Vector3.right * safeSideOffset;
        Vector3 heightOffset = Vector3.up * cameraHeight;

        Vector3 desiredCameraPosition = targetPosition
                                        + backwardOffset
                                        + shoulderOffset
                                        + heightOffset;

        desiredCameraPosition = CheckCameraCollision(
            targetPosition,
            desiredCameraPosition
        );

        currentCameraPosition = Vector3.SmoothDamp(
            currentCameraPosition,
            desiredCameraPosition,
            ref positionVelocity,
            positionSmoothTime
        );

        transform.position = currentCameraPosition;

        // 【核心修改】：废弃原本强行 LookAt 玩家中心的代码
        // 摄像机直接采用由鼠标 yaw 和 pitch 决定好的摄像机空间朝向
        Quaternion desiredRotation = cameraRotation;

        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            desiredRotation,
            Time.deltaTime * (1f / rotationSmoothTime)
        );
    }
    private Vector3 CheckCameraCollision(Vector3 targetPosition, Vector3 desiredPosition)
    {
        Vector3 direction = desiredPosition - targetPosition;
        float targetDistance = direction.magnitude;

        if (targetDistance <= 0.001f)
        {
            return desiredPosition;
        }

        direction.Normalize();

        if (Physics.SphereCast(
            targetPosition,
            collisionRadius,
            direction,
            out RaycastHit hit,
            targetDistance,
            collisionLayers,
            QueryTriggerInteraction.Ignore))
        {
            float safeDistance = Mathf.Max(
                minDistance,
                hit.distance - collisionOffset
            );

            safeDistance = Mathf.Min(
                safeDistance,
                maxDistance
            );

            return targetPosition + direction * safeDistance;
        }

        return desiredPosition;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!lockCursor) return;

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
}