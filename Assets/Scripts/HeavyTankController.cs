using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class HeavyTankController : MonoBehaviour
{
    [Header("动力与重量感 (核心)")]
    [SerializeField, Tooltip("最高时速")] private float maxSpeed = 7f;
    [SerializeField, Tooltip("起步加速度 (值越小，起步越迟钝，体现几十吨的质量)")] private float acceleration = 2.5f;
    [SerializeField, Tooltip("急刹车力度 (值较大，坦克带有巨大惯性缓冲停下)")] private float brakeForce = 8f;
    [SerializeField, Tooltip("履带自然阻力 (松开按键后，齿轮咬合带来的减速)")] private float coastingDrag = 3.5f;

    [Header("履带转向")]
    [SerializeField, Tooltip("最高原地转向速度")] private float maxTurnSpeed = 50f;
    [SerializeField, Tooltip("转向启动阻力 (原地扭动几十吨钢铁需要时间)")] private float turnAcceleration = 100f;
    [SerializeField, Tooltip("松开按键停转力度 (履带侧向摩擦力极大，松手基本立刻停)")] private float turnDrag = 200f;

    [Header("模型方向")]
    [SerializeField] private float modelForwardOffset = 180f;

    private Rigidbody rb;

    // 内部维护的“动量”，不直接受物理引擎干扰
    private float currentSpeed;
    private float currentTurnSpeed;

    private float moveInput;
    private float turnInput;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();

        // 必须锁定X和Z轴，保持坦克底盘像岩石一样死死贴住地面。
        // 真正的厚重感来自于“动量”的计算，而不是物理引擎的乱晃
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.useGravity = true;
    }

    private void Update()
    {
        // 必须使用 GetAxisRaw，不要让 Input Manager 干扰我们自己写的沉重手感
        moveInput = Input.GetAxisRaw("Vertical");
        turnInput = Input.GetAxisRaw("Horizontal");
    }

    private void FixedUpdate()
    {
        CalculateInertia();
        ApplyMovement();
    }

    private void CalculateInertia()
    {
        // 1. 处理纵向厚重感
        if (Mathf.Abs(moveInput) > 0.01f)
        {
            // 判断当前是在加速还是在刹车（输入方向和当前移动方向相反）
            bool isBraking = (moveInput > 0 && currentSpeed < -0.1f) || (moveInput < 0 && currentSpeed > 0.1f);

            float activeAccel = isBraking ? brakeForce : acceleration;
            float targetSpeed = moveInput * maxSpeed;

            currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, activeAccel * Time.fixedDeltaTime);
        }
        else
        {
            // 松开油门，坦克的自重和履带摩擦力让它自然停下
            currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, coastingDrag * Time.fixedDeltaTime);
        }

        // 2. 处理横向转向感
        if (Mathf.Abs(turnInput) > 0.01f)
        {
            // 倒车时反转左右（这是大部分坦克游戏符合直觉的设定）
            float reverseMultiplier = currentSpeed < -0.1f ? -1f : 1f;
            float targetTurn = turnInput * maxTurnSpeed * reverseMultiplier;

            currentTurnSpeed = Mathf.MoveTowards(currentTurnSpeed, targetTurn, turnAcceleration * Time.fixedDeltaTime);
        }
        else
        {
            currentTurnSpeed = Mathf.MoveTowards(currentTurnSpeed, 0f, turnDrag * Time.fixedDeltaTime);
        }
    }

    private void ApplyMovement()
    {
        Vector3 realForward = Quaternion.Euler(0f, modelForwardOffset, 0f) * transform.forward;

        // 核心：强制覆盖线速度（消除侧滑）。
        Vector3 newVelocity = realForward * currentSpeed;
        newVelocity.y = rb.velocity.y;
        rb.velocity = newVelocity;

        // 【修改这里】：解决转弯卡顿
        // 放弃 rb.MoveRotation，直接设置刚体的角速度 (Angular Velocity)。
        // 物理引擎会自动对角速度进行极其丝滑的插值计算。
        // 注意：角速度使用的是“弧度/秒”，所以要把我们设置的“角度(currentTurnSpeed)”乘以 Mathf.Deg2Rad。
        rb.angularVelocity = new Vector3(0f, currentTurnSpeed * Mathf.Deg2Rad, 0f);
    }
    public float CurrentSpeed => currentSpeed;
}