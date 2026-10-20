using UnityEngine;

public enum PlayerMovementAnimation { Idle, Walk, Run, Jump, Fall, Crouch }

/// <summary>Per-avatar presentation configuration; physics, combat and saves stay shared.</summary>
[CreateAssetMenu(menuName = "Beach/Player Animation Profile")]
public sealed class PlayerAnimationProfile : ScriptableObject
{
    public string idleState = "Idle", walkState = "Walk", runState = "Run";
    public string jumpState = "Jump", fallState = "Fall", crouchState = "Crouch";
    public AnimationClip idle, walk, walkBack, run, jump, fall, crouch;
    public bool armsOnlyFire;
    [Range(0f, 1f)] public float singleShotStart = .5f, burstShotStart = .4f, autoShotStart = .1f, standingShotStart = .1f;
    public string State(PlayerMovementAnimation movement)
    {
        switch (movement)
        {
            case PlayerMovementAnimation.Walk: return walkState;
            case PlayerMovementAnimation.Run: return runState;
            case PlayerMovementAnimation.Jump: return jumpState;
            case PlayerMovementAnimation.Fall: return fallState;
            case PlayerMovementAnimation.Crouch: return crouchState;
            default: return idleState;
        }
    }
}
