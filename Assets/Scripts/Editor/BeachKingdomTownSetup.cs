using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Copies the authored demo intact and adapts only the game's scene wiring and routes.
/// </summary>
public static class BeachKingdomTownSetup
{
    public const string ScenePath = "Assets/Scenes/KingdomBattle.unity";
    public const string DemoPath = "Assets/Stylized Medieval Kingdom URP/Scenes/Demo Stylized Medieval.unity";
    public const string Folder = "Assets/Gameplay/KingdomTown/";
    private static readonly Bounds PlayArea = new Bounds(new Vector3(-6, 16, -38), new Vector3(178, 40, 174));

    private static IEnumerable<T> Components<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true));

    private static void Reference(Component owner, string field, Object value)
    {
        var so = new SerializedObject(owner);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    public static string AlignWithDemo()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        if (SceneManager.GetSceneByPath(ScenePath).isLoaded || SceneManager.GetSceneByPath(DemoPath).isLoaded)
        {
            throw new InvalidOperationException("Close saved kingdom/demo tabs before rebuilding; other open scenes are preserved");
        }

        string backup = ".utmp/kingdom-before-demo-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
        Directory.CreateDirectory(backup);
        File.Copy(ScenePath, backup + "/KingdomBattle.unity");
        if (File.Exists(Folder + "KingdomNavMesh.asset"))
        {
            File.Copy(Folder + "KingdomNavMesh.asset", backup + "/KingdomNavMesh.asset");
        }

        var original = SceneManager.GetActiveScene();
        Scene source = default(Scene);
        Scene target = default(Scene);
        try
        {
            source = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            var group = source.GetRootGameObjects().SingleOrDefault(r => r.name == "Beach gameplay · demo layout");
            if (group == null)
            {
                group = new GameObject("Beach gameplay · demo layout");
                SceneManager.MoveGameObjectToScene(group, source);
                foreach (var root in source.GetRootGameObjects())
                {
                    if (root == group || root.name == "Global Volume" || root.name == "Light") continue;
                    root.transform.SetParent(group.transform, true);
                }
            }

            foreach (var nav in group.GetComponentsInChildren<NavMeshSurface>())
            {
                nav.RemoveData();
                Object.DestroyImmediate(nav);
            }

            var oldBand = group.transform.Find("Moat bank navigation separation");
            if (oldBand != null)
            {
                Object.DestroyImmediate(oldBand.gameObject);
            }

            var oldLayout = group.GetComponentInChildren<BeachTownLayout>();
            foreach (Transform child in oldLayout.transform.Cast<Transform>().ToArray())
            {
                Object.DestroyImmediate(child.gameObject);
            }

            oldLayout.name = "Kingdom mission routes";
            target = EditorSceneManager.OpenScene(DemoPath, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(target);
            var demoCamera = Components<Camera>(target).Single();
            var gameplay = Object.Instantiate(group);
            gameplay.name = group.name;
            SceneManager.MoveGameObjectToScene(gameplay, target);
            var camera = gameplay.GetComponentInChildren<Camera>();
            float fov = camera.fieldOfView;
            camera.CopyFrom(demoCamera);
            camera.fieldOfView = fov;
            camera.rect = new Rect(0, 0, 1, 1);
            camera.tag = "MainCamera";
            camera.enabled = true;
            var demoData = demoCamera.GetComponent<UniversalAdditionalCameraData>();
            var data = camera.GetComponent<UniversalAdditionalCameraData>();
            if (demoData != null)
            {
                EditorUtility.CopySerialized(demoData, data);
                data.cameraStack.Clear();
            }

            var cameraVolume = demoCamera.GetComponent<UnityEngine.Rendering.Volume>();
            if (cameraVolume != null)
            {
                var copy = camera.GetComponent<UnityEngine.Rendering.Volume>();
                if (copy == null)
                {
                    copy = camera.gameObject.AddComponent<UnityEngine.Rendering.Volume>();
                }

                EditorUtility.CopySerialized(cameraVolume, copy);
            }

            Object.DestroyImmediate(demoCamera.transform.root.gameObject);
            if (gameplay.GetComponent<NavMeshModifier>() == null)
            {
                gameplay.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            }

            EditorSceneManager.CloseScene(source, true);
            source = default(Scene);
            ConfigureEnvironment(target, gameplay);
            Bake(target, gameplay);
            ConfigureRoutes(target, gameplay);
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(target, ScenePath)) throw new IOException("Cannot save demo-aligned kingdom scene");
            return "Demo layout and lighting retained at original coordinates; gameplay, moat escorts and navigation adapted. Backup: " + backup;
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            if (source.IsValid() && source.isLoaded)
            {
                EditorSceneManager.CloseScene(source, true);
            }

            if (target.IsValid() && target.isLoaded)
            {
                EditorSceneManager.CloseScene(target, true);
            }
        }
    }

    private static void ConfigureEnvironment(Scene scene, GameObject gameplay)
    {
        var arena = gameplay.GetComponentInChildren<ArenaBoundary>();
        var so = new SerializedObject(arena);
        so.FindProperty("playableBounds").boundsValue = PlayArea;
        so.ApplyModifiedPropertiesWithoutUndo();
        var min = PlayArea.min;
        var max = PlayArea.max;
        foreach (string side in new[] { "West", "East", "South", "North" })
        {
            var wall = arena.transform.Find("Boundary" + side);
            var box = wall.GetComponent<BoxCollider>();
            bool vertical = side == "West" || side == "East";
            wall.SetPositionAndRotation(
                new Vector3(
                    vertical ? (side == "West" ? min.x : max.x) : PlayArea.center.x,
                    18,
                    vertical ? PlayArea.center.z : (side == "South" ? min.z : max.z)
                ),
                Quaternion.identity
            );
            wall.localScale = Vector3.one;
            box.center = Vector3.zero;
            box.size = vertical ? new Vector3(1, 30, PlayArea.size.z) : new Vector3(PlayArea.size.x, 30, 1);
        }

        var water = scene.GetRootGameObjects().Single(r => r.name == "Water");
        foreach (var collider in water.GetComponentsInChildren<Collider>())
        {
            collider.enabled = false;
        }

        var modifier = water.GetComponent<NavMeshModifier>();
        if (modifier == null)
        {
            modifier = water.AddComponent<NavMeshModifier>();
        }

        modifier.ignoreFromBuild = true;
        var zone = gameplay.GetComponentInChildren<WaterRefugeZone>();
        var probe = zone.SurfaceProbe;
        probe.sharedMesh = water.GetComponent<MeshFilter>().sharedMesh;
        probe.transform.SetPositionAndRotation(water.transform.position, water.transform.rotation);
        probe.transform.localScale = water.transform.lossyScale;
        probe.isTrigger = true;
        var volume = zone.GetComponent<BoxCollider>();
        zone.transform.SetPositionAndRotation(new Vector3(PlayArea.center.x, 8, PlayArea.center.z), Quaternion.identity);
        zone.transform.localScale = Vector3.one;
        volume.center = Vector3.zero;
        volume.size = new Vector3(PlayArea.size.x, 25, PlayArea.size.z);
        var separation = new GameObject("Moat bank navigation separation");
        separation.transform.SetParent(gameplay.transform, false);
        var band = separation.AddComponent<NavMeshModifierVolume>();
        band.center = new Vector3(PlayArea.center.x, water.transform.position.y, PlayArea.center.z);
        band.size = new Vector3(PlayArea.size.x + 4, 0.5f, PlayArea.size.z + 4);
        band.area = 1;
        GateCollisionSeams(scene);
        var player = gameplay.GetComponentInChildren<PlayerController>();
        var terrain = Components<Terrain>(scene).Single();
        player.transform.SetPositionAndRotation(new Vector3(0.7f, Ground(terrain, 0.7f, 33) + 0.1f, 33), Quaternion.Euler(0, 180, 0));
        var camera = gameplay.GetComponentInChildren<CameraFollow>();
        camera.transform.position = player.transform.position + new Vector3(-0.8f, 2.7f, 6);
        camera.transform.LookAt(player.transform.position + Vector3.up * 1.5f + Vector3.back * 2);
        Physics.SyncTransforms();
    }

    private static void GateCollisionSeams(Scene scene)
    {
        // The demo's drawbridge lip is above the controller/agent step height. Bridge only that seam.
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        foreach (var pair in new[] {
            new[] {
                new Vector3(0.68f, 12.70f, 15.5f),
                new Vector3(0.68f, 13.16f, 19.2f)
            },
            new[] {
                new Vector3(-28.91f, 12.70f, -94.5f),
                new Vector3(-28.91f, 13.16f, -98.2f)
            }
        })
        {
            Vector3 forward = pair[1] - pair[0];
            forward.y = 0;
            Vector3 right = Vector3.Cross(Vector3.up, forward.normalized) * 2;
            int index = vertices.Count;
            vertices.Add(pair[0] - right);
            vertices.Add(pair[0] + right);
            vertices.Add(pair[1] - right);
            vertices.Add(pair[1] + right);
            triangles.AddRange(new[] { index, index + 2, index + 1, index + 1, index + 2, index + 3 });
        }

        string path = Folder + "KingdomGateSeams.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh {
                name = "Demo drawbridge collision seams"
            };
            AssetDatabase.CreateAsset(mesh, path);
        }

        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        var go = new GameObject("Demo drawbridge collision seams", typeof(MeshCollider));
        SceneManager.MoveGameObjectToScene(go, scene);
        go.GetComponent<MeshCollider>().sharedMesh = mesh;
    }

    private static float Ground(Terrain terrain, float x, float z) => terrain.SampleHeight(new Vector3(x, 0, z)) + terrain.transform.position.y;

    private static void Bake(Scene scene, GameObject gameplay)
    {
        var nav = gameplay.GetComponent<NavMeshSurface>();
        if (nav == null)
        {
            nav = gameplay.AddComponent<NavMeshSurface>();
        }

        nav.RemoveData();
        nav.navMeshData = null;
        nav.collectObjects = CollectObjects.Volume;
        nav.center = PlayArea.center;
        nav.size = PlayArea.size;
        nav.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        nav.overrideVoxelSize = true;
        nav.voxelSize = 0.15f;
        nav.overrideTileSize = true;
        nav.tileSize = 128;
        Physics.SyncTransforms();
        nav.BuildNavMesh();
        if (nav.navMeshData == null || nav.navMeshData.sourceBounds.size.sqrMagnitude < 1)
        {
            throw new InvalidOperationException("Demo navigation bake failed");
        }

        var data = nav.navMeshData;
        string path = Folder + "KingdomNavMesh.asset";
        var previous = AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
        if (previous == null)
        {
            AssetDatabase.CreateAsset(data, path);
        }
        else
        {
            nav.RemoveData();
            EditorUtility.CopySerialized(data, previous);
            Object.DestroyImmediate(data);
            nav.navMeshData = previous;
            nav.AddData();
            EditorUtility.SetDirty(previous);
        }

        EditorUtility.SetDirty(nav);
    }

    private static Vector3 Reachable(Terrain terrain, WaterRefugeZone zone, Vector3 origin, Vector2 desired, float clearance = 0)
    {
        var path = new NavMeshPath();
        for (int attempt = 0; attempt < 200; attempt++)
        {
            float radius = attempt == 0 ? 0 : 0.75f * (1 + (attempt - 1) / 16);
            float angle = attempt * 137.5f * Mathf.Deg2Rad;
            var p = new Vector3(desired.x + Mathf.Cos(angle) * radius, 0, desired.y + Mathf.Sin(angle) * radius);
            p.y = Ground(terrain, p.x, p.z) + 0.1f;
            NavMeshHit hit;
            NavMeshHit edge;
            if (!NavMesh.SamplePosition(p, out hit, 1.5f, NavMesh.AllAreas) || Mathf.Abs(hit.position.y - p.y) > 0.8f || !zone.IsDryGround(hit.position, 1f))
            {
                continue;
            }

            if (clearance > 0 && NavMesh.FindClosestEdge(hit.position, out edge, NavMesh.AllAreas) && edge.distance < clearance) continue;
            if (NavMesh.CalculatePath(origin, hit.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
            {
                return hit.position;
            }
        }

        throw new InvalidOperationException("No connected dry demo point near " + desired);
    }

    private static BeachSpawnGate Gate(Transform parent, string title, Vector3 position, TMPro.TMP_FontAsset font, bool water = false)
    {
        var go = new GameObject(title);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        var gate = go.AddComponent<BeachSpawnGate>();
        gate.title = title;
        gate.water = water;
        gate.spread = water ? 2 : 2.5f;
        gate.labelFont = font;
        return gate;
    }

    private static void ConfigureRoutes(Scene scene, GameObject gameplay)
    {
        var terrain = Components<Terrain>(scene).Single();
        var zone = gameplay.GetComponentInChildren<WaterRefugeZone>();
        var player = gameplay.GetComponentInChildren<PlayerController>();
        NavMeshHit spawn;
        if (!NavMesh.SamplePosition(player.transform.position, out spawn, 3, NavMesh.AllAreas))
        {
            throw new InvalidOperationException("Demo entry is not navigable");
        }

        player.transform.position = spawn.position + Vector3.up * 0.08f;
        var layout = gameplay.GetComponentInChildren<BeachTownLayout>();
        var mission = gameplay.GetComponentInChildren<BeachChapterMission>();
        var font = (TMPro.TMP_FontAsset)new SerializedObject(mission).FindProperty("objectiveFont").objectReferenceValue;
        var desired = new[] {
            new[] {
                new Vector2(-40, -4),
                new Vector2(-22, -5),
                new Vector2(0, -8),
                new Vector2(28, -8),
                new Vector2(-40, -18),
                new Vector2(-20, -20),
                new Vector2(5, -15),
                new Vector2(30, -25)
            },
            new[] {
                new Vector2(-28, -34),
                new Vector2(-12, -35),
                new Vector2(0, -35),
                new Vector2(20, -35),
                new Vector2(-32, -50),
                new Vector2(-15, -50),
                new Vector2(5, -48),
                new Vector2(28, -50)
            },
            new[] {
                new Vector2(-30, -73),
                new Vector2(-15, -72),
                new Vector2(3, -72),
                new Vector2(30, -73),
                new Vector2(-35, -82),
                new Vector2(-15, -83),
                new Vector2(6, -84),
                new Vector2(33, -84)
            }
        };
        var lanes = new[] {
            new[] {
                new Vector2(-55, 3),
                new Vector2(-2, 11),
                new Vector2(40, 3)
            },
            new[] {
                new Vector2(-60, -32),
                new Vector2(38, -30),
                new Vector2(-35, -50)
            },
            new[] {
                new Vector2(-55, -80),
                new Vector2(37, -82),
                new Vector2(8, -89)
            }
        };
        var centers = new[] {
            new Vector2(0, -7),
            new Vector2(-4, -35),
            new Vector2(24, -72)
        };
        var titles = new[] { "旧港与外门", "市集与救护街", "内城遗迹广场" };
        var regions = new BeachTownLayout.Region[3];
        for (int i = 0; i < regions.Length; i++)
        {
            int region = i;
            regions[i] = new BeachTownLayout.Region {
                title = titles[i],
                arrivalRadius = 18,
                center = Reachable(terrain, zone, spawn.position, centers[i]),
                objectivePoints = desired[i].Select(p => Reachable(terrain, zone, spawn.position, p)).ToArray(),
                gates = lanes[i].Select((p, index) => Gate(
                    layout.transform,
                    titles[region] + " · 入口" + (index + 1),
                    Reachable(terrain, zone, spawn.position, p),
                    font
                )).ToArray()
            };
        }

        var boss = Gate(layout.transform, "Boss · 东庭", Reachable(terrain, zone, spawn.position, new Vector2(28, -65), 3), font);
        var alternate = Gate(layout.transform, "Boss · 西庭", Reachable(terrain, zone, spawn.position, new Vector2(-46, -70), 3), font);
        layout.Configure(regions, boss, alternate);
        Gate(layout.transform, "护城河 · 北段", new Vector3(69, 12.08f, -15), font, true);
        Gate(layout.transform, "护城河 · 南段", new Vector3(69, 12.08f, -65), font, true);
        var waterPoints = new Vector3[9];
        var shorePoints = new Vector3[9];
        float length = 0;
        for (int i = 0; i < waterPoints.Length; i++)
        {
            float z = 5 - i * 10;
            waterPoints[i] = new Vector3(69, 12.08f, z);
            shorePoints[i] = Reachable(terrain, zone, spawn.position, new Vector2(79, z));
            if (!zone.IsWaterGround(new Vector3(69, Ground(terrain, 69, z), z)))
            {
                throw new InvalidOperationException("Escort outside original moat " + i);
            }

            if (i > 0)
            {
                length += Vector3.Distance(waterPoints[i - 1], waterPoints[i]);
            }
        }

        var routes = AssetDatabase.LoadAssetAtPath<BeachEscortRoutes>(Folder + "KingdomEscortRoutes.asset");
        if (routes == null)
        {
            routes = ScriptableObject.CreateInstance<BeachEscortRoutes>();
            AssetDatabase.CreateAsset(routes, Folder + "KingdomEscortRoutes.asset");
        }

        var entries = new List<BeachEscortRoutes.Route>();
        for (int chapter = 13; chapter <= 25; chapter++)
        {
            for (int wave = 1; wave <= 3; wave++)
            {
                if (BeachStageCatalog.Get(chapter, wave).Mission == BeachMissionType.Escort)
                {
                    entries.Add(new BeachEscortRoutes.Route { chapter = chapter, wave = wave, waterPoints = waterPoints, shorePoints = shorePoints, checkpointIndices = new[] { 3, 6, 8 }, length = length });
                }
            }
        }

        routes.SetRoutes(entries.ToArray());
        EditorUtility.SetDirty(routes);
        Reference(mission, "escortRoutes", routes);
        var escape = new[] {
            new Vector2(0, -22),
            new Vector2(0, -5),
            new Vector2(0.7f, 12),
            new Vector2(0.7f, 21),
            new Vector2(0.7f, 32)
        }.Select(p => Reachable(terrain, zone, spawn.position, p)).ToArray();
        NavMeshHit bridge;
        if (!NavMesh.SamplePosition(new Vector3(0.7f, 13.2f, 21), out bridge, 1.5f, NavMesh.AllAreas))
        {
            throw new InvalidOperationException("Missing drawbridge escape point");
        }

        escape[3] = bridge.position;
        var rescue = new GameObject("Rescue vessel anchor");
        rescue.transform.SetParent(layout.transform, false);
        rescue.transform.position = waterPoints[6];
        layout.ConfigureMissionPositions(escape, rescue.transform);
        var missionSettings = new SerializedObject(mission);
        missionSettings.FindProperty("preserveSceneLighting").boolValue = true;
        missionSettings.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(layout);
        Physics.SyncTransforms();
    }

    public static string RepairNavigation()
    {
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        try
        {
            var gameplay = scene.GetRootGameObjects().Single(g => g.GetComponentInChildren<BeachTownLayout>() != null);
            Bake(scene, gameplay);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);
            return "Demo layout navigation rebuilt";
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
        }
    }
}
