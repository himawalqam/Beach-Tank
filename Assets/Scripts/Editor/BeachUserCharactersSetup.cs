using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Imports the supplied roster without rebuilding scenes or the authored control layout.
/// </summary>
public static class BeachUserCharactersSetup
{
    public const string Output = "Assets/Gameplay/UserCharacters/";

    [Serializable]
    public sealed class Binding
    {
        public string material;
        public string texture;
    }

    [Serializable]
    public sealed class Source
    {
        public string slug;
        public string id;
        public string title;
        public string path;
        public string textures;
        public Binding[] bindings;
    }

    [Serializable]
    private sealed class Manifest
    {
        public Source[] sources;
    }

    public static Source[] Sources => JsonUtility.FromJson<Manifest>(File.ReadAllText("Assets/ThirdParty/UserCharacters/manifest.json")).sources;

    private static void Guard()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
    }

    // Measure deformed geometry in root space, not raw FBX mesh axes or guessed importer units.
    public static Bounds BakedBounds(GameObject go)
    {
        var bounds = new Bounds();
        bool first = true;
        foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            var mesh = new Mesh();
            try
            {
                r.BakeMesh(mesh);
                foreach (var v in mesh.vertices)
                {
                    var p = go.transform.InverseTransformPoint(r.transform.TransformPoint(v));
                    if (first)
                    {
                        bounds = new Bounds(p, Vector3.zero);
                        first = false;
                    }
                    else
                    {
                        bounds.Encapsulate(p);
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mesh);
            }
        }

        if (first) throw new InvalidOperationException("No skinned geometry: " + go.name);
        return bounds;
    }

    public static string Install(string slug)
    {
        Guard();
        Directory.CreateDirectory(Output);
        var source = Sources.Single(s => s.slug == slug);
        var importer = (ModelImporter)AssetImporter.GetAtPath(source.path);
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = slug != "stylized";
        importer.isReadable = true;
        var description = importer.humanDescription;
        // Auto-mapping occasionally mistakes a VRoid hair bone for a jaw.
        description.human = description.human.Where(b => b.humanName != "Jaw" || b.boneName.IndexOf("jaw", StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
        importer.humanDescription = description;
        if (slug == "tactical" || slug == "stylized")
        {
            var clips = importer.defaultClipAnimations.Where(c => c.lastFrame - c.firstFrame > 2).ToArray();
            foreach (var clip in clips)
            {
                clip.loopTime = true;
                clip.lockRootHeightY = true;
                clip.heightFromFeet = true;
                clip.keepOriginalPositionY = false;
                clip.lockRootPositionXZ = true;
                clip.lockRootRotation = true;
            }

            importer.clipAnimations = clips;
        }

        importer.SaveAndReimport();
        var go = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(source.path));
        go.name = "User_" + slug + "_Player";
        try
        {
            var animator = go.GetComponent<Animator>();
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman || !animator.avatar.isValid)
            {
                throw new InvalidOperationException("Invalid Humanoid: " + slug);
            }

            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/PlayerGameplay.controller");
            animator.Rebind();
            animator.Update(0);
            animator.Play("Idle_Guard_AR", 0, 0.3f);
            animator.Update(0.1f);
            var bounds = BakedBounds(go);
            // Correct centimetre/metre export differences at import, keeping physics root scale one.
            if (bounds.size.y < 1.45f || bounds.size.y > 2.1f)
            {
                float ratio = 1.72f / bounds.size.y;
                UnityEngine.Object.DestroyImmediate(go);
                importer.globalScale *= ratio;
                RebuildSkeleton(importer);
                go = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(source.path));
                go.name = "User_" + slug + "_Player";
                animator = go.GetComponent<Animator>();
                animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/PlayerGameplay.controller");
                animator.Rebind();
                animator.Update(0);
                animator.Play("Idle_Guard_AR", 0, 0.3f);
                animator.Update(0.1f);
                bounds = BakedBounds(go);
            }
            // Some supplied exports contain an offset armature. Move all visual roots together.
            var offset = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            foreach (Transform child in go.transform)
            {
                child.localPosition -= offset;
            }

            animator.Rebind();
            animator.Update(0);
            var template = AssetDatabase.LoadAssetAtPath<GameObject>(BeachCharacterRevisionSetup.Output + "Coast_default_Player.prefab");
            foreach (var c in template.GetComponents<Component>())
            {
                if (c is Transform || c is Animator || c is LODGroup) continue;
                UnityEditorInternal.ComponentUtility.CopyComponent(c);
                var old = go.GetComponent(c.GetType());
                if (old == null)
                {
                    UnityEditorInternal.ComponentUtility.PasteComponentAsNew(go);
                }
                else
                {
                    UnityEditorInternal.ComponentUtility.PasteComponentValues(old);
                }
            }

            go.tag = "Player";
            go.layer = template.layer;
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                r.sharedMaterials = r.sharedMaterials.Select(m => MaterialFor(source, m)).ToArray();
                r.quality = SkinQuality.Bone4;
                r.updateWhenOffscreen = false;
                // Bounds are in each renderer's local axes; preserve the importer's animated bounds.
                var local = r.localBounds;
                local.Expand(0.8f);
                r.localBounds = local;
            }

            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                r.sharedMaterials = r.sharedMaterials.Select(m => MaterialFor(source, m)).ToArray();
            }

            var lod = go.GetComponent<LODGroup>();
            if (lod == null)
            {
                lod = go.AddComponent<LODGroup>();
            }

            lod.SetLODs(new[] { new LOD(0.01f, go.GetComponentsInChildren<Renderer>()) });
            lod.RecalculateBounds();
            var combat = go.GetComponent<PlayerCombat>();
            BeachAnimeSetup.Set(combat, "spineBone", animator.GetBoneTransform(HumanBodyBones.Chest));
            foreach (string field in new[] { "rightArmBone", "leftArmBone", "crosshairUI" })
            {
                BeachAnimeSetup.Set(combat, field, null);
            }

            BeachAnimeSetup.Set(combat, "inputSource", go.GetComponent<PlayerInputRouter>());
            BeachAnimeSetup.Set(combat, "shotFeedback", go.GetComponent<ShotFeedback>());
            BeachAnimeSetup.Set(go.GetComponent<PlayerController>(), "inputSource", go.GetComponent<PlayerInputRouter>());
            BeachAnimeSetup.Set(go.GetComponent<PlayerWaterRefuge>(), "waterZone", null);
            BeachAnimeSetup.Set(go.GetComponent<PlayerWaterRefuge>(), "arena", null);
            BeachAnimeSetup.Set(go.GetComponent<PlayerWaterRefuge>(), "feedback", go.GetComponent<RegenerationFeedback>());
            // Mount in the existing firing pose before applying relaxed native Idle animations.
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Rebind();
            animator.Update(0);
            animator.SetLayerWeight(1, 1);
            animator.Play("Idle_Shoot_Ar", 1, 0.3f);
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
            BeachAnimeSetup.Set(combat, "firePoint", muzzle);
            BeachAnimeSetup.Set(combat, "weaponVisual", gun.transform);
            animator.runtimeAnimatorController = CreateOverrides(source);
            animator.Rebind();
            animator.Update(0);
            animator.SetLayerWeight(1, 0);
            animator.Play("Idle_Guard_AR", 0, 0.3f);
            animator.Update(0);
            var finalBounds = BakedBounds(go);
            if (finalBounds.size.y < 1.35f || finalBounds.size.y > 2.2f || Mathf.Abs(finalBounds.center.x) > 0.25f || Mathf.Abs(finalBounds.center.z) > 0.35f)
            {
                throw new InvalidOperationException("Animated geometry escaped the player capsule: " + slug + " " + finalBounds);
            }

            BeachCombatExperienceSetup.ConfigurePlayer(go);
            BeachCurrentCombatRepairSetup.PrepareController();
            BeachCurrentCombatRepairSetup.ConfigureAnimation(source, go);
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, Output + go.name + ".prefab");
            string portrait = Output + slug + ".png";
            BeachFreeAssetsSetup.CaptureActor(prefab, portrait, 640, 800, true);
            AssetDatabase.ImportAsset(portrait, ImportAssetOptions.ForceSynchronousImport);
            var ti = (TextureImporter)AssetImporter.GetAtPath(portrait);
            ti.textureType = TextureImporterType.Sprite;
            ti.mipmapEnabled = false;
            ti.maxTextureSize = 1024;
            ti.SaveAndReimport();
            AssetDatabase.SaveAssets();
            return slug + ": valid Humanoid, " + go.GetComponentsInChildren<SkinnedMeshRenderer>().Sum(r => r.sharedMesh.triangles.Length / 3) + " triangles, height " + finalBounds.size.y.ToString("F2") + ", centre " + finalBounds.center.ToString();
        }
        finally
        {
            if (go != null)
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }

    private static void RebuildSkeleton(ModelImporter importer)
    {
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.SaveAndReimport();
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(importer.assetPath);
        var description = importer.humanDescription;
        description.skeleton = model.GetComponentsInChildren<Transform>().Select(t => new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale }).ToArray();
        importer.humanDescription = description;
        importer.animationType = ModelImporterAnimationType.Human;
        importer.SaveAndReimport();
    }

    private static Material MaterialFor(Source source, Material original)
    {
        if (original == null) throw new InvalidOperationException("Missing source material " + source.slug);
        var binding = source.bindings.FirstOrDefault(b => b.material == original.name);
        Texture texture = binding != null ? AssetDatabase.LoadAssetAtPath<Texture>(binding.texture) : null;
        if (source.slug == "tactical")
        {
            texture = AssetDatabase.LoadAssetAtPath<Texture>(source.textures + "/" + (original.name == "BodyDan1" ? "BodyDan1_albedo.jpeg" : "EquipmentDan1_albedo.jpeg"));
        }

        bool solidEye = source.slug == "stylized" && original.name == "EyeWhite";
        if (texture == null && !solidEye)
        {
            throw new InvalidOperationException("Texture unresolved: " + source.slug + " / " + original.name);
        }

        string safeName = new string(original.name.Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '_').ToArray());
        string path = Output + source.slug + "_" + safeName + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool create = material == null;
        if (create)
        {
            material = new Material(Shader.Find("Beach/Anime Cel")) {
                name = source.slug + " " + original.name
            };
        }

        material.SetTexture("_BaseMap", texture);
        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Cull", 0);
        material.SetFloat("_Cutoff", 0.2f);
        material.SetColor(
            "_ShadowTint",
            original.name.Contains("SKIN") || original.name.Contains("FACE") ? new Color(0.86f, 0.79f, 0.82f) : new Color(0.74f, 0.74f, 0.86f)
        );
        if (create)
        {
            AssetDatabase.CreateAsset(material, path);
        }
        else
        {
            EditorUtility.SetDirty(material);
        }

        return material;
    }

    private static AnimationClip Own(Source s, string name)
    {
        var c = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/ThirdParty/UserCharacters/" + s.slug + "/Animations/" + name + ".anim");
        return c != null && c.humanMotion && c.length > 0.1f ? c : null;
    }

    private static RuntimeAnimatorController CreateOverrides(Source source)
    {
        var baseController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/PlayerGameplay.controller");
        var idle = Own(source, "NewIdle");
        var run = Own(source, "NewRun");
        var walk = Own(source, "NewWalk");
        var back = Own(source, "NewWalkBack");
        var jump = Own(source, "NewJump");
        // Inspect the takes: Tactical has Idle; Aoi has a walking cycle (not an Idle).
        // Aoi's original take retargets correctly; keep it separate from geometry unit conversion.
        string nativePath = source.slug == "stylized" ? "Assets/ThirdParty/UserCharacters/stylized/Animations/OriginalWalk.fbx" : source.path;
        var native = AssetDatabase.LoadAllAssetsAtPath(nativePath).OfType<AnimationClip>().Where(c => c.humanMotion && c.length > 0.1f && !c.name.StartsWith("__")).ToArray();
        if (source.slug == "tactical")
        {
            idle = native.FirstOrDefault(c => c.name == "Armature|ArmatureAction");
        }

        if (source.slug == "stylized")
        {
            walk = native.FirstOrDefault(c => c.name.Contains("mixamo.com"));
        }

        if (idle == null && run == null && walk == null && jump == null) return baseController;
        string path = Output + source.slug + ".overrideController";
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
        bool create = controller == null;
        if (create)
        {
            controller = new AnimatorOverrideController(baseController) {
                name = source.slug + " native + combat"
            };
        }
        else
        {
            controller.runtimeAnimatorController = baseController;
        }

        var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        controller.GetOverrides(overrides);
        for (int i = 0; i < overrides.Count; i++)
        {
            var original = overrides[i].Key;
            var replacement = original.name == "Idle_Guard_AR" ? idle : original.name.StartsWith("Run_") ? run : original.name == "WalkFront_Shoot_AR" ? walk : original.name == "WalkBack_Shoot_AR" ? back : original.name == "Jump" ? jump : null;
            overrides[i] = new KeyValuePair<AnimationClip, AnimationClip>(original, replacement);
        }

        controller.ApplyOverrides(overrides);
        if (create)
        {
            AssetDatabase.CreateAsset(controller, path);
        }
        else
        {
            EditorUtility.SetDirty(controller);
        }

        return controller;
    }

    public static string CommitRoster()
    {
        Guard();
        var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachHubSetup.CharactersPath);
        Undo.RecordObject(catalog, "Install supplied character roster");
        var sources = Sources;
        var entries = catalog.characters.ToList();
        foreach (var source in sources)
        {
            var entry = entries.FirstOrDefault(e => e.id == source.id);
            if (entry == null)
            {
                entry = new BeachCharacterCatalog.Entry {
                    id = source.id,
                    specialty = "海岸队员"
                };
                entries.Add(entry);
            }

            entry.title = source.title;
            if (entry.Retired)
            {
                entry.playerPrefab = null;
                entry.portrait = null;
                entry.isDefault = false;
                continue;
            }

            entry.playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Output + "User_" + source.slug + "_Player.prefab");
            entry.portrait = AssetDatabase.LoadAssetAtPath<Sprite>(Output + source.slug + ".png");
            if (!BeachCharacterBinding.Compatible(entry.playerPrefab) || entry.portrait == null)
            {
                throw new InvalidOperationException("Unprepared character " + source.slug);
            }
        }

        if (entries.Count != BeachProgress.CharacterCount || entries[4].id != "polyart")
        {
            throw new InvalidOperationException("Stable roster index mismatch");
        }

        entries[BeachCharacterCatalog.DefaultIndex].isDefault = true;
        catalog.characters = entries.ToArray();
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
        var scene = SceneManager.GetSceneByPath(BeachHubSetup.HubPath);
        if (!scene.isLoaded)
        {
            scene = EditorSceneManager.OpenScene(BeachHubSetup.HubPath, OpenSceneMode.Additive);
        }

        var menu = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachMainMenu>(true)).Single();
        ResizeRoster(menu, "characterButtons", catalog);
        ResizeRoster(menu.GetComponent<BeachShopUI>(), "characters", catalog);
        var so = new SerializedObject(menu);
        var hero = so.FindProperty("heroPortrait").objectReferenceValue as Image;
        if (hero != null)
        {
            hero.sprite = catalog.characters[0].portrait;
        }

        var heroName = so.FindProperty("heroName").objectReferenceValue as TextMeshProUGUI;
        if (heroName != null)
        {
            heroName.text = catalog.characters[0].title + "\n<size=80%>海岸步枪 · 已就绪</size>";
        }

        var label = so.FindProperty("buildVersionLabel").objectReferenceValue as TextMeshProUGUI;
        if (label != null)
        {
            label.text = BeachRuntimeCapabilities.DeveloperVersion ? "开发者版本\n角色 / 关卡全开放" : "正式版本\n通关解锁章节";
        }

        foreach (var text in menu.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (text.name == "ModelCredits")
            {
                text.text = "Baka / Elle / Futaba / Mona / Mike\nRyan / Aoi / Tactical · Polyart";
            }

            if (text.text.StartsWith("角色收藏 /"))
            {
                text.text = "角色收藏 / " + catalog.characters.Length;
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return "12 characters installed into both existing rosters; original robot and authored UI retained.";
    }

    private static void ResizeRoster(Component owner, string field, BeachCharacterCatalog catalog)
    {
        var so = new SerializedObject(owner);
        var array = so.FindProperty(field);
        int oldCount = array.arraySize;
        var template = array.GetArrayElementAtIndex(oldCount - 1).objectReferenceValue as Button;
        array.arraySize = catalog.characters.Length;
        for (int i = 0; i < array.arraySize; i++)
        {
            var button = i < oldCount ? array.GetArrayElementAtIndex(i).objectReferenceValue as Button : null;
            if (button == null)
            {
                var clone = UnityEngine.Object.Instantiate(template.gameObject, template.transform.parent, false);
                Undo.RegisterCreatedObjectUndo(clone, "Add supplied character card");
                clone.name = "Character_" + catalog.characters[i].id;
                button = clone.GetComponent<Button>();
                button.onClick.RemoveAllListeners();
                array.GetArrayElementAtIndex(i).objectReferenceValue = button;
            }

            var entry = catalog.characters[i];
            var portrait = button.transform.Find("Portrait");
            if (portrait != null)
            {
                portrait.GetComponent<Image>().sprite = entry.portrait;
            }

            button.GetComponentInChildren<TextMeshProUGUI>().text = entry.title + "\n<size=80%>" + entry.specialty + "</size>";
        }

        Undo.RecordObject(owner, "Bind expanded character roster");
        so.ApplyModifiedProperties();
    }
}
