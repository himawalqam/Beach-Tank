using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Repeatable targeted authoring for the 2026-10 presentation and mission revision.
/// </summary>
public static class BeachOverhaulSetup
{
    public const string Art = "Assets/Gameplay/Overhaul/";
    public const string Content = "Assets/Resources/BeachOverhaul/";
    private const string Props = "Assets/ThirdParty/PolyHavenCoastal/";
    private static readonly Color Navy = new Color32(22, 45, 62, 255);
    private static readonly Color Teal = new Color32(29, 198, 182, 255);
    private static readonly Color Orange = new Color32(245, 111, 51, 255);
    private static TMP_FontAsset font;

    public static string Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        System.IO.Directory.CreateDirectory(Art);
        System.IO.Directory.CreateDirectory(Content);
        AssetDatabase.Refresh();
        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BeachGameSetup.FontPath);
        CreateProps();
        CreateParticles();
        CreateCharacters();
        RestyleHud();
        RestyleCoast();
        BeachMobileComfortSetup.Install();
        var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachHubSetup.CharactersPath);
        string allText = "海岸救援海风珊瑚巡逻晴空中继争夺归仓限时转运耐久行动超时炮火路标发生器穿越拆除风暴情报保持移动清敌后守圈交付药品最终救生艇补给";
        for (int chapter = 1; chapter <= 25; chapter++)
        {
            for (int wave = 1; wave <= 3; wave++)
            {
                allText += BeachStageCatalog.Get(chapter, wave).Title;
            }
        }

        foreach (var entry in catalog.characters)
        {
            allText += entry.title;
        }

        string missing = new string(allText.Where(c => !font.HasCharacter(c, true, true)).Distinct().ToArray());
        if (missing.Length > 0) throw new InvalidOperationException("Missing glyphs in complete round/CJK font chain: " + missing);
        foreach (var scene in new[] {
            SceneManager.GetSceneByPath(BeachHubSetup.HubPath),
            SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity")
        })
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        AssetDatabase.SaveAssets();
        return "HUD, 75 stages, PBR props, reusable particle effects and six smooth Humanoid characters installed. Missing glyphs: " + missing;
    }

    public static T Persist<T>(T asset, string path) where T : UnityEngine.Object
    {
        var old = AssetDatabase.LoadAssetAtPath<T>(path);
        if (old != null)
        {
            EditorUtility.CopySerialized(asset, old);
            UnityEngine.Object.DestroyImmediate(asset);
            EditorUtility.SetDirty(old);
            return old;
        }

        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    private static void RestyleCoast()
    {
        BeachMobileComfortSetup.CartoonCoast();
        foreach (var menu in Resources.FindObjectsOfTypeAll<BeachChapterMenu>())
        {
            if (!menu.gameObject.scene.IsValid()) continue;
            var so = new SerializedObject(menu);
            var entries = so.FindProperty("entries");
            entries.arraySize = 25;
            for (int i = 0; i < 25; i++)
            {
                var item = entries.GetArrayElementAtIndex(i);
                var chapter = BeachChapterCatalog.Get(i + 1);
                item.FindPropertyRelative("id").intValue = i + 1;
                item.FindPropertyRelative("title").stringValue = chapter.Title;
                item.FindPropertyRelative("description").stringValue = chapter.Briefing;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static Material Mat(string name, Color tint, float metal = 0f, float smooth = 0.3f, bool glow = false)
    {
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) {
            name = name
        };
        mat.SetColor("_BaseColor", tint);
        mat.SetFloat("_Metallic", metal);
        mat.SetFloat("_Smoothness", smooth);
        if (glow)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", tint * 1.7f);
        }

        return Persist(mat, Art + name + ".mat");
    }

    private static Material Textured(string name, string diffuse, string normal, Color tint)
    {
        var diffuseImporter = (TextureImporter)AssetImporter.GetAtPath(diffuse);
        diffuseImporter.maxTextureSize = 1024;
        diffuseImporter.SaveAndReimport();
        var mat = Mat(name, tint, 0.08f, 0.23f);
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(diffuse));
        if (!string.IsNullOrEmpty(normal))
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(normal);
            importer.textureType = TextureImporterType.NormalMap;
            importer.maxTextureSize = 1024;
            importer.SaveAndReimport();
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normal));
            mat.EnableKeyword("_NORMALMAP");
            mat.SetFloat("_BumpScale", 0.7f);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Bounds BoundsOf(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        var bounds = rs[0].bounds;
        foreach (var r in rs)
        {
            bounds.Encapsulate(r.bounds);
        }

        return bounds;
    }

    private static void Piece(
        GameObject root,
        string name,
        PrimitiveType type,
        Vector3 position,
        Vector3 scale,
        Material mat,
        Vector3 rotation = default
    )
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(root.transform, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        go.transform.localEulerAngles = rotation;
        UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = mat;
    }

    private static void RoundBox(GameObject root, string name, Vector3 pos, Vector3 size, Material material)
    {
        var mesh = new Mesh {
            name = "RoundedCase"
        };
        var vs = new List<Vector3>();
        var ns = new List<Vector3>();
        var ts = new List<int>();
        const int n = 5;
        float bevel = Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.16f;
        for (int face = 0; face < 6; face++)
        {
            Vector3 normal = face == 0 ? Vector3.right : face == 1 ? Vector3.left : face == 2 ? Vector3.up : face == 3 ? Vector3.down : face == 4 ? Vector3.forward : Vector3.back;
            Vector3 a = Mathf.Abs(normal.y) > 0.5f ? Vector3.right : Vector3.up;
            Vector3 b = Vector3.Cross(normal, a);
            int offset = vs.Count;
            for (int y = 0; y <= n; y++)
            {
                for (int x = 0; x <= n; x++)
                {
                    Vector3 raw = Vector3.Scale(normal + a * (2f * x / n - 1) + b * (2f * y / n - 1), size * 0.5f);
                    Vector3 inner = new Vector3(
                        Mathf.Clamp(raw.x, -size.x * 0.5f + bevel, size.x * 0.5f - bevel),
                        Mathf.Clamp(raw.y, -size.y * 0.5f + bevel, size.y * 0.5f - bevel),
                        Mathf.Clamp(raw.z, -size.z * 0.5f + bevel, size.z * 0.5f - bevel)
                    );
                    Vector3 norm = (raw - inner).normalized;
                    vs.Add(inner + norm * bevel);
                    ns.Add(norm);
                }
            }

            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    int i = offset + y * (n + 1) + x;
                    ts.AddRange(new[] { i, i + 1, i + n + 2, i, i + n + 2, i + n + 1 });
                }
            }
        }

        mesh.SetVertices(vs);
        mesh.SetNormals(ns);
        mesh.SetTriangles(ts, 0);
        mesh.RecalculateBounds();
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(root.transform, false);
        go.transform.localPosition = pos;
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    private static GameObject SaveProp(GameObject go, string name)
    {
        NormalizeRoot(go);
        // Combine each material group, preserving original prefab dimensions and GUIDs on reruns.
        var filters = go.GetComponentsInChildren<MeshFilter>();
        var mats = filters.Select(f => f.GetComponent<Renderer>().sharedMaterial).Distinct().ToArray();
        for (int i = 0; i < mats.Length; i++)
        {
            var combine = filters.Where(f => f.GetComponent<Renderer>().sharedMaterial == mats[i]).Select(f => new CombineInstance { mesh = f.sharedMesh, transform = go.transform.worldToLocalMatrix * f.transform.localToWorldMatrix }).ToArray();
            var mesh = new Mesh {
                name = name + "_" + i
            };
            mesh.CombineMeshes(combine, true, true);
            mesh = Persist(mesh, Art + name + "_" + i + ".asset");
            var child = new GameObject("Surface " + i, typeof(MeshFilter), typeof(MeshRenderer));
            child.transform.SetParent(go.transform, false);
            child.GetComponent<MeshFilter>().sharedMesh = mesh;
            child.GetComponent<MeshRenderer>().sharedMaterial = mats[i];
        }

        foreach (var f in filters)
        {
            if (f != null)
            {
                UnityEngine.Object.DestroyImmediate(f.gameObject);
            }
        }

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, Content + name + ".prefab");
        UnityEngine.Object.DestroyImmediate(go);
        return prefab;
    }

    private static void NormalizeRoot(GameObject go)
    {
        Vector3 scale = go.transform.localScale;
        foreach (Transform child in go.transform)
        {
            child.localPosition = Vector3.Scale(child.localPosition, scale);
            child.localScale = Vector3.Scale(child.localScale, scale);
        }

        go.transform.localScale = Vector3.one;
    }

    private static void CreateProps()
    {
        var shell = Mat("HardcaseTeal", new Color(0.06f, 0.25f, 0.29f), 0.3f, 0.35f);
        var steel = Mat("AnodizedSteel", new Color(0.17f, 0.2f, 0.23f), 0.65f, 0.5f);
        var orange = Mat("RescueOrange", Orange, 0.15f, 0.34f);
        var white = Mat("RescueWhite", new Color(0.85f, 0.89f, 0.85f), 0.1f, 0.33f);
        var glow = Mat("StatusTeal", Teal, 0, 0.3f, true);
        var danger = Mat("DangerOrange", new Color(1, 0.18f, 0.03f), 0, 0.3f, true);
        var wood = Textured(
            "WeatheredCargo",
            Props + "wooden_crate_01_diff_1k.jpg",
            Props + "wooden_crate_01_nor_gl_1k.jpg",
            new Color(0.94f, 0.91f, 0.83f)
        );
        var barrel = Textured(
            "PowderOak",
            Props + "wooden_barrels_01_barrel01_diff_1k.png",
            Props + "wooden_barrels_01_barrel01_nor_gl_1k.png",
            new Color(0.85f, 0.8f, 0.7f)
        );
        var crate = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Props + "wooden_crate_01.fbx"));
        crate.name = "mission-cargo";
        foreach (var r in crate.GetComponentsInChildren<Renderer>())
        {
            r.sharedMaterial = wood;
        }

        var bounds = BoundsOf(crate);
        crate.transform.localScale *= 1.2f / bounds.size.x;
        bounds = BoundsOf(crate);
        foreach (Transform child in crate.transform)
        {
            child.position -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        }

        NormalizeRoot(crate);
        Piece(crate, "Locator stripe", PrimitiveType.Cube, new Vector3(0, 0.38f, -0.28f), new Vector3(0.7f, 0.04f, 0.015f), glow);
        SaveProp(crate, "mission-cargo");
        var barrelSource = AssetDatabase.LoadAssetAtPath<GameObject>(Props + "wooden_barrels_01.fbx");
        var filter = barrelSource.GetComponentsInChildren<MeshFilter>().First(f => f.name == "wooden_barrels_01_barrel01");
        var drum = new GameObject("barrel");
        var body = new GameObject("PBR oak staves", typeof(MeshFilter), typeof(MeshRenderer));
        body.transform.SetParent(drum.transform, false);
        body.GetComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
        body.GetComponent<MeshRenderer>().sharedMaterial = barrel;
        body.transform.localScale = Vector3.one * (1.15f / filter.sharedMesh.bounds.size.y);
        bounds = BoundsOf(body);
        body.transform.position -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        Piece(drum, "Volatile band", PrimitiveType.Cylinder, new Vector3(0, 0.8f, 0), new Vector3(0.76f, 0.045f, 0.76f), orange);
        SaveProp(drum, "barrel");
        foreach (bool medical in new[] { false, true })
        {
            var go = new GameObject(medical ? "medical-case" : "ammo-case");
            RoundBox(go, "Beveled lower shell", new Vector3(0, 0.22f, 0), new Vector3(0.9f, 0.44f, 0.58f), medical ? white : shell);
            RoundBox(go, "Raised lid", new Vector3(0, 0.49f, 0), new Vector3(0.91f, 0.12f, 0.59f), medical ? white : shell);
            foreach (float x in new[] { -0.32f, 0.32f })
            {
                Piece(go, "Lock", PrimitiveType.Cube, new Vector3(x, 0.42f, -0.305f), new Vector3(0.085f, 0.15f, 0.05f), steel);
                Piece(go, "Lid rib", PrimitiveType.Cube, new Vector3(x, 0.56f, 0), new Vector3(0.045f, 0.025f, 0.42f), steel);
            }

            Piece(go, "Handle", PrimitiveType.Cube, new Vector3(0, 0.63f, 0), new Vector3(0.35f, 0.045f, 0.06f), steel);
            foreach (float x in new[] { -0.17f, 0.17f })
            {
                Piece(go, "Handle riser", PrimitiveType.Cube, new Vector3(x, 0.595f, 0), new Vector3(0.04f, 0.08f, 0.06f), steel);
            }

            if (medical)
            {
                Piece(
                    go,
                    "Medical cross horizontal",
                    PrimitiveType.Cube,
                    new Vector3(0, 0.29f, -0.298f),
                    new Vector3(0.27f, 0.075f, 0.016f),
                    orange
                );
                Piece(
                    go,
                    "Medical cross vertical",
                    PrimitiveType.Cube,
                    new Vector3(0, 0.29f, -0.299f),
                    new Vector3(0.075f, 0.27f, 0.016f),
                    orange
                );
            }
            else
            {
                for (int i = 0; i < 3; i++)
                {
                    Piece(
                        go,
                        "Cartridge",
                        PrimitiveType.Capsule,
                        new Vector3(-0.12f + i * 0.12f, 0.3f, -0.3f),
                        new Vector3(0.045f, 0.085f, 0.03f),
                        white
                    );
                }
            }

            Piece(go, "Supply locator", PrimitiveType.Cube, new Vector3(0, 0.52f, -0.306f), new Vector3(0.42f, 0.018f, 0.016f), glow);
            SaveProp(go, go.name);
        }

        foreach (string name in new[] { "enemy-generator", "relay-terminal", "route-beacon", "supply-depot" })
        {
            bool enemy = name == "enemy-generator";
            bool depot = name == "supply-depot";
            bool route = name == "route-beacon";
            var go = new GameObject(name);
            RoundBox(go, "Armoured base", new Vector3(0, 0.17f, 0), new Vector3(depot ? 2.1f : 1.25f, 0.34f, depot ? 1.3f : 0.9f), steel);
            if (depot)
            {
                RoundBox(go, "Transfer platform", new Vector3(0, 0.45f, 0), new Vector3(1.5f, 0.3f, 0.95f), shell);
                for (int i = 0; i < 4; i++)
                {
                    Piece(
                        go,
                        "Cargo rail",
                        PrimitiveType.Cylinder,
                        new Vector3(-0.6f + i * 0.4f, 0.61f, 0),
                        new Vector3(0.06f, 0.4f, 0.06f),
                        white,
                        new Vector3(90, 0, 0)
                    );
                }
            }
            else
            {
                RoundBox(go, "Main housing", new Vector3(0, 0.95f, 0), new Vector3(0.65f, 1.4f, 0.55f), enemy ? orange : shell);
                RoundBox(go, "Display bezel", new Vector3(0, 1.2f, -0.3f), new Vector3(0.5f, 0.33f, 0.075f), steel);
                Piece(
                    go,
                    "Status screen",
                    PrimitiveType.Cube,
                    new Vector3(0, 1.2f, -0.345f),
                    new Vector3(0.4f, 0.23f, 0.012f),
                    enemy ? danger : glow
                );
                for (int i = 0; i < 4; i++)
                {
                    Piece(
                        go,
                        "Vent",
                        PrimitiveType.Cube,
                        new Vector3(0, 0.55f + i * 0.08f, -0.29f),
                        new Vector3(0.38f, 0.025f, 0.02f),
                        steel
                    );
                }

                foreach (float x in new[] { -0.42f, 0.42f })
                {
                    Piece(go, "Cooling column", PrimitiveType.Cylinder, new Vector3(x, 0.9f, 0), new Vector3(0.16f, 0.6f, 0.16f), steel);
                    for (int i = 0; i < 5; i++)
                    {
                        Piece(
                            go,
                            "Coil",
                            PrimitiveType.Cylinder,
                            new Vector3(x, 0.5f + i * 0.2f, 0),
                            new Vector3(0.22f, 0.018f, 0.22f),
                            enemy ? danger : glow
                        );
                    }
                }

                Piece(go, "Antenna", PrimitiveType.Cylinder, new Vector3(0, 1.9f, 0), new Vector3(0.04f, 0.27f, 0.04f), steel);
                Piece(go, "Signal light", PrimitiveType.Sphere, new Vector3(0, 2.16f, 0), Vector3.one * (route ? 0.24f : 0.12f), glow);
            }

            SaveProp(go, name);
        }

        var ring = new GameObject("danger-ring");
        var ringMesh = new Mesh {
            name = "TelegraphAnnulus"
        };
        var vertices = new Vector3[128];
        var triangles = new int[384];
        for (int i = 0; i < 64; i++)
        {
            float angle = i * Mathf.PI * 2 / 64;
            var v = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
            vertices[i * 2] = v * 3.25f;
            vertices[i * 2 + 1] = v * 3.5f;
            int k = i * 6;
            int a = i * 2;
            int b = (i * 2 + 2) % 128;
            triangles[k] = a;
            triangles[k + 1] = a + 1;
            triangles[k + 2] = b;
            triangles[k + 3] = a + 1;
            triangles[k + 4] = b + 1;
            triangles[k + 5] = b;
        }

        ringMesh.vertices = vertices;
        ringMesh.triangles = triangles;
        ringMesh.RecalculateNormals();
        ringMesh.RecalculateBounds();
        ringMesh = Persist(ringMesh, Art + "DangerRing.asset");
        ring.AddComponent<MeshFilter>().sharedMesh = ringMesh;
        ring.AddComponent<MeshRenderer>().sharedMaterial = danger;
        PrefabUtility.SaveAsPrefabAsset(ring, Content + "danger-ring.prefab");
        UnityEngine.Object.DestroyImmediate(ring);
        var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        var mission = One<BeachChapterMission>(battle);
        Set(mission, "ammoBoxPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(Content + "ammo-case.prefab"));
        Set(mission, "medicalBoxPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(Content + "medical-case.prefab"));
        for (int i = 1; i <= 2; i++)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Environment/TerrainPalmTree" + i + ".prefab");
            if (source == null) continue;
            var palm = UnityEngine.Object.Instantiate(source);
            palm.name = "coastal-palm-" + i;
            var pb = BoundsOf(palm);
            palm.transform.localScale *= 7f / Mathf.Max(0.1f, pb.size.y);
            NormalizeRoot(palm);
            PrefabUtility.SaveAsPrefabAsset(palm, Content + palm.name + ".prefab");
            UnityEngine.Object.DestroyImmediate(palm);
        }
    }

    private static void CreateParticles()
    {
        var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
        tex.name = "SoftBurst";
        for (int y = 0; y < 64; y++)
        {
            for (int x = 0; x < 64; x++)
            {
                float r = new Vector2((x - 31.5f) / 31.5f, (y - 31.5f) / 31.5f).magnitude;
                float a = Mathf.Pow(Mathf.Clamp01(1 - r), 2);
                tex.SetPixel(x, y, new Color(1, 1, 1, a));
            }
        }

        tex.Apply();
        tex = Persist(tex, Art + "SoftBurst.asset");
        var chip = new Mesh {
            name = "WoodChip"
        };
        chip.vertices = new[] {
            new Vector3(-0.65f, -0.16f, -0.2f),
            new Vector3(0.65f, -0.16f, -0.2f),
            new Vector3(0.45f, -0.16f, 0.2f),
            new Vector3(-0.5f, -0.16f, 0.2f),
            new Vector3(-0.45f, 0.16f, -0.05f),
            new Vector3(0.5f, 0.16f, 0.05f)
        };
        chip.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 5, 0, 5, 4, 3, 4, 5, 3, 5, 2, 0, 4, 3, 1, 2, 5 };
        chip.RecalculateNormals();
        chip.RecalculateBounds();
        chip = Persist(chip, Art + "WoodChip.asset");
        var chipMaterial = Mat("FlyingWood", new Color(0.42f, 0.27f, 0.13f), 0, 0.2f);
        var material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        material.SetTexture("_BaseMap", tex);
        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Surface", 1);
        material.SetFloat("_Blend", 0);
        material.SetFloat("_SrcBlend", 5);
        material.SetFloat("_DstBlend", 10);
        material.SetFloat("_ZWrite", 0);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = 3000;
        material = Persist(material, Art + "SoftParticles.mat");
        var prefab = new GameObject("CombatBurst");
        foreach (string name in new[] { "Sparks", "Smoke", "Debris", "Foam" })
        {
            var go = new GameObject(name);
            go.transform.SetParent(prefab.transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.duration = 2;
            main.maxParticles = name == "Smoke" ? 16 : 64;
            main.startLifetime = name == "Smoke" ? new ParticleSystem.MinMaxCurve(0.8f, 1.6f) : name == "Debris" ? new ParticleSystem.MinMaxCurve(0.6f, 1.1f) : new ParticleSystem.MinMaxCurve(0.25f, 0.8f);
            main.startSpeed = name == "Smoke" ? new ParticleSystem.MinMaxCurve(0.2f, 1) : new ParticleSystem.MinMaxCurve(1.3f, name == "Debris" ? 5 : 6);
            main.startSize = name == "Smoke" ? new ParticleSystem.MinMaxCurve(0.8f, 1.7f) : new ParticleSystem.MinMaxCurve(0.05f, name == "Foam" ? 0.25f : name == "Debris" ? 0.3f : 0.14f);
            main.startColor = name == "Smoke" ? new Color(0.22f, 0.24f, 0.25f, 0.45f) : name == "Debris" ? new Color(0.4f, 0.27f, 0.14f) : Color.white;
            main.gravityModifier = name == "Debris" ? 1 : name == "Smoke" ? -0.06f : 0.25f;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 65;
            shape.radius = 0.2f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, name == "Smoke" ? 0.6f : 1, 1, name == "Smoke" ? 2 : 0));
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
            color.color = gradient;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = name == "Sparks" ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            renderer.lengthScale = 2;
            renderer.velocityScale = 0.06f;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (name == "Debris")
            {
                renderer.renderMode = ParticleSystemRenderMode.Mesh;
                renderer.mesh = chip;
                renderer.sharedMaterial = chipMaterial;
                main.startColor = Color.white;
                main.startRotation3D = true;
                main.startRotationX = new ParticleSystem.MinMaxCurve(0, 6.28f);
                main.startRotationY = new ParticleSystem.MinMaxCurve(0, 6.28f);
                main.startRotationZ = new ParticleSystem.MinMaxCurve(0, 6.28f);
                var spin = ps.rotationOverLifetime;
                spin.enabled = true;
                spin.separateAxes = true;
                spin.x = new ParticleSystem.MinMaxCurve(-5, 5);
                spin.y = new ParticleSystem.MinMaxCurve(-7, 7);
            }

            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        PrefabUtility.SaveAsPrefabAsset(prefab, Content + "CombatBurst.prefab");
        UnityEngine.Object.DestroyImmediate(prefab);
    }

    private static void CreateCharacters() => BeachCharacterRevisionSetup.Install();

    private static T One<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).Single();

    private static void Set(UnityEngine.Object owner, string field, UnityEngine.Object value)
    {
        var so = new SerializedObject(owner);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Region(Transform child, float x, float y, float width, float height)
    {
        BeachUILayout.Region((RectTransform)child, new Vector2(x, y), new Vector2(x + width, y + height));
    }

    private static void Label(
        Transform parent,
        string name,
        string text,
        float x,
        float y,
        float width,
        float height,
        float size,
        TextAlignmentOptions alignment
    )
    {
        var child = parent.Find(name);
        if (child == null)
        {
            child = new GameObject(name, typeof(RectTransform)).transform;
            child.SetParent(parent, false);
        }

        var label = child.GetComponent<TextMeshProUGUI>() ?? child.gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.font = font;
        label.fontSize = size;
        label.enableAutoSizing = false;
        label.alignment = alignment;
        label.raycastTarget = false;
        Region(child, x, y, width, height);
    }

    private static void RestyleHud()
    {
        var scene = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        var ui = One<BeachRunUI>(scene);
        var hud = ui.transform.Find("SafeArea/GameplayHUD");
        var health = hud.Find("HealthPanel");
        var weapon = hud.Find("CombatHUD");
        foreach (var panel in new[] {
            health,
            weapon,
            hud.Find("AdventureHUD/ProgressPanel")
        })
        {
            var image = panel.GetComponent<UnityEngine.UI.Image>();
            image.color = new Color(0.035f, 0.09f, 0.135f, 0.9f);
            foreach (string rim in new[] { "LowerRim", "RaisedRim" })
            {
                var child = panel.Find(rim);
                if (child != null)
                {
                    child.gameObject.SetActive(false);
                }
            }

            var depth = panel.GetComponent<BeachPanelDepth>();
            if (depth != null)
            {
                depth.enabled = false;
            }
        }

        Label(health, "HealthTitle", "生命", 0.1f, 0.5f, 0.15f, 0.44f, 15, TextAlignmentOptions.Left);
        Label(health, "HealthTMP", "100 / 100", 0.65f, 0.47f, 0.3f, 0.48f, 23, TextAlignmentOptions.Right);
        Label(health, "RecoveryStatus", "", 0.27f, 0.55f, 0.36f, 0.35f, 14, TextAlignmentOptions.Center);
        Region(health.Find("HealthIcon"), 0.027f, 0.52f, 0.06f, 0.38f);
        foreach (string name in new[] { "HealthTrack", "HealthTrail", "HealthFill" })
        {
            Region(health.Find(name), 0.03f, 0.18f, 0.94f, 0.2f);
        }

        var fill = health.Find("HealthFill").GetComponent<UnityEngine.UI.Image>();
        fill.type = UnityEngine.UI.Image.Type.Filled;
        fill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
        fill.fillOrigin = 0;
        Region(weapon.Find("WeaponSpinner"), 0.028f, 0.21f, 0.12f, 0.6f);
        Label(weapon, "WeaponTitle", "海风步枪", 0.18f, 0.52f, 0.4f, 0.36f, 18, TextAlignmentOptions.Left);
        Label(weapon, "FireMode", "全自动", 0.18f, 0.13f, 0.29f, 0.28f, 14, TextAlignmentOptions.Left);
        Label(weapon, "AmmoValue", "30 / 30", 0.6f, 0.46f, 0.36f, 0.47f, 27, TextAlignmentOptions.Right);
        Label(weapon, "ReserveValue", "备弹 150", 0.6f, 0.08f, 0.36f, 0.3f, 15, TextAlignmentOptions.Right);
        foreach (string name in new[] { "Hint", "ReloadLabel", "ReloadTrack" })
        {
            var child = weapon.Find(name);
            if (child != null)
            {
                child.gameObject.SetActive(false);
            }
        }

        Region(weapon.Find("ReloadRadial"), 0.025f, 0.18f, 0.13f, 0.66f);
        var progression = hud.Find("AdventureHUD/ProgressPanel/Progression").GetComponent<TextMeshProUGUI>();
        progression.fontSize = 14;
        progression.enableAutoSizing = true;
        progression.fontSizeMin = 12;
        progression.fontSizeMax = 14;
        var feedback = hud.Find("AdventureHUD/Feedback") as RectTransform;
        feedback.sizeDelta = new Vector2(900, 36);
        feedback.anchoredPosition = new Vector2(0, -170);
        feedback.GetComponent<TextMeshProUGUI>().fontSize = 19;
        var layout = ui.GetComponent<BeachHUDLayout>();
        layout.enabled = false;
        layout.enabled = true;
        // Supply director shares the new models, including its periodic pickups.
        var supplies = One<BeachSupplyDirector>(scene);
        var ss = new SerializedObject(supplies);
        foreach (var field in new[] { "ammoPrefab", "ammoBoxPrefab" })
        {
            if (ss.FindProperty(field) != null)
            {
                ss.FindProperty(field).objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(Content + "ammo-case.prefab");
            }
        }

        foreach (var field in new[] { "medicalPrefab", "medkitPrefab" })
        {
            if (ss.FindProperty(field) != null)
            {
                ss.FindProperty(field).objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(Content + "medical-case.prefab");
            }
        }

        ss.ApplyModifiedPropertiesWithoutUndo();
    }
}
