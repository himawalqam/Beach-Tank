using UnityEngine;

/// <summary>Shared Humanoid hand rig. Only socket/grip offsets belong to each character prefab.</summary>
[RequireComponent(typeof(Animator), typeof(PlayerCombat))]
[ExecuteAlways]
public sealed class PlayerWeaponPose : MonoBehaviour
{
    [SerializeField] private Transform weaponSocket, leftHandGrip;
    [SerializeField] private Vector3 weaponPositionOffset, weaponRotationOffset;
    [SerializeField] private Vector3 leftHandGripOffset;
    [SerializeField] private Vector3 rightHandPositionOffset, animatedHandReference, chestPositionReference;
    [SerializeField] private Vector3 rightHandRotationOffset;
    [SerializeField, Min(.01f)] private float gripBlendTime = .18f;
    [SerializeField, Min(.01f)] private float aimBlendTime = .16f;
    [SerializeField, Range(10f, 80f)] private float maxAimCorrection = 55f;
    private Animator animator;
    private PlayerCombat combat;
    private PlayerController controller;
    private Health health;
    private Transform rightHand, leftHand, chest, leftUpperArm, rightUpperArm;
    private float leftReach, rightReach;
    private float gripWeight, aimWeight;
    [SerializeField] private Quaternion rightGoalOffset = Quaternion.identity, leftGoalOffset = Quaternion.identity;
    private bool calibratingGoalAxes;
    public bool HasGrip => leftHandGrip != null && weaponSocket != null;
    public Transform LeftHandGrip => leftHandGrip;
    public float GripWeight => gripWeight;

    private void Awake() => Initialize();
    private void Initialize()
    {
        if (animator != null) return;
        animator = GetComponent<Animator>(); combat = GetComponent<PlayerCombat>();
        controller = GetComponent<PlayerController>(); health = GetComponent<Health>();
        if (!animator.isHuman) return;
        rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
        leftUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        rightUpperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        var leftForearm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        var rightForearm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
        leftReach = (Vector3.Distance(leftUpperArm.position, leftForearm.position) + Vector3.Distance(leftForearm.position, leftHand.position)) * .94f;
        rightReach = (Vector3.Distance(rightUpperArm.position, rightForearm.position) + Vector3.Distance(rightForearm.position, rightHand.position)) * .94f;
        chest = animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.Spine);
        if (weaponSocket != null)
        {
            weaponSocket.localPosition = weaponPositionOffset;
            weaponSocket.localRotation = Quaternion.Euler(weaponRotationOffset);
        }
    }
    private void Update() { if (Application.isPlaying) StepPose(Time.deltaTime); }
    public void StepPose(float deltaTime)
    {
        Initialize();
        bool equipped = HasGrip && combat.HasEquippedWeapon && (health == null || !health.IsDead);
        bool holding = equipped && !combat.IsReloading;
        gripWeight = Mathf.MoveTowards(gripWeight, holding ? 1f : 0f, Mathf.Max(0f, deltaTime) / gripBlendTime);
        aimWeight = Mathf.MoveTowards(aimWeight, holding && (combat.IsShooting || controller != null && controller.IsAiming) ? 1f : 0f,
            Mathf.Max(0f, deltaTime) / aimBlendTime);
    }
    private void OnAnimatorIK(int layerIndex)
    {
        Initialize();
        // Only the final, masked upper-body pass owns hand IK. Base locomotion stays untouched.
        if (layerIndex != 1 || !animator.isHuman || rightHand == null || !HasGrip) return;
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
        Vector3 localMotion = transform.InverseTransformPoint(rightPosition) - animatedHandReference;
        Vector3 targetRightPosition = (chest != null ? chest.position : transform.TransformPoint(chestPositionReference))
            + transform.rotation * (rightHandPositionOffset - chestPositionReference + Vector3.ClampMagnitude(localMotion, .025f));
        Quaternion targetRightRotation = transform.rotation * Quaternion.Euler(rightHandRotationOffset);
        if (aimWeight > 0f && chest != null)
        {
            Vector3 direction = combat.WeaponAimTarget - targetRightPosition;
            if (direction.sqrMagnitude > .001f)
            {
                Quaternion fullCorrection = Quaternion.RotateTowards(Quaternion.identity,
                    Quaternion.FromToRotation(transform.forward, direction.normalized), maxAimCorrection);
                Quaternion correction = Quaternion.Slerp(Quaternion.identity, fullCorrection, aimWeight);
                targetRightPosition = chest.position + correction * (targetRightPosition - chest.position);
                targetRightRotation = correction * targetRightRotation;
            }
        }
        Vector3 wristToGrip = leftHandGrip.TransformPoint(leftHandGripOffset) - rightPosition;
        Quaternion targetCorrection = targetRightRotation * Quaternion.Inverse(rightRotation);
        // Keep both elbows bent, including short arms or a forward-leaning native Run. Move the held rifle,
        // never move the left goal off the rifle to hide an unreachable target.
        for (int i = 0; i < 2; i++)
        {
            Vector3 reach = targetRightPosition + targetCorrection * wristToGrip - leftUpperArm.position;
            targetRightPosition += Vector3.ClampMagnitude(reach, leftReach) - reach;
            reach = targetRightPosition - rightUpperArm.position;
            targetRightPosition = rightUpperArm.position + Vector3.ClampMagnitude(reach, rightReach);
        }
        // A compact chest-level anchor compensates different arm proportions. Keep small authored motion for recoil.
        Vector3 solvedRight = Vector3.Lerp(rightPosition, targetRightPosition, gripWeight);
        Quaternion solvedRotation = Quaternion.Slerp(rightRotation, targetRightRotation, gripWeight);
        Quaternion handCorrection = solvedRotation * Quaternion.Inverse(rightRotation);
        Vector3 gripPosition = solvedRight + handCorrection * wristToGrip;
        Quaternion gripRotation = handCorrection * leftHandGrip.rotation;
        animator.SetIKPositionWeight(AvatarIKGoal.RightHand, gripWeight);
        animator.SetIKRotationWeight(AvatarIKGoal.RightHand, gripWeight);
        animator.SetIKPosition(AvatarIKGoal.RightHand, targetRightPosition);
        animator.SetIKRotation(AvatarIKGoal.RightHand, targetRightRotation * rightGoalOffset);
        animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, gripWeight);
        animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, gripWeight);
        animator.SetIKPosition(AvatarIKGoal.LeftHand, gripPosition);
        animator.SetIKRotation(AvatarIKGoal.LeftHand, gripRotation * leftGoalOffset);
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
        finally { calibratingGoalAxes = false; }
    }
#endif
    private void OnDisable() { gripWeight = aimWeight = 0f; }
}
