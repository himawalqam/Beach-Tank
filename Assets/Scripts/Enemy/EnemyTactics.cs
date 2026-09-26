using UnityEngine;

/// <summary>Original steering helpers inspired by Reynolds separation and DetourCrowd profiles.</summary>
public static class EnemyTactics
{
    public enum Role { Skirmisher, Flanker, Sentinel }
    public static Vector3 Slot(Vector3 center, int identity, float radius, float angleOffset)
    {
        float angle = (identity * 137.50776f + angleOffset) * Mathf.Deg2Rad;
        return center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
    }
    public static Vector3 Separation(Vector3 self, Vector3 neighbor, int selfId, int neighborId, float radius)
    {
        Vector3 delta = self - neighbor;
        delta.y = 0f;
        float distance = delta.magnitude;
        if (distance >= radius) return Vector3.zero;
        if (distance < 0.01f)
        {
            float angle = Mathf.Min(selfId, neighborId) * 137.50776f * Mathf.Deg2Rad;
            delta = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (selfId < neighborId ? 1f : -1f);
        }
        else delta /= distance;
        return delta * (1f - distance / radius);
    }
}
