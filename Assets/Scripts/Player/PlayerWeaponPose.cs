using UnityEngine;

/// <summary>
/// Shared Humanoid hand rig. Only socket/grip offsets belong to each character prefab.
/// </summary>
[RequireComponent(typeof(Animator), typeof(PlayerCombat))]
[ExecuteAlways]
public sealed class PlayerWeaponPose : MonoBehaviour
{
    [SerializeField]
    private Transform weaponSocket;
    [SerializeField]
    private Transform leftHandGrip;
    [SerializeField]
    private Vector3 weaponPositionOffset;
    [SerializeField]
    private Vector3 weaponRotationOffset;
    [Header("新枪挂点前移补偿（沿枪口方向，单位米）")]
    [SerializeField]
    private float pulseForwardOffset;
    [SerializeField]
    private float stickyForwardOffset;
    [SerializeField]
    private Vector3 leftHandGripOffset;
    [SerializeField]
    private Vector3 rightHandPositionOffset;
    [SerializeField]
    private Vector3 animatedHandReference;
    [SerializeField]
    private Vector3 chestPositionReference;
    [SerializeField]
    private Vector3 rightHandRotationOffset;
    [SerializeField, Min(0.01f)]
    private float gripBlendTime = 0.18f;
    [SerializeField, Min(0.01f)]
    private float aimBlendTime = 0.16f;
    [SerializeField, Range(10f, 80f)]
    private float maxAimCorrection = 55f;
    [Header("动画与 IK 控制权")]
    [SerializeField, Range(0f, 1f)]
    private float shootingRightHandWeight = 0.1f;
    [SerializeField, Range(0f, 1f)]
    private float airborneRightHandWeight = 0.5f;
    [SerializeField, Min(0.01f)]
    private float recoilReleaseTime = 0.06f;
    [SerializeField, Range(5f, 60f)]
    private float maxWeaponAnimationAngle = 10f;
    private Animator animator;
    private PlayerCombat combat;
    private PlayerAnimation playerAnimation;
    private PlayerController controller;
    private Health health;
    private Transform rightHand;
    private Transform leftHand;
    private Transform chest;
    private Transform leftUpperArm;
    private Transform rightUpperArm;
    private float leftReach;
    private float rightReach;
    private float gripWeight;
    private float aimWeight;
    private float rightHandWeight = 1f;
    [SerializeField]
    private Quaternion rightGoalOffset = Quaternion.identity;
    [SerializeField]
    private Quaternion leftGoalOffset = Quaternion.identity;
    private bool calibratingGoalAxes;
    private BeachRecoilSpring recoil;

    public bool HasGrip => leftHandGrip != null && weaponSocket != null;

    public Transform LeftHandGrip => leftHandGrip;

    public float GripWeight => gripWeight;

    public float RightHandIKWeight => gripWeight * rightHandWeight;

    public float LeftHandIKWeight => gripWeight;

    public void ApplyRecoil(Vector3 impulse) => recoil.Kick(impulse, BeachRecoil.WeaponLimit);

    public void ResetRecoil() => recoil.Reset();

    private void Awake() => Initialize();

    private void Initialize()
    {
        if (animator != null) return;
        animator = GetComponent<Animator>();
        combat = GetComponent<PlayerCombat>();
        playerAnimation = GetComponent<PlayerAnimation>();
        controller = GetComponent<PlayerController>();
        health = GetComponent<Health>();
        if (!animator.isHuman) return;
        rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
        leftUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        rightUpperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        var leftForearm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        var rightForearm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
        leftReach = (Vector3.Distance(leftUpperArm.position, leftForearm.position) + Vector3.Distance(leftForearm.position, leftHand.position)) * 0.94f;
        rightReach = (Vector3.Distance(rightUpperArm.position, rightForearm.position) + Vector3.Distance(rightForearm.position, rightHand.position)) * 0.94f;
        chest = animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.Spine);
        if (weaponSocket != null)
        {
            weaponSocket.localPosition = weaponPositionOffset;
            weaponSocket.localRotation = Quaternion.Euler(weaponRotationOffset);
        }
    }

    /// <summary>
    /// 槽位 1/2 新枪在挂点内的前移量（世界米），由 BeachWeaponVisuals 施加到枪模型实例。
    /// 挂点本身仍只由本类的 weaponPositionOffset 决定，位移权威唯一；
    /// 放在模型层可避免右手 IK 反馈把挂点前移抵消掉。
    /// </summary>
    public float SlotForwardOffset(int weapon) => weapon == 1 ? pulseForwardOffset : weapon == 2 ? stickyForwardOffset : 0f;

    private void Update()
    {
        if (Application.isPlaying)
        {
            StepPose(Time.deltaTime);
        }
    }

    public void ReleaseShotPose()
    {
        Initialize();
        if (playerAnimation != null && playerAnimation.IsStandingFire && HasGrip && combat.HasEquippedWeapon)
        {
            gripWeight = 1f;
        }
        // Release before this frame's IK pass so the firing pose is not blended back to idle.
        rightHandWeight = Mathf.Min(shootingRightHandWeight, controller != null && controller.IsAirborne ? airborneRightHandWeight : 1f);
    }

    public void StepPose(float deltaTime)
    {
        Initialize();
        if (playerAnimation != null && playerAnimation.IsGettingHit)
        {
            gripWeight = aimWeight = 0f;
            ResetRecoil();
            return;
        }

        bool equipped = HasGrip && combat.HasEquippedWeapon && (health == null || !health.IsDead);
        bool holding = equipped && !combat.IsReloading;
        bool firing = holding && (playerAnimation != null ? playerAnimation.IsWeaponFiring : combat.IsShooting);
        bool airborne = controller != null && controller.IsAirborne;
        float rightTarget = airborne ? airborneRightHandWeight : 1f;
        if (firing)
        {
            rightTarget = Mathf.Min(rightTarget, shootingRightHandWeight);
        }

        float step = Mathf.Max(0f, deltaTime);
        if (!holding)
        {
            ResetRecoil();
        }
        else
        {
            recoil.Step(step, 18f);
        }
        // 后坐阶段快速放权，结束后使用原有握枪淡入时间恢复；连射不会逐枪重新锁住右手。
        rightHandWeight = Mathf.MoveTowards(
            rightHandWeight,
            rightTarget,
            step / (firing && rightTarget < rightHandWeight ? recoilReleaseTime : gripBlendTime)
        );
        gripWeight = Mathf.MoveTowards(gripWeight, holding ? 1f : 0f, Mathf.Max(0f, deltaTime) / gripBlendTime);
        // 装备持枪时也跟随上下观察；瞄准控制权独立于后坐/空中的右手校准权重。
        aimWeight = Mathf.MoveTowards(aimWeight, holding ? 1f : 0f, Mathf.Max(0f, deltaTime) / aimBlendTime);
    }

    private void OnAnimatorIK(int layerIndex)
    {
        Initialize();
        // Only the final, masked upper-body pass owns hand IK. Base locomotion stays untouched.
        if (layerIndex != 1 || !animator.isHuman || rightHand == null || !HasGrip) return;
        if (playerAnimation != null && playerAnimation.IsGettingHit)
        {
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
            animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
            return;
        }

        if (calibratingGoalAxes)
        {
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
            animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 1f);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 1f);
            animator.SetIKRotation(AvatarIKGoal.RightHand, Quaternion.identity);
            animator.SetIKRotation(AvatarIKGoal.LeftHand, Quaternion.identity);
            return;
        }

        Vector3 rightPosition = rightHand.position;
        Quaternion rightRotation = rightHand.rotation;
        // 站立采样只提供不同骨骼比例的校准差值，不能拿它重新构建每个姿势。
        // 用本帧 UpperBody 混合后的右腕作基准，保留蹲下的身体位移和原始射击后坐。
        Vector3 targetRightPosition = rightPosition + transform.rotation * (rightHandPositionOffset - animatedHandReference);
        Quaternion targetRightRotation = transform.rotation * Quaternion.Euler(rightHandRotationOffset);
        Vector3 wristToGrip = leftHandGrip.TransformPoint(leftHandGripOffset) - rightPosition;
        Quaternion targetCorrection = targetRightRotation * Quaternion.Inverse(rightRotation);
        // 不同 Base 姿势经 Retarget 后可能把整把枪转向背面。保留小幅原生后坐，
        // 只限制相对校准持枪方向的过大摆角；按武器几何处理，不分角色或蹲姿特例。
        Vector3 animatedForward = leftHandGrip.parent.forward;
        Vector3 calibratedForward = targetCorrection * animatedForward;
        Vector3 boundedForward = Vector3.RotateTowards(calibratedForward, animatedForward, maxWeaponAnimationAngle * Mathf.Deg2Rad, 0f);
        Quaternion animatedRightRotation = Quaternion.FromToRotation(animatedForward, boundedForward) * rightRotation;
        // 左手目标必须按本帧右手的实际 IK 权重预测；不能继续按旧的满权重枪姿势计算。
        Vector3 solvedRight = Vector3.Lerp(rightPosition, targetRightPosition, RightHandIKWeight);
        Quaternion solvedRotation = Quaternion.Slerp(animatedRightRotation, targetRightRotation, RightHandIKWeight);
        // 2026-11-04：折跃脉冲枪(1)/潮汐黏爆炮(2) 按角色整体前移，避开躯干穿模。
        // 施加在 IK 求解后的右手目标上，让整条手臂带枪前伸；该目标不依赖枪的世界位置，
        // 因此不会像挂点/模型前移那样被 IK 臂长反馈抵消。左手目标由同一 wristToGrip 推导，握持保持贴合。
        float forwardPush = SlotForwardOffset(combat != null ? combat.EquippedWeapon : 0);
        if (forwardPush > 0f)
        {
            solvedRight += transform.rotation * Vector3.forward * forwardPush;
        }
        // 先混合人物原生姿势/后坐，再整体施加视角旋转。不能先瞄准再乘 .1 的射击权重。
        // 左手与枪使用同一旋转，在 IK 求解前计算；不在 LateUpdate 再旋转枪造成脱握。
        if (aimWeight > 0f && chest != null)
        {
            Vector3 direction = combat.WeaponAimTarget - solvedRight;
            if (direction.sqrMagnitude > 0.001f && Vector3.Dot(direction, transform.forward) > 0f)
            {
                Quaternion correction = Quaternion.RotateTowards(
                    Quaternion.identity,
                    Quaternion.FromToRotation(transform.forward, direction.normalized),
                    maxAimCorrection
                );
                correction = Quaternion.Slerp(Quaternion.identity, correction, aimWeight);
                solvedRight = chest.position + correction * (solvedRight - chest.position);
                solvedRotation = correction * solvedRotation;
            }
        }

        // Use the aimed weapon frame before solving either arm. The left grip follows the same
        // kicked wrist, and the existing reach pass keeps both hands attached to the gun.
        Quaternion recoilFrame = solvedRotation * Quaternion.Inverse(targetRightRotation) * transform.rotation;
        solvedRight += recoilFrame * Vector3.back * recoil.Offset.z;
        Quaternion recoilRotation = Quaternion.Euler(-recoil.Offset.x, recoil.Offset.y, -recoil.Offset.y * 0.3f);
        solvedRotation = recoilFrame * recoilRotation * Quaternion.Inverse(recoilFrame) * solvedRotation;

        Quaternion handCorrection = solvedRotation * Quaternion.Inverse(rightRotation);
        // 臂长约束必须作用于混合后的实际枪姿势，否则低右手权重会丢掉可达性修正。
        // 只补偿超出两臂可达范围的部分，不能把左手目标从枪上移走掩盖脱握。
        for (int i = 0; i < 4; i++)
        {
            Vector3 reach = solvedRight + handCorrection * wristToGrip - leftUpperArm.position;
            solvedRight += Vector3.ClampMagnitude(reach, leftReach) - reach;
            reach = solvedRight - rightUpperArm.position;
            solvedRight = rightUpperArm.position + Vector3.ClampMagnitude(reach, rightReach);
        }

        Vector3 gripPosition = solvedRight + handCorrection * wristToGrip;
        Quaternion gripRotation = handCorrection * leftHandGrip.rotation;
        // 原 FBX 自带 HandT/HandQ。直接给求解器低权重会混入那些源骨架的手部目标，
        // 并非在本人物当前右腕与校准目标之间插值，会使枪和预测的左手目标不一致。
        // 先在当前动画的真实腕部姿势上按控制权权重混合，再让 IK 精确实现该目标。
        // 这里的满求解权重不锁到站姿：射击目标仍保留 90% 当前动画，空中保留 50%。
        float solveWeight = gripWeight > 0f ? 1f : 0f;
        animator.SetIKPositionWeight(AvatarIKGoal.RightHand, solveWeight);
        animator.SetIKRotationWeight(AvatarIKGoal.RightHand, solveWeight);
        animator.SetIKPosition(AvatarIKGoal.RightHand, solvedRight);
        animator.SetIKRotation(AvatarIKGoal.RightHand, solvedRotation * rightGoalOffset);
        animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, solveWeight);
        animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, solveWeight);
        animator.SetIKPosition(AvatarIKGoal.LeftHand, Vector3.Lerp(leftHand.position, gripPosition, LeftHandIKWeight));
        animator.SetIKRotation(AvatarIKGoal.LeftHand, Quaternion.Slerp(leftHand.rotation, gripRotation, LeftHandIKWeight) * leftGoalOffset);
    }

#if UNITY_EDITOR
    public void CalibrateGoalAxes()
    {
        Initialize();
        // Probe the actual solver in Edit Mode; exported wrist axes differ between supplied rigs.
        calibratingGoalAxes = true;
        try
        {
            animator.Update(0f);
            rightGoalOffset = Quaternion.Inverse(rightHand.rotation);
            leftGoalOffset = Quaternion.Inverse(leftHand.rotation);
        }
        finally
        {
            calibratingGoalAxes = false;
        }
    }

#endif
    private void OnDisable()
    {
        ResetRecoil();
        gripWeight = aimWeight = 0f;
        rightHandWeight = 1f;
    }
}
