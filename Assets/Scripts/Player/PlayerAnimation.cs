using UnityEngine;

[RequireComponent(typeof(Animator))]
public class PlayerAnimation : MonoBehaviour
{
    [Header("过渡设置")]
    [SerializeField] private float defaultTransitionDuration = 0.2f;
    [SerializeField] private float quickTransitionDuration = 0.1f;
    [SerializeField, Min(0.01f)] private float layerFadeSpeed = 5f;
    [SerializeField, Range(0f, 1f)] private float airborneUpperBodyWeight = 0.5f;
    [SerializeField] private PlayerAnimationProfile profile;
    public PlayerAnimationProfile Profile => profile;

    private Animator animator;
    private bool hasDirectionalWalk;
    private PlayerCombat combat;
    private PlayerController controller;
    private Health health;
    private const string WeaponPose = "Idle_Shoot_Ar";
    public const string StandingFireState = "StandingFire_AR";
    public const string GetHitState = "GetHit";
    public const float GetHitDuration = .65f;
    private float hitRemaining;
    public bool IsGettingHit => hitRemaining > 0f;
    public bool IsStandingFire { get; private set; }
    private bool shotActive;
    private FireMode shotMode;
    private PlayerMovementAnimation movement = PlayerMovementAnimation.Idle;
    private static readonly int MoveX = Animator.StringToHash("MoveX");
    private static readonly int MoveZ = Animator.StringToHash("MoveZ");
    private static readonly int SingleShot = Animator.StringToHash("Shoot_SingleShot_AR");
    private static readonly int BurstShot = Animator.StringToHash("Shoot_BurstShot_AR");
    private static readonly int AutoShot = Animator.StringToHash("Shoot_Autoshot_AR");
    private static readonly int StandingShot = Animator.StringToHash(StandingFireState);
    private string[] currentAnimations = new string[2] { "", "" };

    // 记录每层目标权重的数组（Layer 0 永远是 1，Layer 1 默认是 0）
    private float[] targetLayerWeights = new float[2] { 1f, 0f };

    // 单发的发弹协程会先结束；右手必须等完整射击动作和退出过渡结束后再恢复 IK。
    public bool IsWeaponFiring
    {
        get
        {
            if (IsGettingHit || animator == null || animator.layerCount < 2 || combat != null && combat.IsReloading
                || health != null && health.IsDead) return false;
            if (combat != null && combat.IsShooting) return true;
            if (shotActive) return true;
            if (targetLayerWeights[1] <= 0f && animator.GetLayerWeight(1) <= .001f) return false;
            string requested = currentAnimations[1];
            if (requested == "Shoot_SingleShot_AR" || requested == "Shoot_BurstShot_AR" || requested == "Shoot_Autoshot_AR") return true;
            return IsShotState(animator.GetCurrentAnimatorStateInfo(1).shortNameHash)
                || animator.IsInTransition(1) && IsShotState(animator.GetNextAnimatorStateInfo(1).shortNameHash);
        }
    }

    private static bool IsShotState(int hash) => hash == SingleShot || hash == BurstShot || hash == AutoShot || hash == StandingShot;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        combat = GetComponent<PlayerCombat>();
        controller = GetComponent<PlayerController>();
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
            case PlayerMovementAnimation.Jump: return "Jump";
            case PlayerMovementAnimation.Fall: return "Fall";
            case PlayerMovementAnimation.Crouch: return "Idle_Ducking_AR";
            default: return "Idle_Guard_AR";
        }
    }
    public void PlayMovement(PlayerMovementAnimation movement, bool force = false)
    {
        this.movement = movement;
        if (IsGettingHit) return;
        if (movement == PlayerMovementAnimation.Idle && shotActive && (controller == null || controller.IsStandingIdle))
        {
            PlayStandingShot(false);
            return;
        }
        ResumeMovingShot();
        string state = MovementStateName(movement);
        if (force) PlayForce(state, 0);
        else Play(state, 0, movement == PlayerMovementAnimation.Jump || movement == PlayerMovementAnimation.Fall
            ? quickTransitionDuration : defaultTransitionDuration);
    }

    public void PlayLocomotion(Vector2 direction)
    {
        movement = PlayerMovementAnimation.Walk;
        if (IsGettingHit) return;
        ResumeMovingShot();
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

    private void Update() => StepLayerWeights(Time.deltaTime);

    public void StepLayerWeights(float deltaTime)
    {
        if (animator == null || animator.layerCount < 2) return;
        if (health != null && health.IsDead) hitRemaining = 0f;
        if (IsGettingHit)
        {
            hitRemaining = Mathf.Max(0f, hitRemaining - Mathf.Max(0f, deltaTime));
            animator.SetLayerWeight(1, 0f);
            if (IsGettingHit) return;
            PlayMovement(movement, true); RestoreWeaponPose();
        }
        if (health != null && health.IsDead) targetLayerWeights[1] = 0f;
        // Play/StopLayer 只决定武器层是否启用，不能把 Jump/Fall 的混合权重重新推回 1。
        float targetWeight = targetLayerWeights[1] * (controller != null && controller.IsAirborne ? airborneUpperBodyWeight : 1f);
        float currentWeight = animator.GetLayerWeight(1);
        if (!Mathf.Approximately(currentWeight, targetWeight))
        {
            animator.SetLayerWeight(1, Mathf.MoveTowards(currentWeight, targetWeight, layerFadeSpeed * Mathf.Max(0f, deltaTime)));
        }
    }

    public void Play(string animationName, int layer = 0, float transitionDuration = -1f, float normalizedTime = 0f)
    {
        if (IsGettingHit && animationName != "Die") return;
        // 启用该层；实际权重统一在 StepLayerWeights 中结合移动状态平滑求出。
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
        if (animationName == "Die") hitRemaining = 0f;
        else if (IsGettingHit) return;
        if (layer > 0) targetLayerWeights[layer] = 1f;
        if (animationName == "Reload" || animationName == "Die")
        {
            shotActive = false;
            if (IsStandingFire && animationName == "Reload") Play(MovementStateName(movement), 0, quickTransitionDuration);
            IsStandingFire = false;
        }

        currentAnimations[layer] = animationName;
        float duration = transitionDuration >= 0f ? transitionDuration : quickTransitionDuration;
        animator.CrossFadeInFixedTime(animationName, duration, layer, normalizedTime);
    }

    public void PlayShot(FireMode mode)
    {
        if (IsGettingHit) return;
        shotActive = true;
        shotMode = mode;
        if (controller != null ? controller.IsStandingIdle : movement == PlayerMovementAnimation.Idle)
        {
            PlayStandingShot(true);
            return;
        }
        IsStandingFire = false;
        PlayUpperBodyShot(mode);
    }
    public bool PlayGetHit()
    {
        if (animator == null || health != null && (health.IsDead || health.CurrentHealth <= 0f) || !animator.HasState(0, Animator.StringToHash(GetHitState))) return false;
        hitRemaining = GetHitDuration; shotActive = IsStandingFire = false;
        currentAnimations[0] = GetHitState; currentAnimations[1] = "";
        animator.SetLayerWeight(1, 0f);
        animator.CrossFadeInFixedTime(GetHitState, .045f, 0, 0f);
        return true;
    }
    private void OnDisable() => hitRemaining = 0f;

    private void PlayStandingShot(bool restart)
    {
        if (IsStandingFire && !restart) return;
        IsStandingFire = true;
        currentAnimations[0] = currentAnimations[1] = StandingFireState;
        targetLayerWeights[1] = 1f;
        // 全身使用原始射击片段；上层同步同一片段，仅沿用原有握枪 IK 执行方式。
        animator.SetLayerWeight(1, 1f);
        float start = profile != null ? profile.standingShotStart : .1f;
        animator.Play(StandingFireState, 0, start);
        animator.Play(StandingFireState, 1, start);
    }

    private void ResumeMovingShot()
    {
        if (!IsStandingFire) return;
        IsStandingFire = false;
        if (shotActive) PlayUpperBodyShot(shotMode);
    }

    private void PlayUpperBodyShot(FireMode mode)
    {
        // Sampled firing frames of the existing clips: Single .25s / .5s,
        // Burst .20s / .5s, Auto 1/30s / (1/3)s. Skip the preparation pose.
        string state = mode == FireMode.Single ? "Shoot_SingleShot_AR"
            : mode == FireMode.Burst ? "Shoot_BurstShot_AR" : "Shoot_Autoshot_AR";
        float normalizedTime = mode == FireMode.Single ? .5f : mode == FireMode.Burst ? .4f : .1f;
        if (profile != null) normalizedTime = mode == FireMode.Single ? profile.singleShotStart : mode == FireMode.Burst ? profile.burstShotStart : profile.autoShotStart;
        currentAnimations[1] = state;
        targetLayerWeights[1] = 1f;
        // The whole masked upper body owns the first firing frame, including the torso.
        animator.SetLayerWeight(1, controller != null && controller.IsAirborne ? airborneUpperBodyWeight : 1f);
        animator.Play(state, 1, normalizedTime);
    }

    // 【全新方法】：停止某一层（通过平滑降权重的方式，将控制权还给 Base Layer）
    public void StopLayer(int layer)
    {
        if (layer > 0)
        {
            if (layer == 1)
            {
                shotActive = false;
                if (IsStandingFire) Play(MovementStateName(movement), 0, quickTransitionDuration);
                IsStandingFire = false;
            }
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
        hitRemaining = 0f;
        shotActive = IsStandingFire = false;
        movement = PlayerMovementAnimation.Idle;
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
