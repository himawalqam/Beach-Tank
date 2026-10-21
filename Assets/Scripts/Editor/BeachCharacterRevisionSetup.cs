using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Rebuilds the five coastal humans; the original Polyart robot is preserved.
/// </summary>
public static class BeachCharacterRevisionSetup
{
    public const string Sources = "Assets/ThirdParty/BlenderStudioCoastal/";
    public const string Output = "Assets/Gameplay/CoastalCharacters/";
    public const string Robot = "Assets/Gameplay/Adventure/Polyart_Player.prefab";
    private static readonly string[] Ids = { "default", "summer", "tide", "pirate", "casual" };

    private static void EditOnly()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException("Character authoring requires Edit Mode.");
        }
    }

    private static void Set(Component owner, string name, UnityEngine.Object value)
    {
        var so = new SerializedObject(owner);
        var property = so.FindProperty(name);
        if (property != null)
        {
            property.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    public static string Install()
    {
        EditOnly();
        System.IO.Directory.CreateDirectory(Output);
        AssetDatabase.Refresh();
        foreach (string id in Ids)
        {
            InstallOne(id);
        }

        var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachHubSetup.CharactersPath);
        var robot = catalog.characters.Single(c => c.id == "polyart");
        robot.playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Robot);
        robot.portrait = AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GUIDToAssetPath("eee2c0a5f2c3fef418431ec5b9802505"));
        robot.title = "铁卫 · Polyart";
        RefreshMenuArtwork(catalog);
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
        return "Five detailed coastal humans installed; original Polyart robot retained. Edit Mode only.";
    }

    public static string InstallOne(string id)
    {
        EditOnly();
        System.IO.Directory.CreateDirectory(Output);
        AssetDatabase.Refresh();
        string path = Sources + "Coast_" + id + ".fbx";
        var importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null) throw new InvalidOperationException("Missing coastal source: " + path);
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.isReadable = true;
        importer.importAnimation = false;
        importer.addCollider = false;
        importer.SaveAndReimport();
        var template = AssetDatabase.LoadAssetAtPath<GameObject>(Output + "Coast_default_Player.prefab") ?? AssetDatabase.LoadAssetAtPath<GameObject>(Robot);
        var go = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
        go.name = "Coast_" + id + "_Player";
        try
        {
            var animator = go.GetComponent<Animator>();
            if (animator == null || animator.avatar == null || !animator.avatar.isValid || !animator.avatar.isHuman)
            {
                throw new InvalidOperationException("Invalid coastal Humanoid " + id);
            }

            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/PlayerGameplay.controller");
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var component in template.GetComponents<Component>())
            {
                if (component is Transform || component is Animator || component is LODGroup) continue;
                UnityEditorInternal.ComponentUtility.CopyComponent(component);
                var existing = go.GetComponent(component.GetType());
                if (existing != null)
                {
                    UnityEditorInternal.ComponentUtility.PasteComponentValues(existing);
                }
                else
                {
                    UnityEditorInternal.ComponentUtility.PasteComponentAsNew(go);
                }
            }

            go.tag = "Player";
            go.layer = template.layer;
            var materials = new Dictionary<string, Material>();
            foreach (var renderer in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                renderer.sharedMaterials = renderer.sharedMaterials.Select(source => ConvertMaterial(source, materials)).ToArray();
                renderer.quality = SkinQuality.Bone4;
                renderer.updateWhenOffscreen = false;
                renderer.shadowCastingMode = renderer.name.EndsWith("_LOD1") ? ShadowCastingMode.Off : ShadowCastingMode.On;
                renderer.localBounds = new Bounds(new Vector3(0, 0.8f, 0), new Vector3(3, 2.8f, 3));
            }

            var high = go.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => !r.name.EndsWith("_LOD1")).Cast<Renderer>().ToArray();
            var low = go.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => r.name.EndsWith("_LOD1")).Cast<Renderer>().ToArray();
            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.38f, high), new LOD(0.025f, low) });
            lod.RecalculateBounds();
            var combat = go.GetComponent<PlayerCombat>();
            Set(combat, "spineBone", animator.GetBoneTransform(HumanBodyBones.Chest));
            Set(combat, "rightArmBone", null);
            Set(combat, "leftArmBone", null);
            Set(combat, "crosshairUI", null);
            Set(combat, "inputSource", go.GetComponent<PlayerInputRouter>());
            Set(combat, "shotFeedback", go.GetComponent<ShotFeedback>());
            Set(go.GetComponent<PlayerController>(), "inputSource", go.GetComponent<PlayerInputRouter>());
            Set(go.GetComponent<PlayerWaterRefuge>(), "waterZone", null);
            Set(go.GetComponent<PlayerWaterRefuge>(), "arena", null);
            Set(go.GetComponent<PlayerWaterRefuge>(), "feedback", go.GetComponent<RegenerationFeedback>());
            animator.Rebind();
            animator.Update(0);
            animator.SetLayerWeight(1, 1);
            animator.Play("Idle_Shoot_Ar", 1, 0.2f);
            animator.Update(0.1f);
            var gun = new GameObject("BeachRifle", typeof(MeshFilter), typeof(MeshRenderer));
            gun.GetComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Gameplay/FreeArt/BeachRifle.asset");
            gun.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Gameplay/Overhaul/RescueRifle.mat");
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            gun.transform.position = hand.position + go.transform.forward * 0.23f;
            gun.transform.rotation = go.transform.rotation;
            gun.transform.SetParent(hand, true);
            var muzzle = new GameObject("FirePoint").transform;
            muzzle.SetParent(gun.transform, false);
            muzzle.localPosition = Vector3.forward * 0.41f;
            Set(combat, "firePoint", muzzle);
            Set(combat, "weaponVisual", gun.transform);
            animator.SetLayerWeight(1, 0);
            animator.Play("Idle_Guard_AR", 0, 0.2f);
            animator.Update(0);
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, Output + go.name + ".prefab");
            var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachHubSetup.CharactersPath);
            var entry = catalog.characters.Single(c => c.id == id);
            entry.playerPrefab = prefab;
            entry.title = id == "default" ? "海风 · 夏日泳装" : id == "summer" ? "落日 · 珊瑚泳装" : id == "tide" ? "海岸巡逻" : id == "pirate" ? "珊瑚海盗" : "晴空 · 夏日便装";
            string portrait = Output + "Coast_" + id + "_Portrait.png";
            BeachFreeAssetsSetup.CaptureActor(prefab, portrait, 640, 800, true);
            AssetDatabase.ImportAsset(portrait);
            var ti = (TextureImporter)AssetImporter.GetAtPath(portrait);
            ti.textureType = TextureImporterType.Sprite;
            ti.mipmapEnabled = false;
            ti.maxTextureSize = 1024;
            ti.SaveAndReimport();
            entry.portrait = AssetDatabase.LoadAssetAtPath<Sprite>(portrait);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return "Installed coastal " + id;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    private static Material ConvertMaterial(Material source, Dictionary<string, Material> cache)
    {
        if (source == null) throw new InvalidOperationException("Missing coastal material");
        string name = source.name;
        Material material;
        if (cache.TryGetValue(name, out material)) return material;
        string path = Output + name + ".mat";
        material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.name = name;
            AssetDatabase.CreateAsset(material, path);
        }

        material.SetColor("_BaseColor", source.HasProperty("_Color") ? source.GetColor("_Color") : Color.white);
        material.SetFloat("_Smoothness", name.Contains("Eye") ? 0.58f : name.Contains("Hair") ? 0.25f : 0.18f);
        if (name == "RainSkin" || name == "SnowSkin")
        {
            // Keep the original game's warm, simple cartoon complexion.
            material.SetTexture("_BaseMap", null);
            material.SetColor("_BaseColor", new Color32(246, 187, 150, 255));
        }

        cache.Add(name, material);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void RefreshMenuArtwork(BeachCharacterCatalog catalog)
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(BeachHubSetup.HubPath);
        if (!scene.isLoaded) return;
        var menu = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachMainMenu>(true)).Single();
        var so = new SerializedObject(menu);
        var hero = so.FindProperty("heroPortrait").objectReferenceValue as UnityEngine.UI.Image;
        if (hero != null)
        {
            hero.sprite = catalog.Find("default").portrait;
        }

        foreach (var image in menu.GetComponentsInChildren<UnityEngine.UI.Image>(true))
        {
            if (image.sprite == null) continue;
            string name = System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(image.sprite));
            name = name.Replace("Coastal_", "").Replace("Coast_", "").Replace("_Portrait", "");
            var entry = catalog.Find(name);
            if (entry != null && entry.portrait != null)
            {
                image.sprite = entry.portrait;
            }
        }

        var buttons = so.FindProperty("characterButtons");
        for (int i = 0; i < buttons.arraySize && i < catalog.characters.Length; i++)
        {
            var button = buttons.GetArrayElementAtIndex(i).objectReferenceValue as UnityEngine.UI.Button;
            if (button == null) continue;
            var portrait = button.transform.Find("Portrait");
            if (portrait != null)
            {
                portrait.GetComponent<UnityEngine.UI.Image>().sprite = catalog.characters[i].portrait;
            }

            var label = button.GetComponentInChildren<TMPro.TextMeshProUGUI>();
            if (label != null)
            {
                label.text = catalog.characters[i].title + "\n<size=80%>" + catalog.characters[i].specialty + "</size>";
            }
        }

        var panel = (GameObject)so.FindProperty("characterPanel").objectReferenceValue;
        var card = panel.transform.Find("Card");
        BeachUILayout.Region((RectTransform)card.Find("Title"), new Vector2(0.08f, 0.90f), new Vector2(0.92f, 0.96f));
        var credits = card.Find("ModelCredits");
        if (credits == null)
        {
            credits = new GameObject("ModelCredits", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI)).transform;
            credits.SetParent(card, false);
        }

        BeachUILayout.Region((RectTransform)credits, new Vector2(0.08f, 0.83f), new Vector2(0.92f, 0.895f));
        var text = credits.GetComponent<TMPro.TextMeshProUGUI>();
        text.font = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(BeachGameSetup.FontPath);
        text.text = "Rain Rig (CC) Blender Foundation | studio.blender.org\nSnow Rig (CC) Blender Foundation | studio.blender.org\nCC BY 4.0 · coastal character adaptations";
        text.fontSize = 15;
        text.enableAutoSizing = true;
        text.fontSizeMin = 11;
        text.fontSizeMax = 15;
        text.alignment = TMPro.TextAlignmentOptions.Center;
        text.color = new Color32(49, 89, 101, 255);
        text.raycastTarget = false;
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
    }
}
