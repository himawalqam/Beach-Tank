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
    private readonly float windupDuration;
    private readonly float coolingDuration;
    private readonly float reloadDuration;

    public BeachBatteryPhase Phase { get; private set; }
    public float Remaining { get; private set; }
    public int ShotsFired { get; private set; }
    public int Interruptions { get; private set; }
    public bool CoreExposed => Phase == BeachBatteryPhase.Cooling;
    public float WindupDuration => windupDuration;

    public BeachBatteryCycle(float arrivalDelay, bool firstLesson = false)
    {
        windupDuration = firstLesson ? 7f : WindupSeconds;
        coolingDuration = firstLesson ? 9f : CoolingSeconds;
        reloadDuration = firstLesson ? 4f : ReloadSeconds;
        Phase = BeachBatteryPhase.Arrival;
        Remaining = Math.Max(0f, arrivalDelay);
    }

    public bool Interrupt()
    {
        if (Phase != BeachBatteryPhase.Windup) return false;
        Interruptions++;
        Phase = BeachBatteryPhase.Cooling;
        Remaining = coolingDuration;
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
                    Remaining = windupDuration;
                    onWindup?.Invoke();
                    break;
                case BeachBatteryPhase.Windup:
                    ShotsFired++;
                    Phase = BeachBatteryPhase.Cooling;
                    Remaining = coolingDuration;
                    onShot?.Invoke();
                    break;
                case BeachBatteryPhase.Cooling:
                    Phase = BeachBatteryPhase.Reload;
                    Remaining = reloadDuration;
                    break;
                default:
                    return;
            }
            if (Phase == BeachBatteryPhase.Destroyed) return;
        }
        Remaining -= delta;
    }
}
