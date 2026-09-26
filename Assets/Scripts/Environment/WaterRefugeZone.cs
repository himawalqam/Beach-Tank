using UnityEngine;

/// <summary>Probe the actual two-level water mesh, not its whole bounding box.</summary>
public sealed class WaterRefugeZone : MonoBehaviour
{
    [SerializeField] private MeshCollider surfaceProbe;
    [SerializeField] private BoxCollider refugeVolume;
    [SerializeField, Min(0f)] private float entryDepth = 0.06f;
    [SerializeField, Min(0f)] private float exitTolerance = 0.08f;
    public MeshCollider SurfaceProbe => surfaceProbe;

    public bool ContainsFeet(Vector3 feet, bool previouslyInside = false)
    {
        if (surfaceProbe == null || refugeVolume == null || !isActiveAndEnabled) return false;
        Bounds bounds = refugeVolume.bounds;
        if (feet.x < bounds.min.x || feet.x > bounds.max.x || feet.z < bounds.min.z
            || feet.z > bounds.max.z || feet.y < bounds.min.y) return false;
        Vector3 surface;
        return TryGetSurfacePoint(feet, out surface)
            && feet.y <= surface.y + (previouslyInside ? exitTolerance : -entryDepth);
    }

    public bool TryGetSurfacePoint(Vector3 point, out Vector3 surface)
    {
        surface = point;
        if (surfaceProbe == null || refugeVolume == null || !isActiveAndEnabled) return false;
        float top = surfaceProbe.bounds.max.y + 2f;
        RaycastHit hit;
        if (!surfaceProbe.Raycast(new Ray(new Vector3(point.x, top, point.z), Vector3.down),
            out hit, top - refugeVolume.bounds.min.y + 1f)) return false;
        surface = hit.point;
        return true;
    }
}
