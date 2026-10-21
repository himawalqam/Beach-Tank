using UnityEngine;

/// <summary>
/// One warned attack owns a fixed aim point, including every shot in its burst.
/// </summary>
public sealed class EnemyShotSchedule
{
    public bool IsPending { get; private set; }
    public float NextAttackTime { get; private set; }

    private float releaseTime;
    private Vector3 lockedAimPoint;
    private int shotsRemaining;
    private float burstInterval;

    public void Reset(float nextAttackTime)
    {
        IsPending = false;
        shotsRemaining = 0;
        NextAttackTime = nextAttackTime;
    }

    public bool TryBegin(float now, float interval, float windup, Vector3 aimPoint, int shots = 1, float shotInterval = 0.22f)
    {
        if (IsPending || now < NextAttackTime) return false;
        lockedAimPoint = aimPoint;
        releaseTime = now + Mathf.Max(0f, windup);
        shotsRemaining = Mathf.Clamp(shots, 1, 4);
        burstInterval = Mathf.Max(0.1f, shotInterval);
        NextAttackTime = now + Mathf.Max(interval, Mathf.Max(0f, windup) + (shotsRemaining - 1) * burstInterval + 0.2f);
        IsPending = true;
        return true;
    }

    public bool TryRelease(float now, out Vector3 aimPoint)
    {
        aimPoint = lockedAimPoint;
        if (!IsPending || now < releaseTime) return false;
        shotsRemaining--;
        IsPending = shotsRemaining > 0;
        // Consume before notifying effects; never retarget a burst.
        releaseTime = now + burstInterval;
        return true;
    }

    public void CancelPending()
    {
        IsPending = false;
        shotsRemaining = 0;
    }

    public void DelayUntil(float time) => NextAttackTime = Mathf.Max(NextAttackTime, time);
}
