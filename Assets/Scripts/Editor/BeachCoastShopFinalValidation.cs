using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class CoastFinalProbe
{
    public static string Run()
    {
        var original = SceneManager.GetActiveScene();
        bool refresh = BeachTouchHitArea.SuspendEditorRefresh;
        BeachTouchHitArea.SuspendEditorRefresh = true;
        var log = new System.Collections.Generic.List<string>();
        try
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
            try
            {
                var models = Enumerable.Range(0, BeachWeaponCatalog.Count).Select(i => AssetDatabase.LoadAssetAtPath<GameObject>(BeachStylizedGunSetup.ModelPath(i))).ToArray();
                foreach (var player in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlayerController>(true)))
                {
                    BeachStylizedGunSetup.Bind(player.gameObject, models);
                }

                var view = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachRunUI>(true)).Single();
                var so = new SerializedObject(view);
                foreach (string field in new[] { "pauseMenuButton", "resultMenuButton" })
                {
                    var b = (Button)so.FindProperty(field).objectReferenceValue;
                    b.GetComponentInChildren<TextMeshProUGUI>(true).text = "返回营地";
                }

                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0)
                        {
                            throw new InvalidOperationException("Missing script: " + t.name);
                        }
                    }
                }

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                log.Add("Scene default avatar normalized, camp-return labels preserved; no missing scripts.");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }

            foreach (string path in new[] { "Assets/Shaders/BeachShopBackdrop.shader" })
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
                var messages = ShaderUtil.GetShaderMessages(shader);
                if (messages.Length != 0) throw new InvalidOperationException(string.Join("\n", messages.Select(m => m.message)));
                log.Add("No shader compilation diagnostics: " + path);
            }

            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { BeachStylizedGunSetup.Output }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var gun = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (gun.transform.Find("Muzzle") == null || gun.transform.Find("LeftHandGrip") == null || gun.GetComponentsInChildren<Collider>(true).Length > 0)
                {
                    throw new InvalidOperationException("Invalid gun anchors/colliders: " + path);
                }

                if (!AssetDatabase.GetDependencies(path).Any(p => p.StartsWith("Assets/Low Poly Stylized Gun Demo/") || p.StartsWith("Assets/SciFiWarriorPBRHPPolyart/")))
                {
                    throw new InvalidOperationException("Imported gun source missing: " + path);
                }

                log.Add("Native imported model anchors and dependency valid: " + path);
            }

            var main = original.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachMainMenu>(true)).Single();
            foreach (var t in main.GetComponentsInChildren<Transform>(true))
            {
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0)
                {
                    throw new InvalidOperationException("Missing menu script");
                }
            }

            log.Add("No missing menu scripts.");
            string result = string.Join("\n", log);
            File.WriteAllText("Docs/Testing/CoastShop-20261016/FinalAssets.txt", result);
            return result;
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            BeachTouchHitArea.SuspendEditorRefresh = refresh;
        }
    }

    public static string Preview()
    {
        bool development = EditorUserBuildSettings.development;
        using (new BeachValidationStorageScope())
        {
            try
            {
                EditorUserBuildSettings.development = true;
                var memory = new BeachEconomyValidation.Memory();
                memory.Data[BeachSaveRepository.Key] = BeachSaveRepository.Encode(new BeachProgress(coins: 476, crystals: 0, mastery: new[] { 1, 0, 0, 0, 0 }));
                memory.Data[BeachProfileRepository.Key] = BeachProfileRepository.Encode(new BeachProfile());
                BeachPlatformStorage.EditorValidationStorage = memory;
                using (var f = new BeachPhoneUIValidation.Fixture(true))
                {
                    var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                    var menu = f.Root.GetComponent<BeachMainMenu>();
                    typeof(BeachMainMenu).GetMethod("Start", flags).Invoke(menu, null);
                    var shop = f.Root.GetComponent<BeachShopUI>();
                    typeof(BeachShopUI).GetMethod("Start", flags).Invoke(shop, null);
                    shop.Open();
                    f.Resize(1600, 900, new Rect(0, 0, 1600, 900));
                    shop.Layout();
                    Canvas.ForceUpdateCanvases();
                    f.Camera.Render();
                    var previous = RenderTexture.active;
                    RenderTexture.active = f.Texture;
                    var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
                    try
                    {
                        image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                        image.Apply();
                        File.WriteAllBytes("Docs/Testing/CoastShop-20261016/Shop-Reference-1600x900.png", image.EncodeToPNG());
                    }
                    finally
                    {
                        RenderTexture.active = previous;
                        UnityEngine.Object.DestroyImmediate(image);
                    }

                    return "Reference composition preview captured from actual authored UI; fixture wallet only, no real-wallet writes.";
                }
            }
            finally
            {
                EditorUserBuildSettings.development = development;
            }
        }
    }
}
