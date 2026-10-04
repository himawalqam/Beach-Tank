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
    public static string Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        Directory.CreateDirectory(Output); AssetDatabase.Refresh();
        var rapid = Model("SubmachineGun_2", .66f, new Vector3(-.055f, .045f, .035f));
        var heavy = Model("Shotgun_2", .82f, new Vector3(-.055f, .02f, .16f));
        var rifle = Model("AssaultRifle2_1", .80f, new Vector3(-.055f, .105f, .14f));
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
                Configure(actor, gun, (Transform)combat.FindProperty("firePoint").objectReferenceValue,
                    (Transform)rig.FindProperty("leftHandGrip").objectReferenceValue, rapid, heavy, rifle);
                rig.FindProperty("maxWeaponAnimationAngle").floatValue = 10f;
                rig.FindProperty("maxAimCorrection").floatValue = 75f;
                rig.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(actor, path); count++;
            }
            finally { PrefabUtility.UnloadPrefabContents(actor); }
        }
        // Append only the fourth weapon button in the existing row; preserve the authored menu layout.
        var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(BeachHubSetup.HubPath);
        bool opened = !scene.IsValid() || !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(BeachHubSetup.HubPath, OpenSceneMode.Additive);
        try
        {
            var shop = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachShopUI>(true)).Single();
            var so = new SerializedObject(shop); var buttons = so.FindProperty("weapons");
            if (buttons.arraySize == 3)
            {
                var source = (UnityEngine.UI.Button)buttons.GetArrayElementAtIndex(0).objectReferenceValue;
                var button = UnityEngine.Object.Instantiate(source, source.transform.parent);
                button.name = "PatrolRifle";
                var label = button.GetComponentInChildren<TMPro.TextMeshProUGUI>(); label.text = BeachWeaponCatalog.Title(3);
                buttons.arraySize = 4; buttons.GetArrayElementAtIndex(3).objectReferenceValue = button;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            for (int i = 0; i < buttons.arraySize; i++)
            {
                var button = (UnityEngine.UI.Button)buttons.GetArrayElementAtIndex(i).objectReferenceValue;
                float slot = .93f / buttons.arraySize;
                BeachUILayout.Region((RectTransform)button.transform, new Vector2(.04f + i * slot, .565f), new Vector2(.04f + (i + 1) * slot - .01f, .735f));
            }
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }
        finally { if (opened) EditorSceneManager.CloseScene(scene, true); UnityEngine.SceneManagement.SceneManager.SetActiveScene(original); }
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
        var array = so.FindProperty("models"); array.arraySize = 4;
        array.GetArrayElementAtIndex(0).objectReferenceValue = null;
        for (int i = 0; i < models.Length; i++) array.GetArrayElementAtIndex(i + 1).objectReferenceValue = models[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }
    private static GameObject Model(string slug, float length, Vector3 gripPosition)
    {
        string source = "Assets/ThirdParty/QuaterniusGuns/" + slug + ".fbx";
        var importer = (ModelImporter)AssetImporter.GetAtPath(source);
        importer.importAnimation = false; importer.addCollider = false; importer.isReadable = false;
        importer.SaveAndReimport();
        var root = new GameObject(slug); var visual = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(source));
        visual.name = "Model";
        try
        {
            var bounds = visual.GetComponentsInChildren<Renderer>().First().bounds;
            float scale = length / bounds.size.x;
            // 原始枪管朝 -X，转为项目约定的 +Z；以右手握持点而不是包围盒中心挂枪。
            var rotation = Quaternion.Euler(0, 90, 0); var offset = new Vector3(0, .055f, -.14f);
            var tip = new System.Collections.Generic.List<Vector3>();
            foreach (var mf in visual.GetComponentsInChildren<MeshFilter>())
            foreach (var vertex in mf.sharedMesh.vertices)
            {
                var point = mf.transform.TransformPoint(vertex);
                if (point.x < bounds.min.x + bounds.size.x * .008f) tip.Add(point);
            }
            Vector3 muzzlePosition = rotation * (tip.Aggregate(Vector3.zero, (sum, v) => sum + v) / tip.Count) * scale + offset;
            visual.transform.SetParent(root.transform, true);
            visual.transform.localPosition = offset; visual.transform.localRotation = rotation * visual.transform.localRotation;
            visual.transform.localScale *= scale;
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>())
            {
                renderer.sharedMaterials = renderer.sharedMaterials.Select(Material).ToArray();
                renderer.receiveShadows = false;
            }
            var muzzle = new GameObject("Muzzle").transform; muzzle.SetParent(root.transform, false); muzzle.localPosition = muzzlePosition;
            var grip = new GameObject("LeftHandGrip").transform; grip.SetParent(root.transform, false); grip.localPosition = gripPosition;
            var hand = new GameObject("RightHandContact").transform; hand.SetParent(root.transform, false); hand.localPosition = new Vector3(0, -.035f, -.14f);
            return PrefabUtility.SaveAsPrefabAsset(root, Output + slug + ".prefab");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }
    private static Material Material(Material source)
    {
        string path = Output + source.name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Simple Lit")); mat.name = source.name;
        Color color = source.color;
        color = Color.Lerp(color, new Color(.52f, .6f, .66f), .32f);
        if (source.name.Contains("Wood")) color = new Color(.48f, .30f, .18f);
        if (source.name == "Main") color = new Color(.22f, .42f, .50f);
        mat.SetColor("_BaseColor", color); mat.SetFloat("_Smoothness", .28f);
        mat.SetColor("_EmissionColor", color * .12f); mat.EnableKeyword("_EMISSION");
        AssetDatabase.CreateAsset(mat, path); return mat;
    }
}
