using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Targeted actor integration. Coastal humans use the canonical character installer; monster art is CC0.
/// </summary>
public static class BeachFreeAssetsSetup
{
    private const string Art = "Assets/ThirdParty/Quaternius/";
    private const string Ui = "Assets/ThirdParty/KenneyUI/";
    private const string Output = "Assets/Gameplay/FreeArt";

    public static string InstallEvilDragons()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        const string folder = "Assets/Gameplay/BossDragons/";
        System.IO.Directory.CreateDirectory(folder);
        AssetDatabase.Refresh();
        string[] families = { "DragonNightmare", "DragonSoulEater", "DragonTerrorBringer", "DragonUsurper" };
        string[] colors = { "Blue", "Grey", "Red", "Purple" };
        float[] scales = { 0.75f, 0.75f, 0.55f, 0.65f };
        var template = AssetDatabase.LoadAssetAtPath<GameObject>(Output + "/YellowDragon_Boss.prefab");
        var prefabs = new GameObject[4];
        for (int i = 0; i < families.Length; i++)
        {
            var actor = new GameObject(families[i] + "_Boss");
            actor.layer = template.layer;
            actor.tag = template.tag;
            try
            {
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FourEvilDragonsHP/Prefab/" + families[i] + "/" + colors[i] + ".prefab"));
                visual.name = "DragonVisual";
                visual.transform.SetParent(actor.transform, false);
                visual.transform.localScale = Vector3.one * scales[i];
                var rig = visual.GetComponent<Animator>();
                rig.applyRootMotion = false;
                rig.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                rig.runtimeAnimatorController = DragonController((AnimatorController)rig.runtimeAnimatorController, folder, families[i]);
                rig.Rebind();
                rig.Play(rig.HasState(0, Animator.StringToHash("Idle")) ? "Idle" : "Idle01");
                rig.Update(0.01f);
                Bounds bounds = default;
                bool hasBounds = false;
                foreach (var renderer in visual.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    renderer.updateWhenOffscreen = true;
                    var mesh = new Mesh();
                    renderer.BakeMesh(mesh, true);
                    foreach (var vertex in mesh.vertices)
                    {
                        Vector3 point = actor.transform.InverseTransformPoint(renderer.transform.TransformPoint(vertex));
                        if (!hasBounds)
                        {
                            bounds = new Bounds(point, Vector3.zero);
                            hasBounds = true;
                        }
                        else
                        {
                            bounds.Encapsulate(point);
                        }
                    }

                    UnityEngine.Object.DestroyImmediate(mesh);
                }

                visual.transform.localPosition -= Vector3.up * bounds.min.y;
                var agent = actor.AddComponent<NavMeshAgent>();
                agent.radius = 1.35f;
                agent.height = 3.2f;
                agent.speed = i == 0 ? 3.5f : 3f;
                agent.acceleration = 12f;
                agent.angularSpeed = 120f;
                var body = actor.AddComponent<CapsuleCollider>();
                body.radius = 1.25f;
                body.height = 3.2f;
                body.center = Vector3.up * 1.6f;
                var hp = actor.AddComponent<Health>();
                EditorUtility.CopySerialized(template.GetComponent<Health>(), hp);
                var habitat = actor.AddComponent<EnemyHabitat>();
                EditorUtility.CopySerialized(template.GetComponent<EnemyHabitat>(), habitat);
                var hs = new SerializedObject(habitat);
                hs.FindProperty("groundedMovement").boolValue = true;
                hs.FindProperty("flightHeightRange").vector2Value = Vector2.zero;
                hs.FindProperty("populationLimit").intValue = 1;
                hs.FindProperty("region").enumValueIndex = 0;
                hs.ApplyModifiedPropertiesWithoutUndo();
                var feedback = actor.AddComponent<ShotFeedback>();
                EditorUtility.CopySerialized(template.GetComponent<ShotFeedback>(), feedback);
                var ai = actor.AddComponent<EnemyAI>();
                EditorUtility.CopySerialized(template.GetComponent<EnemyAI>(), ai);
                actor.GetComponent<Animator>().enabled = false;
                actor.GetComponent<Animator>().runtimeAnimatorController = null;
                Transform mouth = visual.GetComponentsInChildren<Transform>().First(t => t.name == "Head");
                var head = mouth;
                var headBody = head.gameObject.AddComponent<SphereCollider>();
                headBody.radius = 0.65f / Mathf.Max(0.01f, head.lossyScale.x);
                string tipName = i == 0 ? "Jaw03" : i == 1 ? "JawTip" : i == 2 ? "Jaw3" : "UpperMouth02";
                mouth = visual.GetComponentsInChildren<Transform>().First(t => t.name == tipName);
                var muzzle = new GameObject("DragonMouth").transform;
                muzzle.SetParent(mouth, false);
                muzzle.localPosition = Vector3.zero;
                var settings = new SerializedObject(ai);
                settings.FindProperty("animatedRig").objectReferenceValue = rig;
                settings.FindProperty("firePoint").objectReferenceValue = muzzle;
                settings.FindProperty("shotFeedback").objectReferenceValue = feedback;
                settings.FindProperty("detectionRange").floatValue = 38f;
                settings.FindProperty("attackRange").floatValue = 28f;
                settings.FindProperty("maintainDistance").floatValue = i == 0 ? 5.5f : 9f;
                settings.FindProperty("hoverBobAmplitude").floatValue = 0f;
                settings.FindProperty("idleAnimation").stringValue = i < 2 ? "Idle" : "Idle01";
                settings.FindProperty("moveAnimation").stringValue = "Walk";
                settings.FindProperty("attackAnimation").stringValue = "Basic Attack";
                settings.FindProperty("hitAnimation").stringValue = "Get Hit";
                settings.FindProperty("deathAnimation").stringValue = "Die";
                settings.ApplyModifiedPropertiesWithoutUndo();
                var boss = actor.AddComponent<BeachBossController>();
                var bs = new SerializedObject(boss);
                bs.FindProperty("usesDragonRig").boolValue = true;
                bs.FindProperty("dragonKind").enumValueIndex = i;
                bs.FindProperty("dragonAnimator").objectReferenceValue = rig;
                bs.FindProperty("dragonVisual").objectReferenceValue = visual.transform;
                bs.FindProperty("dragonMouth").objectReferenceValue = muzzle;
                bs.ApplyModifiedPropertiesWithoutUndo();
                foreach (var item in actor.GetComponentsInChildren<Transform>(true))
                {
                    item.gameObject.layer = actor.layer;
                }

                prefabs[i] = PrefabUtility.SaveAsPrefabAsset(actor, folder + families[i] + "_Boss.prefab");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(actor);
            }
        }

        var original = SceneManager.GetActiveScene();
        var scene = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        bool opened = !scene.isLoaded;
        if (opened)
        {
            scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
        }

        try
        {
            var director = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<EnemyDirector>(true)).Single();
            var so = new SerializedObject(director);
            var bosses = so.FindProperty("bossPrefabs");
            bosses.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                bosses.GetArrayElementAtIndex(i).objectReferenceValue = prefabs[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        finally
        {
            if (opened)
            {
                EditorSceneManager.CloseScene(scene, true);
            }

            SceneManager.SetActiveScene(original);
        }

        return "Four imported dragon rigs and derived controllers wired to the battle director; source assets preserved.";
    }

    private static AnimatorController DragonController(AnimatorController source, string folder, string family)
    {
        string path = folder + family + ".controller";
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (controller == null)
        {
            if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(source), path))
            {
                throw new InvalidOperationException("Cannot copy dragon controller");
            }

            controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        }

        foreach (var layer in controller.layers)
        {
            foreach (var item in layer.stateMachine.states)
            {
                foreach (var transition in item.state.transitions)
                {
                    item.state.RemoveTransition(transition);
                }

                if (!(item.state.motion is AnimationClip clip)) continue;
                bool loop = item.state.name.StartsWith("Idle") || item.state.name.StartsWith("Walk") || item.state.name == "Run" || item.state.name.StartsWith("Fly") && !item.state.name.Contains("Attack") && !item.state.name.Contains("Shoot");
                if (clip.isLooping != loop)
                {
                    string clipPath = folder + family + "_" + item.state.name.Replace(" ", "") + ".anim";
                    var copy = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                    if (copy == null)
                    {
                        copy = UnityEngine.Object.Instantiate(clip);
                        copy.name = clip.name;
                        var cfg = AnimationUtility.GetAnimationClipSettings(copy);
                        cfg.loopTime = loop;
                        AnimationUtility.SetAnimationClipSettings(copy, cfg);
                        AssetDatabase.CreateAsset(copy, clipPath);
                    }

                    item.state.motion = copy;
                }
            }

            foreach (var transition in layer.stateMachine.anyStateTransitions)
            {
                layer.stateMachine.RemoveAnyStateTransition(transition);
            }

            layer.stateMachine.defaultState = layer.stateMachine.states.First(s => s.state.name == "Idle" || s.state.name == "Idle01").state;
        }

        if (family == "DragonUsurper" && !controller.layers[0].stateMachine.states.Any(s => s.state.name == "Take Off"))
        {
            var clip = AssetDatabase.LoadAllAssetsAtPath("Assets/FourEvilDragonsHP/Animations/DragonUsurper/takeOff.fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
            controller.layers[0].stateMachine.AddState("Take Off").motion = clip;
        }

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssetIfDirty(controller);
        return controller;
    }

    private static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        Folder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'));
        AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'), System.IO.Path.GetFileName(path));
    }

    private static void Set(UnityEngine.Object obj, string field, UnityEngine.Object value)
    {
        var so = new SerializedObject(obj);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Number(UnityEngine.Object obj, string field, float value)
    {
        var so = new SerializedObject(obj);
        so.FindProperty(field).floatValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Transform Bone(GameObject go, string name) => go.GetComponentsInChildren<Transform>(true).First(t => t.name == name);

    private static T Persist<T>(T asset, string path) where T : UnityEngine.Object
    {
        var existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        EditorUtility.CopySerialized(asset, existing);
        UnityEngine.Object.DestroyImmediate(asset);
        EditorUtility.SetDirty(existing);
        return existing;
    }

    private static void Materials(GameObject go, string model, bool textured)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                string path = Output + "/" + model + "_" + mats[i].name + ".mat";
                var replacement = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (replacement == null)
                {
                    replacement = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    replacement.SetColor("_BaseColor", textured ? Color.white : mats[i].color);
                    if (textured)
                    {
                        replacement.SetTexture(
                            "_BaseMap",
                            AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Monsters/" + model + "_Texture.png")
                        );
                    }

                    replacement.SetFloat("_Smoothness", 0.08f);
                    AssetDatabase.CreateAsset(replacement, path);
                }

                if (!textured && mats[i].name == "Skin")
                {
                    replacement.SetColor("_BaseColor", new Color32(245, 181, 137, 255));
                    EditorUtility.SetDirty(replacement);
                }

                mats[i] = replacement;
            }

            r.sharedMaterials = mats;
        }
    }

    public static string CreateActors()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only.");
        Folder(Output);
        var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        if (!battle.isLoaded) throw new InvalidOperationException("Load battle additively first.");
        var source = battle.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlayerController>(true)).Single();
        var original = SceneManager.GetActiveScene();
        var temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(temp);
        try
        {
            BeachCharacterRevisionSetup.Install();
            var bosses = new GameObject[3];
            string[] names = { "Crab", "Cthulhu", "YellowDragon" };
            for (int i = 0; i < names.Length; i++)
            {
                bosses[i] = CreateBoss(names[i], i + 1);
            }

            var director = battle.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<EnemyDirector>(true)).Single();
            var ds = new SerializedObject(director);
            var array = ds.FindProperty("bossPrefabs");
            array.arraySize = bosses.Length;
            for (int i = 0; i < bosses.Length; i++)
            {
                array.GetArrayElementAtIndex(i).objectReferenceValue = bosses[i];
            }

            ds.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(battle);
            EditorSceneManager.SaveScene(battle);
            return "Five coastal humans, the original robot and three independently animated Boss prefabs wired; source Geometry preserved.";
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(temp, true);
        }
    }

    private static GameObject CreateBoss(string name, int tier)
    {
        ConfigureBossLoops(name);
        var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemy/Swarm09PA.prefab");
        var go = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Monsters/" + name + ".fbx"));
        go.name = name + "_Boss";
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        // Resize the visual only; physics / navigation dimensions stay in metres.
        foreach (Transform child in go.transform)
        {
            child.localScale *= tier == 1 ? 1.35f : 1.15f;
        }

        Materials(go, name, true);
        var anim = go.GetComponent<Animator>();
        string controllerPath = Output + "/" + name + "_Boss.controller";
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            var clips = AssetDatabase.LoadAllAssetsAtPath(Art + "Monsters/" + name + ".fbx").OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToArray();
            foreach (string stateName in new[] { "Idle", "Move", "Attack", "Hit", "Die" })
            {
                string clipName = stateName == "Idle" ? tier == 1 ? "Idle" : "Flying" : stateName == "Move" ? tier == 1 ? "Walk" : "Flying" : stateName == "Attack" ? tier == 1 ? "Bite_InPlace" : "Bite_Front" : stateName == "Hit" ? "HitRecieve" : "Death";
                var state = controller.layers[0].stateMachine.AddState(stateName);
                state.motion = clips.First(c => c.name == clipName);
                if (stateName == "Idle")
                {
                    controller.layers[0].stateMachine.defaultState = state;
                }
            }
        }

        anim.runtimeAnimatorController = controller;
        anim.applyRootMotion = false;
        var agent = go.AddComponent<NavMeshAgent>();
        agent.radius = tier == 1 ? 0.95f : 0.65f;
        agent.height = 2f;
        agent.speed = tier == 1 ? 2.3f : 3.2f;
        agent.angularSpeed = 160f;
        var capsule = go.AddComponent<CapsuleCollider>();
        capsule.radius = agent.radius;
        capsule.height = 2f;
        capsule.center = Vector3.up;
        var health = go.AddComponent<Health>();
        EditorUtility.CopySerialized(source.GetComponent<Health>(), health);
        var habitat = go.AddComponent<EnemyHabitat>();
        EditorUtility.CopySerialized(source.GetComponent<EnemyHabitat>(), habitat);
        var hs = new SerializedObject(habitat);
        hs.FindProperty("groundedMovement").boolValue = tier == 1;
        hs.FindProperty("flightHeightRange").vector2Value = tier == 1 ? new Vector2(0.4f, 0.5f) : tier == 2 ? new Vector2(1.1f, 1.8f) : new Vector2(1.4f, 2.1f);
        hs.ApplyModifiedPropertiesWithoutUndo();
        var feedback = go.AddComponent<ShotFeedback>();
        EditorUtility.CopySerialized(source.GetComponent<ShotFeedback>(), feedback);
        var ai = go.AddComponent<EnemyAI>();
        EditorUtility.CopySerialized(source.GetComponent<EnemyAI>(), ai);
        var muzzle = new GameObject("FirePoint").transform;
        muzzle.SetParent(go.transform, false);
        muzzle.localPosition = new Vector3(0, 1f, 0.85f);
        Set(ai, "firePoint", muzzle);
        Set(ai, "shotFeedback", feedback);
        Number(ai, "hoverBobAmplitude", tier == 1 ? 0.01f : 0.08f);
        Number(ai, "attackWindup", tier == 1 ? 0.8f : 0.65f);
        Number(ai, "fireRate", tier == 1 ? 3f : 2.8f);
        var settings = new SerializedObject(ai);
        foreach (var pair in new[] {
            new[] { "idleAnimation", "Idle" },
            new[] { "moveAnimation", "Move" },
            new[] { "attackAnimation", "Attack" },
            new[] { "hitAnimation", "Hit" },
            new[] { "deathAnimation", "Die" }
        })
        {
            settings.FindProperty(pair[0]).stringValue = pair[1];
        }

        settings.ApplyModifiedPropertiesWithoutUndo();
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, Output + "/" + name + "_Boss.prefab");
        UnityEngine.Object.DestroyImmediate(go);
        return prefab;
    }

    public static void ConfigureBossLoops(string name)
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(Art + "Monsters/" + name + ".fbx");
        var clips = importer.clipAnimations;
        if (clips.Length == 0)
        {
            clips = importer.defaultClipAnimations;
        }

        foreach (var clip in clips)
        {
            string state = clip.name.Substring(clip.name.LastIndexOf('|') + 1);
            clip.loopTime = state == "Idle" || state == "Walk" || state == "Flying";
        }

        importer.clipAnimations = clips;
        importer.SaveAndReimport();
    }

    public static string StyleScenes()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Ui.TrimEnd('/') }))
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 256;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        var rounded = AssetDatabase.LoadAssetAtPath<Sprite>(Ui + "button_rectangle_depth_gloss.png");
        var flat = AssetDatabase.LoadAssetAtPath<Sprite>(Ui + "button_rectangle_flat.png");
        var circle = AssetDatabase.LoadAssetAtPath<Sprite>(Ui + "button_round_depth_gloss.png");
        var square = AssetDatabase.LoadAssetAtPath<Sprite>(Ui + "button_square_depth_gloss.png");
        var squareFlat = AssetDatabase.LoadAssetAtPath<Sprite>(Ui + "button_square_flat.png");
        int count = 0;
        foreach (string path in new[] { BeachHubSetup.HubPath, "Assets/Scenes/SampleScene.unity" })
        {
            var scene = SceneManager.GetSceneByPath(path);
            if (!scene.isLoaded) throw new InvalidOperationException("Load " + path);
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var button in root.GetComponentsInChildren<UnityEngine.UI.Button>(true))
                {
                    var image = button.targetGraphic as UnityEngine.UI.Image;
                    if (image == null) continue;
                    Vector2 size = ((RectTransform)button.transform).sizeDelta;
                    bool card = size.y > 0 && size.x > 0 && size.x / size.y < 1.5f;
                    var normal = card ? square : rounded;
                    var pressed = card ? squareFlat : flat;
                    image.sprite = normal;
                    image.type = UnityEngine.UI.Image.Type.Simple;
                    button.transition = UnityEngine.UI.Selectable.Transition.SpriteSwap;
                    button.spriteState = new UnityEngine.UI.SpriteState {
                        highlightedSprite = normal,
                        selectedSprite = normal,
                        pressedSprite = pressed,
                        disabledSprite = pressed
                    };
                    var label = button.GetComponentInChildren<TextMeshProUGUI>();
                    if (label != null)
                    {
                        label.color = new Color32(255, 252, 241, 255);
                    }

                    count++;
                }

                foreach (var image in root.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                {
                    if (image.gameObject.GetComponent<UnityEngine.UI.Button>() != null) continue;
                    if (image.sprite == flat || (image.sprite != null && image.sprite.name == "UISprite" && image.type == UnityEngine.UI.Image.Type.Sliced))
                    {
                        image.sprite = null;
                        image.type = UnityEngine.UI.Image.Type.Simple;
                    }
                    else if (image.sprite != null && image.sprite.name == "Knob")
                    {
                        image.sprite = circle;
                    }
                }
            }

            if (path == BeachHubSetup.HubPath)
            {
                StyleCollection(scene);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        return count + " buttons restyled from Kenney CC0 PNGs; pressed artwork and four portrait cards enabled.";
    }

    private static void StyleCollection(Scene scene)
    {
        var menu = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachMainMenu>(true)).Single();
        var so = new SerializedObject(menu);
        var array = so.FindProperty("characterButtons");
        var template = ((UnityEngine.UI.Button)array.GetArrayElementAtIndex(0).objectReferenceValue).gameObject;
        var parent = (RectTransform)template.transform.parent;
        parent.sizeDelta = new Vector2(1100, 660);
        var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachHubSetup.CharactersPath);
        catalog.characters[0].title = "初始队员";
        EditorUtility.SetDirty(catalog);
        while (array.arraySize < catalog.characters.Length)
        {
            var clone = UnityEngine.Object.Instantiate(template, parent);
            clone.name = "Character" + array.arraySize;
            int index = array.arraySize;
            array.arraySize++;
            array.GetArrayElementAtIndex(index).objectReferenceValue = clone.GetComponent<UnityEngine.UI.Button>();
        }

        for (int i = 0; i < array.arraySize; i++)
        {
            var button = (UnityEngine.UI.Button)array.GetArrayElementAtIndex(i).objectReferenceValue;
            var rect = (RectTransform)button.transform;
            rect.sizeDelta = new Vector2(230, 260);
            rect.anchoredPosition = new Vector2((i - (array.arraySize - 1) * 0.5f) * 252f, 25);
            button.image.color = new Color32(52, 148, 170, 255);
            var label = button.GetComponentInChildren<TextMeshProUGUI>();
            label.fontSize = 23;
            label.text = catalog.characters[i].title + "\n<size=80%>" + (i == 0 ? "已解锁" : "广告解锁") + "</size>";
            label.rectTransform.anchorMin = new Vector2(0, 0);
            label.rectTransform.anchorMax = new Vector2(1, 0);
            label.rectTransform.pivot = new Vector2(0.5f, 0);
            label.rectTransform.sizeDelta = new Vector2(-14, 60);
            label.rectTransform.anchoredPosition = new Vector2(0, 12);
            var portrait = rect.Find("Portrait") as RectTransform;
            if (portrait == null)
            {
                portrait = new GameObject("Portrait", typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<RectTransform>();
                portrait.SetParent(rect, false);
            }

            portrait.anchorMin = portrait.anchorMax = new Vector2(0.5f, 1);
            portrait.pivot = new Vector2(0.5f, 1);
            portrait.anchoredPosition = new Vector2(0, -10);
            portrait.sizeDelta = new Vector2(208, 174);
            portrait.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
            portrait.GetComponent<UnityEngine.UI.Image>().preserveAspect = true;
            portrait.GetComponent<UnityEngine.UI.Image>().sprite = catalog.characters[i].portrait;
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        var detail = (TextMeshProUGUI)so.FindProperty("characterDetail").objectReferenceValue;
        detail.text = "初始队员 · 已解锁\n选择角色后出击";
        detail.rectTransform.anchoredPosition = new Vector2(0, -167);
        detail.rectTransform.sizeDelta = new Vector2(1000, 60);
        ((UnityEngine.UI.Button)so.FindProperty("unlockCharacter").objectReferenceValue).GetComponent<RectTransform>().anchoredPosition = new Vector2(-200, -257);
        ((UnityEngine.UI.Button)so.FindProperty("closeCharacters").objectReferenceValue).GetComponent<RectTransform>().anchoredPosition = new Vector2(200, -257);
        ((TextMeshProUGUI)so.FindProperty("chapterDetail").objectReferenceValue).text = "第 1 章 · 初夏海岸\n三关一轮 · 第 3 关迎战 Boss\n巨蟹守卫 · 单体蓄力 · 熟悉走位";
    }

    public static string CreatePortraits()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachHubSetup.CharactersPath);
        var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        var source = battle.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlayerController>(true)).Single().gameObject;
        foreach (var entry in catalog.characters)
        {
            string path = Output + "/" + entry.id + "_Portrait.png";
            CaptureActor(entry.isDefault ? source : entry.playerPrefab, path, 512, 512, true);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 512;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SaveAndReimport();
            entry.portrait = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
        return "Four portraits rendered from real playable prefabs, not promotional placeholder images.";
    }

    public static void CaptureActor(GameObject prefab, string path, int width, int height, bool human, string pose = null)
    {
        var original = SceneManager.GetActiveScene();
        var temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        RenderTexture target = null;
        Texture2D image = null;
        Camera captureCamera = null;
        RenderTexture previous = RenderTexture.active;
        try
        {
            SceneManager.SetActiveScene(temp);
            var actor = UnityEngine.Object.Instantiate(prefab);
            actor.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var lod in actor.GetComponentsInChildren<LODGroup>())
            {
                lod.ForceLOD(0);
            }

            foreach (var renderer in actor.GetComponentsInChildren<Renderer>().Where(r => r.name.EndsWith("_LOD1")))
            {
                renderer.enabled = false;
            }

            foreach (var t in actor.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = 31;
            }

            var animator = actor.GetComponent<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (animator.runtimeAnimatorController != null)
            {
                animator.Rebind();
                animator.Update(0f);
                if (human && animator.layerCount > 1)
                {
                    animator.SetLayerWeight(1, 0f);
                }

                animator.Play(human ? "Idle_Guard_AR" : "Idle", 0, 0.3f);
                animator.Update(0.15f);
                if (pose != null)
                {
                    if (human)
                    {
                        animator.SetLayerWeight(1, 1f);
                        animator.Play(pose, 1, 0.3f);
                    }
                    else
                    {
                        animator.Play(pose, 0, 0.3f);
                    }

                    animator.Update(0.15f);
                }
            }

            var camera = new GameObject("ArtCaptureCamera", typeof(Camera)).GetComponent<Camera>();
            captureCamera = camera;
            camera.orthographic = true;
            camera.cullingMask = 1 << 31;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.86f, 0.95f, 0.96f, human ? 0f : 1f);
            Bounds bounds = new Bounds();
            bool hasBounds = false;
            foreach (var r in actor.GetComponentsInChildren<Renderer>().Where(r => !r.name.EndsWith("_LOD1")))
            {
                var skinned = r as SkinnedMeshRenderer;
                if (skinned != null && actor.GetComponent<LODGroup>() != null)
                {
                    var baked = new Mesh();
                    skinned.BakeMesh(baked);
                    foreach (var vertex in baked.vertices)
                    {
                        var p = skinned.transform.TransformPoint(vertex);
                        if (!hasBounds)
                        {
                            bounds = new Bounds(p, Vector3.zero);
                            hasBounds = true;
                        }
                        else
                        {
                            bounds.Encapsulate(p);
                        }
                    }

                    UnityEngine.Object.DestroyImmediate(baked);
                }
                else if (!hasBounds)
                {
                    bounds = r.bounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(r.bounds);
                }
            }

            camera.orthographicSize = Mathf.Max(bounds.extents.y, bounds.extents.x) * 1.15f;
            camera.transform.position = bounds.center + new Vector3(2, 0.8f, 5).normalized * 10;
            camera.transform.LookAt(bounds.center);
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 25;
            var light = new GameObject("ArtCaptureSun", typeof(Light)).GetComponent<Light>();
            light.type = LightType.Directional;
            light.cullingMask = 1 << 31;
            light.intensity = 1.2f;
            light.color = new Color(1f, 0.96f, 0.88f);
            light.transform.rotation = Quaternion.Euler(35, 160, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.62f, 0.66f);
            target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image = new Texture2D(width, height, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            System.IO.File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            if (captureCamera != null)
            {
                captureCamera.targetTexture = null;
            }

            RenderTexture.active = previous;
            if (target != null)
            {
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
            }

            if (image != null)
            {
                UnityEngine.Object.DestroyImmediate(image);
            }

            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(temp, true);
        }
    }
}
