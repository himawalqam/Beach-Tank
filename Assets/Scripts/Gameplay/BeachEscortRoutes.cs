using System;
using UnityEngine;

/// <summary>
/// Water routes baked against this arena's terrain, water mesh and reachable shoreline.
/// </summary>
public sealed class BeachEscortRoutes : ScriptableObject
{
    [Serializable]
    public sealed class Route
    {
        public int chapter;
        public int wave;
        public Vector3[] waterPoints;
        public Vector3[] shorePoints;
        public int[] checkpointIndices;
        public float length;
    }

    [SerializeField]
    private Route[] routes;

    public Route[] Entries => routes;

    public Route Find(int chapter, int wave)
    {
        if (routes != null)
        {
            foreach (var route in routes)
            {
                if (route.chapter == chapter && route.wave == wave) return route;
            }
        }

        return null;
    }

#if UNITY_EDITOR
    public void SetRoutes(Route[] value) => routes = value;
#endif
}
