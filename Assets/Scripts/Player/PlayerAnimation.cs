using UnityEngine;

[RequireComponent(typeof(Animator))]
public class PlayerAnimation : MonoBehaviour
{
    [Header("过渡设置")]
    [SerializeField] private float defaultTransitionDuration = 0.2f;
    [SerializeField] private float quickTransitionDuration = 0.1f;
    [SerializeField] private float layerFadeSpeed = 5f; // 新增：图层权重的淡入淡出速度 (5f 代表大约 0.2 秒淡出)
    [SerializeField] private PlayerAnimationProfile profile;
    public PlayerAnimationProfile Profile => profile;

    private Animator animator;
    private bool hasDirectionalWalk;
    private PlayerCombat combat;
    private Health health;
    private const string WeaponPose = "Idle_Shoot_Ar";
    private static readonly int MoveX = Animator.StringToHash("MoveX");
    private static readonly int MoveZ = Animator.StringToHash("MoveZ");
    private string[] currentAnimations = new string[2] { "", "" };

    // 记录每层目标权重的数组（Layer 0 永远是 1，Layer 1 默认是 0）
    private float[] targetLayerWeights = new float[2] { 1f, 0f };

    private void Awake()
    {
        animator = GetComponent<Animator>();
        combat = GetComponent<PlayerCombat>();
        health = GetComponent<Health>();
        hasDirectionalWalk = animator.HasState(0, Animator.StringToHash(profile != null ? profile.walkState : "DirectionalWalk"));
        RestoreWeaponPose();
    }

    public string MovementStateName(PlayerMovementAnimation movement)
    {
        if (profile != null) return profile.State(movement);
        switch (movement)
        {
            case PlayerMovementAnimation.Walk: return "DirectionalWalk";
            case PlayerMovementAnimation.Run: return "Run_guard_AR";
            case PlayerMovementAnimation.Jump:
            case PlayerMovementAnimation.Fall: return "Jump";
            case PlayerMovementAnimation.Crouch: return "Idle_Ducking_AR";
            default: return "Idle_Guard_AR";
        }
    }
    public void PlayMovement(PlayerMovementAnimation movement, bool force = false)
    {
        string state = MovementStateName(movement);
        if (force) PlayForce(state, 0);
        else Play(state, 0, movement == PlayerMovementAnimation.Jump || movement == PlayerMovementAnimation.Fall
            ? quickTransitionDuration : defaultTransitionDuration);
    }

    public void PlayLocomotion(Vector2 direction)
    {
        if (hasDirectionalWalk)
        {
            animator.SetFloat(MoveX, direction.x, 0.08f, Time.deltaTime);
            animator.SetFloat(MoveZ, direction.y, 0.08f, Time.deltaTime);
            Play(profile != null ? profile.walkState : "DirectionalWalk", 0);
        }
        else if (Mathf.Abs(direction.y) >= Mathf.Abs(direction.x))
            Play(direction.y >= 0f ? "WalkFront_Shoot_AR" : "WalkBack_Shoot_AR", 0);
        else Play(direction.x >= 0f ? "WalkRight_Shoot_AR" : "WalkLeft_Shoot_AR", 0);
    }

    private void Update()
    {
        if (health != null && health.IsDead) targetLayerWeights[1] = 0f;
        // 核心魔法：每帧平滑过渡 Layer 1 的权重
        float currentWeight = animator.GetLayerWeight(1);
        if (!Mathf.Approximately(currentWeight, targetLayerWeights[1]))
        {
            animator.SetLayerWeight(1, Mathf.MoveTowards(currentWeight, targetLayerWeights[1], layerFadeSpeed * Time.deltaTime));
        }
    }

    public void Play(string animationName, int layer = 0, float transitionDuration = -1f, float normalizedTime = 0f)
    {
        // 如果要在上半身播放动画，立刻将目标权重设为 1
        if (layer > 0) targetLayerWeights[layer] = 1f;

        int targetStateHash = Animator.StringToHash(animationName);
        bool currentStateMatches = animator.GetCurrentAnimatorStateInfo(layer).shortNameHash == targetStateHash;
        bool nextStateMatches = animator.IsInTransition(layer) && animator.GetNextAnimatorStateInfo(layer).shortNameHash == targetStateHash;
        if (currentAnimations[layer] == animationName && (currentStateMatches || nextStateMatches)) return;
        currentAnimations[layer] = animationName;

        float duration = transitionDuration >= 0f ? transitionDuration : defaultTransitionDuration;
        animator.CrossFadeInFixedTime(animationName, duration, layer, normalizedTime);
    }

    public void PlayForce(string animationName, int layer = 0, float transitionDuration = -1f, float normalizedTime = 0f)
    {
        if (layer > 0) targetLayerWeights[layer] = 1f;

        currentAnimations[layer] = animationName;
        float duration = transitionDuration >= 0f ? transitionDuration : quickTransitionDuration;
        animator.CrossFadeInFixedTime(animationName, duration, layer, normalizedTime);
    }

    // 【全新方法】：停止某一层（通过平滑降权重的方式，将控制权还给 Base Layer）
    public void StopLayer(int layer)
    {
        if (layer > 0)
        {
            if (layer == 1 && combat != null && combat.HasEquippedWeapon && (health == null || !health.IsDead))
                RestoreWeaponPose();
            else { targetLayerWeights[layer] = 0f; currentAnimations[layer] = ""; }
        }
    }

    private void RestoreWeaponPose()
    {
        if (animator != null && animator.layerCount > 1 && combat != null && combat.HasEquippedWeapon
            && animator.HasState(1, Animator.StringToHash(WeaponPose))) Play(WeaponPose, 1);
    }

    public bool IsAnimationFinished(int layer = 0)
    {
        AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(layer);
        return stateInfo.normalizedTime >= 1f && !animator.IsInTransition(layer);
    }

    public void ResetForRun()
    {
        currentAnimations[0] = currentAnimations[1] = "";
        targetLayerWeights[0] = 1f;
        targetLayerWeights[1] = 0f;
        animator.Rebind();
        animator.Update(0f);
        animator.SetLayerWeight(0, 1f);
        animator.SetLayerWeight(1, 0f);
        PlayForce(MovementStateName(PlayerMovementAnimation.Idle), 0, 0f);
        RestoreWeaponPose();
    }
}
