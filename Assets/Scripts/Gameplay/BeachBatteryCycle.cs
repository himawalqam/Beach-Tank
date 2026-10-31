using System;

public enum BeachBatteryPhase
{
    Arrival,
    Windup,
    Cooling,
    Reload,
    Destroyed
}

/// <summary>Scaled mission time drives every artillery window, including interruptions.</summary>
public sealed class BeachBatteryCycle
{
    public const float WindupSeconds = 5f;
    public const float CoolingSeconds = 6f;
    public const float ReloadSeconds = 1f;

    public BeachBatteryPhase Phase { get; private set; }
    public float Remaining { get; private set; }
    public int ShotsFired { get; private set; }
    public int Interruptions { get; private set; }
    public bool CoreExposed => Phase == BeachBatteryPhase.Cooling;

    public BeachBatteryCycle(float arrivalDelay)
    {
        Phase = BeachBatteryPhase.Arrival;
        Remaining = Math.Max(0f, arrivalDelay);
    }

    public bool Interrupt()
    {
        if (Phase != BeachBatteryPhase.Windup) return false;
        Interruptions++;
        Phase = BeachBatteryPhase.Cooling;
        Remaining = CoolingSeconds;
        return true;
    }

    public void Destroy()
    {
        Phase = BeachBatteryPhase.Destroyed;
        Remaining = 0f;
    }

    public void Tick(float delta, Action onShot = null, Action onWindup = null)
    {
        if (Phase == BeachBatteryPhase.Destroyed || delta <= 0f || float.IsNaN(delta) || float.IsInfinity(delta)) return;
        // A bounded caller clock may cross several phases after a slow frame.
        while (delta >= Remaining)
        {
            delta -= Remaining;
            switch (Phase)
            {
                case BeachBatteryPhase.Arrival:
                case BeachBatteryPhase.Reload:
                    Phase = BeachBatteryPhase.Windup;
                    Remaining = WindupSeconds;
                    onWindup?.Invoke();
                    break;
                case BeachBatteryPhase.Windup:
                    ShotsFired++;
                    Phase = BeachBatteryPhase.Cooling;
                    Remaining = CoolingSeconds;
                    onShot?.Invoke();
                    break;
                case BeachBatteryPhase.Cooling:
                    Phase = BeachBatteryPhase.Reload;
                    Remaining = ReloadSeconds;
                    break;
                default:
                    return;
            }
            if (Phase == BeachBatteryPhase.Destroyed) return;
        }
        Remaining -= delta;
    }
}
