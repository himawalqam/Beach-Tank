using System;
using UnityEngine;

/// <summary>
/// Scene-authored locations for the existing three-wave missions and reinforcement lanes.
/// </summary>
public sealed class BeachTownLayout : MonoBehaviour
{
    [Serializable]
    public sealed class Region
    {
        public string title;
        public Vector3 center;
        public float arrivalRadius = 16f;
        public Vector3[] objectivePoints;
        public Vector3[] facilityPoints;
        public Vector3 playerEntry;
        public bool hasPlayerEntry;
        public Vector3[] convoyPoints;
        public BeachSpawnGate[] gates;
        public BeachSpawnGate[] bossGates;
    }

    [Serializable]
    public sealed class ChapterRoute
    {
        public int chapter;
        public Vector3 entry;
        public int[] regions;
    }

    [SerializeField]
    private Region[] regions;
    [SerializeField]
    private BeachSpawnGate bossGate;
    [SerializeField]
    private BeachSpawnGate alternateBossGate;
    [SerializeField]
    private Vector3[] bridgeEscapePoints;
    [SerializeField]
    private Transform rescueVesselPoint;
    [SerializeField]
    private ChapterRoute[] chapterRoutes;

    public Region[] Regions => regions;

    public Vector3[] BridgeEscapePoints => bridgeEscapePoints;

    public Transform RescueVesselPoint => rescueVesselPoint;

    public Region Stage(int regionId) => regions[Mathf.Clamp(regionId - 1, 0, regions.Length - 1)];

    public Region Route(int chapter, int wave) => Stage(RegionFor(chapter, wave));

    public int RegionFor(int chapter, int wave)
    {
        var route = FindChapterRoute(chapter);
        if (route != null && route.regions != null && route.regions.Length > 0)
        {
            return Mathf.Clamp(route.regions[Mathf.Clamp(wave - 1, 0, route.regions.Length - 1)], 1, regions.Length);
        }

        int region = BeachStageCatalog.Get(chapter, wave).Region;
        return region > 0 ? region : wave;
    }

    public bool TryGetChapterEntry(int chapter, out Vector3 point)
    {
        var route = FindChapterRoute(chapter);
        point = route != null ? route.entry : Vector3.zero;
        return route != null;
    }

    private ChapterRoute FindChapterRoute(int chapter)
    {
        if (chapterRoutes == null) return null;
        foreach (var route in chapterRoutes)
        {
            if (route != null && route.chapter == chapter) return route;
        }

        return null;
    }

    public Vector3 ObjectivePoint(int regionId, int index) => Stage(regionId).objectivePoints[index % Stage(regionId).objectivePoints.Length];

    public bool Reached(Vector3 position, int regionId)
    {
        var region = Stage(regionId);
        Vector3 delta = position - region.center;
        delta.y = 0;
        return delta.sqrMagnitude <= region.arrivalRadius * region.arrivalRadius && Mathf.Abs(position.y - region.center.y) < 5f;
    }

    public bool AllowsGate(BeachSpawnGate gate, int regionId, bool boss)
    {
        if (gate.water) return true;
        if (boss)
        {
            var localGates = Stage(regionId).bossGates;
            if (localGates == null || localGates.Length == 0) return gate == bossGate || gate == alternateBossGate;
            foreach (var candidate in localGates)
            {
                if (candidate == gate) return true;
            }

            return false;
        }
        foreach (var candidate in Stage(regionId).gates)
        {
            if (candidate == gate) return true;
        }

        return false;
    }

#if UNITY_EDITOR
    public void ConfigureChapterRoutes(ChapterRoute[] value) => chapterRoutes = value;

    public void Configure(Region[] value, BeachSpawnGate boss, BeachSpawnGate alternate = null)
    {
        regions = value;
        bossGate = boss;
        alternateBossGate = alternate;
    }

    public void ConfigureMissionPositions(Vector3[] escape, Transform rescue)
    {
        bridgeEscapePoints = escape;
        rescueVesselPoint = rescue;
    }
#endif
}
