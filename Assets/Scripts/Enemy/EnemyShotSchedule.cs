using UnityEngine;

/// <summary>One attack owns one locked aim point and can release only once.</summary>
public sealed class EnemyShotSchedule
{
    public bool IsPending { get; private set; }
    public float NextAttackTime { get; private set; }
    private float releaseTime;
    private Vector3 lockedAimPoint;

    public void Reset(float nextAttackTime)
    {
        IsPending = false;
        NextAttackTime = nextAttackTime;
    }

    public bool TryBegin(float now, float interval, float windup, Vector3 aimPoint)
    {
        if (IsPending || now < NextAttackTime) return false;
        lockedAimPoint = aimPoint;
        releaseTime = now + Mathf.Max(0f, windup);
        NextAttackTime = now + Mathf.Max(0.1f, interval);
        IsPending = true;
        return true;
    }

    public bool TryRelease(float now, out Vector3 aimPoint)
    {
        aimPoint = lockedAimPoint;
        if (!IsPending || now < releaseTime) return false;
        IsPending = false; // Consume before applying damage or notifying effects.
        return true;
    }

    public void CancelPending() => IsPending = false;
    public void DelayUntil(float time) => NextAttackTime = Mathf.Max(NextAttackTime, time);
}
