using UnityEngine;

/// <summary>
/// XZ limits shared by spawning and navigation. Walls are static scene colliders.
/// </summary>
public sealed class ArenaBoundary : MonoBehaviour
{
    [SerializeField]
    private Bounds playableBounds;

    public Bounds PlayableBounds => playableBounds;

    public Vector3 Clamp(Vector3 point, float margin = 1f)
    {
        Vector3 min = playableBounds.min;
        Vector3 max = playableBounds.max;
        point.x = Mathf.Clamp(point.x, min.x + margin, max.x - margin);
        point.z = Mathf.Clamp(point.z, min.z + margin, max.z - margin);
        return point;
    }

    public bool Contains(Vector3 point, float margin = 1f)
    {
        Vector3 clamped = Clamp(point, margin);
        return Mathf.Abs(point.x - clamped.x) < 0.01f && Mathf.Abs(point.z - clamped.z) < 0.01f;
    }
}
