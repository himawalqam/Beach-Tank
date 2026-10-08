using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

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

    [MenuItem("Tools/Beach/Validate Immediate Fire (Edit Mode)")]
    public static void ValidateImmediateFireMenu() => Debug.Log(ValidateImmediateFire());

    public static string ValidateImmediateFire()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
            throw new InvalidOperationException("Immediate fire validation requires idle Edit Mode.");
        int checks = 0;
        Action<bool, string> check = (valid, message) =>
        {
            if (!valid) throw new InvalidOperationException("Immediate fire: " + message);
            checks++;
        };
        var scene = EditorSceneManager.NewPreviewScene();
        var randomState = UnityEngine.Random.state;
        try
        {
            var shared = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animations/PlayerGameplay.controller");
            foreach (var part in new[] { AvatarMaskBodyPart.Body, AvatarMaskBodyPart.LeftArm, AvatarMaskBodyPart.RightArm })
                check(shared.layers[1].avatarMask.GetHumanoidBodyPartActive(part), "Entire torso and both arms enabled: " + part);
            foreach (var source in BeachUserCharactersSetup.Sources)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BeachUserCharactersSetup.Output + "User_" + source.slug + "_Player.prefab");
                var actor = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                try
                {
                    var animator = actor.GetComponent<Animator>();
                    var animation = actor.GetComponent<PlayerAnimation>();
                    var rig = actor.GetComponent<PlayerWeaponPose>();
                    var movement = actor.GetComponent<PlayerController>();
                    var combat = actor.GetComponent<PlayerCombat>();
                    var input = actor.GetComponent<PlayerInputRouter>();
                    var health = actor.GetComponent<Health>();
                    health.ResetHealth();
                    Call(combat, "Awake"); Call(movement, "Awake"); Call(animation, "Awake");
                    combat.BindInput(input);
                    Set(combat, "shotFeedback", null); Set(combat, "hitMask", (LayerMask)0);
                    Set(input, "<FireHeld>k__BackingField", true);
                    animator.Rebind(); animator.Update(0f);
                    using (var handler = new HumanPoseHandler(animator.avatar, actor.transform))
                    foreach (var mode in new[] { FireMode.Single, FireMode.Burst, FireMode.Auto })
                    {
                        SetMovement(movement, PlayerMovementAnimation.Idle);
                        animator.Play(animation.MovementStateName(PlayerMovementAnimation.Idle), 0, .3f);
                        animator.SetLayerWeight(1, 0f); animator.Update(0f);
                        var basis = new HumanPose(); handler.GetHumanPose(ref basis);
                        rig.StepPose(1f);
                        animation.PlayShot(mode); rig.ReleaseShotPose();
                        check(Mathf.Abs(animator.GetLayerWeight(1) - 1f) < .001f, source.slug + "/" + mode + " Full upper body on press");
                        check(Mathf.Abs(rig.RightHandIKWeight - .1f) < .001f, source.slug + "/" + mode + " Recoil released on press");
                        animator.Update(0f);
                        string state = mode == FireMode.Single ? "Shoot_SingleShot_AR" : mode == FireMode.Burst ? "Shoot_BurstShot_AR" : "Shoot_Autoshot_AR";
                        float time = mode == FireMode.Single ? .5f : mode == FireMode.Burst ? .4f : .1f;
                        var info = animator.GetCurrentAnimatorStateInfo(1);
                        check(info.IsName(state) && !animator.IsInTransition(1) && Mathf.Abs(info.normalizedTime - time) < .001f,
                            source.slug + "/" + mode + " Already at firing frame without advancing time");
                        var firing = new HumanPose(); handler.GetHumanPose(ref firing);
                        float torsoMotion = 0f;
                        for (int muscle = 0; muscle < HumanTrait.MuscleCount; muscle++)
                        {
                            string name = HumanTrait.MuscleName[muscle];
                            float change = Mathf.Abs(firing.muscles[muscle] - basis.muscles[muscle]);
                            if (name.StartsWith("Spine") || name.StartsWith("Chest")) torsoMotion = Mathf.Max(torsoMotion, change);
                            if (name.Contains("Leg") || name.Contains("Foot") || name.Contains("Toes") || name.StartsWith("Head") || name.StartsWith("Neck"))
                                check(change < .002f, source.slug + "/" + mode + " Base retains " + name);
                        }
                        check(torsoMotion > .015f, source.slug + "/" + mode + " Torso is already in shooting pose: " + torsoMotion);
                        var rootPosition = actor.transform.position; var rootRotation = actor.transform.rotation;
                        Set(combat, "currentFireMode", mode);
                        int rounds = combat.CurrentAmmo, shots = combat.ShotsFired;
                        var routine = (IEnumerator)typeof(PlayerCombat).GetMethod("FireHitscanRoutine", Hidden).Invoke(combat,
                            new object[] { mode == FireMode.Single ? 1 : 3, .2f });
                        bool waiting = routine.MoveNext();
                        check(combat.CurrentAmmo == rounds - 1 && combat.ShotsFired == shots + 1,
                            source.slug + "/" + mode + " First round spent before any yield");
                        check(mode == FireMode.Single ? !waiting && !combat.IsShooting : waiting && combat.IsShooting,
                            source.slug + "/" + mode + " Only subsequent rounds wait");
                        if (waiting)
                        {
                            routine.MoveNext();
                            check(combat.ShotsFired == shots + 1, source.slug + "/" + mode + " No second round without interval");
                        }
                        float cooldown = Get<float>(combat, "nextFireTime");
                        combat.CancelActions();
                        check(Get<float>(combat, "nextFireTime") == cooldown, source.slug + "/" + mode + " Release does not add a firing delay");
                        SetMovement(movement, PlayerMovementAnimation.Jump);
                        animation.PlayShot(mode); rig.ReleaseShotPose();
                        check(Mathf.Abs(animator.GetLayerWeight(1) - .5f) < .001f, source.slug + "/" + mode + " Airborne blend retained");
                        check(actor.transform.position == rootPosition && Quaternion.Angle(actor.transform.rotation, rootRotation) < .001f,
                            source.slug + "/" + mode + " Root remains stationary");
                    }
                    foreach (string blocked in new[] { "reload", "dead", "empty", "released" })
                    {
                        var ammo = Get<WeaponAmmo>(combat, "ammo");
                        ammo.Reset(30, 150); health.ResetHealth();
                        Set(combat, "currentFireMode", FireMode.Auto);
                        Set(combat, "<IsReloading>k__BackingField", blocked == "reload");
                        Set(input, "<FireHeld>k__BackingField", blocked != "released");
                        if (blocked == "empty") while (ammo.SpendRound()) { }
                        if (blocked == "dead") Set(health, "currentHealth", 0f);
                        int shots = combat.ShotsFired;
                        var routine = (IEnumerator)typeof(PlayerCombat).GetMethod("FireHitscanRoutine", Hidden).Invoke(combat, new object[] { 3, .2f });
                        routine.MoveNext();
                        check(combat.ShotsFired == shots, source.slug + " Still blocks " + blocked);
                    }
                }
                finally { UnityEngine.Object.DestroyImmediate(actor); }
            }
            return checks + " immediate-fire checks passed: all 11 Humanoids / three modes; real Animator and ammunition routine, no Play Mode.";
        }
        finally { UnityEngine.Random.state = randomState; EditorSceneManager.ClosePreviewScene(scene); }
    }

    public static string ValidateStandingFireMotion()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required.");
        var scene = EditorSceneManager.NewPreviewScene();
        var report = new StringBuilder();
        int checks = 0;
        try
        {
            var cameraObject = new GameObject("Standing fire probe camera", typeof(Camera));
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            var camera = cameraObject.GetComponent<Camera>(); camera.transform.position = new Vector3(0, 1.4f, -3);
            foreach (var source in BeachUserCharactersSetup.Sources)
            {
                var actor = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BeachUserCharactersSetup.Output + "User_" + source.slug + "_Player.prefab"), scene);
                try
                {
                    var animator = actor.GetComponent<Animator>(); var animation = actor.GetComponent<PlayerAnimation>();
                    var combat = actor.GetComponent<PlayerCombat>(); var rig = actor.GetComponent<PlayerWeaponPose>();
                    var movement = actor.GetComponent<PlayerController>(); actor.GetComponent<Health>().ResetHealth();
                    Call(combat, "Awake"); Call(movement, "Awake"); Call(animation, "Awake");
                    Set(combat, "aimCamera", camera); Set(combat, "hitMask", (LayerMask)0);
                    SetMovement(movement, PlayerMovementAnimation.Idle);
                    foreach (var mode in new[] { FireMode.Single, FireMode.Burst, FireMode.Auto })
                    {
                        animator.Rebind(); animator.Update(0f);
                        animator.Play(animation.MovementStateName(PlayerMovementAnimation.Idle), 0, .25f);
                        rig.StepPose(1f); animation.PlayShot(mode); rig.ReleaseShotPose();
                        Vector3 position = actor.transform.position; Quaternion rotation = actor.transform.rotation;
                        var poses = new Quaternion[41, 3]; float gripError = 0f, torsoMotion = 0f;
                        for (int frame = 0; frame < 41; frame++)
                        {
                            animation.StepLayerWeights(.02f); rig.StepPose(.02f); animator.Update(.02f);
                            int boneIndex = 0;
                            foreach (var bone in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest })
                            {
                                var transform = animator.GetBoneTransform(bone);
                                poses[frame, boneIndex++] = transform != null ? transform.localRotation : Quaternion.identity;
                            }
                            gripError = Mathf.Max(gripError, Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.LeftHand).position, rig.LeftHandGrip.position));
                        }
                        for (int i = 0; i < 41; i++) for (int j = i + 1; j < 41; j++) for (int bone = 0; bone < 3; bone++)
                            torsoMotion = Mathf.Max(torsoMotion, Quaternion.Angle(poses[i, bone], poses[j, bone]));
                        string label = source.slug + "/" + mode;
                        if (torsoMotion < 4.5f || torsoMotion > 10f) throw new InvalidOperationException(label + " standing firing torso outside visible, bounded range: " + torsoMotion + " degrees");
                        if (gripError > .03f) throw new InvalidOperationException(label + " left hand leaves grip: " + gripError);
                        if (actor.transform.position != position || Quaternion.Angle(actor.transform.rotation, rotation) > .001f)
                            throw new InvalidOperationException(label + " firing moves player root");
                        animation.StopLayer(1);
                        for (int frame = 0; frame < 40; frame++) { animation.StepLayerWeights(.02f); rig.StepPose(.02f); animator.Update(.02f); }
                        if (animation.IsWeaponFiring || Mathf.Abs(rig.RightHandIKWeight - 1f) > .001f)
                            throw new InvalidOperationException(label + " firing does not return to held Idle");
                        checks += 4;
                        report.AppendLine(label + ": torso=" + torsoMotion.ToString("F3") + " deg; grip=" + gripError.ToString("F5") + " m");
                    }
                }
                finally { UnityEngine.Object.DestroyImmediate(actor); }
            }
            return checks + " standing firing motion/grip/root/release checks passed; real Animator in Edit Mode.\n" + report;
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    private static void Set(object target, string field, object value) => target.GetType().GetField(field, Hidden).SetValue(target, value);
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
