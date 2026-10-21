using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Prefab configuration, not object names/tags. Navigation remains on the existing baked mesh.
/// </summary>
[DisallowMultipleComponent]
public sealed class EnemyHabitat : MonoBehaviour
{
    public enum Region
    {
        Land,
        Water
    }

    [SerializeField]
    private Region region = Region.Land;
    [SerializeField, Min(0f)]
    private float spawnWeight = 1f;
    [SerializeField, Min(1)]
    private int populationLimit = 8;
    [SerializeField]
    private Vector2 spawnDistance = new Vector2(15f, 25f);
    [SerializeField]
    private Vector2 flightHeightRange = new Vector2(0.8f, 2.4f);
    [SerializeField]
    private bool groundedMovement;
    [SerializeField, Range(1, 25)]
    private int unlockChapter = 1;
    [SerializeField, Min(0.5f)]
    private float shoreClearance = 1.25f;
    private static WaterRefugeZone cachedZone;
    private static Vector3[] waterPoints;
    private static Vector3[] landPoints;
    private Vector3[] corners = new Vector3[32];

    public Region Habitat => region;

    public bool IsWater => region == Region.Water;

    public int UnlockChapter => unlockChapter;

    public float SpawnWeight => spawnWeight;

    public int PopulationLimit => populationLimit;

    public Vector2 SpawnDistance => spawnDistance;

    public bool GroundedMovement => groundedMovement;

    public Vector2 FlightHeightRange => groundedMovement ? Vector2.zero : flightHeightRange;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache()
    {
        cachedZone = null;
        waterPoints = landPoints = null;
    }

    public static void Prime(WaterRefugeZone zone)
    {
        if (waterPoints != null && cachedZone == zone && waterPoints.Length + landPoints.Length > 0) return;
        var wet = new List<Vector3>();
        var dry = new List<Vector3>();
        foreach (Vector3 point in NavMesh.CalculateTriangulation().vertices)
        {
            if (zone != null && zone.IsWaterGround(point))
            {
                wet.Add(point);
            }
            else if (zone == null || zone.IsDryGround(point))
            {
                dry.Add(point);
            }
        }

        cachedZone = zone;
        waterPoints = wet.ToArray();
        landPoints = dry.ToArray();
    }

    public bool Allows(Vector3 ground, WaterRefugeZone zone, ArenaBoundary arena = null)
    {
        if (arena != null && !arena.Contains(ground, 1.5f)) return false;
        // Missing water configuration must never admit sea enemies into an arbitrary habitat.
        if (zone == null) return !IsWater;
        return IsWater ? zone.IsWaterGround(ground) : zone.IsDryGround(ground, shoreClearance);
    }

    public bool TryProject(
        Vector3 desired,
        WaterRefugeZone zone,
        ArenaBoundary arena,
        int areaMask,
        out Vector3 ground,
        float maxDistance = 18f
    )
    {
        ground = desired;
        if (arena != null)
        {
            desired = arena.Clamp(desired, 2f);
        }

        NavMeshHit hit;
        if (NavMesh.SamplePosition(desired, out hit, 4f, areaMask) && Allows(hit.position, zone, arena))
        {
            ground = hit.position;
            return true;
        }

        Prime(zone);
        var points = IsWater ? waterPoints : landPoints;
        float best = maxDistance * maxDistance;
        bool found = false;
        foreach (Vector3 point in points)
        {
            Vector3 delta = point - desired;
            delta.y = 0f;
            if (delta.sqrMagnitude >= best) continue;
            if (!Allows(point, zone, arena)) continue;
            best = delta.sqrMagnitude;
            ground = point;
            found = true;
        }

        return found;
    }

    public bool AllowsPath(NavMeshPath path, WaterRefugeZone zone, ArenaBoundary arena)
    {
        int count = path.GetCornersNonAlloc(corners);
        while (count == corners.Length && corners.Length < 128)
        {
            System.Array.Resize(ref corners, corners.Length * 2);
            count = path.GetCornersNonAlloc(corners);
        }

        if (count == 0 || count == corners.Length) return false;
        for (int i = 0; i < count; i++)
        {
            if (!Allows(corners[i], zone, arena)) return false;
            if (i == 0) continue;
            int steps = Mathf.CeilToInt(Vector3.Distance(corners[i - 1], corners[i]) / 1.25f);
            for (int j = 1; j < steps; j++)
            {
                if (!Allows(Vector3.Lerp(corners[i - 1], corners[i], j / (float)steps), zone, arena)) return false;
            }
        }

        return true;
    }

    private void OnValidate()
    {
        shoreClearance = Mathf.Max(0.5f, shoreClearance);
        spawnDistance.x = Mathf.Max(2f, spawnDistance.x);
        spawnDistance.y = Mathf.Max(spawnDistance.x, spawnDistance.y);
        flightHeightRange.x = Mathf.Max(0.4f, flightHeightRange.x);
        flightHeightRange.y = Mathf.Max(flightHeightRange.x, flightHeightRange.y);
    }
}
