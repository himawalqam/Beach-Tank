using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Creates a cohesive harbor from Unity's Boat Attack meshes and painted atlases.
/// </summary>
public static class BeachHarborSetup
{
    private const string Source = "Assets/ThirdParty/AnimeHarbor/BoatAttack/Objects/";
    private const string Art = BeachAnimeSetup.Art;
    private static Terrain terrain;

    public static string Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        var scene = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        SceneManager.SetActiveScene(scene);
        terrain = UnityEngine.Object.FindObjectOfType<Terrain>();
        var old = GameObject.Find("Anime Harbor");
        if (old != null)
        {
            UnityEngine.Object.DestroyImmediate(old);
        }

        var root = new GameObject("Anime Harbor");
        var geometry = GameObject.Find("Geometry");
        foreach (Transform child in geometry.transform)
        {
            if (child.GetComponent<Terrain>() == null && child.name != "water")
            {
                child.gameObject.SetActive(false);
            }
        }

        var buildings = AssetDatabase.LoadAssetAtPath<GameObject>(Source + "props/houses/HousesJetty_LOW.fbx");
        var material = Painted(
            "Harbor Buildings",
            Source + "props/houses/Maps/HousesJetty_LOW_Matr_BuildingsJettys_AlbedoTransparency.tif"
        );
        // Open center boulevard, two distinct side neighborhoods, unobstructed entry lanes.
        float[] xs = { -42, -22, -3, 57, 79, 105 };
        for (int row = 0; row < 3; row++)
        {
            for (int col = 0; col < xs.Length; col++)
            {
                string name = "House0" + (1 + (row * 3 + col) % 5);
                var mesh = buildings.GetComponentsInChildren<MeshFilter>().First(m => m.name == name).sharedMesh;
                Piece(
                    root.transform,
                    "Harbor home " + row + "-" + col,
                    mesh,
                    material,
                    new Vector3(xs[col], 0, -83 + row * 16),
                    col < 3 ? 90 : -90,
                    1.5f,
                    true
                );
            }
        }

        var palm = AssetDatabase.LoadAssetAtPath<GameObject>(Source + "environment/Trees/Meshes/Palm_01.fbx");
        var palmTexture = Source + "environment/Trees/Maps/Trees_Albedo.png";
        var palmMaterial = Painted("Harbor Palms", palmTexture);
        for (int i = 0; i < 14; i++)
        {
            var mesh = palm.GetComponentInChildren<MeshFilter>().sharedMesh;
            var tree = Piece(
                root.transform,
                "Harbor palm " + i,
                mesh,
                palmMaterial,
                new Vector3(-58 + i * 12, 0, -43),
                i * 59,
                7f / Mathf.Max(0.1f, mesh.bounds.size.y),
                false
            );
            var trunk = tree.AddComponent<CapsuleCollider>();
            trunk.height = mesh.bounds.size.y * 0.65f;
            trunk.radius = mesh.bounds.size.y * 0.035f;
            trunk.center = Vector3.up * trunk.height * 0.5f;
        }

        var rocks = AssetDatabase.LoadAssetAtPath<GameObject>(Source + "environment/Cliffs/Meshes/Env_Rocks.fbx");
        var rockMaterial = Painted("Harbor Rocks", Source + "environment/Cliffs/Maps/Rocks_defaultMat_BaseCurvature.tif");
        var rockMeshes = rocks.GetComponentsInChildren<MeshFilter>().Select(m => m.sharedMesh).ToArray();
        for (int i = 0; i < 18; i++)
        {
            var mesh = rockMeshes[i % rockMeshes.Length];
            Piece(
                root.transform,
                "Breakwater rock " + i,
                mesh,
                rockMaterial,
                new Vector3(-56 + i * 10, 0, -33 + Mathf.Sin(i * 0.4f) * 5),
                i * 57,
                5f / Mathf.Max(0.1f, mesh.bounds.size.x),
                true
            );
        }

        var tower = AssetDatabase.LoadAssetAtPath<GameObject>(Source + "environment/Cliffs/Meshes/Env_Hero_Tower.fbx").GetComponentInChildren<MeshFilter>().sharedMesh;
        var towerTex = AssetDatabase.FindAssets("t:Texture2D", new[] { Source + "environment/Cliffs" }).Select(AssetDatabase.GUIDToAssetPath).First(p => p.Contains("Hero_defaultMat_BaseCurvature"));
        Piece(
            root.transform,
            "Harbor lighthouse",
            tower,
            Painted("Harbor Lighthouse", towerTex),
            new Vector3(107, 0, -25),
            -35,
            17f / tower.bounds.size.y,
            true
        );
        var jetty = buildings.GetComponentsInChildren<MeshFilter>().First(m => m.name == "JettyLong01").sharedMesh;
        for (int i = 0; i < 5; i++)
        {
            Piece(root.transform, "Fishing pier " + i, jetty, material, new Vector3(28, 0, -38 + i * 5), 0, 1.2f, false);
        }

        var gates = GameObject.Find("Harbor Arrival Lanes");
        if (gates != null)
        {
            UnityEngine.Object.DestroyImmediate(gates);
        }

        gates = new GameObject("Harbor Arrival Lanes");
        Gate(gates, "西侧街口", new Vector3(-13, 0, -66), false);
        Gate(gates, "东侧街口", new Vector3(68, 0, -68), false);
        Gate(gates, "灯塔小路", new Vector3(33, 0, -43), false);
        Gate(gates, "港湾水道", new Vector3(26, 0, -15), true);
        Gate(gates, "东侧浅滩", new Vector3(65, 0, -12), true);
        var nav = UnityEngine.Object.FindObjectOfType<Unity.AI.Navigation.NavMeshSurface>();
        nav.BuildNavMesh();
        foreach (var gate in gates.GetComponentsInChildren<BeachSpawnGate>())
        {
            UnityEngine.AI.NavMeshHit hit;
            if (UnityEngine.AI.NavMesh.SamplePosition(gate.transform.position, out hit, 8, UnityEngine.AI.NavMesh.AllAreas))
            {
                gate.transform.position = hit.position;
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        return "Harbor: 18 homes, 14 palms, 18 breakwater rocks, lighthouse, pier; five authored arrival lanes; NavMesh rebaked.";
    }

    private static Material Painted(string name, string texture)
    {
        var map = AssetDatabase.LoadAssetAtPath<Texture2D>(texture);
        if (map == null) throw new InvalidOperationException("Missing harbor atlas: " + texture);
        var importer = (TextureImporter)AssetImporter.GetAtPath(texture);
        if (importer.maxTextureSize > 2048)
        {
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
        }

        string path = Art + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool create = mat == null;
        if (create)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Simple Lit")) {
                name = name
            };
        }

        mat.shader = Shader.Find("Universal Render Pipeline/Simple Lit");
        mat.SetTexture("_BaseMap", map);
        mat.SetFloat("_Smoothness", 0);
        mat.SetColor("_SpecColor", Color.black);
        mat.SetFloat("_Cull", name.Contains("Palms") ? 0 : 2);
        mat.SetFloat("_Cutoff", 0.25f);
        if (create)
        {
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            EditorUtility.SetDirty(mat);
        }

        return mat;
    }

    private static GameObject Piece(
        Transform parent,
        string name,
        Mesh mesh,
        Material material,
        Vector3 position,
        float yaw,
        float scale,
        bool collider
    )
    {
        position.y = terrain.SampleHeight(position) + terrain.transform.position.y;
        var root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        root.transform.localScale = Vector3.one * scale;
        var visual = new GameObject("Painted mesh", typeof(MeshFilter), typeof(MeshRenderer));
        visual.transform.SetParent(root.transform, false);
        Bounds b = mesh.bounds;
        visual.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
        visual.GetComponent<MeshFilter>().sharedMesh = mesh;
        visual.GetComponent<MeshRenderer>().sharedMaterial = material;
        if (collider)
        {
            var box = root.AddComponent<BoxCollider>();
            box.center = Vector3.up * b.size.y * 0.38f;
            box.size = new Vector3(b.size.x * 0.65f, b.size.y * 0.76f, b.size.z * 0.65f);
        }

        root.isStatic = visual.isStatic = true;
        return root;
    }

    private static void Gate(GameObject parent, string title, Vector3 p, bool water)
    {
        p.y = terrain.SampleHeight(p) + terrain.transform.position.y;
        var go = new GameObject(title);
        go.transform.SetParent(parent.transform, false);
        go.transform.position = p;
        var gate = go.AddComponent<BeachSpawnGate>();
        gate.title = title;
        gate.water = water;
        gate.labelFont = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(BeachGameSetup.FontPath);
    }
}
