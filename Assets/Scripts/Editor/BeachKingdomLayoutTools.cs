using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Rebuilds the authored Kingdom routes without changing the user's environment visibility.
/// </summary>
public static class BeachKingdomLayoutTools
{
    private const string ScenePath = "Assets/Scenes/KingdomBattle.unity";
    private const string BackupDirectory = ".utmp/kingdom-expansion-review/backup";

    [Serializable]
    private sealed class ObjectState
    {
        public int id;
        public string path;
        public bool active;
        public Vector3 position;
        public Quaternion rotation;
        public Vector3 scale;
    }

    [Serializable]
    private sealed class StateSnapshot
    {
        public ObjectState[] objects;
    }

    [MenuItem("Beach/Kingdom/1. Expand boundaries and bake navigation")]
    public static void ExpandWorld()
    {
        Scene scene = RequireScene();
        var arena = Find<ArenaBoundary>(scene);
        var surface = Find<NavMeshSurface>(scene);
        Backup(scene, surface);
        Undo.RecordObject(arena, "Expand Kingdom playable bounds");
        var serialized = new SerializedObject(arena);
        serialized.FindProperty("playableBounds").boundsValue = new Bounds(new Vector3(30f, 22f, -77.5f), new Vector3(360f, 60f, 455f));
        serialized.ApplyModifiedProperties();

        SetWall(scene, "BoundaryWest", new Vector3(-150f, 40f, -77.5f), new Vector3(1f, 100f, 455f));
        SetWall(scene, "BoundaryEast", new Vector3(210f, 40f, -77.5f), new Vector3(1f, 100f, 455f));
        SetWall(scene, "BoundarySouth", new Vector3(30f, 40f, -305f), new Vector3(360f, 100f, 1f));
        SetWall(scene, "BoundaryNorth", new Vector3(30f, 40f, 150f), new Vector3(360f, 100f, 1f));

        var water = Find<WaterRefugeZone>(scene);
        var volume = new SerializedObject(water).FindProperty("refugeVolume").objectReferenceValue as BoxCollider;
        if (volume != null)
        {
            Undo.RecordObject(volume, "Expand Kingdom water detection");
            volume.center = volume.transform.InverseTransformPoint(new Vector3(30f, 5f, -77.5f));
            volume.size = new Vector3(360f, 45f, 455f);
            EditorUtility.SetDirty(volume);
        }

        EnsureBridgeCollision(scene);
        Undo.RecordObject(surface, "Expand Kingdom navigation");
        surface.center = new Vector3(30f, 22f, -77.5f) - surface.transform.position;
        surface.size = new Vector3(360f, 60f, 455f);
        NavMeshData previous = surface.navMeshData;
        surface.BuildNavMesh();
        NavMeshData baked = surface.navMeshData;
        if (baked == null) throw new InvalidOperationException("Expanded navigation bake produced no data.");
        if (previous != null && AssetDatabase.Contains(previous))
        {
            surface.RemoveData();
            EditorUtility.CopySerialized(baked, previous);
            surface.navMeshData = previous;
            surface.AddData();
            EditorUtility.SetDirty(previous);
            UnityEngine.Object.DestroyImmediate(baked);
        }
        else if (!AssetDatabase.Contains(baked))
        {
            AssetDatabase.CreateAsset(baked, "Assets/Gameplay/KingdomTown/KingdomExpandedNavMesh.asset");
        }

        EditorUtility.SetDirty(surface);
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssetIfDirty(surface.navMeshData);
    }

    [MenuItem("Beach/Kingdom/2. Author chapter regions")]
    public static void AuthorRegions()
    {
        Scene scene = RequireScene();
        var layout = Find<BeachTownLayout>(scene);
        var director = Find<EnemyDirector>(scene);
        var arena = Find<ArenaBoundary>(scene);
        var water = Find<WaterRefugeZone>(scene);
        var terrain = Find<Terrain>(scene);
        var regions = new List<BeachTownLayout.Region>(layout.Regions.Take(3));
        var existing = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
            .FirstOrDefault(t => t.name == "Expanded chapter entries");
        if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);
        var host = new GameObject("Expanded chapter entries");
        Undo.RegisterCreatedObjectUndo(host, "Author Kingdom regions");
        host.transform.SetParent(director.transform, false);
        var font = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachSpawnGate>(true))
            .Select(g => g.labelFont).FirstOrDefault(f => f != null);

        string[] names = { "北门外营地", "东湖岸战场", "南门外通路", "南部村落", "南部桥区与河湾" };
        Vector3[] centers =
        {
            new Vector3(0f, 13f, 79f),
            new Vector3(125f, 13f, -35f),
            new Vector3(-30f, 13f, -134f),
            new Vector3(-84f, 13f, -219f),
            new Vector3(74f, 13f, -235f)
        };
        for (int i = 0; i < names.Length; i++)
        {
            Vector3 center = Ground(centers[i], terrain, arena, water);
            var points = new List<Vector3>();
            Vector3[] offsets =
            {
                new Vector3(-15f, 0f, -12f), new Vector3(0f, 0f, -14f), new Vector3(15f, 0f, -12f),
                new Vector3(-18f, 0f, 0f), Vector3.zero, new Vector3(18f, 0f, 0f),
                new Vector3(-15f, 0f, 14f), new Vector3(15f, 0f, 14f)
            };
            foreach (Vector3 offset in offsets)
            {
                Vector3 point = Ground(center + offset, terrain, arena, water, center);
                if (points.All(p => (p - point).sqrMagnitude >= 16f)) points.Add(point);
            }
            if (points.Count < 5) throw new InvalidOperationException(names[i] + " has insufficient distinct reachable objective points.");

            var gates = new List<BeachSpawnGate>();
            foreach (Vector3 offset in new[] { new Vector3(-28f, 0f, 5f), new Vector3(28f, 0f, 5f), new Vector3(0f, 0f, 29f) })
            {
                Vector3 point = Ground(center + offset, terrain, arena, water, center);
                var entry = new GameObject(names[i] + " · 入口 " + (gates.Count + 1));
                Undo.RegisterCreatedObjectUndo(entry, "Author Kingdom entry");
                entry.transform.SetParent(host.transform, false);
                entry.transform.position = point;
                var gate = entry.AddComponent<BeachSpawnGate>();
                gate.title = entry.name;
                gate.spread = 6f;
                gate.labelFont = font;
                gates.Add(gate);
            }

            regions.Add(new BeachTownLayout.Region
            {
                title = names[i], center = center, arrivalRadius = 20f, objectivePoints = points.ToArray(),
                gates = gates.ToArray(), bossGates = gates.ToArray()
            });
        }

        int[][] mapping =
        {
            new[] { 1, 1, 1 }, new[] { 4, 4, 4 }, new[] { 5, 5, 5 }, new[] { 1, 2, 2 },
            new[] { 2, 2, 3 }, new[] { 6, 6, 6 }, new[] { 7, 7, 7 }, new[] { 4, 4, 4 },
            new[] { 8, 8, 8 }, new[] { 8, 8, 8 }, new[] { 7, 7, 7 }, new[] { 1, 1, 1 }, new[] { 5, 5, 5 }
        };
        var routes = new List<BeachTownLayout.ChapterRoute>();
        for (int i = 0; i < mapping.Length; i++)
        {
            var first = regions[mapping[i][0] - 1];
            Vector3 entry = Ground(first.center + new Vector3(0f, 0f, -10f), terrain, arena, water, first.center);
            if (i == 0 || i == 3 || i == 11)
            {
                var oldPlayer = Find<PlayerController>(scene);
                entry = oldPlayer.transform.position;
            }
            routes.Add(new BeachTownLayout.ChapterRoute { chapter = i + 13, entry = entry, regions = mapping[i] });
        }

        var saved = new SerializedObject(layout);
        var boss = saved.FindProperty("bossGate").objectReferenceValue as BeachSpawnGate;
        var alternate = saved.FindProperty("alternateBossGate").objectReferenceValue as BeachSpawnGate;
        Undo.RecordObject(layout, "Configure Kingdom chapter routes");
        layout.Configure(regions.ToArray(), boss, alternate);
        layout.ConfigureChapterRoutes(routes.ToArray());
        EditorUtility.SetDirty(layout);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    public static Vector3 Ground(Vector3 desired, Terrain terrain, ArenaBoundary arena, WaterRefugeZone water, Vector3? connectedTo = null)
    {
        var path = new NavMeshPath();
        for (int attempt = 0; attempt < 160; attempt++)
        {
            float angle = attempt * 137.5f * Mathf.Deg2Rad;
            float radius = attempt == 0 ? 0f : 2f + attempt / 12 * 1.8f;
            Vector3 candidate = desired + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
            candidate.y = terrain.SampleHeight(candidate) + terrain.transform.position.y + 0.3f;
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2.5f, NavMesh.AllAreas)) continue;
            if (Mathf.Abs(hit.position.y - candidate.y) > 2.8f || !arena.Contains(hit.position, 4f) || !water.IsDryGround(hit.position, 1.3f)) continue;
            if (Physics.CheckCapsule(hit.position + Vector3.up * 0.65f, hit.position + Vector3.up * 1.65f, 0.5f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            if (connectedTo.HasValue && (!NavMesh.CalculatePath(connectedTo.Value, hit.position, NavMesh.AllAreas, path)
                || path.status != NavMeshPathStatus.PathComplete)) continue;
            return hit.position;
        }

        throw new InvalidOperationException("No safe connected dry anchor near " + desired);
    }

    private static void SetWall(Scene scene, string name, Vector3 position, Vector3 size)
    {
        var wall = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BoxCollider>(true)).Single(c => c.name == name);
        Undo.RecordObject(wall.transform, "Move Kingdom boundary");
        Undo.RecordObject(wall, "Resize Kingdom boundary");
        wall.transform.position = position;
        wall.center = Vector3.zero;
        wall.size = size;
        EditorUtility.SetDirty(wall);
    }

    private static void EnsureBridgeCollision(Scene scene)
    {
        var bridges = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
            .Where(t => t.gameObject.activeInHierarchy && t.name.StartsWith("Bridge", StringComparison.OrdinalIgnoreCase)).ToArray();
        foreach (var bridge in bridges)
        {
            if (bridge.GetComponentsInChildren<Collider>().Length > 0) continue;
            foreach (var mesh in bridge.GetComponentsInChildren<MeshFilter>())
            {
                if (mesh.sharedMesh == null) continue;
                var collider = Undo.AddComponent<MeshCollider>(mesh.gameObject);
                collider.sharedMesh = mesh.sharedMesh;
            }
        }
    }

    private static void Backup(Scene scene, NavMeshSurface surface)
    {
        Directory.CreateDirectory(BackupDirectory);
        string snapshot = Path.Combine(BackupDirectory, "objects.json");
        if (!File.Exists(snapshot))
        {
            var state = new StateSnapshot
            {
                objects = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Select(t => new ObjectState
                {
                    id = t.gameObject.GetInstanceID(), path = AnimationUtility.CalculateTransformPath(t, null), active = t.gameObject.activeSelf,
                    position = t.localPosition, rotation = t.localRotation, scale = t.localScale
                }).ToArray()
            };
            File.WriteAllText(snapshot, JsonUtility.ToJson(state, true));
        }
        foreach (string path in new[] { ScenePath, AssetDatabase.GetAssetPath(surface.navMeshData), "Assets/Gameplay/KingdomTown/KingdomEscortRoutes.asset" })
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) continue;
            string target = Path.Combine(BackupDirectory, Path.GetFileName(path));
            if (!File.Exists(target)) File.Copy(path, target);
        }
    }

    private static Scene RequireScene()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.path != ScenePath) throw new InvalidOperationException("Open KingdomBattle in EditMode first.");
        return scene;
    }

    private static T Find<T>(Scene scene) where T : Component
    {
        return scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).First();
    }
}
