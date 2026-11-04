using UnityEngine;

/// <summary>Bounded, deterministic tuning for the three replacement weapon slots.</summary>
public static class BeachExoticWeaponRules
{
    public const int StickyCapacity = 8;
    public const float StickyFuse = 1.1f;
    public const float StickyFlightLifetime = 4f;
    public const float StickySpeed = 25f;

    public static float ChargeDuration(int mastery, bool anchorModule) => 1.15f * (mastery >= 1 ? 0.9f : 1f) * (anchorModule ? 1.2f : 1f);

    public static float ChargeDamage(float charge) => Mathf.Lerp(0.3f, 2.15f, Mathf.Clamp01(charge));

    public static int ChargePierce(float charge, int mastery) => charge >= 0.99f ? (mastery >= 2 ? 3 : 2) : charge >= 0.5f ? 1 : 0;

    public static float PenetrationDamage(int targetIndex, int mastery) => Mathf.Pow(mastery >= 2 ? 0.84f : 0.72f, Mathf.Max(0, targetIndex));

    public static float RicochetDamage(int mastery) => mastery >= 3 ? 1.65f : 1.4f;

    public static float StickyRadius(int mastery) => mastery >= 3 ? 3.6f : 3.2f;

    public static float BlastDamage(float distance, float radius)
    {
        if (radius <= 0f || distance > radius) return 0f;
        return Mathf.Lerp(1f, 0.3f, Mathf.Clamp01(distance / radius));
    }

    public static Vector3 Reflect(Vector3 direction, Vector3 normal)
    {
        if (direction.sqrMagnitude < 0.0001f || normal.sqrMagnitude < 0.0001f) return Vector3.zero;
        return Vector3.Reflect(direction.normalized, normal.normalized).normalized;
    }
}

/// <summary>A release latch prevents a held trigger from resuming a cancelled charge.</summary>
public sealed class BeachWeaponCharge
{
    private float elapsed;
    private float duration = 1f;
    private bool requiresRelease;

    public bool Active { get; private set; }
    public float Progress => Active ? Mathf.Clamp01(elapsed / duration) : 0f;

    public bool Step(bool pressed, bool held, bool released, bool allowed, float delta, float chargeDuration, out float power)
    {
        power = 0f;
        duration = Mathf.Max(0.1f, chargeDuration);
        if (!held) requiresRelease = false;
        if (!allowed)
        {
            Cancel();
            return false;
        }

        if (pressed && !requiresRelease)
        {
            Active = true;
            elapsed = 0f;
        }

        if (!Active) return false;
        if (!held && !released)
        {
            Cancel();
            return false;
        }
        elapsed = Mathf.Min(duration, elapsed + Mathf.Max(0f, delta));
        if (!released) return false;
        power = Mathf.Clamp01(elapsed / duration);
        Active = false;
        elapsed = 0f;
        requiresRelease = true;
        return true;
    }

    public void Cancel()
    {
        if (Active) requiresRelease = true;
        Active = false;
        elapsed = 0f;
    }
}
