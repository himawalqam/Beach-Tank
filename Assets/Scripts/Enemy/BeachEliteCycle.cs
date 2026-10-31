using System;

/// <summary>Scaled-time clock shared by the three cancellable specialist actions.</summary>
public sealed class BeachEliteCycle
{
    public const int Idle = 0;
    public const int Windup = 1;
    public const int Travelling = 2;
    public const int Recovery = 3;

    public int Phase { get; private set; }
    public float Remaining { get; private set; }
    public bool Ready => Phase == Idle;

    public void Reset(float recovery)
    {
        Begin(recovery > 0f ? Recovery : Idle, recovery);
    }

    public void Begin(int phase, float duration)
    {
        Phase = phase;
        Remaining = float.IsNaN(duration) || float.IsInfinity(duration) ? 0f : Math.Max(0f, duration);
    }

    public bool Advance(float delta)
    {
        if (delta <= 0f || float.IsNaN(delta) || float.IsInfinity(delta) || Remaining <= 0f) return false;
        Remaining = Math.Max(0f, Remaining - delta);
        if (Remaining > 0f) return false;
        if (Phase == Recovery) Phase = Idle;
        return true;
    }
}
