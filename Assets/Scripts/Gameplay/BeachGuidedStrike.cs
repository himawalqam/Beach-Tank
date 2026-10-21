using UnityEngine;

public enum BeachStrikePhase
{
    Idle,
    Tracking,
    Locked,
    Released
}

/// <summary>
/// One attack at a time: tracking changes the aim, lock freezes it for the full escape interval.
/// </summary>
public sealed class BeachGuidedStrike
{
    public BeachStrikePhase Phase { get; private set; }
    public Vector3 Point { get; private set; }
    public int Identity { get; private set; }
    public float Remaining { get; private set; }

    private float lockDuration;

    public void Begin(Vector3 point, float warning = 1.4f)
    {
        Identity++;
        Point = point;
        Phase = BeachStrikePhase.Tracking;
        Remaining = 0.65f;
        lockDuration = Mathf.Max(1.2f, warning);
    }

    public void Tick(float delta, Vector3 trackingPoint)
    {
        if (delta <= 0f || float.IsNaN(delta) || float.IsInfinity(delta)) return;
        if (Phase == BeachStrikePhase.Tracking)
        {
            Point = trackingPoint;
            Remaining -= delta;
            if (Remaining <= 0f)
            {
                Phase = BeachStrikePhase.Locked;
                Remaining = lockDuration;
            }
        }
        else if (Phase == BeachStrikePhase.Locked)
        {
            Remaining -= delta;
            if (Remaining <= 0f)
            {
                Remaining = 0f;
                Phase = BeachStrikePhase.Released;
            }
        }
    }

    public void Cancel()
    {
        Phase = BeachStrikePhase.Idle;
        Remaining = 0f;
    }
}
