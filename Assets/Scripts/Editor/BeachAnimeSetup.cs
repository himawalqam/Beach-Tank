using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Targeted anime asset integration. Never rebuilds the player's authored control layout.
/// </summary>
public static class BeachAnimeSetup
{
    public const string Art = "Assets/Gameplay/AnimeHarbor/";
    private const string Sources = "Assets/ThirdParty/AnimeHarbor/";

    public static string InstallCharacter(string id)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        System.IO.Directory.CreateDirectory(Art);
        string file = id == "default" ? "UnityChanTPK/Models/01_kohaku_A/01_kohaku_A.fbx" : id == "summer" ? "UnityChanTPK/Models/03_misaki/03_misaki.fbx" : id == "tide" ? "UnityChanTPK/Models/02_yuko/02_yuko.fbx" : id == "pirate" ? "UnityChanTPK/Models/04_yuji/04_yuji.fbx" : "UnityChan/Models/unitychan.fbx";
        var importer = (ModelImporter)AssetImporter.GetAtPath(Sources + file);
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = false;
        importer.isReadable = true;
        importer.SaveAndReimport();
        var go = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Sources + file));
        go.name = "Anime_" + id + "_Player";
        try
        {
            var animator = go.GetComponent<Animator>();
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman || !animator.avatar.isValid)
            {
                throw new InvalidOperationException("Invalid anime rig: " + file);
            }

            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/PlayerGameplay.controller");
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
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
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                // The FBX retains obsolete non-skinned eye helpers; the live rig has EYE_DEF instead.
                if (r.name.EndsWith("_old"))
                {
                    r.gameObject.SetActive(false);
                    continue;
                }

                if (r.sharedMaterials.Any(m => m != null && (m.name.Contains("Wep") || m.name.Contains("Weapon"))))
                {
                    UnityEngine.Object.DestroyImmediate(r.gameObject);
                    continue;
                }

                r.sharedMaterials = r.sharedMaterials.Select(ConvertMaterial).ToArray();
                var skinned = r as SkinnedMeshRenderer;
                if (skinned != null)
                {
                    skinned.quality = SkinQuality.Bone4;
                    skinned.updateWhenOffscreen = false;
                    skinned.localBounds = new Bounds(new Vector3(0, 0.9f, 0), new Vector3(2.4f, 2.8f, 2.4f));
                }
            }

            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.01f, go.GetComponentsInChildren<Renderer>()) });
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
            Set(combat, "firePoint", muzzle);
            Set(combat, "weaponVisual", gun.transform);
            animator.SetLayerWeight(1, 0);
            animator.Play("Idle_Guard_AR", 0, 0.3f);
            animator.Update(0);
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, Art + go.name + ".prefab");
            var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachHubSetup.CharactersPath);
            var entry = catalog.characters.Single(c => c.id == id);
            entry.playerPrefab = prefab;
            entry.title = id == "default" ? "大鸟琥珀 · 战斗服" : id == "summer" ? "藤原美咲" : id == "tide" ? "神林优子" : id == "pirate" ? "大鸟佑司" : "大鸟琥珀 · 经典服";
            string portrait = Art + go.name + ".png";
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
            return id + ": " + go.GetComponentsInChildren<SkinnedMeshRenderer>().Sum(r => r.sharedMesh.triangles.Length / 3) + " triangles; valid Humanoid";
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    private static Material ConvertMaterial(Material source)
    {
        if (source == null) throw new InvalidOperationException("Missing anime material");
        string path = Art + "Cel_" + AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source)) + ".mat";
        var result = AssetDatabase.LoadAssetAtPath<Material>(path);
        var so = new SerializedObject(source);
        var textures = so.FindProperty("m_SavedProperties.m_TexEnvs");
        Texture texture = null;
        for (int i = 0; i < textures.arraySize; i++)
        {
            var p = textures.GetArrayElementAtIndex(i);
            string key = p.FindPropertyRelative("first").stringValue;
            var value = p.FindPropertyRelative("second.m_Texture").objectReferenceValue as Texture;
            if (value != null && (key == "_BaseMap" || key == "_MainTex" && texture == null))
            {
                texture = value;
            }
        }

        bool create = result == null;
        if (create)
        {
            result = new Material(Shader.Find("Beach/Anime Cel")) {
                name = source.name + " Cel"
            };
        }

        result.SetTexture("_BaseMap", texture);
        result.SetColor("_BaseColor", Color.white);
        if (source.name.ToLowerInvariant().Contains("face") || source.name.ToLowerInvariant().Contains("skin"))
        {
            result.SetColor("_ShadowTint", new Color(0.86f, 0.79f, 0.82f));
        }

        if (create)
        {
            AssetDatabase.CreateAsset(result, path);
        }
        else
        {
            EditorUtility.SetDirty(result);
        }

        return result;
    }

    public static void Set(Component owner, string name, UnityEngine.Object value)
    {
        var so = new SerializedObject(owner);
        var p = so.FindProperty(name);
        if (p != null)
        {
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    public static string RefreshMenus()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachHubSetup.CharactersPath);
        var scene = SceneManager.GetSceneByPath(BeachHubSetup.HubPath);
        if (!scene.isLoaded)
        {
            scene = EditorSceneManager.OpenScene(BeachHubSetup.HubPath, OpenSceneMode.Additive);
        }

        foreach (var menu in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachMainMenu>(true)))
        {
            var so = new SerializedObject(menu);
            var hero = so.FindProperty("heroPortrait").objectReferenceValue as UnityEngine.UI.Image;
            if (hero != null)
            {
                hero.sprite = catalog.Find("default").portrait;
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

            foreach (var text in menu.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true).Where(t => t.name == "ModelCredits"))
            {
                text.text = "二次元角色 © Unity Technologies Japan\nUnity-Chan License 3.0 · unity3d.jp/unity-chan_contents/";
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return "Menu portraits and visible model credits updated; robot preserved.";
    }
}
