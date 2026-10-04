using System;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Disposable Edit Mode fixtures: evaluate real Humanoid layers/IK without moving the player or saving assets.</summary>
public static class BeachAnimationOwnershipValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    [InitializeOnLoadMethod]
    private static void RunRequestedValidation()
    {
        // 只有本地显式创建请求文件时执行一次；普通项目加载不自动运行验收。
        const string request = ".utmp/animation-ownership/probe.request";
        if (!File.Exists(request)) return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) return;
            File.Delete(request);
            try { RunMenu(); }
            catch (Exception e)
            {
                File.WriteAllText(".utmp/animation-ownership/validation.txt", "FAILED (Edit Mode):\n" + e);
                Debug.LogException(e);
            }
        };
    }

    [MenuItem("Tools/Beach/Validate Animation Ownership (Edit Mode)")]
    public static void RunMenu()
    {
        string report = Validate();
        Directory.CreateDirectory(".utmp/animation-ownership");
        File.WriteAllText(".utmp/animation-ownership/validation.txt", report);
        Debug.Log(report);
    }

    public static string Validate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
            throw new InvalidOperationException("Animation ownership validation requires idle Edit Mode.");
        var report = new StringBuilder();
        int checks = 0;
        Action<bool, string> check = (valid, message) =>
        {
            if (!valid) throw new InvalidOperationException("Animation ownership: " + message);
            checks++;
        };
        var shared = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animations/PlayerGameplay.controller");
        var mask = shared.layers[1].avatarMask;
        check(shared.layers[1].iKPass && shared.layers[1].blendingMode == AnimatorLayerBlendingMode.Override, "UpperBody IK pass/Override");
        check(AssetDatabase.GetAssetPath(mask) == "Assets/Animations/UpperBodyWeaponNoHead.mask", "Existing mask reused");
        foreach (var part in new[] { AvatarMaskBodyPart.Root, AvatarMaskBodyPart.Head, AvatarMaskBodyPart.LeftLeg,
            AvatarMaskBodyPart.RightLeg, AvatarMaskBodyPart.LeftFootIK, AvatarMaskBodyPart.RightFootIK })
            check(!mask.GetHumanoidBodyPartActive(part), "Masked out " + part);
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            foreach (var source in BeachUserCharactersSetup.Sources)
            {
                string path = BeachUserCharactersSetup.Output + "User_" + source.slug + "_Player.prefab";
                var actor = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), scene);
                try
                {
                    var animator = actor.GetComponent<Animator>();
                    var animation = actor.GetComponent<PlayerAnimation>();
                    var rig = actor.GetComponent<PlayerWeaponPose>();
                    var movement = actor.GetComponent<PlayerController>();
                    actor.GetComponent<Health>().ResetHealth();
                    Call(actor.GetComponent<PlayerCombat>(), "Awake"); Call(movement, "Awake"); Call(animation, "Awake");
                    animator.Rebind(); animator.Update(0);
                    check(animator.isHuman && animator.avatar.isValid && !animator.applyRootMotion, source.slug + " Humanoid/no root motion");
                    Vector3 rootPosition = actor.transform.position;
                    Quaternion rootRotation = actor.transform.rotation;
                    Action<int> step = frames =>
                    {
                        for (int i = 0; i < frames; i++)
                        {
                            animation.StepLayerWeights(.02f); rig.StepPose(.02f); animator.Update(.02f);
                        }
                    };
                    Action<PlayerMovementAnimation> enter = state =>
                    {
                        SetMovement(movement, state);
                        animator.Play(animation.MovementStateName(state), 0, .25f);
                        animation.PlayForce("Idle_Shoot_Ar", 1, 0f);
                        step(25);
                    };
                    foreach (var state in new[] { PlayerMovementAnimation.Idle, PlayerMovementAnimation.Walk,
                        PlayerMovementAnimation.Run, PlayerMovementAnimation.Jump, PlayerMovementAnimation.Fall, PlayerMovementAnimation.Crouch })
                    {
                        enter(state);
                        bool air = state == PlayerMovementAnimation.Jump || state == PlayerMovementAnimation.Fall;
                        check(Mathf.Abs(animator.GetLayerWeight(1) - (air ? .5f : 1f)) < .001f, source.slug + "/" + state + " UpperBody weight");
                        check(Mathf.Abs(rig.RightHandIKWeight - (air ? .5f : 1f)) < .001f, source.slug + "/" + state + " Right IK");
                        check(Mathf.Abs(rig.LeftHandIKWeight - 1f) < .001f, source.slug + "/" + state + " Left IK");
                        float error = Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.LeftHand).position,
                            rig.LeftHandGrip.TransformPoint(Get<Vector3>(rig, "leftHandGripOffset")));
                        float facing = Vector3.Dot(rig.LeftHandGrip.parent.forward, actor.transform.forward);
                        check(error < (air ? .08f : .02f), source.slug + "/" + state + " Grip error " + error);
                        if (!air) check(facing > .7f, source.slug + "/" + state + " Rifle forward " + facing);
                        report.AppendLine(source.slug + "/" + state + ": grip=" + error.ToString("F5") + " m; forward=" + facing.ToString("F4"));
                    }
                    // Falling -> landing must use the same fade path as jumping, without snapping back to 1.
                    enter(PlayerMovementAnimation.Fall); SetMovement(movement, PlayerMovementAnimation.Idle);
                    step(1);
                    check(animator.GetLayerWeight(1) > .5f && animator.GetLayerWeight(1) < 1f
                        && rig.RightHandIKWeight > .5f && rig.RightHandIKWeight < 1f, source.slug + " Landing smooths layer and right hand");
                    step(25);
                    check(Mathf.Approximately(rig.RightHandIKWeight, 1f), source.slug + " Landing recovers");
                    foreach (var state in new[] { PlayerMovementAnimation.Idle, PlayerMovementAnimation.Crouch, PlayerMovementAnimation.Jump })
                    foreach (string shot in new[] { "Shoot_SingleShot_AR", "Shoot_BurstShot_AR", "Shoot_Autoshot_AR" })
                    {
                        enter(state);
                        // Deliberately leave IsShooting=false: the animation tail must still release right-hand IK.
                        animation.PlayForce(shot, 1, .1f); step(20);
                        check(animation.IsWeaponFiring && Mathf.Abs(rig.RightHandIKWeight - .1f) < .001f,
                            source.slug + "/" + state + "/" + shot + " Full animation owns recoil");
                        step(20);
                        check(Mathf.Abs(rig.RightHandIKWeight - .1f) < .001f, source.slug + "/" + shot + " No relock during sustained shot state");
                        // Compare actual recoil motion with the same retargeted clip without IK, not just requested weights.
                        var raw = new Vector3[16]; var solved = new Vector3[16];
                        for (int sample = 0; sample < raw.Length; sample++)
                        {
                            float t = sample / 15f;
                            rig.enabled = false;
                            animator.Play(animation.MovementStateName(state), 0, .25f); animator.Play(shot, 1, t); animator.Update(0f);
                            raw[sample] = animator.GetBoneTransform(HumanBodyBones.RightHand).position;
                            rig.enabled = true; rig.StepPose(1f);
                            animator.Play(animation.MovementStateName(state), 0, .25f); animator.Play(shot, 1, t); animator.Update(0f);
                            solved[sample] = animator.GetBoneTransform(HumanBodyBones.RightHand).position;
                            float gripError = Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.LeftHand).position, rig.LeftHandGrip.position);
                            check(gripError < (movement.IsAirborne ? .08f : .03f), source.slug + "/" + state + "/" + shot + " Moving foregrip " + gripError);
                            if (state == PlayerMovementAnimation.Crouch)
                                check(Vector3.Dot(rig.LeftHandGrip.parent.forward, actor.transform.forward) > .5f,
                                    source.slug + "/" + shot + " Crouching rifle stays forward");
                        }
                        float rawMotion = Motion(raw), solvedMotion = Motion(solved);
                        check(rawMotion < .002f || solvedMotion > rawMotion * .25f, source.slug + "/" + shot + " Recoil is not locked by IK");
                        report.AppendLine(source.slug + "/" + state + "/" + shot + ": raw recoil=" + rawMotion.ToString("F5")
                            + "; solved recoil=" + solvedMotion.ToString("F5"));
                        animation.StopLayer(1); step(5);
                        check(rig.RightHandIKWeight < (movement.IsAirborne ? .5f : 1f), source.slug + "/" + shot + " Exit crossfade retains release");
                        step(30);
                        check(!animation.IsWeaponFiring && Mathf.Abs(rig.RightHandIKWeight - (movement.IsAirborne ? .5f : 1f)) < .001f,
                            source.slug + "/" + shot + " Hold recovers");
                    }
                    check(actor.transform.position == rootPosition && Quaternion.Angle(actor.transform.rotation, rootRotation) < .001f,
                        source.slug + " Animation does not move root");
                }
                finally { UnityEngine.Object.DestroyImmediate(actor); }
            }
            return checks + " real Animator/IK checks in disposable Edit Mode fixtures; no Play Mode.\n" + report;
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    private static void SetMovement(PlayerController movement, PlayerMovementAnimation state)
    {
        var kind = typeof(PlayerController).GetNestedType("MovementState", BindingFlags.NonPublic);
        typeof(PlayerController).GetField("movementState", Hidden).SetValue(movement,
            Enum.Parse(kind, state == PlayerMovementAnimation.Jump ? "Jumping" : state == PlayerMovementAnimation.Fall ? "Falling" : "Grounded"));
    }
    private static void Call(object target, string name) => target.GetType().GetMethod(name, Hidden).Invoke(target, null);
    private static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, Hidden).GetValue(target);
    private static float Motion(Vector3[] points)
    {
        float distance = 0f;
        for (int i = 0; i < points.Length; i++) for (int j = i + 1; j < points.Length; j++)
            distance = Mathf.Max(distance, Vector3.Distance(points[i], points[j]));
        return distance;
    }
}
