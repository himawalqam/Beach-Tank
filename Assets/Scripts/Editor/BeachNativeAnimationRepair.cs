using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Uses supplied locomotion, crops native Jump windup, and keeps the existing masked combat/IK.
/// </summary>
public static class BeachNativeAnimationRepair
{
    private const string Folder = "Assets/Gameplay/UserCharacters/AnimationProfiles/";

    public static AnimationClip NativeJump(BeachUserCharactersSetup.Source source)
    {
        var original = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/ThirdParty/UserCharacters/" + source.slug + "/Animations/NewJump.anim");
        if (original == null || !original.humanMotion || original.length < 1.3f) return null;
        // These supplied takes contain ground windup + takeoff + landing. Physics already jumps immediately.
        // Use the takeoff section of the SAME character's clip, without changing or deleting that source.
        const float start = 20f / 30f;
        const float end = 37f / 30f;
        var actor = AssetDatabase.LoadAssetAtPath<GameObject>(BeachUserCharactersSetup.Output + "User_" + source.slug + "_Player.prefab");
        if (actor == null)
        {
            actor = AssetDatabase.LoadAssetAtPath<GameObject>(BeachCharacterRevisionSetup.Output + "Coast_default_Player.prefab");
        }

        var physics = new SerializedObject(actor.GetComponent<PlayerController>());
        float height = physics.FindProperty("jumpHeight").floatValue;
        float gravity = physics.FindProperty("gravity").floatValue;
        if (height <= 0 || gravity >= 0) throw new InvalidOperationException("Invalid existing jump physics " + source.slug);
        float duration = Mathf.Sqrt(-2f * height / gravity);
        float sourceDuration = end - start;
        var clip = UnityEngine.Object.Instantiate(original);
        clip.name = source.slug + " Native Jump Takeoff";
        foreach (var binding in AnimationUtility.GetCurveBindings(original))
        {
            var curve = AnimationUtility.GetEditorCurve(original, binding);
            var keys = Enumerable.Range(0, 18).Select(i =>
            {
                float t = i / 17f * duration;
                float sourceTime = start + i / 17f * sourceDuration;
                float tangent = (curve.Evaluate(sourceTime + 0.001f) - curve.Evaluate(sourceTime - 0.001f)) / 0.002f * sourceDuration / duration;
                return new Keyframe(t, curve.Evaluate(sourceTime), tangent, tangent);
            }).ToArray();
            AnimationUtility.SetEditorCurve(clip, binding, new AnimationCurve(keys));
        }

        foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(original))
        {
            AnimationUtility.SetObjectReferenceCurve(
                clip,
                binding,
                AnimationUtility.GetObjectReferenceCurve(original, binding).Where(k => k.time >= start && k.time <= end).Select(k => new ObjectReferenceKeyframe { time = (k.time - start) / sourceDuration * duration, value = k.value }).ToArray()
            );
        }

        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.startTime = 0;
        settings.stopTime = duration;
        settings.loopTime = false;
        settings.loopBlend = false;
        // Do not bake the source's vertical travel into the body: CharacterController owns jump altitude.
        settings.loopBlendPositionY = false;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AnimationUtility.SetAnimationEvents(clip, new AnimationEvent[0]);
        string path = Folder + source.slug + "_NativeJump.anim";
        var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        EditorUtility.CopySerialized(clip, existing);
        UnityEngine.Object.DestroyImmediate(clip);
        EditorUtility.SetDirty(existing);
        return existing;
    }

    public static string Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animations/PlayerGameplay.controller");
        var layers = controller.layers;
        var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>("Assets/Animations/UpperBodyWeaponNoHead.mask");
        if (mask == null || mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.Root) || mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.Head) || mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg) || mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.RightLeg))
        {
            throw new InvalidOperationException("Existing upper body mask invalid");
        }

        layers[0].defaultWeight = 1;
        layers[1].defaultWeight = 1;
        layers[1].avatarMask = mask;
        layers[1].iKPass = true;
        layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
        controller.layers = layers;
        EditorUtility.SetDirty(controller);
        int changed = 0;
        foreach (var source in BeachUserCharactersSetup.Sources)
        {
            var jump = NativeJump(source);
            if (jump == null) continue;
            // Missing native takes must be reported, never relabel a robot Jump as native.
            string profilePath = Folder + source.slug + ".asset";
            var profile = AssetDatabase.LoadAssetAtPath<PlayerAnimationProfile>(profilePath);
            profile.jump = jump;
            EditorUtility.SetDirty(profile);
            var overrides = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(BeachUserCharactersSetup.Output + source.slug + ".overrideController");
            var pairs = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<AnimationClip, AnimationClip>>();
            overrides.GetOverrides(pairs);
            int index = pairs.FindIndex(pair => pair.Key.name == "Jump");
            if (index < 0) throw new InvalidOperationException("Missing existing Jump override " + source.slug);
            pairs[index] = new System.Collections.Generic.KeyValuePair<AnimationClip, AnimationClip>(pairs[index].Key, jump);
            overrides.ApplyOverrides(pairs);
            EditorUtility.SetDirty(overrides);
            changed++;
        }

        AssetDatabase.SaveAssets();
        return changed + " native Jump takeoffs aligned to existing physical ascent (no loop/baked altitude); original animations preserved; Base weight 1; existing no-head mask and upper IK retained";
    }
}
