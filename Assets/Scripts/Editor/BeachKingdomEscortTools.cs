using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>Southern rescue routes stay in open water and use the connected southern bank.</summary>
public static class BeachKingdomEscortTools
{
    [MenuItem("Beach/Kingdom/3. Author southern escort routes")]
    public static void AuthorRoutes()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.name != "KingdomBattle") throw new InvalidOperationException("KingdomBattle EditMode required.");
        var roots = scene.GetRootGameObjects();
        var layout = roots.SelectMany(r => r.GetComponentsInChildren<BeachTownLayout>(true)).Single();
        var arena = roots.SelectMany(r => r.GetComponentsInChildren<ArenaBoundary>(true)).Single();
        var water = roots.SelectMany(r => r.GetComponentsInChildren<WaterRefugeZone>(true)).Single();
        var terrain = roots.SelectMany(r => r.GetComponentsInChildren<Terrain>(true)).Single();
        var mission = roots.SelectMany(r => r.GetComponentsInChildren<BeachChapterMission>(true)).Single();
        var asset = new SerializedObject(mission).FindProperty("escortRoutes").objectReferenceValue as BeachEscortRoutes;
        if (asset == null) throw new InvalidOperationException("Bound Kingdom escort route asset missing.");
        var routes = asset.Entries.Where(r => r.chapter != 19 && r.chapter != 21 && r.chapter != 22).ToList();
        Vector3[] village =
        {
            new Vector3(40f, 12f, -195f), new Vector3(32f, 12f, -199f), new Vector3(24f, 12f, -199f),
            new Vector3(16f, 12f, -203f), new Vector3(8f, 12f, -203f), new Vector3(4f, 12f, -205f),
            new Vector3(0f, 12f, -207f)
        };
        Vector3[] bay =
        {
            new Vector3(44f, 12f, -203f), new Vector3(56f, 12f, -207f), new Vector3(68f, 12f, -211f),
            new Vector3(80f, 12f, -215f), new Vector3(92f, 12f, -217f), new Vector3(104f, 12f, -217f),
            new Vector3(110f, 12f, -211f)
        };
        routes.Add(BuildRoute(19, 1, village, terrain, arena, water));
        routes.Add(BuildRoute(21, 3, bay, terrain, arena, water));
        routes.Add(BuildRoute(22, 2, bay.Reverse().ToArray(), terrain, arena, water));
        Undo.RecordObject(asset, "Author southern rescue routes");
        asset.SetRoutes(routes.ToArray());
        EditorUtility.SetDirty(asset);

        var serialized = new SerializedObject(layout);
        var chapterRoutes = serialized.FindProperty("chapterRoutes");
        for (int i = 0; i < chapterRoutes.arraySize; i++)
        {
            var route = chapterRoutes.GetArrayElementAtIndex(i);
            if (route.FindPropertyRelative("chapter").intValue == 19)
            {
                route.FindPropertyRelative("entry").vector3Value = routes.First(r => r.chapter == 19).shorePoints[0];
            }
        }
        serialized.ApplyModifiedProperties();
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    private static BeachEscortRoutes.Route BuildRoute(int chapter, int wave, Vector3[] desired, Terrain terrain, ArenaBoundary arena, WaterRefugeZone water)
    {
        desired = ResolveHullPath(desired, terrain, water);
        var waterPoints = new Vector3[desired.Length];
        var shorePoints = new Vector3[desired.Length];
        float length = 0f;
        for (int i = 0; i < desired.Length; i++)
        {
            if (!water.TryGetSurfacePoint(desired[i], out Vector3 surface)) throw new InvalidOperationException("No water for " + chapter + "/" + i);
            waterPoints[i] = surface + Vector3.up * 0.08f;
            Vector3 shore = desired[i] + Vector3.back * 13f;
            shorePoints[i] = BeachKingdomLayoutTools.Ground(shore, terrain, arena, water, i > 0 ? (Vector3?)shorePoints[i - 1] : null);
            if (Vector3.Distance(shorePoints[i], waterPoints[i]) > 18f) throw new InvalidOperationException("Shore beyond escort following range: " + chapter + "/" + i);
            if (i == 0) continue;
            Vector3 from = waterPoints[i - 1];
            Vector3 to = waterPoints[i];
            float distance = Vector3.Distance(from, to);
            length += distance;
            Quaternion heading = Quaternion.LookRotation(to - from);
            int samples = Mathf.CeilToInt(distance);
            for (int sample = 0; sample <= samples; sample++)
            {
                Vector3 point = Vector3.Lerp(from, to, (float)sample / samples);
                var obstacles = Physics.OverlapBox(point + Vector3.up * 0.65f, new Vector3(1.1f, 0.7f, 2.6f), heading,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                var obstacle = obstacles.FirstOrDefault(c => c != water.SurfaceProbe && c.gameObject.activeInHierarchy);
                if (obstacle != null) throw new InvalidOperationException("Rescue hull blocked by " + obstacle.name + " at " + point + " chapter " + chapter);
            }
        }
        return new BeachEscortRoutes.Route
        {
            chapter = chapter, wave = wave, waterPoints = waterPoints, shorePoints = shorePoints,
            checkpointIndices = new[] { Mathf.Max(1, desired.Length / 3), Mathf.Max(2, desired.Length * 2 / 3), desired.Length - 1 }, length = length
        };
    }

    private static Vector3[] ResolveHullPath(Vector3[] guide, Terrain terrain, WaterRefugeZone water)
    {
        var nodes = new Dictionary<Vector2Int, Vector3>();
        for (int z = -230; z <= -180; z += 2)
        {
            for (int x = -45; x <= 130; x += 2)
            {
                Vector3 p = new Vector3(x, 12f, z);
                if (!water.TryGetSurfacePoint(p, out Vector3 surface)) continue;
                float ground = terrain.SampleHeight(p) + terrain.transform.position.y;
                if (ground > surface.y - 0.3f) continue;
                p.y = surface.y + 0.08f;
                var obstacles = Physics.OverlapBox(p + Vector3.up * 0.65f, new Vector3(2.75f, 0.7f, 2.75f), Quaternion.identity,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                if (obstacles.Any(c => c != water.SurfaceProbe && c.gameObject.activeInHierarchy)) continue;
                nodes.Add(new Vector2Int(x, z), p);
            }
        }
        if (nodes.Count == 0) throw new InvalidOperationException("No navigable southern water with hull clearance.");

        var result = new List<Vector3>();
        Vector2Int previous = NearestNode(guide[0], nodes);
        result.Add(nodes[previous]);
        foreach (Vector3 target in guide.Skip(1))
        {
            Vector2Int destination = NearestNode(target, nodes);
            if (previous == destination) continue;
            var queue = new Queue<Vector2Int>();
            var parents = new Dictionary<Vector2Int, Vector2Int>();
            queue.Enqueue(previous);
            parents[previous] = previous;
            while (queue.Count > 0 && !parents.ContainsKey(destination))
            {
                Vector2Int node = queue.Dequeue();
                foreach (Vector2Int direction in new[] { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down })
                {
                    Vector2Int next = node + direction * 2;
                    if (!nodes.ContainsKey(next) || parents.ContainsKey(next)) continue;
                    parents[next] = node;
                    queue.Enqueue(next);
                }
            }
            if (!parents.ContainsKey(destination)) throw new InvalidOperationException("Southern water guide crosses an impassable hull obstacle near " + target);
            var segment = new List<Vector3>();
            for (Vector2Int node = destination; node != previous; node = parents[node]) segment.Add(nodes[node]);
            segment.Reverse();
            result.AddRange(segment);
            previous = destination;
        }
        // Keep turns and discard collinear grid nodes; every retained segment was hull-cleared above.
        for (int i = result.Count - 2; i > 0; i--)
        {
            if (Vector3.Cross(result[i] - result[i - 1], result[i + 1] - result[i]).sqrMagnitude < 0.001f) result.RemoveAt(i);
        }
        if (result.Count < 4) throw new InvalidOperationException("Southern rescue route needs three distinct stops.");
        return result.ToArray();
    }

    private static Vector2Int NearestNode(Vector3 point, Dictionary<Vector2Int, Vector3> nodes)
    {
        var candidate = nodes.OrderBy(n => (n.Value - point).sqrMagnitude).First();
        if ((candidate.Value - point).sqrMagnitude > 144f) throw new InvalidOperationException("No hull-clear water near " + point);
        return candidate.Key;
    }
}
