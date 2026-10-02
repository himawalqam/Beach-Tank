using UnityEngine;

/// <summary>Touch distance uses the short screen axis, independent of landscape aspect ratio.</summary>
public static class BeachTouchMath
{
    public static Vector2 Stick(Vector2 displacement)
    {
        float length = Mathf.Min(1f, displacement.magnitude);
        if (length <= .1f) return Vector2.zero;
        return displacement.normalized * Mathf.InverseLerp(.1f, 1f, length);
    }
    public static bool ShouldRun(float amount, bool running) => amount >= (running ? .85f : .92f);
    public static Vector2 LookDelta(Vector2 pixels, int width, int height, float degrees)
        => pixels * (degrees / Mathf.Max(1, Mathf.Min(width, height)));
}
