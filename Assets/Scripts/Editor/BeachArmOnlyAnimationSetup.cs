using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Keep each character's locomotion while Rifle animations own only the arms.
/// </summary>
public static class BeachArmOnlyAnimationSetup
{
    private const string Folder = BeachRifleAnimationSetup.Folder;

    private static AnimationClip BodyClip(string name, AnimationClip source)
    {
        string path = Folder + name + ".anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip != null) return clip;
        if (source == null || !source.humanMotion) throw new InvalidOperationException("Missing Humanoid body motion " + name);
        clip = UnityEngine.Object.Instantiate(source);
        clip.name = name;
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    public static string Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(BeachRifleAnimationSetup.ControllerPath);
        var original = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animations/PlayerGameplay.controller");
        var states = original.layers[0].stateMachine.states.Select(s => s.state).ToArray();
        Func<string, AnimationClip> source = name => (AnimationClip)states.Single(s => s.name == name).motion;
        var idle = BodyClip("BodyIdle", source("Idle_Guard_AR"));
        var front = BodyClip("BodyWalkFront", source("WalkFront_Shoot_AR"));
        var back = BodyClip("BodyWalkBack", source("WalkBack_Shoot_AR"));
        var left = BodyClip("BodyWalkLeft", source("WalkLeft_Shoot_AR"));
        var right = BodyClip("BodyWalkRight", source("WalkRight_Shoot_AR"));
        var run = BodyClip("BodyRun", source("Run_guard_AR"));
        var jump = BodyClip("BodyJump", source("Jump"));
        var fall = BodyClip("BodyFall", source("Fall"));
        var crouch = BodyClip("BodyCrouch", source("Idle_Ducking_AR"));
        var walk = AssetDatabase.LoadAllAssetsAtPath(BeachRifleAnimationSetup.ControllerPath).OfType<BlendTree>().FirstOrDefault(t => t.name == "Character body walk");
        if (walk == null)
        {
            walk = new BlendTree {
                name = "Character body walk"
            };
            AssetDatabase.AddObjectToAsset(walk, controller);
        }

        walk.blendType = BlendTreeType.SimpleDirectional2D;
        walk.blendParameter = "MoveX";
        walk.blendParameterY = "MoveZ";
        walk.useAutomaticThresholds = false;
        walk.children = new ChildMotion[0];
        walk.AddChild(idle, Vector2.zero);
        walk.AddChild(front, Vector2.up);
        walk.AddChild(back, Vector2.down);
        walk.AddChild(left, Vector2.left);
        walk.AddChild(right, Vector2.right);
        EditorUtility.SetDirty(walk);
        foreach (var child in controller.layers[0].stateMachine.states)
        {
            var state = child.state;
            string name = state.name;
            if (name == "Idle_Ducking_AR" || name == "Crouch")
            {
                state.motion = crouch;
            }
            else if (name == "Idle" || name.StartsWith("Idle_") || name == PlayerAnimation.StandingFireState)
            {
                state.motion = idle;
            }
            else if (name == "Walk" || name == "DirectionalWalk")
            {
                state.motion = walk;
            }
            else if (name.StartsWith("WalkFront"))
            {
                state.motion = front;
            }
            else if (name.StartsWith("WalkBack"))
            {
                state.motion = back;
            }
            else if (name.StartsWith("WalkLeft"))
            {
                state.motion = left;
            }
            else if (name.StartsWith("WalkRight"))
            {
                state.motion = right;
            }
            else if (name == "Run" || name.StartsWith("Run_"))
            {
                state.motion = run;
            }
            else if (name == "Jump")
            {
                state.motion = jump;
            }
            else if (name == "Fall")
            {
                state.motion = fall;
            }

            EditorUtility.SetDirty(state);
        }

        const string maskPath = Folder + "RifleArmsOnly.mask";
        var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(maskPath);
        if (mask == null)
        {
            mask = new AvatarMask {
                name = "RifleArmsOnly"
            };
            AssetDatabase.CreateAsset(mask, maskPath);
        }

        for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
        {
            var part = (AvatarMaskBodyPart)i;
            mask.SetHumanoidBodyPartActive(
                part,
                part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm || part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers || part == AvatarMaskBodyPart.LeftHandIK || part == AvatarMaskBodyPart.RightHandIK
            );
        }

        mask.transformCount = 0;
        EditorUtility.SetDirty(mask);
        var layers = controller.layers;
        layers[0].iKPass = false;
        layers[1].iKPass = true;
        layers[1].avatarMask = mask;
        controller.layers = layers;
        EditorUtility.SetDirty(controller);
        var upright = AssetDatabase.LoadAssetAtPath<PlayerAnimationProfile>("Assets/Gameplay/UserCharacters/AnimationProfiles/arisa.asset");
        foreach (var character in BeachUserCharactersSetup.Sources)
        {
            var native = AssetDatabase.LoadAssetAtPath<PlayerAnimationProfile>("Assets/Gameplay/UserCharacters/AnimationProfiles/" + character.slug + ".asset");
            var profile = AssetDatabase.LoadAssetAtPath<PlayerAnimationProfile>(Folder + character.slug + ".asset");
            if (native == null || profile == null) throw new InvalidOperationException("Missing body profile " + character.slug);
            bool ownWalk = AssetDatabase.GetAssetPath(native.walk).StartsWith("Assets/ThirdParty/UserCharacters/");
            bool ownRun = AssetDatabase.GetAssetPath(native.run).StartsWith("Assets/ThirdParty/UserCharacters/");
            profile.idle = native.idle;
            profile.walk = ownWalk ? native.walk : upright.walk;
            profile.walkBack = ownWalk ? native.walkBack : upright.walkBack;
            profile.run = ownRun ? native.run : upright.run;
            profile.jump = native.jump;
            profile.fall = native.fall;
            profile.crouch = native.crouch;
            profile.armsOnlyFire = true;
            EditorUtility.SetDirty(profile);
            string overridePath = Folder + character.slug + ".overrideController";
            var overrides = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(overridePath);
            if (overrides == null)
            {
                overrides = new AnimatorOverrideController(controller);
                AssetDatabase.CreateAsset(overrides, overridePath);
            }
            else
            {
                overrides.runtimeAnimatorController = controller;
            }

            overrides.name = character.slug;
            overrides.ApplyOverrides(new List<KeyValuePair<AnimationClip, AnimationClip>> { new KeyValuePair<AnimationClip, AnimationClip>(idle, profile.idle), new KeyValuePair<AnimationClip, AnimationClip>(front, profile.walk), new KeyValuePair<AnimationClip, AnimationClip>(back, profile.walkBack), new KeyValuePair<AnimationClip, AnimationClip>(run, profile.run), new KeyValuePair<AnimationClip, AnimationClip>(jump, native.jump), new KeyValuePair<AnimationClip, AnimationClip>(fall, native.fall), new KeyValuePair<AnimationClip, AnimationClip>(crouch, native.crouch) });
            EditorUtility.SetDirty(overrides);
            string path = BeachUserCharactersSetup.Output + "User_" + character.slug + "_Player.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                root.GetComponent<Animator>().runtimeAnimatorController = overrides;
                var animation = new SerializedObject(root.GetComponent<PlayerAnimation>());
                animation.FindProperty("profile").objectReferenceValue = profile;
                animation.ApplyModifiedPropertiesWithoutUndo();
                BeachCombatExperienceSetup.ConfigurePlayer(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        AssetDatabase.SaveAssets();
        return "11 character body profiles restored; Rifle layer restricted to arms/fingers/hand IK; Polyart unchanged";
    }
}
