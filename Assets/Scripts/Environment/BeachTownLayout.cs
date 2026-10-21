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
        public BeachSpawnGate[] gates;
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

    public Region[] Regions => regions;

    public Vector3[] BridgeEscapePoints => bridgeEscapePoints;

    public Transform RescueVesselPoint => rescueVesselPoint;

    public Region Stage(int regionId) => regions[Mathf.Clamp(regionId - 1, 0, regions.Length - 1)];

    public Region Route(int chapter, int wave) => Stage(RegionFor(chapter, wave));

    public int RegionFor(int chapter, int wave)
    {
        int region = BeachStageCatalog.Get(chapter, wave).Region;
        return region > 0 ? region : wave;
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
        if (boss) return gate == bossGate || gate == alternateBossGate;
        foreach (var candidate in Stage(regionId).gates)
        {
            if (candidate == gate) return true;
        }

        return false;
    }

#if UNITY_EDITOR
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
