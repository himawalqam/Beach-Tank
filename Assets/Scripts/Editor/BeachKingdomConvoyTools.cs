using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>Authors vehicle-wide roads independently from infantry objective anchors.</summary>
public static class BeachKingdomConvoyTools
{
    [MenuItem("Beach/Kingdom/4. Author vehicle-clear convoy roads")]
    public static string AuthorRoads()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.name != "KingdomBattle") throw new InvalidOperationException("KingdomBattle EditMode required.");
        var roots = scene.GetRootGameObjects();
        var layout = roots.SelectMany(r => r.GetComponentsInChildren<BeachTownLayout>(true)).Single();
        var water = roots.SelectMany(r => r.GetComponentsInChildren<WaterRefugeZone>(true)).Single();
        var terrain = roots.SelectMany(r => r.GetComponentsInChildren<Terrain>(true)).Single();
        var arena = roots.SelectMany(r => r.GetComponentsInChildren<ArenaBoundary>(true)).Single();
        var results = new List<string>();
        Undo.RecordObject(layout, "Author vehicle-clear Kingdom roads");
        foreach (int regionId in new[] { 1, 2, 7, 8 })
        {
            var region = layout.Stage(regionId);
            var candidates = new List<Vector3>();
            var connection = new NavMeshPath();
            for (int z = -40; z <= 40; z += 8)
            {
                for (int x = -40; x <= 40; x += 8)
                {
                    Vector3 desired = region.center + new Vector3(x, 0f, z);
                    desired.y = terrain.SampleHeight(desired) + terrain.transform.position.y + 0.3f;
                    if (!NavMesh.SamplePosition(desired, out NavMeshHit hit, 2f, NavMesh.AllAreas)
                        || !arena.Contains(hit.position, 5f) || !water.IsDryGround(hit.position, 2f)) continue;
                    if (Physics.OverlapBox(hit.position + Vector3.up, new Vector3(2.85f, 0.75f, 2.85f), Quaternion.identity,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).Any(c => c.GetComponentInParent<Health>() == null)) continue;
                    if (!NavMesh.CalculatePath(region.center, hit.position, NavMesh.AllAreas, connection)
                        || connection.status != NavMeshPathStatus.PathComplete) continue;
                    candidates.Add(hit.position);
                }
            }
            var route = new List<Vector3>();
            float distance = 0f;
            // Prefer a readable straight drive. Reject winding pedestrian corners against real hull geometry.
            bool found = false;
            for (int i = 0; i < candidates.Count && !found; i++)
            {
                for (int j = candidates.Count - 1; j > i; j--)
                {
                    float separation = Vector3.Distance(candidates[i], candidates[j]);
                    if (separation < 32f || separation > 95f) continue;
                    if (!BeachCombatScenario.TryBuildConvoyRoute(new[] { candidates[i], candidates[j] }, route, out distance)) continue;
                    if (distance < 32f) continue;
                    found = true;
                    break;
                }
            }
            if (!found) throw new InvalidOperationException(region.title + " has no vehicle-clear road; do not deploy a clipping convoy.");
            region.convoyPoints = new Vector3[5];
            for (int i = 0; i < region.convoyPoints.Length; i++) region.convoyPoints[i] = AlongRoute(route, distance * i / 4f);
            results.Add(region.title + ": " + distance.ToString("F1") + "m, " + candidates.Count + " body-clear candidates");
        }
        EditorUtility.SetDirty(layout);
        return string.Join("\n", results);
    }

    private static Vector3 AlongRoute(List<Vector3> route, float distance)
    {
        for (int i = 1; i < route.Count; i++)
        {
            float segment = Vector3.Distance(route[i - 1], route[i]);
            if (distance <= segment) return Vector3.Lerp(route[i - 1], route[i], segment > 0f ? distance / segment : 0f);
            distance -= segment;
        }
        return route[route.Count - 1];
    }
}
