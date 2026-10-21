using UnityEngine;

public enum PlayerMovementAnimation
{
    Idle,
    Walk,
    Run,
    Jump,
    Fall,
    Crouch
}

/// <summary>
/// Per-avatar presentation configuration; physics, combat and saves stay shared.
/// </summary>
[CreateAssetMenu(menuName = "Beach/Player Animation Profile")]
public sealed class PlayerAnimationProfile : ScriptableObject
{
    public string idleState = "Idle";
    public string walkState = "Walk";
    public string runState = "Run";
    public string jumpState = "Jump";
    public string fallState = "Fall";
    public string crouchState = "Crouch";
    public AnimationClip idle;
    public AnimationClip walk;
    public AnimationClip walkBack;
    public AnimationClip run;
    public AnimationClip jump;
    public AnimationClip fall;
    public AnimationClip crouch;
    public bool armsOnlyFire;
    [Range(0f, 1f)]
    public float singleShotStart = 0.5f;
    [Range(0f, 1f)]
    public float burstShotStart = 0.4f;
    [Range(0f, 1f)]
    public float autoShotStart = 0.1f;
    [Range(0f, 1f)]
    public float standingShotStart = 0.1f;

    public string State(PlayerMovementAnimation movement)
    {
        switch (movement)
        {
            case PlayerMovementAnimation.Walk:
                return walkState;
            case PlayerMovementAnimation.Run:
                return runState;
            case PlayerMovementAnimation.Jump:
                return jumpState;
            case PlayerMovementAnimation.Fall:
                return fallState;
            case PlayerMovementAnimation.Crouch:
                return crouchState;
            default:
                return idleState;
        }
    }
}
