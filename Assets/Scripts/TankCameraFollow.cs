using UnityEngine;

public class TankCameraFollow : MonoBehaviour
{
    [Header("跟随目标")]
    [SerializeField] private Transform target;

    [Header("摄像机距离")]
    [SerializeField] private float distance = 10f;
    [SerializeField] private float height = 7f;

    [Header("跟随平滑度 (越小越紧跟)")]
    [SerializeField] private float positionSmoothTime = 0.15f;
    [SerializeField] private float rotationSmoothTime = 0.1f;

    [Header("看向目标")]
    [SerializeField] private float lookHeight = 1.5f;

    [Header("坦克模型方向")]
    [SerializeField] private float forwardOffset = 180f;

    // SmoothDamp 需要的引用变量
    private Vector3 positionVelocity;

    private void LateUpdate()
    {
        if (target == null)
            return;

        // 1. 位置计算
        Vector3 tankForward = Quaternion.Euler(0f, forwardOffset, 0f) * target.forward;
        tankForward.y = 0f;
        tankForward.Normalize();

        Vector3 desiredPosition = target.position - tankForward * distance + Vector3.up * height;

        // 使用 SmoothDamp 替代 Lerp。这是解决摄像机追随物理物体卡顿的最佳实践。
        transform.position = Vector3.SmoothDamp(
            transform.position, 
            desiredPosition, 
            ref positionVelocity, 
            positionSmoothTime
        );

        // 2. 旋转计算
        Vector3 lookPosition = target.position + Vector3.up * lookHeight;
        Vector3 lookDirection = lookPosition - transform.position;

        if (lookDirection.sqrMagnitude > 0.001f)
        {
            Quaternion desiredRotation = Quaternion.LookRotation(lookDirection, Vector3.up);

            // Quaternion 的 Slerp 配合 Time.deltaTime 也能用，但为了更顺滑的手感，我们可以动态调整速率
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                desiredRotation,
                Time.deltaTime * (1f / rotationSmoothTime) 
            );
        }
    }
}