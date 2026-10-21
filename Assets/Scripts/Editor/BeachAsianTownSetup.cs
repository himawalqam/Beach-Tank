using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Unity.AI.Navigation;

/// <summary>
/// Authors this town in Edit Mode; source-package prefabs, materials and demo are read-only.
/// </summary>
public static class BeachAsianTownSetup
{
    public const string Folder = "Assets/Gameplay/AsianCoast/";
    public const string RootName = "Asian Coastal Town";
    private const string Package = "Assets/Assets/Stylized Asia RG/";
    private const float Sea = -13.05f;
    private static Terrain terrain;
    private static Transform structures;
    private static Transform vegetation;
    private static Transform details;
    private static readonly Vector2[] MainRoad = {
        new Vector2(27, -78),
        new Vector2(27, -57),
        new Vector2(31, -41),
        new Vector2(26, -24),
        new Vector2(26, -10),
        new Vector2(26, 17),
        new Vector2(42, 34),
        new Vector2(56, 55)
    };
    private static readonly Vector2[] LeftRoad = {
        new Vector2(27, -62),
        new Vector2(10, -53),
        new Vector2(10, -40),
        new Vector2(16, -24),
        new Vector2(26, -18)
    };
    private static readonly Vector2[] RightRoad = {
        new Vector2(27, -62),
        new Vector2(42, -53),
        new Vector2(48, -35),
        new Vector2(64, -23),
        new Vector2(77, -10),
        new Vector2(64, 16),
        new Vector2(42, 30)
    };

    public static float Height(float x, float z)
    {
        // A modest two-terrace island; beaches ease into the seabed rather than vertical box edges.
        var q = new Vector2(Mathf.Abs(x - 27) - 44, Mathf.Abs(z - 3.5f) - 73.5f);
        float shore = 18 - (Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0));
        shore = Mathf.Min(shore, 88 - x + 2.2f * Mathf.Sin(z * 0.09f), z + 87 + 2.8f * Mathf.Sin(x * 0.065f));
        float land = -16.1f + 3.95f * Mathf.SmoothStep(0, 1, Mathf.Clamp01(shore / 11f));
        float terrace = 2.4f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-2, 12, z));
        float upper = 0.9f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(33, 48, z));
        float westernBank = 2.8f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-4, -25, x));
        land += (terrace + upper + westernBank) * Mathf.Clamp01(shore / 12f);
        // Tidal inlet crossed by two genuine bridges; the west end curls into a planted rock bank.
        float inlet = 1f - Mathf.SmoothStep(0, 1, Mathf.Clamp01((Mathf.Abs(z + 10) - 2f) / 3f));
        inlet *= Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-28, -15, x));
        land = Mathf.Lerp(land, -15.3f, inlet);
        return land;
    }

    private static T Store<T>(T value, string filename) where T : UnityEngine.Object
    {
        string path = Folder + filename;
        var old = AssetDatabase.LoadAssetAtPath<T>(path);
        if (old == null)
        {
            AssetDatabase.CreateAsset(value, path);
            return value;
        }

        var oldMesh = old as Mesh;
        var sourceMesh = value as Mesh;
        if (oldMesh != null && sourceMesh != null)
        {
            // CopySerialized can leave the renderer's native vertex buffer stale until reimport.
            oldMesh.Clear();
            oldMesh.vertices = sourceMesh.vertices;
            oldMesh.uv = sourceMesh.uv;
            oldMesh.triangles = sourceMesh.triangles;
            oldMesh.normals = sourceMesh.normals;
            oldMesh.RecalculateBounds();
            oldMesh.UploadMeshData(false);
        }
        else
        {
            EditorUtility.CopySerialized(value, old);
        }

        UnityEngine.Object.DestroyImmediate(value);
        EditorUtility.SetDirty(old);
        return old;
    }

    private static Transform Group(string name, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static Bounds Bounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds;
        foreach (var r in rs)
        {
            b.Encapsulate(r.bounds);
        }

        return b;
    }

    private static GameObject Model(
        string asset,
        string name,
        float x,
        float z,
        float yaw = 0,
        float scale = 1,
        Transform parent = null,
        bool solid = true,
        bool distant = false
    )
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Package + "Prefabs/" + asset + " Variant.prefab");
        if (prefab == null) throw new InvalidOperationException("Missing source prefab " + asset);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        go.transform.SetParent(parent ?? structures, false);
        go.transform.localScale = Vector3.one * scale;
        go.transform.rotation = Quaternion.Euler(0, yaw, 0);
        go.transform.position = Vector3.zero;
        var b = Bounds(go);
        go.transform.position = new Vector3(x - b.center.x, Height(x, z) - b.min.y, z - b.center.z);
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = distant ? ShadowCastingMode.Off : ShadowCastingMode.On;
            r.receiveShadows = true;
        }

        if (!solid)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>())
            {
                c.enabled = false;
            }
        }

        foreach (var t in go.GetComponentsInChildren<Transform>())
        {
            GameObjectUtility.SetStaticEditorFlags(
                t.gameObject,
                StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic
            );
        }

        return go;
    }

    private static void Building(string asset, string name, float x, float z, float yaw, float scale = 1)
    {
        var go = Model(asset, name, x, z, yaw, scale);
        // A compact building shell is cheaper than the 16k-triangle decorative roof collider.
        foreach (var c in go.GetComponentsInChildren<Collider>())
        {
            c.enabled = false;
        }

        UnityEngine.Bounds b;
        BeachCollisionGeometry.TryLocalBounds(go, out b);
        var box = go.AddComponent<BoxCollider>();
        box.center = new Vector3(b.center.x, b.min.y + b.size.y * 0.38f, b.center.z);
        box.size = new Vector3(b.size.x * 0.8f, b.size.y * 0.76f, b.size.z * 0.78f);
    }

    private static void Tree(string asset, string name, float x, float z, float yaw, float scale)
    {
        var go = Model(asset, name, x, z, yaw, scale, vegetation, false);
        var trunk = go.AddComponent<CapsuleCollider>();
        trunk.radius = 0.28f;
        trunk.height = 3.4f;
        trunk.center = new Vector3(0, 1.7f, 0);
    }

    private static void Wall(string name, float x, float z, float yaw, float length, float height = 1)
    {
        var go = Model("GardenWall_3", name, x, z, yaw);
        go.transform.localScale = new Vector3(length / 3f, height, 1);
        var b = Bounds(go);
        go.transform.position += Vector3.up * (Height(x, z) - b.min.y);
    }

    private static float RoadDistance(Vector2 p, Vector2[] line)
    {
        float best = float.MaxValue;
        for (int i = 1; i < line.Length; i++)
        {
            var d = line[i] - line[i - 1];
            float t = Mathf.Clamp01(Vector2.Dot(p - line[i - 1], d) / d.sqrMagnitude);
            best = Mathf.Min(best, Vector2.Distance(p, line[i - 1] + d * t));
        }

        return best;
    }

    private static void Ground(Transform root)
    {
        var data = new TerrainData {
            heightmapResolution = 257,
            alphamapResolution = 256,
            size = new Vector3(200, 24, 200),
            baseMapResolution = 512
        };
        var heights = new float[257, 257];
        for (int z = 0; z < 257; z++)
        {
            for (int x = 0; x < 257; x++)
            {
                heights[z, x] = (Height(-73.2f + x * 200f / 256, -100 + z * 200f / 256) + 18) / 24f;
            }
        }

        data.SetHeights(0, 0, heights);
        var layerNames = new[] { "Grass Layer", "NewLayer", "Brick Layer" };
        var layers = new TerrainLayer[3];
        for (int i = 0; i < 3; i++)
        {
            var l = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<TerrainLayer>(Package + "Layers/" + layerNames[i] + ".terrainlayer"));
            l.name = "Coastal " + layerNames[i];
            l.tileSize = Vector2.one * (i == 0 ? 10 : 6);
            l.normalScale = 0.15f;
            l.smoothness = 0.05f;
            l.metallic = 0;
            layers[i] = Store(l, "GroundLayer" + i + ".terrainlayer");
        }

        data.terrainLayers = layers;
        data = Store(data, "TownTerrain.asset");
        PaintGround(data);
        var go = Terrain.CreateTerrainGameObject(data);
        go.name = "Coastal terraces and tidal inlet";
        go.transform.SetParent(root, false);
        go.transform.position = new Vector3(-73.2f, -18, -100);
        terrain = go.GetComponent<Terrain>();
        terrain.materialTemplate = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/TerrainLit.mat");
        terrain.heightmapPixelError = 8;
        terrain.basemapDistance = 110;
        terrain.drawInstanced = true;
        terrain.treeDistance = 0;
    }

    private static void PaintGround(TerrainData data)
    {
        var paint = new float[256, 256, 3];
        for (int z = 0; z < 256; z++)
        {
            for (int x = 0; x < 256; x++)
            {
                var p = new Vector2(-73.2f + x * 200f / 255, -100 + z * 200f / 255);
                float distance = Mathf.Min(RoadDistance(p, MainRoad), RoadDistance(p, LeftRoad), RoadDistance(p, RightRoad));
                float road = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(3.6f, 5.5f, distance));
                float courtyard = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(13, 18, Mathf.Max(Mathf.Abs(p.x - 28), Mathf.Abs(p.y - 21))));
                float arena = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(16, 22, Vector2.Distance(p, new Vector2(56, 62))));
                float beach = 1 - Mathf.Clamp01((Height(p.x, p.y) + 13.05f) / 1.1f);
                float paving = Mathf.Max(courtyard * 0.82f, arena * 0.92f);
                road = Mathf.Max(road, beach);
                paint[z, x, 2] = paving;
                paint[z, x, 1] = (1 - paving) * road;
                paint[z, x, 0] = (1 - paving) * (1 - road);
            }
        }

        data.SetAlphamaps(0, 0, paint);
        EditorUtility.SetDirty(data);
    }

    private static Mesh WaterMesh()
    {
        var m = new Mesh {
            name = "Coastal sea plane"
        };
        m.vertices = new[] {
            new Vector3(-2000, 0, -2000),
            new Vector3(-2000, 0, 2000),
            new Vector3(2000, 0, 2000),
            new Vector3(2000, 0, -2000)
        };
        m.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
        m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        m.RecalculateNormals();
        m.RecalculateBounds();
        return Store(m, "SeaPlane.asset");
    }

    private static void Water(Transform root, Scene scene)
    {
        var mesh = WaterMesh();
        var material = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<Material>(Package + "Materials/Water IS.mat"));
        material.name = "Coastal summer water";
        material = Store(material, "SummerWater.mat");
        var go = new GameObject("Summer sea and tidal inlet", typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(root, false);
        go.transform.position = new Vector3(26.8f, Sea, 0);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        var zone = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<WaterRefugeZone>()).Single();
        var probe = zone.SurfaceProbe;
        probe.transform.position = go.transform.position;
        probe.transform.rotation = Quaternion.identity;
        probe.transform.localScale = Vector3.one;
        probe.sharedMesh = mesh;
        probe.gameObject.layer = 2;
    }

    private static void Bridges(Transform root)
    {
        foreach (float x in new[] { 26f, 77f })
        {
            var bridge = Model("RiverBridge_1", x == 26 ? "Main tidal bridge" : "Seaward flanking bridge", x, -10, 90, 0.6f);
            bridge.transform.position = new Vector3(x, -12.15f, -10);
            // Source deck rises 2.1m; its ends meet the road.
        }

        var covered = Model("FootBridge_1", "Covered coastal overlook", 77, 28, 0, 0.7f);
        // This roofed footbridge is on a dry quay, not the only route across the channel.
        var stairs = Model("Stairs_1", "Shrine stair approach", 26, 5, 180, 0.5f);
        stairs.transform.localScale = new Vector3(1.15f, 0.26f, 0.65f);
        var b = Bounds(stairs);
        stairs.transform.position += new Vector3(26 - b.center.x, -12.15f - b.min.y, 5 - b.center.z);
        // Keep the visual treads but use one smooth, low-triangle ramp to avoid 0.18m step-limit snags.
        foreach (var c in stairs.GetComponentsInChildren<Collider>())
        {
            c.enabled = false;
        }

        var ramp = new GameObject("Continuous stair ramp", typeof(MeshCollider));
        ramp.transform.SetParent(root, false);
        var m = new Mesh {
            name = "Stair walking ramp"
        };
        m.vertices = new[] {
            new Vector3(23.5f, -12.15f, -2),
            new Vector3(23.5f, -9.75f, 12),
            new Vector3(28.5f, -9.75f, 12),
            new Vector3(28.5f, -12.15f, -2)
        };
        m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        m.RecalculateNormals();
        m.RecalculateBounds();
        ramp.GetComponent<MeshCollider>().sharedMesh = Store(m, "StairRamp.asset");
    }

    private static void Architecture()
    {
        Building("Small Building_1", "A · Fisherman's hut", 12, -74, 15, 0.85f);
        Building("Building_4", "A · Arrival tea house", 45, -74, -20, 1.2f);
        Model("Gate_1", "A · Town entrance", 27, -63, 0, 2);
        Building("Building_1", "B · Warm roof merchant house", 0, -54, 0, 0.72f);
        Building("Building_3", "B · West alley shop", 6, -35, 90, 1.05f);
        Building("Building_6", "B · East corner house", 53, -44, 90, 0.85f);
        Building("Building_2", "B · West canal house", 7, -19, 180, 0.85f);
        Building("Building 5", "B · Canal tea room", 54, -23, 180, 0.9f);
        Building("Building_2", "B · South market house", 44, -60, 180, 0.75f);
        Building("Small Building_1", "B · Side lane store", -12, -28, 35, 0.9f);
        Wall("B · West corner cover", 18, -35, 20, 4.2f, 0.58f);
        Wall("B · East market cover", 38, -25, -15, 4.5f, 0.55f);
        Model("Rock_4", "B · River stone cover", 39, -47, 20, 1.1f);
        Model("Cart_1", "B · Market cart cover", 21, -52, -35, 1.35f);
        Building("Dojo_1", "C · Hillside dojo", -5, 17, 90, 0.52f);
        Building("Pagoda", "C · Sakura lookout pagoda", 5, 39, 0, 0.95f);
        Building("Shrine_1", "C · Courtyard shrine", 42, 36, 180, 1.4f);
        Model("GardenWall_Gate", "C · Courtyard entry gate", 26, 12, 0, 1.65f);
        Wall("C · West garden wall", 11, 24, 90, 19, 0.9f);
        Wall("C · North garden wall", 26, 39, 0, 13, 0.8f);
        Wall("C · Low defensive wall", 43, 15, 0, 4, 0.58f);
        Model("Rock_4", "C · Planted rock cover", 17, 30, 55, 1.4f);
        Model("Gong", "C · Dojo gong", 7, 13, 90, 1.4f, details, false);
        Model("Drum", "C · Ceremony drum", 9, 17, 10, 1.3f, details, false);
        Building("Shrine_1", "D · Sea shrine backdrop", 56, 86, 180, 2.2f);
        Building("Pagoda", "D · Headland tower", 82, 84, 15, 1.05f);
        Model("Gate_1", "D · Final terrace threshold", 52, 40, 0, 2.2f);
        Model("Rock_4", "D · West evasion cover", 39, 55, 70, 1.8f);
        Model("Rock_4", "D · Northeast evasion cover", 73, 76, -20, 1.6f);
        Wall("D · East shelter", 76, 61, 80, 5, 0.57f);
        Wall("D · Southwest shelter", 44, 44, -20, 4.5f, 0.55f);
        foreach (var p in new[] {
            new Vector2(-35, -61),
            new Vector2(-30, -23),
            new Vector2(-24, 18),
            new Vector2(-17, 44),
            new Vector2(79, -77),
            new Vector2(93, 9),
            new Vector2(95, 42),
            new Vector2(30, 84)
        })
        {
            Model("Rock_2", "Shoreline outcrop", p.x, p.y, p.x * 7, 0.65f, structures, true, true);
        }
    }

    private static void PlantsAndProps()
    {
        Tree("Sakura_1", "A · Pink entry silhouette", 3, -76, 20, 0.78f);
        Tree("Sakura_2", "A · Entry right framing", 54, -72, -35, 0.7f);
        Tree("Sakura_1", "B · West shop garden", -4, -31, 95, 0.75f);
        Tree("Sakura_2", "B · Canal bank blossom", 68, -29, 12, 0.8f);
        Tree("Sakura_2", "C · Courtyard hero tree", 13, 21, -18, 0.85f);
        Tree("Sakura_1", "C · Dojo edge blossom", -16, 8, 145, 0.8f);
        Tree("Sakura_1", "C · Pagoda blossom", -4, 37, 35, 0.72f);
        Tree("Sakura_2", "C · Northeast framing", 55, 32, 80, 0.76f);
        Tree("Sakura_1", "D · Western blossom", 28, 64, 90, 0.82f);
        Tree("Sakura_2", "D · East sea framing", 84, 72, 30, 0.75f);
        Tree("Sakura_1", "D · Rear shrine framing", 44, 88, 150, 0.8f);
        Tree("Sakura_2", "D · Rear right framing", 70, 89, 25, 0.8f);
        // Hand-authored, uneven clusters at garden edges; no regular rows or full-map grass blanket.
        var clusters = new[] {
            new Vector2(-15, -43),
            new Vector2(60, -55),
            new Vector2(-12, 28),
            new Vector2(56, 25),
            new Vector2(32, 76),
            new Vector2(83, 41)
        };
        var offsets = new[] {
            new Vector2(-2, 0),
            new Vector2(0.3f, 1.7f),
            new Vector2(2.2f, -0.5f),
            new Vector2(1, 3.8f)
        };
        for (int i = 0; i < clusters.Length; i++)
        {
            for (int j = 0; j < offsets.Length; j++)
            {
                var p = clusters[i] + offsets[j];
                Model("Bambo_1", "Garden bamboo cluster", p.x, p.y, i * 53 + j * 31, 1.1f + j * 0.13f, vegetation, false, true);
            }
        }

        var beds = new[] {
            new Vector2(7, -71),
            new Vector2(48, -69),
            new Vector2(-2, -39),
            new Vector2(13, -35),
            new Vector2(57, -27),
            new Vector2(72, -18),
            new Vector2(7, 15),
            new Vector2(8, 31),
            new Vector2(45, 39),
            new Vector2(59, 25),
            new Vector2(37, 55),
            new Vector2(77, 70)
        };
        for (int i = 0; i < beds.Length; i++)
        {
            var p = beds[i];
            Model("Bush_1", "Planted garden edge", p.x, p.y, i * 79, 0.85f, vegetation, false, true);
            Model("Grass", "Sparse ground tuft", p.x + 1.1f, p.y - 0.7f, i * 47, 0.9f, vegetation, false, true);
            if (i % 2 == 0)
            {
                Model("Flower_2_Multi", "Small summer flower bed", p.x - 0.7f, p.y + 0.9f, i * 53, 0.8f, details, false, true);
            }
        }

        foreach (var p in new[] {
            new Vector2(20, -62),
            new Vector2(34, -63),
            new Vector2(20, 9),
            new Vector2(32, 9),
            new Vector2(48, 40),
            new Vector2(59, 40),
            new Vector2(49, 81),
            new Vector2(64, 81)
        })
        {
            Model("Stone Lamp_1", "Route stone lantern", p.x, p.y, 0, 2.1f, details);
        }

        Model("Table_1", "B · Market tea table", 36, -56, 25, 1.5f, details, false);
        Model("Chair_1", "B · Tea stool", 35, -58, 50, 1.25f, details, false);
        Model("Umbrella", "B · Summer market umbrella", 38, -56, 0, 3.2f, details, false);
        Model("Sign_1", "A · Town wayfinding", 31, -61, 180, 1.35f, details, false);
        Model("Sign_1", "C · Shrine approach sign", 47, 33, 0, 1.3f, details, false);
        Model("Pot", "B · Shop pot", 10, -32, 0, 1.1f, details, false);
        Model("Pot", "C · Shrine pot", 40, 33, 0, 1.1f, details, false);
        foreach (float z in new[] { -51f, -44f, -37f, 23f, 32f, 39f })
        {
            Model("Fence 1_1", "Coastal quay fence", 85, z, 0, 1.7f, details);
        }

        var boat = Model("Boat_1", "Moored summer fishing boat", 104, -56, 10, 0.62f, details, false, true);
        boat.transform.position += Vector3.up * (Sea + 0.1f - Bounds(boat).min.y);
        foreach (var p in new[] {
            new Vector2(88, -17),
            new Vector2(87, 2),
            new Vector2(87, 35)
        })
        {
            Model("Reed Multi", "Tidal bank reeds", p.x, p.y, p.x * 3, 1, vegetation, false, true);
        }
    }

    private static Vector3 Point(float x, float z) => new Vector3(x, Height(x, z) + 0.08f, z);

    private static BeachSpawnGate Gate(
        Transform parent,
        string name,
        float x,
        float z,
        TMPro.TMP_FontAsset font,
        bool water = false,
        float spread = 3
    )
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = water ? new Vector3(x, -16.1f, z) : Point(x, z);
        var gate = go.AddComponent<BeachSpawnGate>();
        gate.title = name;
        gate.water = water;
        gate.spread = spread;
        gate.labelFont = font;
        return gate;
    }

    private static void Gameplay(GameObject root, Scene scene)
    {
        var roots = scene.GetRootGameObjects();
        var mission = roots.SelectMany(r => r.GetComponentsInChildren<BeachChapterMission>()).Single();
        var old = new SerializedObject(mission);
        var font = (TMPro.TMP_FontAsset)old.FindProperty("objectiveFont").objectReferenceValue;
        var lanes = Group("Town reinforcement lanes", root.transform);
        var layout = root.AddComponent<BeachTownLayout>();
        var regions = new[] {
            new BeachTownLayout.Region {
                title = "樱港街巷",
                center = Point(27, -40),
                arrivalRadius = 18,
                objectivePoints = new[] {
                    Point(25, -43),
                    Point(40, -38),
                    Point(27, -23),
                    Point(50, -30),
                    Point(15, -25),
                    Point(33, -54),
                    Point(13, -52),
                    Point(48, -50)
                },
                gates = new[] {
                    Gate(lanes, "街巷西口", -8, -42, font),
                    Gate(lanes, "街巷东口", 66, -40, font),
                    Gate(lanes, "水桥南口", 27, -18, font)
                }
            },
            new BeachTownLayout.Region {
                title = "樱庭神社",
                center = Point(29, 23),
                arrivalRadius = 16,
                objectivePoints = new[] {
                    Point(27, 20),
                    Point(38, 27),
                    Point(23, 34),
                    Point(37, 13),
                    Point(17, 15),
                    Point(47, 24),
                    Point(25, 10),
                    Point(46, 32)
                },
                gates = new[] {
                    Gate(lanes, "道场侧路", -13, 6, font),
                    Gate(lanes, "神社海侧", 64, 19, font),
                    Gate(lanes, "高地北路", 33, 44, font)
                }
            },
            new BeachTownLayout.Region {
                title = "海望 Boss 广场",
                center = Point(56, 62),
                arrivalRadius = 19,
                objectivePoints = new[] {
                    Point(56, 54),
                    Point(48, 63),
                    Point(65, 61),
                    Point(54, 74),
                    Point(68, 50),
                    Point(43, 70),
                    Point(62, 78),
                    Point(71, 68)
                },
                gates = new[] {
                    Gate(lanes, "广场西坡", 31, 58, font),
                    Gate(lanes, "广场海侧", 84, 57, font),
                    Gate(lanes, "神社北口", 55, 78, font)
                }
            }
        };
        var boss = Gate(lanes, "Boss · 神社前庭", 56, 72, font, false, 2.5f);
        Gate(lanes, "南侧海湾", 101, -30, font, true, 4);
        Gate(lanes, "北侧航道", 102, 48, font, true, 4);
        layout.Configure(regions, boss);
        old.FindProperty("townLayout").objectReferenceValue = layout;
        old.ApplyModifiedPropertiesWithoutUndo();
        var director = roots.SelectMany(r => r.GetComponentsInChildren<EnemyDirector>()).Single();
        var so = new SerializedObject(director);
        so.FindProperty("townLayout").objectReferenceValue = layout;
        so.ApplyModifiedPropertiesWithoutUndo();
        var routes = ScriptableObject.CreateInstance<BeachEscortRoutes>();
        var entries = new List<BeachEscortRoutes.Route>();
        for (int chapter = 1; chapter <= 25; chapter++)
        {
            for (int wave = 1; wave <= 3; wave++)
            {
                if (BeachStageCatalog.Get(chapter, wave).Mission == BeachMissionType.Escort)
                {
                    var water = new Vector3[9];
                    var shore = new Vector3[9];
                    float length = 0;
                    for (int i = 0; i < 9; i++)
                    {
                        float z = -40 + i * 13;
                        water[i] = new Vector3(95, Sea + 0.08f, z);
                        shore[i] = Point(77, z);
                        if (i > 0)
                        {
                            length += Vector3.Distance(water[i - 1], water[i]);
                        }
                    }

                    entries.Add(new BeachEscortRoutes.Route { chapter = chapter, wave = wave, waterPoints = water, shorePoints = shore, checkpointIndices = new[] { 3, 6, 8 }, length = length });
                }
            }
        }

        routes.SetRoutes(entries.ToArray());
        routes = Store(routes, "TownEscortRoutes.asset");
        old.FindProperty("escortRoutes").objectReferenceValue = routes;
        old.ApplyModifiedPropertiesWithoutUndo();
        var player = roots.SelectMany(r => r.GetComponentsInChildren<PlayerController>()).Single();
        player.transform.position = Point(27, -77);
        player.transform.rotation = Quaternion.identity;
        var camera = roots.SelectMany(r => r.GetComponentsInChildren<CameraFollow>()).Single();
        camera.transform.position = player.transform.position + new Vector3(0.8f, 2.7f, -6);
        camera.transform.LookAt(player.transform.position + Vector3.up * 1.5f + Vector3.forward * 2);
    }

    public static string FixHead()
    {
        const string path = "Assets/Animations/UpperBodyWeaponNoHead.mask";
        var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(path);
        if (mask == null)
        {
            mask = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<AvatarMask>("Assets/UpperBodyMask.mask"));
            mask.name = "UpperBodyWeaponNoHead";
            AssetDatabase.CreateAsset(mask, path);
        }

        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, false);
        EditorUtility.SetDirty(mask);
        var c = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animations/PlayerGameplay.controller");
        var layers = c.layers;
        layers[1].avatarMask = mask;
        layers[1].iKPass = true;
        c.layers = layers;
        EditorUtility.SetDirty(c);
        AssetDatabase.SaveAssets();
        return "Original mask retained; shared combat layer excludes Head/Neck; hand IK stays enabled.";
    }

    private static void Lighting(Scene scene)
    {
        var roots = scene.GetRootGameObjects();
        var sun = roots.SelectMany(r => r.GetComponentsInChildren<Light>()).Single(l => l.type == LightType.Directional);
        sun.transform.rotation = Quaternion.Euler(48, -35, 0);
        sun.color = new Color(1, 0.94f, 0.84f);
        sun.intensity = 1.05f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.72f;
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.63f, 0.78f, 0.94f);
        RenderSettings.ambientEquatorColor = new Color(0.56f, 0.65f, 0.62f);
        RenderSettings.ambientGroundColor = new Color(0.32f, 0.39f, 0.42f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.0035f;
        RenderSettings.fogColor = new Color(0.68f, 0.85f, 0.96f);
        var sky = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<Material>(Package + "Sky/Sky Material.mat"));
        RenderSettings.skybox = Store(sky, "SummerSky.mat");
        var volume = roots.SelectMany(r => r.GetComponentsInChildren<Volume>()).Single();
        var profile = UnityEngine.Object.Instantiate(volume.sharedProfile);
        profile.name = "Asian coast summer";
        // Clone sub-assets too; editing an instantiated profile must never mutate its source components.
        profile.components = volume.sharedProfile.components.Select(c => UnityEngine.Object.Instantiate(c)).ToList();
        var existing = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Folder + "SummerVolume.asset");
        if (existing != null)
        {
            throw new InvalidOperationException("SummerVolume already exists; preserve it and adjust in Inspector.");
        }

        AssetDatabase.CreateAsset(profile, Folder + "SummerVolume.asset");
        foreach (var c in profile.components)
        {
            AssetDatabase.AddObjectToAsset(c, profile);
        }

        ColorAdjustments color;
        if (!profile.TryGet(out color))
        {
            color = profile.Add<ColorAdjustments>(true);
            AssetDatabase.AddObjectToAsset(color, profile);
        }

        color.postExposure.Override(0.2f);
        color.contrast.Override(5);
        color.saturation.Override(7);
        Bloom bloom;
        if (profile.TryGet(out bloom))
        {
            bloom.intensity.Override(0.18f);
            bloom.threshold.Override(1.05f);
            bloom.highQualityFiltering.Override(false);
        }

        WhiteBalance balance;
        if (profile.TryGet(out balance))
        {
            balance.temperature.Override(5);
            balance.tint.Override(3);
        }

        DepthOfField depth;
        if (profile.TryGet(out depth))
        {
            depth.active = false;
        }

        MotionBlur blur;
        if (profile.TryGet(out blur))
        {
            blur.active = false;
        }

        volume.sharedProfile = profile;
        EditorUtility.SetDirty(profile);
    }

    private static void SavePreservingUI(Scene scene)
    {
        var open = typeof(EditorSceneManager).GetMethods(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).Single(m => m.Name == "OpenPreviewScene" && m.GetParameters().Length == 1);
        string baseline = ".utmp/asian-town/59dd214-before/SampleScene.unity";
        if (!File.Exists(baseline))
        {
            baseline = scene.path;
        }

        Scene original;
        BeachTouchHitArea.SuspendEditorRefresh = true;
        try
        {
            original = (Scene)open.Invoke(null, new object[] { Path.GetFullPath(baseline) });
        }
        finally
        {
            BeachTouchHitArea.SuspendEditorRefresh = false;
        }

        try
        {
            var rects = original.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RectTransform>(true)).ToDictionary(r => GlobalObjectId.GetGlobalObjectIdSlow(r).targetObjectId);
            var pads = original.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<UnityEngine.UI.Graphic>(true)).ToDictionary(g => GlobalObjectId.GetGlobalObjectIdSlow(g).targetObjectId, g => g.raycastPadding);
            foreach (var r in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<RectTransform>(true)))
            {
                RectTransform source;
                if (!rects.TryGetValue(GlobalObjectId.GetGlobalObjectIdSlow(r).targetObjectId, out source)) continue;
                r.anchorMin = source.anchorMin;
                r.anchorMax = source.anchorMax;
                r.pivot = source.pivot;
                r.sizeDelta = source.sizeDelta;
                r.anchoredPosition3D = source.anchoredPosition3D;
                r.localScale = source.localScale;
                r.localRotation = source.localRotation;
            }

            foreach (var g in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<UnityEngine.UI.Graphic>(true)))
            {
                Vector4 p;
                if (pads.TryGetValue(GlobalObjectId.GetGlobalObjectIdSlow(g).targetObjectId, out p))
                {
                    g.raycastPadding = p;
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Scene save failed");
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(original);
        }
    }

    [MenuItem("Tools/Beach Game/Asian Coast/Build Authored Town")]
    private static void BuildMenu()
    {
        Debug.Log(Build());
    }

    public static string Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        var scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/SampleScene.unity" || scene.isDirty)
        {
            throw new InvalidOperationException("Open clean SampleScene first");
        }

        if (scene.GetRootGameObjects().Any(g => g.name == RootName))
        {
            throw new InvalidOperationException("Town already authored; adjust existing scene instead of replacing it.");
        }

        Directory.CreateDirectory(Folder);
        AssetDatabase.Refresh();
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Author Asian Coastal Town");
        var legacy = new GameObject("Legacy Environment · preserved and disabled");
        Undo.RegisterCreatedObjectUndo(legacy, "Preserve old environment");
        foreach (var name in new[] { "Geometry", "Anime Harbor", "Harbor Arrival Lanes" })
        {
            var go = scene.GetRootGameObjects().Single(r => r.name == name);
            Undo.SetTransformParent(go.transform, legacy.transform, "Archive old environment");
        }

        legacy.SetActive(false);
        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Create town");
        structures = Group("Buildings, routes and cover", root.transform);
        vegetation = Group("Grouped vegetation", root.transform);
        details = Group("Small environmental details", root.transform);
        Ground(root.transform);
        Water(root.transform, scene);
        Architecture();
        Bridges(root.transform);
        PlantsAndProps();
        Gameplay(root, scene);
        FixHead();
        Lighting(scene);
        RefineEnvironment(scene);
        Bake(scene);
        SavePreservingUI(scene);
        return "Authored town, original environment preserved, physics-collider NavMesh baked, mission/gates/escort repositioned, head-only mask repair; EditMode.";
    }

    private static void Bake(Scene scene)
    {
        var nav = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<NavMeshSurface>()).Single();
        UnityEditor.AI.NavMeshBuilder.ClearAllNavMeshes();
        nav.RemoveData();
        nav.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        nav.collectObjects = CollectObjects.All;
        nav.overrideVoxelSize = true;
        nav.voxelSize = 0.15f;
        nav.overrideTileSize = true;
        nav.tileSize = 128;
        nav.BuildNavMesh();
        if (nav.navMeshData == null) throw new Exception("NavMesh bake failed");
        nav.navMeshData = Store(nav.navMeshData, "TownNavMesh.asset");
        nav.RemoveData();
        nav.AddData();
        EditorUtility.SetDirty(nav);
        BridgeLinks(scene);
        AssetDatabase.SaveAssets();
    }

    private static void BridgeLinks(Scene scene)
    {
        // The project agent climbs 0.10m; the retained bridge mesh and player accept its 0.15m end lip.
        // Short, bidirectional links join the walking surfaces without changing project-wide agent settings.
        var root = scene.GetRootGameObjects().Single(r => r.name == RootName);
        Transform group = root.transform.Find("Bridge approach navigation");
        if (group == null)
        {
            group = Group("Bridge approach navigation", root.transform);
        }

        foreach (float x in new[] { 26f, 77f })
        {
            foreach (bool north in new[] { false, true })
            {
                string name = "Bridge " + x + (north ? " north lip" : " south lip");
                var t = group.Find(name);
                var go = t != null ? t.gameObject : new GameObject(name);
                go.transform.SetParent(group, false);
                float landZ = north ? -0.8f : -19.2f;
                float deckZ = north ? -3.6f : -16.4f;
                RaycastHit hit;
                if (!Physics.Raycast(new Vector3(x, 4, deckZ), Vector3.down, out hit, 25, ~(1 << 2), QueryTriggerInteraction.Ignore))
                {
                    throw new Exception("Missing bridge surface " + name);
                }

                NavMeshHit land;
                NavMeshHit deck;
                if (!NavMesh.SamplePosition(Point(x, landZ), out land, 1, NavMesh.AllAreas) || !NavMesh.SamplePosition(hit.point, out deck, 0.8f, NavMesh.AllAreas))
                {
                    throw new Exception("Missing approach NavMesh " + name);
                }

                var link = go.GetComponent<NavMeshLink>() ?? go.AddComponent<NavMeshLink>();
                link.agentTypeID = 0;
                link.area = 0;
                link.width = 1.8f;
                link.bidirectional = true;
                link.startPoint = land.position;
                link.endPoint = deck.position;
                link.autoUpdate = false;
                link.UpdateLink();
            }
        }
    }

    private static void RefineEnvironment(Scene scene)
    {
        var root = scene.GetRootGameObjects().Single(r => r.name == RootName);
        structures = root.transform.Find("Buildings, routes and cover");
        vegetation = root.transform.Find("Grouped vegetation");
        details = root.transform.Find("Small environmental details");
        terrain = root.GetComponentInChildren<Terrain>();
        var seaMesh = WaterMesh();
        root.transform.Find("Summer sea and tidal inlet").GetComponent<MeshFilter>().sharedMesh = seaMesh;
        var zone = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<WaterRefugeZone>()).Single();
        zone.SurfaceProbe.sharedMesh = seaMesh;
        var data = terrain.terrainData;
        var heights = new float[257, 257];
        for (int z = 0; z < 257; z++)
        {
            for (int x = 0; x < 257; x++)
            {
                heights[z, x] = (Height(-73.2f + x * 200f / 256, -100 + z * 200f / 256) + 18) / 24f;
            }
        }

        data.SetHeights(0, 0, heights);
        PaintGround(data);
        terrain.Flush();
        var grass = data.terrainLayers[0];
        grass.diffuseRemapMax = new Vector4(0.85f, 0.95f, 0.72f, 0);
        foreach (var layer in data.terrainLayers)
        {
            // Terrain/Lit takes diffuse alpha as smoothness even when layer.smoothness is zero.
            var remap = layer.diffuseRemapMax;
            remap.w = 0;
            layer.diffuseRemapMax = remap;
            layer.normalMapTexture = null;
            layer.maskMapTexture = null;
            layer.normalScale = 0;
            layer.smoothness = 0;
            layer.metallic = 0;
            EditorUtility.SetDirty(layer);
        }
        // Two staggered frontages pinch the street without closing either flanking lane.
        if (structures.Find("B · West market frontage") == null)
        {
            Building("Building_2", "B · West market frontage", 16, -44, 0, 0.95f);
        }

        if (structures.Find("B · East market frontage") == null)
        {
            Building("Building_4", "B · East market frontage", 40, -34, 20, 1.25f);
        }

        if (details.Find("B · Street lantern") == null)
        {
            Model("Stone Lamp_1", "B · Street lantern", 33, -42, 0, 2.1f, details);
        }

        if (details.Find("B · Market stall screen") == null)
        {
            Model("Fence 1_1", "B · Market stall screen", 35, -54, 25, 2.1f, details);
        }

        if (vegetation.Find("A · Port blossom canopy") == null)
        {
            Tree("Sakura_3", "A · Port blossom canopy", 6, -66, 20, 0.75f);
        }

        if (vegetation.Find("B · Market grove canopy") == null)
        {
            Tree("Sakura_3", "B · Market grove canopy", 2, -27, 85, 0.72f);
        }

        if (vegetation.Find("C · Garden canopy") == null)
        {
            Tree("Sakura_3", "C · Garden canopy", 10, 31, -15, 0.8f);
        }

        if (vegetation.Find("D · Sea terrace canopy") == null)
        {
            Tree("Sakura_3", "D · Sea terrace canopy", 76, 70, 45, 0.75f);
        }

        var tower = structures.Find("D · Headland tower");
        var towerBounds = Bounds(tower.gameObject);
        tower.position += new Vector3(74 - towerBounds.center.x, 0, 82 - towerBounds.center.z);
        var coastalBridge = structures.Find("Seaward flanking bridge");
        coastalBridge.position = new Vector3(77, Mathf.Min(Height(77, -18.5f), Height(77, -1.5f)), -10);
        foreach (var group in new[] { structures, vegetation, details })
        {
            foreach (Transform child in group)
            {
                if (child.name == "Main tidal bridge" || child.name == "Seaward flanking bridge" || child.name == "Shrine stair approach" || child.name == "Moored summer fishing boat")
                {
                    continue;
                }

                var bounds = Bounds(child.gameObject);
                child.position += Vector3.up * (Height(bounds.center.x, bounds.center.z) - bounds.min.y);
            }
        }

        var layout = root.GetComponent<BeachTownLayout>();
        layout.Regions[0].objectivePoints[6] = Point(13, -52);
        layout.Regions[2].gates[1].transform.position = Point(78, 57);
        var boss = root.GetComponentsInChildren<BeachSpawnGate>().Single(g => g.title == "Boss · 神社前庭");
        boss.transform.position = Point(56, 74);
        var alternate = root.GetComponentsInChildren<BeachSpawnGate>().FirstOrDefault(g => g.title == "Boss · 海侧前庭");
        if (alternate == null)
        {
            alternate = Gate(root.transform.Find("Town reinforcement lanes"), "Boss · 海侧前庭", 68, 62, boss.labelFont, false, 2.5f);
        }

        layout.Configure(layout.Regions, boss, alternate);
        foreach (var region in layout.Regions)
        {
            region.center = Point(region.center.x, region.center.z);
            for (int i = 0; i < region.objectivePoints.Length; i++)
            {
                region.objectivePoints[i] = Point(region.objectivePoints[i].x, region.objectivePoints[i].z);
            }
        }

        EditorUtility.SetDirty(layout);
        foreach (var gate in root.GetComponentsInChildren<BeachSpawnGate>())
        {
            if (!gate.water)
            {
                gate.transform.position = Point(gate.transform.position.x, gate.transform.position.z);
            }
        }

        var escort = AssetDatabase.LoadAssetAtPath<BeachEscortRoutes>(Folder + "TownEscortRoutes.asset");
        foreach (var route in escort.Entries)
        {
            for (int i = 0; i < route.shorePoints.Length; i++)
            {
                var point = Point(route.shorePoints[i].x, route.shorePoints[i].z);
                if (i == 2)
                {
                    point.y = coastalBridge.position.y + 1.46f;
                }
                // Meet the boat from the raised quay bridge, safely above the inlet.
                route.shorePoints[i] = point;
            }
        }

        EditorUtility.SetDirty(escort);
        Physics.SyncTransforms();
        // Keep sea-floor navigation for water enemies, but prevent land paths cutting through shallows.
        // This affects navigation only: the existing player's water/refuge collision and movement remain valid.
        var separation = root.transform.Find("Shallow-water navigation separation");
        var separationObject = separation != null ? separation.gameObject : new GameObject("Shallow-water navigation separation");
        separationObject.transform.SetParent(root.transform, false);
        var band = separationObject.GetComponent<NavMeshModifierVolume>() ?? separationObject.AddComponent<NavMeshModifierVolume>();
        band.center = new Vector3(26.8f, -13.175f, 0);
        band.size = new Vector3(210, 0.95f, 205);
        band.area = NavMesh.GetAreaFromName("Not Walkable");
        // Imported leaf alpha loses coverage in distant mips. Only our copy is reimported.
        string leaf = Folder + "SakuraCoverage.png";
        if (!File.Exists(leaf))
        {
            AssetDatabase.CopyAsset(Package + "Textures/Sakura Tree Texture.png", leaf);
        }

        var importer = (TextureImporter)AssetImporter.GetAtPath(leaf);
        if (!importer.mipMapsPreserveCoverage || importer.alphaTestReferenceValue != 0.3f)
        {
            importer.mipMapsPreserveCoverage = true;
            importer.alphaTestReferenceValue = 0.3f;
            importer.SaveAndReimport();
        }

        var material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "SakuraCoverage.mat");
        if (material == null)
        {
            material = Store(
                UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<Material>(Package + "Materials/Sakura Tree Mat.mat")),
                "SakuraCoverage.mat"
            );
        }

        material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(leaf));
        material.SetFloat("_Cutoff", 0.3f);
        EditorUtility.SetDirty(material);
        foreach (var r in vegetation.GetComponentsInChildren<Renderer>())
        {
            var materials = r.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i].name == "Sakura Tree Mat" || materials[i] == material)
                {
                    materials[i] = material;
                }
            }

            r.sharedMaterials = materials;
        }

        RenderSettings.fogDensity = 0.0018f;
        var waterMaterial = AssetDatabase.LoadAssetAtPath<Material>(Folder + "SummerWater.mat");
        waterMaterial.SetColor("Color_E0824245", new Color(0.025f, 0.58f, 0.76f, 0.55f));
        waterMaterial.SetColor("Color_A271762B", new Color(0.015f, 0.32f, 0.57f, 0.92f));
        EditorUtility.SetDirty(waterMaterial);
        var sky = RenderSettings.skybox;
        if (sky != null && sky.HasProperty("_Exposure"))
        {
            sky.SetFloat("_Exposure", 0.5f);
            EditorUtility.SetDirty(sky);
        }
        // Water remains the package shader on our material; its source asset stays untouched.
    }

    public static string Refine()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        var scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/SampleScene.unity") throw new InvalidOperationException("SampleScene only");
        RefineEnvironment(scene);
        Bake(scene);
        SavePreservingUI(scene);
        return "Organic coastline, persistent terrain paint, staggered market frontages, foliage mip coverage; rebaked and saved.";
    }
}
