using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Targeted repair only: profiles, existing Impact and the existing BGM sources.
/// </summary>
public static class BeachCurrentCombatRepairSetup
{
    private const string Folder = "Assets/Gameplay/UserCharacters/AnimationProfiles/";

    private static AnimatorController Controller => AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animations/PlayerGameplay.controller");

    private static AnimatorState State(string name) => Controller.layers[0].stateMachine.states.Single(s => s.state.name == name).state;

    private static AnimationClip Motion(string name) => (AnimationClip)State(name).motion;

    private static AnimationClip Own(BeachUserCharactersSetup.Source source, string name)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/ThirdParty/UserCharacters/" + source.slug + "/Animations/" + name + ".anim");
        return clip != null && clip.humanMotion && clip.length > 0.1f ? clip : null;
    }

    private static AnimationClip FallFallback()
    {
        const string path = "Assets/Animations/PlayerFallFallback.anim";
        var result = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (result != null) return result;
        var source = Motion("Jump");
        result = UnityEngine.Object.Instantiate(source);
        result.name = "PlayerFallFallback";
        // A held airborne pose, not a looping jump or a ground locomotion while falling.
        foreach (var binding in AnimationUtility.GetCurveBindings(result))
        {
            var curve = AnimationUtility.GetEditorCurve(source, binding);
            AnimationUtility.SetEditorCurve(result, binding, AnimationCurve.Constant(0, 1, curve.Evaluate(source.length * 0.55f)));
        }

        var settings = AnimationUtility.GetAnimationClipSettings(result);
        settings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(result, settings);
        AssetDatabase.CreateAsset(result, path);
        return result;
    }

    public static void PrepareController()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        var c = Controller;
        var machine = c.layers[0].stateMachine;
        foreach (var pair in new[] {
            new[] { "Idle", "Idle_Guard_AR" },
            new[] { "Walk", "DirectionalWalk" },
            new[] { "Run", "Run_guard_AR" },
            new[] { "Crouch", "Idle_Ducking_AR" }
        })
        {
            var found = machine.states.FirstOrDefault(s => s.state.name == pair[0]).state;
            var state = found != null ? found : machine.AddState(pair[0]);
            state.motion = State(pair[1]).motion;
            state.speed = State(pair[1]).speed;
            EditorUtility.SetDirty(state);
        }

        var fall = machine.states.FirstOrDefault(s => s.state.name == "Fall").state;
        if (fall == null)
        {
            fall = machine.AddState("Fall");
        }

        fall.motion = FallFallback();
        EditorUtility.SetDirty(fall);
        var clip = AssetDatabase.LoadAllAssetsAtPath("Assets/SciFiWarriorPBRHPPolyart/Animations/Shoot_AutoShot_AR.fbx").OfType<AnimationClip>().Single(c => c.name == "Shoot_Autoshot_AR");
        foreach (var layer in c.layers)
        {
            var shot = layer.stateMachine.states.FirstOrDefault(s => s.state.name == PlayerAnimation.StandingFireState).state;
            if (shot == null)
            {
                shot = layer.stateMachine.AddState(PlayerAnimation.StandingFireState);
            }

            shot.motion = clip;
            EditorUtility.SetDirty(shot);
        }

        var layers = c.layers;
        layers[0].iKPass = false;
        layers[1].iKPass = true;
        layers[1].avatarMask = AssetDatabase.LoadAssetAtPath<AvatarMask>("Assets/Animations/UpperBodyWeaponNoHead.mask") ?? AssetDatabase.LoadAssetAtPath<AvatarMask>("Assets/UpperBodyMask.mask");
        c.layers = layers;
        EditorUtility.SetDirty(c);
    }

    public static void ConfigureAnimation(BeachUserCharactersSetup.Source source, GameObject actor)
    {
        System.IO.Directory.CreateDirectory(Folder);
        string path = Folder + source.slug + ".asset";
        var p = AssetDatabase.LoadAssetAtPath<PlayerAnimationProfile>(path);
        bool create = p == null;
        if (create)
        {
            p = ScriptableObject.CreateInstance<PlayerAnimationProfile>();
        }

        p.idle = Own(source, "NewIdle") ?? Motion("Idle_Guard_AR");
        p.walk = Own(source, "NewWalk") ?? Motion("WalkFront_Shoot_AR");
        p.walkBack = Own(source, "NewWalkBack") ?? Motion("WalkBack_Shoot_AR");
        p.run = Own(source, "NewRun") ?? Motion("Run_guard_AR");
        p.jump = BeachNativeAnimationRepair.NativeJump(source) ?? Own(source, "NewJump") ?? Motion("Jump");
        p.fall = Own(source, "NewFall") ?? FallFallback();
        p.crouch = Own(source, "NewCrouch") ?? Own(source, "NewDuck") ?? Motion("Idle_Ducking_AR");
        if (source.slug == "tactical")
        {
            p.idle = AssetDatabase.LoadAllAssetsAtPath(source.path).OfType<AnimationClip>().Single(c => c.name == "Armature|ArmatureAction");
        }

        if (source.slug == "stylized")
        {
            p.walk = AssetDatabase.LoadAllAssetsAtPath("Assets/ThirdParty/UserCharacters/stylized/Animations/OriginalWalk.fbx").OfType<AnimationClip>().Single(c => c.name == "mixamo.com");
        }

        if (create)
        {
            AssetDatabase.CreateAsset(p, path);
        }
        else
        {
            EditorUtility.SetDirty(p);
        }

        bool hasNative = new[] { p.idle, p.walk, p.run, p.jump, p.fall, p.crouch }.Any(c => AssetDatabase.GetAssetPath(c).StartsWith("Assets/ThirdParty/UserCharacters/"));
        RuntimeAnimatorController runtime = Controller;
        if (hasNative)
        {
            string overridePath = BeachUserCharactersSetup.Output + source.slug + ".overrideController";
            var overrides = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(overridePath);
            bool fresh = overrides == null;
            if (fresh)
            {
                overrides = new AnimatorOverrideController(Controller);
            }
            else
            {
                overrides.runtimeAnimatorController = Controller;
            }

            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            overrides.GetOverrides(pairs);
            for (int i = 0; i < pairs.Count; i++)
            {
                var key = pairs[i].Key;
                AnimationClip replacement = null;
                switch (key.name)
                {
                    case "Idle_Guard_AR":
                    case "Idle_gunMiddle_AR":
                        replacement = p.idle;
                        break;
                    case "WalkFront_Shoot_AR":
                    case "WalkLeft_Shoot_AR":
                    case "WalkRight_Shoot_AR":
                        replacement = p.walk;
                        break;
                    case "WalkBack_Shoot_AR":
                        replacement = p.walkBack;
                        break;
                    case "Run_guard_AR":
                    case "Run_gunMiddle_AR":
                        replacement = p.run;
                        break;
                    case "Jump":
                        replacement = p.jump;
                        break;
                    case "PlayerFallFallback":
                        replacement = p.fall;
                        break;
                    case "Idle_Ducking_AR":
                        replacement = p.crouch;
                        break;
                }

                if (replacement != null)
                {
                    pairs[i] = new KeyValuePair<AnimationClip, AnimationClip>(key, replacement == key ? null : replacement);
                }
            }

            overrides.ApplyOverrides(pairs);
            if (fresh)
            {
                AssetDatabase.CreateAsset(overrides, overridePath);
            }
            else
            {
                EditorUtility.SetDirty(overrides);
            }

            runtime = overrides;
        }

        actor.GetComponent<Animator>().runtimeAnimatorController = runtime;
        actor.GetComponent<Animator>().applyRootMotion = false;
        var animation = new SerializedObject(actor.GetComponent<PlayerAnimation>());
        animation.FindProperty("profile").objectReferenceValue = p;
        animation.ApplyModifiedPropertiesWithoutUndo();
    }

    public static string Apply()
    {
        PrepareController();
        foreach (var source in BeachUserCharactersSetup.Sources)
        {
            string path = BeachUserCharactersSetup.Output + "User_" + source.slug + "_Player.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                ConfigureAnimation(source, root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        const string impact = "Assets/Resources/BeachAnime/Impact.prefab";
        var fx = PrefabUtility.LoadPrefabContents(impact);
        try
        {
            BeachAnimeVfxSetup.ConfigureImpact(fx);
            PrefabUtility.SaveAsPrefabAsset(fx, impact);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(fx);
        }

        foreach (string path in new[] { BeachHubSetup.HubPath, "Assets/Scenes/SampleScene.unity" })
        {
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened)
            {
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            }

            try
            {
                if (scene.isDirty) throw new InvalidOperationException("Unsaved user edits: " + path);
                SaveMusicScene(scene, path);
            }
            finally
            {
                if (opened)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        AssetDatabase.SaveAssets();
        return "11 per-avatar animation profiles; old states/robot retained; layer-1 IK enabled; existing Impact improved; existing BGM restored";
    }

    private static void SaveMusicScene(Scene scene, string authoredPath)
    {
        // ExecuteAlways mobile layout scripts resize cards to the current Editor viewport.
        // Do not bake those incidental sizes/touch paddings when changing only the BGM flag.
        var open = typeof(EditorSceneManager).GetMethods(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).Single(m => m.Name == "OpenPreviewScene" && m.GetParameters().Length == 1);
        Scene original;
        bool wasSuspended = BeachTouchHitArea.SuspendEditorRefresh;
        BeachTouchHitArea.SuspendEditorRefresh = true;
        try
        {
            original = (Scene)open.Invoke(null, new object[] { System.IO.Path.GetFullPath(authoredPath) });
        }
        finally
        {
            BeachTouchHitArea.SuspendEditorRefresh = wasSuspended;
        }

        try
        {
            var sizes = original.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RectTransform>(true)).ToDictionary(r => GlobalObjectId.GetGlobalObjectIdSlow(r).targetObjectId, r => r.sizeDelta);
            var pads = original.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<UnityEngine.UI.Graphic>(true)).ToDictionary(g => GlobalObjectId.GetGlobalObjectIdSlow(g).targetObjectId, g => g.raycastPadding);
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var rect in root.GetComponentsInChildren<RectTransform>(true))
                {
                    Vector2 size;
                    if (sizes.TryGetValue(GlobalObjectId.GetGlobalObjectIdSlow(rect).targetObjectId, out size))
                    {
                        rect.sizeDelta = size;
                    }
                }

                foreach (var graphic in root.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
                {
                    Vector4 pad;
                    if (pads.TryGetValue(GlobalObjectId.GetGlobalObjectIdSlow(graphic).targetObjectId, out pad))
                    {
                        graphic.raycastPadding = pad;
                    }
                }

                foreach (var audio in root.GetComponentsInChildren<BeachAudio>(true))
                {
                    var so = new SerializedObject(audio);
                    so.FindProperty("musicEnabled").boolValue = true;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(original);
        }
    }
}
