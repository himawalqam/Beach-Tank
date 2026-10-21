using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Authored scene/prefab integration in Edit Mode. Does not run gameplay.
/// </summary>
public static class BeachCombatRevisionSetup
{
    private const string Art = "Assets/ThirdParty/Quaternius/Monsters/";
    private const string Output = "Assets/Gameplay/FreeArt/";

    public static string ApplyUI()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only.");
        foreach (string name in new[] { "WaterLocked", "WaterUnlocked" })
        {
            string path = "Assets/UI/Beach/WaterRecovery/" + name + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 256;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        BeachUIRepair.RepairLoadedScenes();
        var scene = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        if (!scene.isLoaded) throw new InvalidOperationException("Load SampleScene additively first.");
        var view = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachRunUI>(true)).Single();
        if (view.GetComponent<BeachHUDLayout>() == null)
        {
            Undo.AddComponent<BeachHUDLayout>(view.gameObject);
        }

        var safe = view.transform.Find("SafeArea");
        var hud = safe.Find("GameplayHUD");
        var icon = hud.Find("WaterRecoveryIcon");
        if (icon == null)
        {
            var go = new GameObject("WaterRecoveryIcon", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(hud, false);
            icon = go.transform;
            Undo.RegisterCreatedObjectUndo(go, "Add water recovery icon");
        }

        Box(icon, new Vector2(0.5f, 0f), new Vector2(178f, 66f), new Vector2(46f, 52f));
        var image = icon.GetComponent<Image>();
        image.preserveAspect = true;
        image.raycastTarget = false;
        image.color = Color.white;
        image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Beach/WaterRecovery/WaterLocked.png");
        var panel = safe.Find("RevivePanel");
        if (panel == null)
        {
            panel = UnityEngine.Object.Instantiate(safe.Find("PausePanel").gameObject, safe).transform;
            panel.name = "RevivePanel";
            Undo.RegisterCreatedObjectUndo(panel.gameObject, "Add revive decision panel");
        }

        panel.SetAsLastSibling();
        safe.Find("AdPlaceholderPanel").SetAsLastSibling();
        var card = panel.Find("Card");
        Box(card, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(580f, 380f));
        var title = card.Find("Title").GetComponent<TextMeshProUGUI>();
        title.text = "还有机会！";
        Text(title, 34f);
        Region(title.transform, 0.12f, 0.70f, 0.88f, 0.82f);
        var countdown = card.Find("Countdown");
        if (countdown == null)
        {
            countdown = UnityEngine.Object.Instantiate(title, card).transform;
            countdown.name = "Countdown";
            Undo.RegisterCreatedObjectUndo(countdown.gameObject, "Add revive countdown");
        }

        countdown.GetComponent<TextMeshProUGUI>().text = "15 秒";
        Text(countdown.GetComponent<TextMeshProUGUI>(), 58f);
        Region(countdown, 0.08f, 0.47f, 0.92f, 0.66f);
        var detail = card.Find("Subtitle").GetComponent<TextMeshProUGUI>();
        detail.text = "观看广告 · 恢复 50 生命\n保留当前任务进度 · 复活后保护 3 秒";
        Text(detail, 22f);
        Region(detail.transform, 0.06f, 0.28f, 0.94f, 0.44f);
        var watch = card.Find("Resume").GetComponent<Button>();
        watch.onClick = new Button.ButtonClickedEvent();
        watch.GetComponentInChildren<TextMeshProUGUI>().text = "看广告复活";
        Region(watch.transform, 0.08f, 0.10f, 0.60f, 0.23f);
        Text(watch.GetComponentInChildren<TextMeshProUGUI>(), 25f);
        var decline = card.Find("Restart").GetComponent<Button>();
        decline.onClick = new Button.ButtonClickedEvent();
        decline.GetComponentInChildren<TextMeshProUGUI>().text = "放弃";
        Region(decline.transform, 0.65f, 0.10f, 0.92f, 0.23f);
        Text(decline.GetComponentInChildren<TextMeshProUGUI>(), 25f);
        card.Find("Menu").gameObject.SetActive(false);
        var settings = new SerializedObject(view);
        Reference(settings, "waterRecoveryIcon", image);
        Reference(settings, "waterLockedSprite", image.sprite);
        Reference(
            settings,
            "waterUnlockedSprite",
            AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Beach/WaterRecovery/WaterUnlocked.png")
        );
        Reference(settings, "revivePanel", panel.gameObject);
        Reference(settings, "reviveCountdown", countdown.GetComponent<TextMeshProUGUI>());
        Reference(settings, "reviveDetail", detail);
        Reference(settings, "reviveButton", watch);
        Reference(settings, "declineReviveButton", decline);
        settings.ApplyModifiedProperties();
        foreach (var label in hud.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            label.raycastTarget = false;
        }

        foreach (string path in new[] { "WaveBackdrop", "HealthPanel", "CombatHUD", "BossHUD" })
        {
            foreach (var graphic in hud.Find(path).GetComponentsInChildren<Image>(true))
            {
                graphic.raycastTarget = false;
            }
        }

        foreach (var rect in view.GetComponentsInChildren<RectTransform>(true))
        {
            rect.localScale = Vector3.one;
        }

        hud.Find("SupplyHint").gameObject.SetActive(false);
        hud.Find("BossHUD").gameObject.SetActive(false);
        panel.gameObject.SetActive(false);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        return "Compact HUD, paired water sprites, boss tracking and revive panel saved. All authored UI scales = 1.";
    }

    public static string CreateEnemies()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only.");
        string[] names = { "Mushroom", "Bee", "Cactus", "Bat", "Ghost", "Demon" };
        int[] chapters = { 3, 6, 9, 12, 16, 21 };
        var prefabs = names.Select((name, i) => CreateEnemy(name, chapters[i], i)).ToArray();
        var scene = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        var director = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<EnemyDirector>(true)).Single();
        var settings = new SerializedObject(director);
        var list = settings.FindProperty("enemyPrefabs");
        var existing = Enumerable.Range(0, list.arraySize).Select(i => list.GetArrayElementAtIndex(i).objectReferenceValue).Where(o => o != null).ToList();
        foreach (var prefab in prefabs)
        {
            if (!existing.Contains(prefab))
            {
                existing.Add(prefab);
            }
        }

        list.arraySize = existing.Count;
        for (int i = 0; i < existing.Count; i++)
        {
            list.GetArrayElementAtIndex(i).objectReferenceValue = existing[i];
        }

        settings.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        return "Integrated " + prefabs.Length + " additional normal enemies; total " + existing.Count + ".";
    }

    private static GameObject CreateEnemy(string name, int chapter, int index)
    {
        string modelPath = Art + name + ".fbx";
        var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
        if (importer == null) throw new InvalidOperationException("Missing " + modelPath);
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.importAnimation = true;
        var clips = importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations;
        foreach (var clip in clips)
        {
            string shortName = clip.name.Substring(clip.name.LastIndexOf('|') + 1);
            clip.name = shortName;
            clip.loopTime = shortName.IndexOf("Idle", StringComparison.OrdinalIgnoreCase) >= 0 || shortName.IndexOf("Walk", StringComparison.OrdinalIgnoreCase) >= 0 || shortName.IndexOf("Flying", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        importer.clipAnimations = clips;
        importer.SaveAndReimport();
        var animations = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToArray();
        if (animations.Length == 0) throw new InvalidOperationException("No animations in " + name);
        var go = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath));
        go.name = name + "_Enemy";
        try
        {
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var renderers = go.GetComponentsInChildren<Renderer>();
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
            }

            float height = index == 0 ? 0.85f : 1.25f;
            float visualSize = height / Mathf.Max(0.1f, bounds.size.y);
            foreach (Transform child in go.transform)
            {
                child.localScale *= visualSize;
                child.localPosition *= visualSize;
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(Output + name + "_Enemy.mat");
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                material.SetFloat("_Smoothness", 0.12f);
                material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Art + name + "_Texture.png"));
                AssetDatabase.CreateAsset(material, Output + name + "_Enemy.mat");
            }

            foreach (var renderer in renderers)
            {
                renderer.sharedMaterials = Enumerable.Repeat(material, renderer.sharedMaterials.Length).ToArray();
            }

            var animator = go.GetComponent<Animator>();
            if (animator == null)
            {
                animator = go.AddComponent<Animator>();
            }

            string controllerPath = Output + name + "_Enemy.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
                string[] states = { "Idle", "Move", "Attack", "Hit", "Die" };
                foreach (string stateName in states)
                {
                    string[] keywords = stateName == "Idle" ? new[] { "Idle", "Flying" } : stateName == "Move" ? new[] { "Walk", "Run", "Flying", "Jump" } : stateName == "Attack" ? new[] { "Attack", "Bite", "Punch" } : stateName == "Hit" ? new[] { "Hit", "Damage" } : new[] { "Death", "Die" };
                    AnimationClip clip = null;
                    foreach (string keyword in keywords)
                    {
                        clip = animations.FirstOrDefault(c => c.name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0);
                        if (clip != null) break;
                    }

                    if (clip == null)
                    {
                        clip = animations[0];
                    }

                    var state = controller.layers[0].stateMachine.AddState(stateName);
                    state.motion = clip;
                    if (stateName == "Idle")
                    {
                        controller.layers[0].stateMachine.defaultState = state;
                    }
                }
            }

            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            var template = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemy/Swarm09PA.prefab");
            var agent = go.AddComponent<NavMeshAgent>();
            agent.radius = 0.5f;
            agent.height = 1.5f;
            agent.speed = index == 0 ? 0f : 2.5f + index * 0.3f;
            agent.angularSpeed = 180f;
            var collider = go.AddComponent<CapsuleCollider>();
            collider.radius = 0.5f;
            collider.height = 1.5f;
            collider.center = Vector3.up * 0.65f;
            var hp = go.AddComponent<Health>();
            var hs = new SerializedObject(hp);
            hs.FindProperty("maxHealth").floatValue = 35f + index * 12f;
            hs.ApplyModifiedPropertiesWithoutUndo();
            var habitat = go.AddComponent<EnemyHabitat>();
            EditorUtility.CopySerialized(template.GetComponent<EnemyHabitat>(), habitat);
            hs = new SerializedObject(habitat);
            hs.FindProperty("unlockChapter").intValue = chapter;
            hs.FindProperty("region").enumValueIndex = index == 4 ? 1 : 0;
            hs.FindProperty("groundedMovement").boolValue = index == 0 || index == 2;
            hs.FindProperty("flightHeightRange").vector2Value = new Vector2(0.9f, 1.7f);
            hs.FindProperty("populationLimit").intValue = 14;
            hs.FindProperty("spawnWeight").floatValue = 1f;
            hs.ApplyModifiedPropertiesWithoutUndo();
            var feedback = go.AddComponent<ShotFeedback>();
            EditorUtility.CopySerialized(template.GetComponent<ShotFeedback>(), feedback);
            var ai = go.AddComponent<EnemyAI>();
            EditorUtility.CopySerialized(template.GetComponent<EnemyAI>(), ai);
            var muzzle = new GameObject("FirePoint").transform;
            muzzle.SetParent(go.transform, false);
            muzzle.localPosition = new Vector3(0f, 0.85f, 0.55f);
            hs = new SerializedObject(ai);
            Reference(hs, "firePoint", muzzle);
            Reference(hs, "shotFeedback", feedback);
            hs.FindProperty("hoverBobAmplitude").floatValue = index == 0 || index == 2 ? 0.01f : 0.08f;
            hs.FindProperty("attackWindup").floatValue = 0.7f;
            hs.FindProperty("fireRate").floatValue = 3.2f - index * 0.2f;
            hs.FindProperty("shotDamage").floatValue = 7f + index;
            if (index == 0)
            {
                hs.FindProperty("attackRange").floatValue = 18f;
                hs.FindProperty("maintainDistance").floatValue = 14f;
                hs.FindProperty("fieldOfView").floatValue = 360f;
            }

            foreach (var pair in new[] {
                new[] { "idleAnimation", "Idle" },
                new[] { "moveAnimation", "Move" },
                new[] { "attackAnimation", "Attack" },
                new[] { "hitAnimation", "Hit" },
                new[] { "deathAnimation", "Die" }
            })
            {
                hs.FindProperty(pair[0]).stringValue = pair[1];
            }

            hs.ApplyModifiedPropertiesWithoutUndo();
            return PrefabUtility.SaveAsPrefabAsset(go, Output + name + "_Enemy.prefab");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    private static void Reference(SerializedObject settings, string name, UnityEngine.Object value) => settings.FindProperty(name).objectReferenceValue = value;

    private static void Region(Transform item, float x0, float y0, float x1, float y1) => BeachUILayout.Region((RectTransform)item, new Vector2(x0, y0), new Vector2(x1, y1));

    private static void Box(Transform item, Vector2 anchor, Vector2 position, Vector2 size)
    {
        var rect = (RectTransform)item;
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        rect.localScale = Vector3.one;
    }

    private static void Text(TextMeshProUGUI label, float size)
    {
        label.enableAutoSizing = true;
        label.fontSizeMin = 18f;
        label.fontSizeMax = size;
        label.fontSize = size;
        label.overflowMode = TextOverflowModes.Ellipsis;
    }
}
