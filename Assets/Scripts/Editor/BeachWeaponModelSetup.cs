using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
// Targeted authoring, called explicitly; does not rebuild characters, UI or environments.
public static class BeachWeaponModelSetup
{
    public const string Output = "Assets/Gameplay/Weapons/";

    public static string InstallCoastal()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        Directory.CreateDirectory(Output + "Styloo");
        AssetDatabase.Refresh();
        var rapid = CoastalModel(
            "mac10",
            0.55f,
            new Vector3(0.02f, -0.07f, 0),
            new Vector3(-0.04f, -0.01f, 0.008f),
            new Color(0.65f, 0.94f, 1f)
        );
        var heavy = CoastalModel(
            "shotgun",
            0.86f,
            new Vector3(0.1f, -0.01f, 0),
            new Vector3(-0.15f, 0.03f, 0.014f),
            new Color(1f, 0.76f, 0.65f)
        );
        var precision = CoastalModel(
            "awp",
            1.1f,
            new Vector3(0.05f, -0.02f, 0),
            new Vector3(-0.19f, 0.015f, 0.016f),
            new Color(0.68f, 0.92f, 0.94f)
        );
        int count = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { BeachUserCharactersSetup.Output }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (source.GetComponent<BeachWeaponVisuals>() == null) continue;
            var actor = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var visuals = new SerializedObject(actor.GetComponent<BeachWeaponVisuals>());
                var models = visuals.FindProperty("models");
                if (models.arraySize != 4 || models.GetArrayElementAtIndex(0).objectReferenceValue != null)
                {
                    throw new InvalidOperationException("Original rifle must remain unchanged: " + path);
                }

                models.GetArrayElementAtIndex(1).objectReferenceValue = rapid;
                models.GetArrayElementAtIndex(2).objectReferenceValue = heavy;
                models.GetArrayElementAtIndex(3).objectReferenceValue = precision;
                visuals.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(actor, path);
                count++;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(actor);
            }
        }

        AssetDatabase.SaveAssets();
        return "Approved Styloo coastal guns installed on " + count + " character prefabs; original rifle retained.";
    }

    private static GameObject CoastalModel(string slug, float length, Vector3 rightContact, Vector3 frontContact, Color tint)
    {
        string source = "Assets/ThirdParty/StylooGuns/" + slug + ".fbx";
        var visual = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(source));
        var root = new GameObject("Coastal_" + slug);
        visual.name = "Model";
        try
        {
            var points = visual.GetComponentsInChildren<MeshFilter>().SelectMany(m => m.sharedMesh.vertices.Select(v => m.transform.TransformPoint(v))).ToArray();
            float minimum = points.Min(p => p.x);
            float maximum = points.Max(p => p.x);
            float scale = length / (maximum - minimum);
            var rotation = Quaternion.Euler(0, 90, 0);
            var offset = new Vector3(0, -0.035f, -0.14f) - rotation * rightContact * scale;
            Vector3 muzzlePosition = points.Where(p => p.x < minimum + (maximum - minimum) * 0.004f).Aggregate(Vector3.zero, (sum, p) => sum + p) / points.Count(p => p.x < minimum + (maximum - minimum) * 0.004f);
            Vector3 gripPosition = points.OrderBy(p => (p - frontContact).sqrMagnitude).First();
            visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = offset;
            visual.transform.localRotation = rotation * visual.transform.localRotation;
            visual.transform.localScale *= scale;
            string texture = slug == "mac10" ? "mac10mat" : slug == "shotgun" ? "shotgunfinal" : "snipermat";
            string normalPath = "Assets/ThirdParty/StylooGuns/Textures/" + texture + "_normal.png";
            var normalImporter = (TextureImporter)AssetImporter.GetAtPath(normalPath);
            normalImporter.textureType = TextureImporterType.NormalMap;
            normalImporter.maxTextureSize = 512;
            normalImporter.SaveAndReimport();
            var mat = AssetDatabase.LoadAssetAtPath<Material>(Output + "Styloo/" + slug + ".mat");
            if (mat == null)
            {
                mat = new Material(Shader.Find("Beach/Anime Cel"));
                AssetDatabase.CreateAsset(mat, Output + "Styloo/" + slug + ".mat");
            }

            mat.shader = Shader.Find("Beach/Anime Cel");
            mat.SetTexture(
                "_BaseMap",
                AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/StylooGuns/Textures/" + texture + "_color.png")
            );
            mat.SetColor("_BaseColor", tint);
            mat.DisableKeyword("_NORMALMAP");
            mat.SetColor("_AccentColor", slug == "shotgun" ? new Color(1f, 0.62f, 0.42f) : new Color(0.24f, 0.78f, 0.86f));
            mat.SetFloat("_AccentStrength", 1f);
            EditorUtility.SetDirty(mat);
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>())
            {
                renderer.sharedMaterials = renderer.sharedMaterials.Select(m => mat).ToArray();
                renderer.receiveShadows = false;
            }

            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(root.transform, false);
            muzzle.localPosition = rotation * muzzlePosition * scale + offset + Vector3.forward * 0.004f;
            var grip = new GameObject("LeftHandGrip").transform;
            grip.SetParent(root.transform, false);
            grip.localPosition = rotation * gripPosition * scale + offset;
            var hand = new GameObject("RightHandContact").transform;
            hand.SetParent(root.transform, false);
            hand.localPosition = new Vector3(0, -0.035f, -0.14f);
            return PrefabUtility.SaveAsPrefabAsset(root, Output + "Styloo/" + slug + ".prefab");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    public static string Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        Directory.CreateDirectory(Output);
        AssetDatabase.Refresh();
        var rapid = Model("SubmachineGun_2", 0.66f, new Vector3(-0.055f, 0.045f, 0.035f));
        var heavy = Model("Shotgun_2", 0.82f, new Vector3(-0.055f, 0.02f, 0.16f));
        var rifle = Model("AssaultRifle2_1", 0.80f, new Vector3(-0.055f, 0.105f, 0.14f));
        int count = 0;
        foreach (var source in BeachUserCharactersSetup.Sources)
        {
            string path = BeachUserCharactersSetup.Output + "User_" + source.slug + "_Player.prefab";
            var actor = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var combat = new SerializedObject(actor.GetComponent<PlayerCombat>());
                var rig = new SerializedObject(actor.GetComponent<PlayerWeaponPose>());
                var gun = (Transform)combat.FindProperty("weaponVisual").objectReferenceValue;
                Configure(
                    actor,
                    gun,
                    (Transform)combat.FindProperty("firePoint").objectReferenceValue,
                    (Transform)rig.FindProperty("leftHandGrip").objectReferenceValue,
                    rapid,
                    heavy,
                    rifle
                );
                rig.FindProperty("maxWeaponAnimationAngle").floatValue = 10f;
                rig.FindProperty("maxAimCorrection").floatValue = 75f;
                rig.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(actor, path);
                count++;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(actor);
            }
        }
        // Append only the fourth weapon button in the existing row; preserve the authored menu layout.
        var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(BeachHubSetup.HubPath);
        bool opened = !scene.IsValid() || !scene.isLoaded;
        if (opened)
        {
            scene = EditorSceneManager.OpenScene(BeachHubSetup.HubPath, OpenSceneMode.Additive);
        }

        try
        {
            var shop = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachShopUI>(true)).Single();
            var so = new SerializedObject(shop);
            var buttons = so.FindProperty("weapons");
            if (buttons.arraySize == 3)
            {
                var source = (UnityEngine.UI.Button)buttons.GetArrayElementAtIndex(0).objectReferenceValue;
                var button = UnityEngine.Object.Instantiate(source, source.transform.parent);
                button.name = "PatrolRifle";
                var label = button.GetComponentInChildren<TMPro.TextMeshProUGUI>();
                label.text = BeachWeaponCatalog.Title(3);
                buttons.arraySize = 4;
                buttons.GetArrayElementAtIndex(3).objectReferenceValue = button;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            for (int i = 0; i < buttons.arraySize; i++)
            {
                var button = (UnityEngine.UI.Button)buttons.GetArrayElementAtIndex(i).objectReferenceValue;
                float slot = 0.93f / buttons.arraySize;
                BeachUILayout.Region(
                    (RectTransform)button.transform,
                    new Vector2(0.04f + i * slot, 0.565f),
                    new Vector2(0.04f + (i + 1) * slot - 0.01f, 0.735f)
                );
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        finally
        {
            if (opened)
            {
                EditorSceneManager.CloseScene(scene, true);
            }

            UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
        }

        AssetDatabase.SaveAssets();
        return "Three CC0 gun prefabs; " + count + " Humanoid visual sets; original rifle retained; fourth shop choice added without changing save schema.";
    }

    private static void Configure(GameObject actor, Transform gun, Transform muzzle, Transform grip, params GameObject[] models)
    {
        var visuals = actor.GetComponent<BeachWeaponVisuals>() ?? actor.AddComponent<BeachWeaponVisuals>();
        var so = new SerializedObject(visuals);
        so.FindProperty("weaponRoot").objectReferenceValue = gun;
        so.FindProperty("firePoint").objectReferenceValue = muzzle;
        so.FindProperty("leftHandGrip").objectReferenceValue = grip;
        so.FindProperty("originalRenderer").objectReferenceValue = gun.GetComponent<Renderer>();
        var array = so.FindProperty("models");
        array.arraySize = 4;
        array.GetArrayElementAtIndex(0).objectReferenceValue = null;
        for (int i = 0; i < models.Length; i++)
        {
            array.GetArrayElementAtIndex(i + 1).objectReferenceValue = models[i];
        }

        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static GameObject Model(string slug, float length, Vector3 gripPosition)
    {
        string source = "Assets/ThirdParty/QuaterniusGuns/" + slug + ".fbx";
        var importer = (ModelImporter)AssetImporter.GetAtPath(source);
        importer.importAnimation = false;
        importer.addCollider = false;
        importer.isReadable = false;
        importer.SaveAndReimport();
        var root = new GameObject(slug);
        var visual = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(source));
        visual.name = "Model";
        try
        {
            var bounds = visual.GetComponentsInChildren<Renderer>().First().bounds;
            float scale = length / bounds.size.x;
            // 原始枪管朝 -X，转为项目约定的 +Z；以右手握持点而不是包围盒中心挂枪。
            var rotation = Quaternion.Euler(0, 90, 0);
            var offset = new Vector3(0, 0.055f, -0.14f);
            var tip = new System.Collections.Generic.List<Vector3>();
            foreach (var mf in visual.GetComponentsInChildren<MeshFilter>())
            {
                foreach (var vertex in mf.sharedMesh.vertices)
                {
                    var point = mf.transform.TransformPoint(vertex);
                    if (point.x < bounds.min.x + bounds.size.x * 0.008f)
                    {
                        tip.Add(point);
                    }
                }
            }

            Vector3 muzzlePosition = rotation * (tip.Aggregate(Vector3.zero, (sum, v) => sum + v) / tip.Count) * scale + offset;
            visual.transform.SetParent(root.transform, true);
            visual.transform.localPosition = offset;
            visual.transform.localRotation = rotation * visual.transform.localRotation;
            visual.transform.localScale *= scale;
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>())
            {
                renderer.sharedMaterials = renderer.sharedMaterials.Select(Material).ToArray();
                renderer.receiveShadows = false;
            }

            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(root.transform, false);
            muzzle.localPosition = muzzlePosition;
            var grip = new GameObject("LeftHandGrip").transform;
            grip.SetParent(root.transform, false);
            grip.localPosition = gripPosition;
            var hand = new GameObject("RightHandContact").transform;
            hand.SetParent(root.transform, false);
            hand.localPosition = new Vector3(0, -0.035f, -0.14f);
            return PrefabUtility.SaveAsPrefabAsset(root, Output + slug + ".prefab");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    private static Material Material(Material source)
    {
        string path = Output + source.name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Simple Lit"));
        mat.name = source.name;
        Color color = source.color;
        color = Color.Lerp(color, new Color(0.52f, 0.6f, 0.66f), 0.32f);
        if (source.name.Contains("Wood"))
        {
            color = new Color(0.48f, 0.30f, 0.18f);
        }

        if (source.name == "Main")
        {
            color = new Color(0.22f, 0.42f, 0.50f);
        }

        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", 0.28f);
        mat.SetColor("_EmissionColor", color * 0.12f);
        mat.EnableKeyword("_EMISSION");
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }
}
