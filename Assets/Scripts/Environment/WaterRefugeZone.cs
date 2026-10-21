using UnityEngine;

/// <summary>
/// Probe the actual two-level water mesh, not its whole bounding box.
/// </summary>
public sealed class WaterRefugeZone : MonoBehaviour
{
    [SerializeField]
    private MeshCollider surfaceProbe;
    [SerializeField]
    private BoxCollider refugeVolume;
    [SerializeField, Min(0f)]
    private float entryDepth = 0.06f;
    [SerializeField, Min(0f)]
    private float exitTolerance = 0.08f;

    public MeshCollider SurfaceProbe => surfaceProbe;

    public bool TryRaycastSurface(Ray ray, float distance, out RaycastHit hit)
    {
        hit = default;
        if (!isActiveAndEnabled || surfaceProbe == null || !surfaceProbe.enabled || distance <= 0f) return false;
        if (surfaceProbe.Raycast(ray, out hit, distance)) return true;
        // A shot leaving the water meets the back of this one-sided surface mesh.
        if (!surfaceProbe.Raycast(new Ray(ray.GetPoint(distance), -ray.direction), out hit, distance)) return false;
        hit.distance = distance - hit.distance;
        return true;
    }

    // Navigation must not use the player's submerged-feet hysteresis: the baked mesh can sit
    // slightly ABOVE a rendered shoreline. Keep a dry buffer for agents' radii/avoidance.
    public bool IsWaterGround(Vector3 ground, float surfaceTolerance = 0.25f)
    {
        Vector3 surface;
        return TryGetSurfacePoint(ground, out surface) && ground.y <= surface.y + surfaceTolerance;
    }

    public bool IsDryGround(Vector3 ground, float shoreClearance = 1.25f)
    {
        if (IsWaterGround(ground)) return false;
        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.PI * 0.25f;
            Vector3 sample = ground + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * shoreClearance;
            if (IsWaterGround(sample)) return false;
        }

        return true;
    }

    public bool ContainsFeet(Vector3 feet, bool previouslyInside = false)
    {
        if (surfaceProbe == null || refugeVolume == null || !isActiveAndEnabled) return false;
        Bounds bounds = refugeVolume.bounds;
        if (feet.x < bounds.min.x || feet.x > bounds.max.x || feet.z < bounds.min.z || feet.z > bounds.max.z || feet.y < bounds.min.y)
        {
            return false;
        }

        Vector3 surface;
        return TryGetSurfacePoint(feet, out surface) && feet.y <= surface.y + (previouslyInside ? exitTolerance : -entryDepth);
    }

    public bool TryGetSurfacePoint(Vector3 point, out Vector3 surface)
    {
        surface = point;
        if (surfaceProbe == null || refugeVolume == null || !isActiveAndEnabled) return false;
        float top = surfaceProbe.bounds.max.y + 2f;
        RaycastHit hit;
        if (!surfaceProbe.Raycast(new Ray(new Vector3(point.x, top, point.z), Vector3.down), out hit, top - refugeVolume.bounds.min.y + 1f))
        {
            return false;
        }

        surface = hit.point;
        return true;
    }
}
