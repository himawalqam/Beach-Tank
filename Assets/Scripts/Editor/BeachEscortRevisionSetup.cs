using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Selected supply art, coastal route authoring and UI treatment. Never enters Play Mode.
/// </summary>
public static class BeachEscortRevisionSetup
{
    private const string Output = "Assets/Gameplay/Supplies/";
    private const string RoutePath = "Assets/Gameplay/BeachEscortRoutes.asset";
    private const float Cell = 3f;
    private const float Clearance = 3f;

    private sealed class Node
    {
        public Vector3 water;
        public Vector3 shore;
        public int x;
        public int z;
        public readonly List<int> links = new List<int>();
    }

    private static void EditOnly()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required.");
    }

    private static Scene Battle()
    {
        var scene = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        if (!scene.isLoaded) throw new InvalidOperationException("Load SampleScene additively first.");
        return scene;
    }

    private static T Find<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).Single();

    public static string InstallSupplies()
    {
        EditOnly();
        System.IO.Directory.CreateDirectory(Output);
        AssetDatabase.Refresh();
        var ammo = SupplyPrefab("AmmoBox", "Assets/ThirdParty/PolyHaven/AmmoBox/", "AmmoBox", 0.85f, 0.25f);
        var medkit = SupplyPrefab("Medkit", "Assets/ThirdParty/ProxyGames/Medkit/", "Medkit", 0.7f, 0.04f);
        var owner = Find<BeachRunController>(Battle());
        var mission = owner.GetComponent<BeachChapterMission>();
        if (mission == null)
        {
            mission = Undo.AddComponent<BeachChapterMission>(owner.gameObject);
        }

        var settings = new SerializedObject(mission);
        settings.FindProperty("ammoBoxPrefab").objectReferenceValue = ammo;
        settings.FindProperty("medicalBoxPrefab").objectReferenceValue = medkit;
        settings.FindProperty("escortMarkerMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/HitscanFeedback.mat");
        settings.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(Battle());
        EditorSceneManager.SaveScene(Battle());
        AssetDatabase.SaveAssets();
        return "Dedicated medkit and ammunition prefabs installed and scene references saved.";
    }

    private static GameObject SupplyPrefab(string name, string folder, string source, float width, float metal)
    {
        var modelImporter = (ModelImporter)AssetImporter.GetAtPath(folder + source + ".fbx");
        modelImporter.importAnimation = false;
        modelImporter.importCameras = false;
        modelImporter.importLights = false;
        modelImporter.materialImportMode = ModelImporterMaterialImportMode.None;
        modelImporter.SaveAndReimport();
        string diffuse = folder + source + "_Diffuse" + (source == "AmmoBox" ? ".jpg" : ".png");
        foreach (string path in new[] {
            diffuse,
            folder + source + "_Normal.png"
        })
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            bool normal = path.Contains("_Normal");
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !normal;
            importer.maxTextureSize = 1024;
            importer.mipmapEnabled = true;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SaveAndReimport();
        }

        string materialPath = Output + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, materialPath);
        }

        material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(diffuse));
        material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(folder + source + "_Normal.png"));
        material.EnableKeyword("_NORMALMAP");
        material.SetFloat("_BumpScale", 0.7f);
        material.SetFloat("_Metallic", metal);
        material.SetFloat("_Smoothness", 0.3f);
        material.SetColor("_BaseColor", Color.white);
        var root = new GameObject(name);
        try
        {
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(folder + source + ".fbx"));
            visual.name = "Model";
            visual.transform.SetParent(root.transform, false);
            var renderers = visual.GetComponentsInChildren<Renderer>();
            foreach (var renderer in renderers)
            {
                renderer.sharedMaterials = Enumerable.Repeat(material, renderer.sharedMaterials.Length).ToArray();
            }

            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
            }

            visual.transform.localScale *= width / Mathf.Max(bounds.size.x, bounds.size.z);
            bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
            }

            visual.transform.position -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
            }

            var collider = root.AddComponent<BoxCollider>();
            collider.center = bounds.center;
            collider.size = bounds.size;
            return PrefabUtility.SaveAsPrefabAsset(root, Output + name + ".prefab");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    public static bool ClearWater(Vector3 point, WaterRefugeZone water, Terrain terrain, ArenaBoundary arena, out Vector3 surface)
    {
        surface = point;
        if (!arena.Contains(point, Clearance + 2f) || !water.TryGetSurfacePoint(point, out surface)) return false;
        for (int i = 0; i <= 8; i++)
        {
            float angle = i * Mathf.PI * 0.25f;
            Vector3 sample = i == 8 ? point : point + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Clearance;
            Vector3 sea;
            // This water mesh has sloping shoreline ramps, rather than a constant elevation.
            if (!water.TryGetSurfacePoint(sample, out sea) || Mathf.Abs(sea.y - surface.y) > 1f) return false;
            float ground = terrain.SampleHeight(sample) + terrain.transform.position.y;
            if (sea.y - ground < 0.55f) return false;
        }

        foreach (var collider in Physics.OverlapBox(
            surface + Vector3.up * 0.7f,
            new Vector3(Clearance, 0.55f, Clearance),
            Quaternion.identity,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore
        ))
        {
            if (collider == water.SurfaceProbe || collider is TerrainCollider || collider.GetComponentInParent<PlayerController>() != null || collider.GetComponentInParent<EnemyAI>() != null || collider.GetComponentInParent<WaterRefugeZone>() != null)
            {
                continue;
            }

            return false;
        }

        surface.y += 0.08f;
        return true;
    }

    public static string BakeRoutes()
    {
        EditOnly();
        var scene = Battle();
        var terrain = Find<Terrain>(scene);
        var water = Find<WaterRefugeZone>(scene);
        var arena = Find<ArenaBoundary>(scene);
        var player = Find<PlayerController>(scene);
        Physics.SyncTransforms();
        var bounds = arena.PlayableBounds;
        var dry = new List<Vector3>();
        var navigation = new NavMeshPath();
        NavMeshHit origin;
        if (!NavMesh.SamplePosition(player.transform.position, out origin, 8f, NavMesh.AllAreas))
        {
            throw new InvalidOperationException("Player shore is not navigable.");
        }

        int columns = Mathf.FloorToInt(bounds.size.x / Cell);
        int rows = Mathf.FloorToInt(bounds.size.z / Cell);
        for (int x = 2; x < columns - 2; x++)
        {
            for (int z = 2; z < rows - 2; z++)
            {
                var point = new Vector3(bounds.min.x + x * Cell, 0f, bounds.min.z + z * Cell);
                point.y = terrain.SampleHeight(point) + terrain.transform.position.y;
                NavMeshHit hit;
                if (!NavMesh.SamplePosition(point, out hit, 1.5f, NavMesh.AllAreas) || !water.IsDryGround(hit.position, 1.6f) || !water.IsDryGround(hit.position, 1.4f) || !water.IsDryGround(hit.position, 1.25f) || !water.IsDryGround(hit.position, 0.7f))
                {
                    continue;
                }

                if (NavMesh.CalculatePath(origin.position, hit.position, NavMesh.AllAreas, navigation) && navigation.status == NavMeshPathStatus.PathComplete)
                {
                    dry.Add(hit.position);
                }
            }
        }

        var nodes = new List<Node>();
        var grid = new Dictionary<int, int>();
        for (int x = 2; x < columns - 2; x++)
        {
            for (int z = 2; z < rows - 2; z++)
            {
                var point = new Vector3(bounds.min.x + x * Cell, 0f, bounds.min.z + z * Cell);
                Vector3 surface;
                if (!ClearWater(point, water, terrain, arena, out surface)) continue;
                Vector3 shore = Vector3.zero;
                float closest = 15f * 15f;
                foreach (var land in dry)
                {
                    float distance = (new Vector2(land.x - point.x, land.z - point.z)).sqrMagnitude;
                    if (distance >= closest) continue;
                    closest = distance;
                    shore = land;
                }

                if (shore == Vector3.zero) continue;
                grid[x * rows + z] = nodes.Count;
                nodes.Add(new Node { x = x, z = z, water = surface, shore = shore });
            }
        }

        for (int i = 0; i < nodes.Count; i++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (dx == 0 && dz == 0) continue;
                    var node = nodes[i];
                    int other;
                    if (!grid.TryGetValue((node.x + dx) * rows + node.z + dz, out other) || Mathf.Abs(node.water.y - nodes[other].water.y) > 0.8f)
                    {
                        continue;
                    }

                    bool safe = true;
                    for (int step = 1; step <= 4; step++)
                    {
                        Vector3 surface;
                        if (!ClearWater(Vector3.Lerp(node.water, nodes[other].water, step / 5f), water, terrain, arena, out surface))
                        {
                            safe = false;
                            break;
                        }
                    }

                    if (safe)
                    {
                        node.links.Add(other);
                    }
                }
            }
        }

        if (nodes.Count == 0) throw new InvalidOperationException("No coastal water nodes pass hull clearance.");
        // Small inlet pockets cannot carry a full escort. Choose the largest hull-safe coastal component.
        var visited = new HashSet<int>();
        var connected = new HashSet<int>();
        var queue = new Queue<int>();
        for (int seed = 0; seed < nodes.Count; seed++)
        {
            if (!visited.Add(seed)) continue;
            var component = new HashSet<int> {
                seed
            };
            queue.Enqueue(seed);
            while (queue.Count > 0)
            {
                foreach (int next in nodes[queue.Dequeue()].links)
                {
                    if (visited.Add(next))
                    {
                        component.Add(next);
                        queue.Enqueue(next);
                    }
                }
            }

            if (component.Count > connected.Count)
            {
                connected = component;
            }
        }

        int center = connected.OrderBy(i => (nodes[i].water - player.transform.position).sqrMagnitude).First();
        bool acrossX = connected.Max(i => nodes[i].water.x) - connected.Min(i => nodes[i].water.x) >= connected.Max(i => nodes[i].water.z) - connected.Min(i => nodes[i].water.z);
        int left = connected.OrderBy(i => acrossX ? nodes[i].water.x : nodes[i].water.z).First();
        int right = connected.OrderByDescending(i => acrossX ? nodes[i].water.x : nodes[i].water.z).First();
        if (left == center || right == center)
        {
            center = connected.OrderBy(i => (nodes[i].water - Vector3.Lerp(nodes[left].water, nodes[right].water, 0.5f)).sqrMagnitude).First();
        }

        var routes = new List<BeachEscortRoutes.Route>();
        int[] chapters = { 9, 13, 16, 24 };
        for (int c = 0; c < chapters.Length; c++)
        {
            for (int wave = 1; wave <= (chapters[c] == 24 ? 2 : 3); wave++)
            {
                float reach = 70f + c * 15f;
                int[] docks = {
                    center,
                    AlongPath(nodes, Path(nodes, center, left), reach),
                    AlongPath(nodes, Path(nodes, center, right), reach)
                };
                int direction = c % 2 == 0 ? 1 : 2;
                int start = ((wave - 1) * direction) % 3;
                int finish = (start + direction) % 3;
                var indices = Path(nodes, docks[start], docks[finish]);
                var path = new BeachEscortRoutes.Route {
                    chapter = chapters[c],
                    wave = wave,
                    waterPoints = indices.Select(i => nodes[i].water).ToArray(),
                    shorePoints = indices.Select(i => nodes[i].shore).ToArray()
                };
                float[] distance = new float[indices.Count];
                for (int i = 1; i < distance.Length; i++)
                {
                    distance[i] = distance[i - 1] + Vector3.Distance(path.waterPoints[i - 1], path.waterPoints[i]);
                }

                path.length = distance[distance.Length - 1];
                if (path.length < 25f)
                {
                    throw new InvalidOperationException("Coastal route too short: " + path.chapter + "/" + wave + ", " + path.length);
                }

                int stops = Mathf.Min(5, BeachChapterCatalog.Get(path.chapter).ObjectiveCount + wave - 1);
                path.checkpointIndices = new int[stops];
                for (int stop = 0; stop < stops; stop++)
                {
                    float goal = path.length * (stop + 1) / stops;
                    int index = Array.FindIndex(distance, d => d >= goal - 0.01f);
                    path.checkpointIndices[stop] = Mathf.Max(stop == 0 ? 1 : path.checkpointIndices[stop - 1] + 1, index);
                }

                routes.Add(path);
            }
        }

        var asset = AssetDatabase.LoadAssetAtPath<BeachEscortRoutes>(RoutePath);
        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<BeachEscortRoutes>();
            AssetDatabase.CreateAsset(asset, RoutePath);
        }

        asset.SetRoutes(routes.ToArray());
        EditorUtility.SetDirty(asset);
        var mission = Find<BeachChapterMission>(scene);
        var settings = new SerializedObject(mission);
        settings.FindProperty("escortRoutes").objectReferenceValue = asset;
        settings.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return "Baked " + routes.Count + " coastal routes, " + nodes.Count + " water nodes, " + connected.Count + " connected. " + string.Join(
            "; ",
            routes.Select(r => r.chapter + "/" + r.wave + ": " + r.length.ToString("F1") + "m").ToArray()
        );
    }

    private static List<int> Path(List<Node> nodes, int from, int to)
    {
        var open = new List<int> {
            from
        };
        var cost = new Dictionary<int, float> {
            [from] = 0f
        };
        var parent = new Dictionary<int, int>();
        var closed = new HashSet<int>();
        while (open.Count > 0)
        {
            int current = open.OrderBy(i => cost[i] + Vector3.Distance(nodes[i].water, nodes[to].water)).First();
            open.Remove(current);
            if (current == to)
            {
                var result = new List<int> {
                    to
                };
                while (current != from)
                {
                    current = parent[current];
                    result.Add(current);
                }

                result.Reverse();
                return result;
            }

            closed.Add(current);
            foreach (int next in nodes[current].links)
            {
                if (closed.Contains(next)) continue;
                float distance = cost[current] + Vector3.Distance(nodes[current].water, nodes[next].water);
                if (cost.ContainsKey(next) && cost[next] <= distance) continue;
                cost[next] = distance;
                parent[next] = current;
                if (!open.Contains(next))
                {
                    open.Add(next);
                }
            }
        }

        throw new InvalidOperationException("Coastal dock is unreachable.");
    }

    private static int AlongPath(List<Node> nodes, List<int> path, float length)
    {
        float distance = 0f;
        for (int i = 1; i < path.Count; i++)
        {
            distance += Vector3.Distance(nodes[path[i - 1]].water, nodes[path[i]].water);
            if (distance >= length) return path[i];
        }

        return path[path.Count - 1];
    }

    public static string ApplyUI()
    {
        EditOnly();
        var scene = Battle();
        var view = Find<BeachRunUI>(scene);
        var safe = view.transform.Find("SafeArea");
        var hud = safe.Find("GameplayHUD");
        var bar = hud.Find("EscortHUD");
        if (bar == null)
        {
            bar = UnityEngine.Object.Instantiate(hud.Find("BossHUD").gameObject, hud).transform;
            bar.name = "EscortHUD";
        }

        var settings = new SerializedObject(view);
        settings.FindProperty("escortHud").objectReferenceValue = bar.gameObject;
        var boss = new SerializedObject(view);
        var title = (TextMeshProUGUI)boss.FindProperty("bossTitle").objectReferenceValue;
        var fill = (Image)boss.FindProperty("bossFill").objectReferenceValue;
        settings.FindProperty("escortTitle").objectReferenceValue = bar.Find(Relative(title.transform, hud.Find("BossHUD"))).GetComponent<TextMeshProUGUI>();
        settings.FindProperty("escortFill").objectReferenceValue = bar.Find(Relative(fill.transform, hud.Find("BossHUD"))).GetComponent<Image>();
        settings.ApplyModifiedPropertiesWithoutUndo();
        var hint = hud.Find("SupplyHint").GetComponent<TextMeshProUGUI>();
        var hintBackdrop = hud.Find("InteractionBackdrop");
        if (hintBackdrop == null)
        {
            var go = new GameObject("InteractionBackdrop", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(hud, false);
            hintBackdrop = go.transform;
        }

        var hintRect = hint.rectTransform;
        var hintBackgroundRect = (RectTransform)hintBackdrop;
        hintBackgroundRect.anchorMin = hintRect.anchorMin;
        hintBackgroundRect.anchorMax = hintRect.anchorMax;
        hintBackgroundRect.pivot = hintRect.pivot;
        hintBackgroundRect.anchoredPosition = hintRect.anchoredPosition;
        hintBackgroundRect.sizeDelta = new Vector2(hintRect.sizeDelta.x, 32f);
        hintBackdrop.GetComponent<Image>().color = new Color(0.025f, 0.12f, 0.17f, 0.88f);
        hintBackdrop.GetComponent<Image>().raycastTarget = false;
        hintBackdrop.SetSiblingIndex(hint.transform.GetSiblingIndex());
        hintBackdrop.gameObject.SetActive(false);
        settings.Update();
        settings.FindProperty("interactionBackdrop").objectReferenceValue = hintBackdrop.gameObject;
        settings.ApplyModifiedPropertiesWithoutUndo();
        hint.enableAutoSizing = true;
        hint.fontSizeMin = 14f;
        hint.fontSizeMax = 18f;
        hint.enableWordWrapping = false;
        var encounter = hud.Find("Encounter").GetComponent<TextMeshProUGUI>();
        encounter.enableAutoSizing = true;
        encounter.fontSizeMin = 14f;
        encounter.fontSizeMax = 20f;
        encounter.enableWordWrapping = false;
        foreach (string path in new[] { "WaveBackdrop", "HealthPanel", "CombatHUD", "BossHUD", "EscortHUD" })
        {
            var image = hud.Find(path).GetComponent<Image>();
            image.color = new Color(0.045f, 0.18f, 0.24f, 0.96f);
            Depth(image, true);
        }

        var wallet = safe.Find("WalletBackdrop").GetComponent<Image>();
        wallet.color = new Color(0.045f, 0.18f, 0.24f, 0.96f);
        Depth(wallet, true);
        foreach (string path in new[] { "Wave", "Encounter", "HealthPanel/HealthTMP", "CombatHUD/AmmoValue" })
        {
            hud.Find(path).GetComponent<TextMeshProUGUI>().color = new Color(1f, 0.97f, 0.86f);
        }

        safe.Find("Wallet").GetComponent<TextMeshProUGUI>().color = new Color(1f, 0.97f, 0.86f);
        foreach (var button in view.GetComponentsInChildren<Button>(true))
        {
            Depth(button.GetComponent<Image>(), false);
        }

        foreach (var rect in view.GetComponentsInChildren<RectTransform>(true))
        {
            rect.localScale = Vector3.one;
        }

        bar.gameObject.SetActive(false);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        var hub = SceneManager.GetSceneByPath("Assets/Scenes/BeachMainMenu.unity");
        if (hub.isLoaded)
        {
            foreach (var button in hub.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Button>(true)))
            {
                Depth(button.GetComponent<Image>(), false);
            }

            EditorSceneManager.MarkSceneDirty(hub);
            EditorSceneManager.SaveScene(hub);
        }

        return "UI gradient lighting, raised rims and drop shadows applied; ship hull bar wired; all RectTransform scales one.";
    }

    private static string Relative(Transform child, Transform root)
    {
        var names = new List<string>();
        while (child != root)
        {
            names.Add(child.name);
            child = child.parent;
        }

        names.Reverse();
        return string.Join("/", names.ToArray());
    }

    private static void Depth(Image image, bool rim)
    {
        if (image == null) return;
        if (image.GetComponent<BeachPanelDepth>() == null)
        {
            image.gameObject.AddComponent<BeachPanelDepth>();
        }

        var shadow = image.GetComponent<Shadow>();
        if (shadow == null)
        {
            shadow = image.gameObject.AddComponent<Shadow>();
        }

        shadow.effectColor = new Color(0.025f, 0.075f, 0.1f, 0.7f);
        shadow.effectDistance = new Vector2(0f, -4f);
        shadow.useGraphicAlpha = true;
        if (!rim) return;
        foreach (string name in new[] { "RaisedRim", "LowerRim" })
        {
            var child = image.transform.Find(name);
            if (child == null)
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(image.transform, false);
                child = go.transform;
            }

            var line = child.GetComponent<Image>();
            line.raycastTarget = false;
            bool upper = name == "RaisedRim";
            line.color = upper ? new Color(0.85f, 1f, 1f, 0.24f) : new Color(0.01f, 0.06f, 0.1f, 0.5f);
            var rect = (RectTransform)child;
            rect.anchorMin = new Vector2(0f, upper ? 1f : 0f);
            rect.anchorMax = new Vector2(1f, upper ? 1f : 0f);
            rect.pivot = new Vector2(0.5f, upper ? 1f : 0f);
            rect.sizeDelta = new Vector2(-8f, 2f);
            rect.anchoredPosition = new Vector2(0f, upper ? -2f : 2f);
            child.SetAsFirstSibling();
        }
    }
}
