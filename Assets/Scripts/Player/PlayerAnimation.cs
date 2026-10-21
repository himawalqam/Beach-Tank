using UnityEngine;

[RequireComponent(typeof(Animator))]
public class PlayerAnimation : MonoBehaviour
{
    [Header("动画层混合")]
    [SerializeField, Min(0.01f)]
    private float layerFadeSpeed = 5f;
    [SerializeField, Range(0f, 1f)]
    private float airborneUpperBodyWeight = 0.5f;
    [SerializeField]
    private PlayerAnimationProfile profile;
    [SerializeField]
    private bool nativeWeaponAnimations;
    [SerializeField]
    private AnimationCurve nativeIdleBodyX;
    [SerializeField]
    private AnimationCurve nativeIdleBodyY;
    [SerializeField]
    private AnimationCurve nativeIdleBodyZ;
    [SerializeField]
    private AnimationCurve nativeIdleBodyW;

    public PlayerAnimationProfile Profile => profile;

    public bool UsesNativeWeaponAnimations => nativeWeaponAnimations;

    public bool UsesAnimatorGraph { get; private set; }

    public const string StandingFireState = "StandingFire_AR";
    public const string NativeIdleFireState = "IdleFire_WalkUpper_AR";
    public const string GetHitState = "GetHit";
    public const float GetHitDuration = 0.65f;

    public bool IsGettingHit => hitRemaining > 0f;

    public bool IsStandingFire { get; private set; }

    private Animator animator;
    private PlayerCombat combat;
    private PlayerController controller;
    private Health health;
    private Transform nativeSpine;
    private Transform nativeHips;
    private bool hasDirectionalWalk;
    private bool shotActive;
    private bool reloadRequested;
    private bool deadRequested;
    private float hitRemaining;
    private FireMode shotMode;
    private PlayerMovementAnimation movement = PlayerMovementAnimation.Idle;
    private static readonly int MoveX = Animator.StringToHash("MoveX");
    private static readonly int MoveZ = Animator.StringToHash("MoveZ");
    private static readonly int Movement = Animator.StringToHash("Movement");
    private static readonly int Firing = Animator.StringToHash("Firing");
    private static readonly int Mode = Animator.StringToHash("FireMode");
    private static readonly int Aiming = Animator.StringToHash("Aiming");
    private static readonly int Reloading = Animator.StringToHash("Reloading");
    private static readonly int Dead = Animator.StringToHash("Dead");
    private static readonly int GettingHit = Animator.StringToHash("GettingHit");
    private static readonly int HasWeapon = Animator.StringToHash("HasWeapon");
    private static readonly int ArmsOnly = Animator.StringToHash("ArmsOnly");
    private static readonly int ShotOffset = Animator.StringToHash("ShotOffset");
    private static readonly int BaseShot = Animator.StringToHash("BaseShot");
    private static readonly int UpperShot = Animator.StringToHash("UpperShot");
    private static readonly int Hit = Animator.StringToHash("Hit");
    private static readonly int NativeIdleShot = Animator.StringToHash(NativeIdleFireState);
    private static readonly int StandingShot = Animator.StringToHash(StandingFireState);
    private static readonly int SingleShot = Animator.StringToHash("Shoot_SingleShot_AR");
    private static readonly int BurstShot = Animator.StringToHash("Shoot_BurstShot_AR");
    private static readonly int AutoShot = Animator.StringToHash("Shoot_Autoshot_AR");

    private bool IsDead => deadRequested || health != null && health.IsDead;

    private bool IsReloading => reloadRequested || combat != null && combat.IsReloading;

    public bool IsWeaponFiring => animator != null && !IsGettingHit && !IsReloading && !IsDead && (shotActive || combat != null && combat.IsShooting || animator.layerCount > 1 && animator.GetLayerWeight(1) > 0.001f && (IsShotState(animator.GetCurrentAnimatorStateInfo(1).shortNameHash) || animator.IsInTransition(1) && IsShotState(animator.GetNextAnimatorStateInfo(1).shortNameHash)));

    private static bool IsShotState(int hash) => hash == SingleShot || hash == BurstShot || hash == AutoShot || hash == StandingShot || hash == NativeIdleShot;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        combat = GetComponent<PlayerCombat>();
        controller = GetComponent<PlayerController>();
        health = GetComponent<Health>();
        if (nativeWeaponAnimations)
        {
            nativeSpine = animator.GetBoneTransform(HumanBodyBones.Spine);
            nativeHips = animator.GetBoneTransform(HumanBodyBones.Hips);
        }

        hasDirectionalWalk = animator.HasState(0, Animator.StringToHash(MovementStateName(PlayerMovementAnimation.Walk)));
        UsesAnimatorGraph = false;
        foreach (var parameter in animator.parameters)
        {
            if (parameter.nameHash == Movement && parameter.type == AnimatorControllerParameterType.Int)
            {
                UsesAnimatorGraph = true;
                break;
            }
        }

        if (!UsesAnimatorGraph)
        {
            if (Application.isPlaying)
            {
                Debug.LogError("Player Animator is missing its parameter-driven graph.", this);
            }

            return;
        }

        animator.SetBool("GraphEnabled", true);
        PublishParameters();
    }

    public string MovementStateName(PlayerMovementAnimation state)
    {
        if (nativeWeaponAnimations && state == PlayerMovementAnimation.Fall) return "Jump";
        if (profile != null) return profile.State(state);
        switch (state)
        {
            case PlayerMovementAnimation.Walk:
                return nativeWeaponAnimations ? "DirectionalWalk" : "Walk";
            case PlayerMovementAnimation.Run:
                return nativeWeaponAnimations ? "Run_guard_AR" : "Run";
            case PlayerMovementAnimation.Jump:
                return "Jump";
            case PlayerMovementAnimation.Fall:
                return "Fall";
            case PlayerMovementAnimation.Crouch:
                return nativeWeaponAnimations ? "Idle_Ducking_AR" : "Crouch";
            default:
                return nativeWeaponAnimations ? "Idle_Guard_AR" : "Idle";
        }
    }

    public void PlayMovement(PlayerMovementAnimation state, bool force = false)
    {
        movement = state;
        PublishParameters();
    }

    public void PlayLocomotion(Vector2 direction)
    {
        movement = PlayerMovementAnimation.Walk;
        if (UsesAnimatorGraph && hasDirectionalWalk)
        {
            animator.SetFloat(MoveX, direction.x, 0.08f, Time.deltaTime);
            animator.SetFloat(MoveZ, direction.y, 0.08f, Time.deltaTime);
        }

        PublishParameters();
    }

    private void Update() => StepLayerWeights(Time.deltaTime);

    public void StepLayerWeights(float deltaTime)
    {
        if (animator == null) return;
        hitRemaining = IsDead ? 0f : Mathf.Max(0f, hitRemaining - Mathf.Max(0f, deltaTime));
        PublishParameters();
        if (animator.layerCount < 2) return;
        if (IsDead || IsGettingHit)
        {
            animator.SetLayerWeight(1, 0f);
            return;
        }

        bool aiming = controller != null && controller.IsAiming;
        float target = nativeWeaponAnimations ? (shotActive || IsReloading || aiming ? 1f : 0f) : combat != null && combat.HasEquippedWeapon ? 1f : 0f;
        if (controller != null && controller.IsAirborne)
        {
            target *= nativeWeaponAnimations ? (IsWeaponFiring ? 1f : 0f) : airborneUpperBodyWeight;
        }

        animator.SetLayerWeight(1, Mathf.MoveTowards(animator.GetLayerWeight(1), target, layerFadeSpeed * Mathf.Max(0f, deltaTime)));
    }

    private void PublishParameters()
    {
        IsStandingFire = !nativeWeaponAnimations && (profile == null || !profile.armsOnlyFire) && shotActive && movement == PlayerMovementAnimation.Idle && !IsDead && !IsGettingHit && !IsReloading;
        if (!UsesAnimatorGraph) return;
        animator.SetInteger(Movement, (int)movement);
        animator.SetInteger(Mode, (int)shotMode);
        animator.SetBool(Firing, shotActive && !IsDead && !IsGettingHit && !IsReloading);
        animator.SetBool(Aiming, controller != null && controller.IsAiming);
        animator.SetBool(Reloading, IsReloading && !IsDead);
        animator.SetBool(Dead, IsDead);
        animator.SetBool(GettingHit, IsGettingHit && !IsDead);
        animator.SetBool(HasWeapon, combat != null && combat.HasEquippedWeapon);
        animator.SetBool(ArmsOnly, nativeWeaponAnimations || profile != null && profile.armsOnlyFire);
        float offset = shotMode == FireMode.Single ? 0.5f : shotMode == FireMode.Burst ? 0.4f : 0.1f;
        if (profile != null)
        {
            offset = IsStandingFire ? profile.standingShotStart : shotMode == FireMode.Single ? profile.singleShotStart : shotMode == FireMode.Burst ? profile.burstShotStart : profile.autoShotStart;
        }
        else if (IsStandingFire)
        {
            offset = 0.1f;
        }

        animator.SetFloat(ShotOffset, nativeWeaponAnimations ? 0f : offset);
    }

    public void PlayShot(FireMode mode)
    {
        if (IsGettingHit || IsDead || IsReloading) return;
        shotActive = true;
        shotMode = mode;
        PublishParameters();
        if (!UsesAnimatorGraph) return;
        animator.ResetTrigger(BaseShot);
        animator.ResetTrigger(UpperShot);
        animator.SetTrigger(BaseShot);
        animator.SetTrigger(UpperShot);
        if (animator.layerCount > 1)
        {
            animator.SetLayerWeight(
                1,
                controller != null && controller.IsAirborne ? (nativeWeaponAnimations ? 1f : airborneUpperBodyWeight) : 1f
            );
        }
    }

    public bool PlayGetHit()
    {
        if (animator == null || IsDead || health != null && health.CurrentHealth <= 0f || !animator.HasState(0, Animator.StringToHash(GetHitState)))
        {
            return false;
        }

        hitRemaining = GetHitDuration;
        shotActive = false;
        PublishParameters();
        if (UsesAnimatorGraph)
        {
            animator.ResetTrigger(Hit);
            animator.SetTrigger(Hit);
        }

        if (animator.layerCount > 1)
        {
            animator.SetLayerWeight(1, 0f);
        }

        return true;
    }

    // Combat publishes intent; state selection and blend timing live in the Animator graph.
    public void Play(
        string animationName,
        int layer = 0,
        float transitionDuration = -1f,
        float normalizedTime = 0f
    ) => RequestState(animationName, layer);

    public void PlayForce(
        string animationName,
        int layer = 0,
        float transitionDuration = -1f,
        float normalizedTime = 0f
    ) => RequestState(animationName, layer);

    private void RequestState(string name, int layer)
    {
        if (name == "Die")
        {
            hitRemaining = 0f;
            deadRequested = true;
            shotActive = reloadRequested = false;
            PublishParameters();
            return;
        }

        if (IsGettingHit || IsDead) return;
        if (name == GetHitState)
        {
            PlayGetHit();
            return;
        }

        if (layer > 0)
        {
            if (name == "Reload")
            {
                shotActive = false;
                reloadRequested = true;
                if (nativeWeaponAnimations && UsesAnimatorGraph)
                {
                    animator.SetFloat("NativeReloadSpeed", 2.666667f / Mathf.Max(0.01f, combat.ReloadDuration));
                }

                PublishParameters();
                return;
            }

            if (name == "Empty" || name == "Idle_Shoot_Ar")
            {
                StopLayer(layer);
                return;
            }

            PlayShot(name == "Shoot_SingleShot_AR" ? FireMode.Single : name == "Shoot_BurstShot_AR" ? FireMode.Burst : FireMode.Auto);
            return;
        }

        foreach (PlayerMovementAnimation state in System.Enum.GetValues(typeof(PlayerMovementAnimation)))
        {
            if (name == MovementStateName(state))
            {
                PlayMovement(state);
                return;
            }
        }

        if (name.StartsWith("Walk"))
        {
            PlayLocomotion(name.Contains("Left") ? Vector2.left : name.Contains("Right") ? Vector2.right : name.Contains("Back") ? Vector2.down : Vector2.up);
        }
    }

    public void StopLayer(int layer)
    {
        if (layer != 1) return;
        shotActive = reloadRequested = false;
        if (UsesAnimatorGraph)
        {
            animator.ResetTrigger(BaseShot);
            animator.ResetTrigger(UpperShot);
        }

        PublishParameters();
    }

    private void OnDisable() => hitRemaining = 0f;

    public bool IsAnimationFinished(int layer = 0)
    {
        var state = animator.GetCurrentAnimatorStateInfo(layer);
        return state.normalizedTime >= 1f && !animator.IsInTransition(layer);
    }

    public void ResetForRun()
    {
        hitRemaining = 0f;
        shotActive = reloadRequested = deadRequested = IsStandingFire = false;
        movement = PlayerMovementAnimation.Idle;
        animator.Rebind();
        if (UsesAnimatorGraph)
        {
            animator.SetBool("GraphEnabled", true);
            PublishParameters();
        }

        animator.SetLayerWeight(0, 1f);
        if (animator.layerCount > 1)
        {
            animator.SetLayerWeight(1, 0f);
        }

        animator.Update(0f);
    }

    public void AlignNativeIdleUpperBody(Transform rightWeapon, Transform leftWeapon)
    {
        if (!nativeWeaponAnimations || nativeSpine == null || nativeHips == null || nativeIdleBodyW == null || nativeIdleBodyW.length == 0)
        {
            return;
        }

        float weight = animator.GetLayerWeight(1);
        var state = animator.GetCurrentAnimatorStateInfo(1);
        if (animator.IsInTransition(1))
        {
            var next = animator.GetNextAnimatorStateInfo(1);
            float blend = animator.GetAnimatorTransitionInfo(1).normalizedTime;
            if (next.shortNameHash == NativeIdleShot)
            {
                state = next;
                weight *= blend;
            }
            else if (state.shortNameHash == NativeIdleShot)
            {
                weight *= 1f - blend;
            }
            else
            {
                return;
            }
        }
        else if (state.shortNameHash != NativeIdleShot) return;
        if (weight <= 0.001f) return;
        float time = Mathf.Repeat(state.normalizedTime, 1f);
        Quaternion authoredHips = new Quaternion(
            nativeIdleBodyX.Evaluate(time),
            nativeIdleBodyY.Evaluate(time),
            nativeIdleBodyZ.Evaluate(time),
            nativeIdleBodyW.Evaluate(time)
        ).normalized;
        // The upper mask excludes root orientation. Restore the walking orientation above the idle hips only.
        Quaternion correction = Quaternion.Slerp(
            Quaternion.identity,
            transform.rotation * authoredHips * Quaternion.Inverse(nativeHips.rotation),
            Mathf.Clamp01(weight)
        );
        Vector3 pivot = nativeHips.position;
        nativeSpine.SetPositionAndRotation(pivot + correction * (nativeSpine.position - pivot), correction * nativeSpine.rotation);
        if (rightWeapon != null)
        {
            rightWeapon.SetPositionAndRotation(pivot + correction * (rightWeapon.position - pivot), correction * rightWeapon.rotation);
        }

        if (leftWeapon != null)
        {
            leftWeapon.SetPositionAndRotation(pivot + correction * (leftWeapon.position - pivot), correction * leftWeapon.rotation);
        }
    }
}
