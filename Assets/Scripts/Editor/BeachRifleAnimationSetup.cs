using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Explicit CLI authoring of Motus Rifle derivatives; the robot and source controller are retained.
/// </summary>
public static class BeachRifleAnimationSetup
{
    public const string Folder = "Assets/Gameplay/RifleAnimations/";
    public const string ControllerPath = Folder + "RifleGameplay.controller";
    private const string Source = "Assets/Rifle_01_v25/FBX/Animation/MIL2_M3_W2_";
    private static readonly string[] Slugs = {
        "arisa",
        "souta",
        "yong",
        "elle",
        "futaba",
        "baka",
        "mike",
        "mona",
        "ryan",
        "stylized",
        "tactical"
    };

    private static AnimationClip Clip(string name, bool loop)
    {
        string path = Folder + name + ".anim";
        var importer = (ModelImporter)AssetImporter.GetAtPath(Source + name + ".fbx");
        if (importer.animationType != ModelImporterAnimationType.Human)
        {
            var reference = (ModelImporter)AssetImporter.GetAtPath(Source + "Stand_Fire_Single.fbx");
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            importer.sourceAvatar = reference.sourceAvatar;
            importer.SaveAndReimport();
        }

        var source = AssetDatabase.LoadAllAssetsAtPath(Source + name + ".fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__"));
        if (!source.humanMotion) throw new InvalidOperationException("Humanoid import required: " + name);
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null)
        {
            clip = UnityEngine.Object.Instantiate(source);
            AssetDatabase.CreateAsset(clip, path);
        }
        else
        {
            EditorUtility.CopySerialized(source, clip);
        }

        clip.name = name;
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        settings.loopBlend = loop;
        settings.loopBlendOrientation = true;
        settings.loopBlendPositionXZ = true;
        settings.loopBlendPositionY = !name.Contains("Jump");
        settings.keepOriginalPositionY = false;
        settings.heightFromFeet = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    private static IEnumerable<AnimatorState> States(AnimatorStateMachine machine)
    {
        foreach (var state in machine.states)
        {
            yield return state.state;
        }

        foreach (var child in machine.stateMachines)
        {
            foreach (var state in States(child.stateMachine))
            {
                yield return state;
            }
        }
    }

    private static AnimationClip JumpPhase(AnimationClip source)
    {
        const float start = 0.65f;
        const float duration = 0.65f;
        string path = Folder + "RifleJump.anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null)
        {
            clip = UnityEngine.Object.Instantiate(source);
            AssetDatabase.CreateAsset(clip, path);
        }
        else
        {
            EditorUtility.CopySerialized(source, clip);
        }

        foreach (var binding in AnimationUtility.GetCurveBindings(source))
        {
            var curve = AnimationUtility.GetEditorCurve(source, binding);
            var keys = new Keyframe[40];
            for (int i = 0; i < keys.Length; i++)
            {
                float t = duration * i / (keys.Length - 1);
                keys[i] = new Keyframe(t, curve.Evaluate(start + t));
            }

            AnimationUtility.SetEditorCurve(clip, binding, new AnimationCurve(keys));
        }

        clip.name = "RifleJump";
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.startTime = 0;
        settings.stopTime = duration;
        settings.loopTime = false;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        clip.EnsureQuaternionContinuity();
        EditorUtility.SetDirty(clip);
        return clip;
    }

    private static BlendTree Directional(
        AnimatorController controller,
        string name,
        AnimationClip idle,
        AnimationClip front,
        AnimationClip back,
        AnimationClip left,
        AnimationClip right
    )
    {
        var tree = AssetDatabase.LoadAllAssetsAtPath(ControllerPath).OfType<BlendTree>().FirstOrDefault(t => t.name == name);
        if (tree == null)
        {
            tree = new BlendTree {
                name = name
            };
            AssetDatabase.AddObjectToAsset(tree, controller);
        }

        tree.children = new ChildMotion[0];
        tree.blendType = BlendTreeType.SimpleDirectional2D;
        tree.blendParameter = "MoveX";
        tree.blendParameterY = "MoveZ";
        tree.useAutomaticThresholds = false;
        tree.AddChild(idle, Vector2.zero);
        tree.AddChild(front, Vector2.up);
        tree.AddChild(back, Vector2.down);
        tree.AddChild(left, Vector2.left);
        tree.AddChild(right, Vector2.right);
        return tree;
    }

    public static string CreateController()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        Directory.CreateDirectory(Folder);
        AssetDatabase.Refresh();
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) == null && !AssetDatabase.CopyAsset("Assets/Animations/PlayerGameplay.controller", ControllerPath))
        {
            throw new IOException("Controller copy failed");
        }

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        var idle = Clip("Stand_Aim_Idle_v2", true);
        var run = Clip("Jog_Aim_F_Loop_IP", true);
        var jump = JumpPhase(Clip("Stand_Aim_Jump", false));
        var crouch = Clip("Crouch_Aim_Idle", true);
        var walk = Directional(
            controller,
            "Rifle directional walk",
            idle,
            Clip("Walk_Aim_F_Loop_IP", true),
            Clip("Walk_Aim_B_Loop_IP", true),
            Clip("Walk_Aim_L_Loop_IP", true),
            Clip("Walk_Aim_R_Loop_IP", true)
        );
        var low = Directional(
            controller,
            "Rifle directional crouch",
            crouch,
            Clip("CrouchWalk_Aim_F_Loop_IP", true),
            Clip("CrouchWalk_Aim_B_Loop_IP", true),
            Clip("CrouchWalk_Aim_L_CIR_Loop_IP", true),
            Clip("CrouchWalk_Aim_R_CIR_Loop_IP", true)
        );
        var single = Recoil("Stand_Fire_Single", "RifleFireSingle", 0.5f, false);
        var burst = Recoil("Stand_Fire_Burst", "RifleFireBurst", 0.5f, false);
        var auto = Recoil("Stand_Fire_Single", "RifleFireLoop", 0.24f, true);
        var reload = Clip("Stand_Aim_Reload", false);
        foreach (var layer in controller.layers)
        {
            foreach (var state in States(layer.stateMachine))
            {
                string name = state.name;
                if (name == "Idle" || name.StartsWith("Idle_") && name != "Idle_Ducking_AR")
                {
                    state.motion = idle;
                }
                else if (name == "Walk" || name == "DirectionalWalk")
                {
                    state.motion = walk;
                }
                else if (name.StartsWith("WalkFront"))
                {
                    state.motion = Clip("Walk_Aim_F_Loop_IP", true);
                }
                else if (name.StartsWith("WalkBack"))
                {
                    state.motion = Clip("Walk_Aim_B_Loop_IP", true);
                }
                else if (name.StartsWith("WalkLeft"))
                {
                    state.motion = Clip("Walk_Aim_L_Loop_IP", true);
                }
                else if (name.StartsWith("WalkRight"))
                {
                    state.motion = Clip("Walk_Aim_R_Loop_IP", true);
                }
                else if (name == "Run" || name.StartsWith("Run_"))
                {
                    state.motion = run;
                }
                else if (name == "Jump")
                {
                    state.motion = jump;
                }
                else if (name == "Crouch" || name == "Idle_Ducking_AR")
                {
                    state.motion = low;
                }
                else if (name == "Shoot_SingleShot_AR")
                {
                    state.motion = single;
                }
                else if (name == "Shoot_BurstShot_AR")
                {
                    state.motion = burst;
                }
                else if (name == "Shoot_Autoshot_AR" || name == PlayerAnimation.StandingFireState)
                {
                    state.motion = auto;
                }
                else if (name.StartsWith("Reload"))
                {
                    state.motion = reload;
                    state.speed = reload.length / 2f;
                }

                EditorUtility.SetDirty(state);
            }
        }

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return BeachArmOnlyAnimationSetup.Apply();
    }

    private static AnimationClip Recoil(string sourceName, string name, float duration, bool loop)
    {
        var source = AssetDatabase.LoadAllAssetsAtPath(Source + sourceName + ".fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__"));
        if (!source.humanMotion) throw new InvalidOperationException("Humanoid import required: " + sourceName);
        string path = Folder + name + ".anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null)
        {
            clip = UnityEngine.Object.Instantiate(source);
            AssetDatabase.CreateAsset(clip, path);
        }
        else
        {
            EditorUtility.CopySerialized(source, clip);
        }

        clip.name = name;
        foreach (var binding in AnimationUtility.GetCurveBindings(source))
        {
            var curve = AnimationUtility.GetEditorCurve(source, binding);
            string property = binding.propertyName;
            bool torso = property.StartsWith("Spine ") || property.StartsWith("Chest ") || property.StartsWith("UpperChest ");
            bool arm = property.Contains("Arm Front-Back") || property.Contains("Arm Down-Up") || property.Contains("Shoulder Front-Back");
            float gain = torso ? 2.2f : arm ? 1.6f : 1f;
            float baseline = curve.Evaluate(0);
            float timeScale = duration / source.length;
            var keys = curve.keys;
            for (int i = 0; i < keys.Length; i++)
            {
                var key = keys[i];
                key.time *= timeScale;
                float value = baseline + (key.value - baseline) * gain;
                if (torso || arm)
                {
                    value = Mathf.Clamp(value, -1f, 1f);
                }

                key.value = value;
                key.inTangent *= gain / timeScale;
                key.outTangent *= gain / timeScale;
                keys[i] = key;
            }
            // A complete single-shot kick and recovery makes a seamless sustained-fire loop.
            if (loop)
            {
                keys[keys.Length - 1].value = keys[0].value;
            }

            AnimationUtility.SetEditorCurve(clip, binding, new AnimationCurve(keys));
        }

        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.startTime = 0;
        settings.stopTime = duration;
        settings.loopTime = loop;
        settings.loopBlend = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        clip.EnsureQuaternionContinuity();
        EditorUtility.SetDirty(clip);
        return clip;
    }

    public static string SampleJump()
    {
        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        var actor = (GameObject)PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>(BeachUserCharactersSetup.Output + "User_baka_Player.prefab"),
            scene
        );
        var lines = new List<string>();
        try
        {
            foreach (var script in actor.GetComponentsInChildren<MonoBehaviour>())
            {
                script.enabled = false;
            }

            var a = actor.GetComponent<Animator>();
            a.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            a.applyRootMotion = false;
            a.Rebind();
            a.Update(0);
            for (int i = 0; i <= 23; i++)
            {
                a.Play("Jump", 0, i / 23f);
                a.SetLayerWeight(1, 0);
                a.Update(0);
                var hips = a.GetBoneTransform(HumanBodyBones.Hips);
                var foot = a.GetBoneTransform(HumanBodyBones.LeftFoot);
                lines.Add((i * 0.1f).ToString("F1") + " hips=" + hips.position.y.ToString("F3") + " foot=" + foot.position.y.ToString("F3"));
            }

            return string.Join("\n", lines);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(actor);
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    public static string Bind(float fallSample)
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        var fall = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "Stand_Aim_Jump.anim"));
        fall.name = "Rifle airborne hold";
        foreach (var binding in AnimationUtility.GetCurveBindings(fall))
        {
            var curve = AnimationUtility.GetEditorCurve(fall, binding);
            AnimationUtility.SetEditorCurve(fall, binding, AnimationCurve.Constant(0, 1, curve.Evaluate(fallSample)));
        }

        string fallPath = Folder + "Airborne.anim";
        var old = AssetDatabase.LoadAssetAtPath<AnimationClip>(fallPath);
        if (old == null)
        {
            AssetDatabase.CreateAsset(fall, fallPath);
        }
        else
        {
            EditorUtility.CopySerialized(fall, old);
            UnityEngine.Object.DestroyImmediate(fall);
            fall = old;
        }

        var settings = AnimationUtility.GetAnimationClipSettings(fall);
        settings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(fall, settings);
        foreach (var layer in controller.layers)
        {
            foreach (var state in States(layer.stateMachine))
            {
                if (state.name == "Fall")
                {
                    state.motion = fall;
                    EditorUtility.SetDirty(state);
                }
            }
        }

        foreach (string slug in Slugs)
        {
            string path = BeachUserCharactersSetup.Output + "User_" + slug + "_Player.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var animator = root.GetComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                string profilePath = Folder + slug + ".asset";
                var profile = AssetDatabase.LoadAssetAtPath<PlayerAnimationProfile>(profilePath);
                if (profile == null)
                {
                    profile = ScriptableObject.CreateInstance<PlayerAnimationProfile>();
                    AssetDatabase.CreateAsset(profile, profilePath);
                }

                profile.idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "Stand_Aim_Idle_v2.anim");
                profile.walk = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "Walk_Aim_F_Loop_IP.anim");
                profile.walkBack = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "Walk_Aim_B_Loop_IP.anim");
                profile.run = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "Jog_Aim_F_Loop_IP.anim");
                profile.jump = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "RifleJump.anim");
                profile.fall = fall;
                profile.crouch = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "Crouch_Aim_Idle.anim");
                profile.singleShotStart = profile.burstShotStart = profile.autoShotStart = profile.standingShotStart = 0.1f;
                EditorUtility.SetDirty(profile);
                var animation = new SerializedObject(root.GetComponent<PlayerAnimation>());
                animation.FindProperty("profile").objectReferenceValue = profile;
                animation.FindProperty("airborneUpperBodyWeight").floatValue = 0.5f;
                animation.ApplyModifiedPropertiesWithoutUndo();
                BeachCombatExperienceSetup.ConfigurePlayer(root);
                var rig = root.GetComponent<PlayerWeaponPose>();
                rig.enabled = false;
                animator.Play("Idle", 0, 0.3f);
                animator.Play("Idle_Shoot_Ar", 1, 0.3f);
                animator.SetLayerWeight(1, 1);
                animator.Update(0);
                var wrist = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                var fingers = new[] {
                    HumanBodyBones.LeftIndexIntermediate,
                    HumanBodyBones.LeftMiddleIntermediate,
                    HumanBodyBones.LeftRingIntermediate,
                    HumanBodyBones.LeftThumbDistal
                };
                Vector3 center = Vector3.zero;
                int contacts = 0;
                foreach (var finger in fingers)
                {
                    var bone = animator.GetBoneTransform(finger);
                    if (bone != null)
                    {
                        center += bone.position;
                        contacts++;
                    }
                }

                if (contacts < 2) throw new InvalidOperationException("Insufficient finger contacts: " + slug);
                center /= contacts;
                var grip = rig.LeftHandGrip;
                grip.rotation = wrist.rotation;
                var visuals = new SerializedObject(root.GetComponent<BeachWeaponVisuals>());
                visuals.FindProperty("leftGripContactOffset").vector3Value = grip.parent.InverseTransformVector(wrist.position - center);
                visuals.ApplyModifiedPropertiesWithoutUndo();
                rig.enabled = true;
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        AssetDatabase.SaveAssets();
        return BeachArmOnlyAnimationSetup.Apply();
    }

    public static string FitWeapons()
    {
        var offsets = new[] {
            new Vector3(-0.055f, -0.001f, 0.053f),
            new Vector3(-0.053f, 0.009f, 0.058f),
            new Vector3(-0.053f, -0.004f, 0.088f),
            new Vector3(-0.053f, -0.023f, 0.058f),
            new Vector3(-0.053f, 0.014f, 0.078f)
        };
        var depths = new[] { 0.23f, 0.16f, 0.25f, 0.27f, 0.20f };
        for (int i = 0; i < 5; i++)
        {
            string path = BeachStylizedGunSetup.ModelPath(i);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var model = root.transform.Find("Model");
                model.localPosition = new Vector3(0, -0.035f, -0.14f) - new Vector3(0, -0.08f, 0) * model.localScale.x + offsets[i];
                var points = model.GetComponentsInChildren<MeshFilter>().SelectMany(m => m.sharedMesh.vertices.Select(v => root.transform.InverseTransformPoint(m.transform.TransformPoint(v)))).ToArray();
                var section = points.Where(p => Mathf.Abs(p.z - depths[i]) < 0.035f).ToArray();
                if (section.Length == 0) throw new InvalidOperationException("No handguard section: " + path);
                var grip = root.transform.Find("LeftHandGrip");
                grip.localPosition = new Vector3(
                    (section.Min(p => p.x) + section.Max(p => p.x)) * 0.5f,
                    (section.Min(p => p.y) + section.Max(p => p.y)) * 0.5f,
                    depths[i]
                );
                grip.localRotation = Quaternion.identity;
                float end = points.Max(p => p.z);
                var tips = points.Where(p => p.z > end - 0.005f).ToArray();
                root.transform.Find("Muzzle").localPosition = tips.Aggregate(Vector3.zero, (sum, p) => sum + p) / tips.Length + Vector3.forward * 0.005f;
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        return "Five guns aligned to palms/foreguards; muzzle markers follow geometry";
    }
}
