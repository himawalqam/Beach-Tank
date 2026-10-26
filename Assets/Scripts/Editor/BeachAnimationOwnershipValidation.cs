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

/// <summary>
/// Disposable Edit Mode fixtures: evaluate real Humanoid layers/IK without moving the player or saving assets.
/// </summary>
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
            try
            {
                RunMenu();
            }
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
        {
            throw new InvalidOperationException("Animation ownership validation requires idle Edit Mode.");
        }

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
        foreach (var part in new[] {
            AvatarMaskBodyPart.Root,
            AvatarMaskBodyPart.Head,
            AvatarMaskBodyPart.LeftLeg,
            AvatarMaskBodyPart.RightLeg,
            AvatarMaskBodyPart.LeftFootIK,
            AvatarMaskBodyPart.RightFootIK
        })
        {
            check(!mask.GetHumanoidBodyPartActive(part), "Masked out " + part);
        }

        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            foreach (var source in BeachEditorAssets.CharacterSources)
            {
                string path = BeachEditorAssets.CharacterFolder + "User_" + source.slug + "_Player.prefab";
                var actor = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), scene);
                try
                {
                    var animator = actor.GetComponent<Animator>();
                    var animation = actor.GetComponent<PlayerAnimation>();
                    var rig = actor.GetComponent<PlayerWeaponPose>();
                    var movement = actor.GetComponent<PlayerController>();
                    actor.GetComponent<Health>().ResetHealth();
                    Call(actor.GetComponent<PlayerCombat>(), "Awake");
                    Call(movement, "Awake");
                    Call(animation, "Awake");
                    animator.Rebind();
                    animator.Update(0);
                    check(
                        animator.isHuman && animator.avatar.isValid && !animator.applyRootMotion,
                        source.slug + " Humanoid/no root motion"
                    );
                    Vector3 rootPosition = actor.transform.position;
                    Quaternion rootRotation = actor.transform.rotation;
                    Action<int> step = frames =>
                    {
                        for (int i = 0; i < frames; i++)
                        {
                            animation.StepLayerWeights(0.02f);
                            rig.StepPose(0.02f);
                            animator.Update(0.02f);
                        }
                    };
                    Action<PlayerMovementAnimation> enter = state =>
                    {
                        SetMovement(movement, state);
                        animation.PlayMovement(state, true);
                        animator.Play(animation.MovementStateName(state), 0, 0.25f);
                        animation.PlayForce("Idle_Shoot_Ar", 1, 0f);
                        step(25);
                    };
                    foreach (var state in new[] {
                        PlayerMovementAnimation.Idle,
                        PlayerMovementAnimation.Walk,
                        PlayerMovementAnimation.Run,
                        PlayerMovementAnimation.Jump,
                        PlayerMovementAnimation.Fall,
                        PlayerMovementAnimation.Crouch
                    })
                    {
                        enter(state);
                        bool air = state == PlayerMovementAnimation.Jump || state == PlayerMovementAnimation.Fall;
                        check(
                            Mathf.Abs(animator.GetLayerWeight(1) - (air ? 0.5f : 1f)) < 0.001f,
                            source.slug + "/" + state + " UpperBody weight"
                        );
                        check(Mathf.Abs(rig.RightHandIKWeight - (air ? 0.5f : 1f)) < 0.001f, source.slug + "/" + state + " Right IK");
                        check(Mathf.Abs(rig.LeftHandIKWeight - 1f) < 0.001f, source.slug + "/" + state + " Left IK");
                        float error = Vector3.Distance(
                            animator.GetBoneTransform(HumanBodyBones.LeftHand).position,
                            rig.LeftHandGrip.TransformPoint(Get<Vector3>(rig, "leftHandGripOffset"))
                        );
                        float facing = Vector3.Dot(rig.LeftHandGrip.parent.forward, actor.transform.forward);
                        check(error < (air ? 0.08f : 0.02f), source.slug + "/" + state + " Grip error " + error);
                        if (!air)
                        {
                            check(facing > 0.7f, source.slug + "/" + state + " Rifle forward " + facing);
                        }

                        report.AppendLine(source.slug + "/" + state + ": grip=" + error.ToString("F5") + " m; forward=" + facing.ToString("F4"));
                    }
                    // Falling -> landing must use the same fade path as jumping, without snapping back to 1.
                    enter(PlayerMovementAnimation.Fall);
                    SetMovement(movement, PlayerMovementAnimation.Idle);
                    step(1);
                    check(
                        animator.GetLayerWeight(1) > 0.5f && animator.GetLayerWeight(1) < 1f && rig.RightHandIKWeight > 0.5f && rig.RightHandIKWeight < 1f,
                        source.slug + " Landing smooths layer and right hand"
                    );
                    step(25);
                    check(Mathf.Approximately(rig.RightHandIKWeight, 1f), source.slug + " Landing recovers");
                    foreach (var state in new[] { PlayerMovementAnimation.Idle, PlayerMovementAnimation.Crouch, PlayerMovementAnimation.Jump })
                    {
                        foreach (string shot in new[] { "Shoot_SingleShot_AR", "Shoot_BurstShot_AR", "Shoot_Autoshot_AR" })
                        {
                            enter(state);
                            // Deliberately leave IsShooting=false: the animation tail must still release right-hand IK.
                            animation.PlayForce(shot, 1, 0.1f);
                            step(20);
                            check(
                                animation.IsWeaponFiring && Mathf.Abs(rig.RightHandIKWeight - 0.1f) < 0.001f,
                                source.slug + "/" + state + "/" + shot + " Full animation owns recoil"
                            );
                            step(20);
                            check(
                                Mathf.Abs(rig.RightHandIKWeight - 0.1f) < 0.001f,
                                source.slug + "/" + shot + " No relock during sustained shot state"
                            );
                            // Compare actual recoil motion with the same retargeted clip without IK, not just requested weights.
                            var raw = new Vector3[16];
                            var solved = new Vector3[16];
                            for (int sample = 0; sample < raw.Length; sample++)
                            {
                                float t = sample / 15f;
                                rig.enabled = false;
                                animator.Play(animation.MovementStateName(state), 0, 0.25f);
                                animator.Play(shot, 1, t);
                                animator.Update(0f);
                                raw[sample] = animator.GetBoneTransform(HumanBodyBones.RightHand).position;
                                rig.enabled = true;
                                rig.StepPose(1f);
                                animator.Play(animation.MovementStateName(state), 0, 0.25f);
                                animator.Play(shot, 1, t);
                                animator.Update(0f);
                                solved[sample] = animator.GetBoneTransform(HumanBodyBones.RightHand).position;
                                float gripError = Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.LeftHand).position, rig.LeftHandGrip.position);
                                check(
                                    gripError < (movement.IsAirborne ? 0.08f : 0.03f),
                                    source.slug + "/" + state + "/" + shot + " Moving foregrip " + gripError
                                );
                                if (state == PlayerMovementAnimation.Crouch)
                                {
                                    check(
                                        Vector3.Dot(rig.LeftHandGrip.parent.forward, actor.transform.forward) > 0.5f,
                                        source.slug + "/" + shot + " Crouching rifle stays forward"
                                    );
                                }
                            }

                            float rawMotion = Motion(raw);
                            float solvedMotion = Motion(solved);
                            check(
                                rawMotion < 0.002f || solvedMotion > rawMotion * 0.25f,
                                source.slug + "/" + shot + " Recoil is not locked by IK"
                            );
                            report.AppendLine(source.slug + "/" + state + "/" + shot + ": raw recoil=" + rawMotion.ToString("F5") + "; solved recoil=" + solvedMotion.ToString("F5"));
                            animation.StopLayer(1);
                            step(5);
                            check(
                                rig.RightHandIKWeight < (movement.IsAirborne ? 0.5f : 1f),
                                source.slug + "/" + shot + " Exit crossfade retains release"
                            );
                            step(30);
                            float idleWeight = movement.IsAirborne ? 0.5f : 1f;
                            check(
                                !animation.IsWeaponFiring && Mathf.Abs(rig.RightHandIKWeight - idleWeight) < 0.001f,
                                source.slug + "/" + shot + " Idle/moving pose recovers"
                            );
                        }
                    }

                    check(
                        actor.transform.position == rootPosition && Quaternion.Angle(actor.transform.rotation, rootRotation) < 0.001f,
                        source.slug + " Animation does not move root"
                    );
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(actor);
                }
            }

            return checks + " real Animator/IK checks in disposable Edit Mode fixtures; no Play Mode.\n" + report;
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    [MenuItem("Tools/Beach/Validate Immediate Fire (Edit Mode)")]
    public static void ValidateImmediateFireMenu() => Debug.Log(ValidateImmediateFire());

    public static string ValidateImmediateFire()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
        {
            throw new InvalidOperationException("Immediate fire validation requires idle Edit Mode.");
        }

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
            {
                check(shared.layers[1].avatarMask.GetHumanoidBodyPartActive(part), "Entire torso and both arms enabled: " + part);
            }

            foreach (var source in BeachEditorAssets.CharacterSources)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BeachEditorAssets.CharacterFolder + "User_" + source.slug + "_Player.prefab");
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
                    Call(combat, "Awake");
                    Call(movement, "Awake");
                    Call(animation, "Awake");
                    combat.BindInput(input);
                    Set(combat, "shotFeedback", null);
                    Set(combat, "hitMask", (LayerMask)0);
                    Set(input, "<FireHeld>k__BackingField", true);
                    animator.Rebind();
                    animator.Update(0f);
                    using (var handler = new HumanPoseHandler(animator.avatar, actor.transform))
                    {
                        foreach (var mode in new[] { FireMode.Single, FireMode.Burst, FireMode.Auto })
                        {
                            SetMovement(movement, PlayerMovementAnimation.Idle);
                            animator.Play(animation.MovementStateName(PlayerMovementAnimation.Idle), 0, 0.3f);
                            animator.SetLayerWeight(1, 0f);
                            animator.Update(0f);
                            var basis = new HumanPose();
                            handler.GetHumanPose(ref basis);
                            rig.StepPose(1f);
                            animation.PlayShot(mode);
                            rig.ReleaseShotPose();
                            bool armsOnly = animation.Profile != null && animation.Profile.armsOnlyFire;
                            check(
                                animation.IsStandingFire != armsOnly && Mathf.Abs(animator.GetLayerWeight(1) - 1f) < 0.001f,
                                source.slug + "/" + mode + " Configured firing ownership on press"
                            );
                            check(Mathf.Abs(rig.RightHandIKWeight - 0.1f) < 0.001f, source.slug + "/" + mode + " Recoil released on press");
                            animator.Update(0f);
                            var info = animator.GetCurrentAnimatorStateInfo(0);
                            check(
                                armsOnly ? info.IsName(animation.MovementStateName(PlayerMovementAnimation.Idle)) : info.IsName(PlayerAnimation.StandingFireState) && !animator.IsInTransition(0) && Mathf.Abs(info.normalizedTime - 0.1f) < 0.001f,
                                source.slug + "/" + mode + " Firing keeps configured base pose without advancing time"
                            );
                            var firing = new HumanPose();
                            handler.GetHumanPose(ref firing);
                            float torsoMotion = 0f;
                            for (int muscle = 0; muscle < HumanTrait.MuscleCount; muscle++)
                            {
                                string name = HumanTrait.MuscleName[muscle];
                                float change = Mathf.Abs(firing.muscles[muscle] - basis.muscles[muscle]);
                                if (name.StartsWith("Spine") || name.StartsWith("Chest"))
                                {
                                    torsoMotion = Mathf.Max(torsoMotion, change);
                                }
                            }

                            check(
                                armsOnly ? torsoMotion < 0.003f : torsoMotion > 0.015f,
                                source.slug + "/" + mode + " Configured torso ownership: " + torsoMotion
                            );
                            var rootPosition = actor.transform.position;
                            var rootRotation = actor.transform.rotation;
                            Set(combat, "currentFireMode", mode);
                            int rounds = combat.CurrentAmmo;
                            int shots = combat.ShotsFired;
                            var routine = (IEnumerator)typeof(PlayerCombat).GetMethod("FireHitscanRoutine", Hidden).Invoke(combat, new object[] { mode == FireMode.Single ? 1 : 3, 0.2f });
                            bool waiting = routine.MoveNext();
                            check(
                                combat.CurrentAmmo == rounds - 1 && combat.ShotsFired == shots + 1,
                                source.slug + "/" + mode + " First round spent before any yield"
                            );
                            check(
                                mode == FireMode.Single ? !waiting && !combat.IsShooting : waiting && combat.IsShooting,
                                source.slug + "/" + mode + " Only subsequent rounds wait"
                            );
                            if (waiting)
                            {
                                routine.MoveNext();
                                check(combat.ShotsFired == shots + 1, source.slug + "/" + mode + " No second round without interval");
                            }

                            float cooldown = Get<float>(combat, "nextFireTime");
                            combat.CancelActions();
                            check(
                                Get<float>(combat, "nextFireTime") == cooldown,
                                source.slug + "/" + mode + " Release does not add a firing delay"
                            );
                            SetMovement(movement, PlayerMovementAnimation.Jump);
                            animation.PlayShot(mode);
                            rig.ReleaseShotPose();
                            check(
                                Mathf.Abs(animator.GetLayerWeight(1) - 0.5f) < 0.001f,
                                source.slug + "/" + mode + " Airborne blend retained"
                            );
                            check(
                                actor.transform.position == rootPosition && Quaternion.Angle(actor.transform.rotation, rootRotation) < 0.001f,
                                source.slug + "/" + mode + " Root remains stationary"
                            );
                        }
                    }

                    foreach (string blocked in new[] { "reload", "dead", "empty", "released" })
                    {
                        var ammo = Get<WeaponAmmo>(combat, "ammo");
                        ammo.Reset(30, 150);
                        health.ResetHealth();
                        Set(combat, "currentFireMode", FireMode.Auto);
                        Set(combat, "<IsReloading>k__BackingField", blocked == "reload");
                        Set(input, "<FireHeld>k__BackingField", blocked != "released");
                        if (blocked == "empty")
                        {
                            while (ammo.SpendRound())
                            {
                            }
                        }

                        if (blocked == "dead")
                        {
                            Set(health, "currentHealth", 0f);
                        }

                        int shots = combat.ShotsFired;
                        var routine = (IEnumerator)typeof(PlayerCombat).GetMethod("FireHitscanRoutine", Hidden).Invoke(combat, new object[] { 3, 0.2f });
                        routine.MoveNext();
                        check(combat.ShotsFired == shots, source.slug + " Still blocks " + blocked);
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(actor);
                }
            }

            return checks + " immediate-fire checks passed: all 11 Humanoids / three modes; real Animator and ammunition routine, no Play Mode.";
        }
        finally
        {
            UnityEngine.Random.state = randomState;
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    public static string ValidateStandingFireMotion()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required.");
        var scene = EditorSceneManager.NewPreviewScene();
        var report = new StringBuilder();
        int checks = 0;
        Action<bool, string> check = (valid, message) =>
        {
            if (!valid) throw new InvalidOperationException("Standing fire: " + message);
            checks++;
        };
        try
        {
            var cameraObject = new GameObject("Standing fire probe camera", typeof(Camera));
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            var camera = cameraObject.GetComponent<Camera>();
            camera.transform.position = new Vector3(0, 1.4f, -3);
            var shared = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animations/PlayerGameplay.controller");
            AnimatorState shotState = null;
            foreach (var child in shared.layers[0].stateMachine.states)
            {
                if (child.state.name == PlayerAnimation.StandingFireState)
                {
                    shotState = child.state;
                }
            }

            check(
                shotState != null && AssetDatabase.GetAssetPath(shotState.motion) == "Assets/SciFiWarriorPBRHPPolyart/Animations/Shoot_AutoShot_AR.fbx",
                "Base uses the original read-only FBX clip"
            );
            check(
                shared.layers[0].avatarMask == null && !shared.layers[0].iKPass && shared.layers[1].iKPass,
                "Full body with original upper-layer IK routing"
            );
            var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("t:BeachCharacterCatalog")[0]));
            foreach (var entry in catalog.characters)
            {
                if (!entry.Available) continue;
                var profile = entry.playerPrefab.GetComponent<PlayerAnimation>().Profile;
                if (profile != null && profile.armsOnlyFire) continue;
                var actor = (GameObject)PrefabUtility.InstantiatePrefab(entry.playerPrefab, scene);
                try
                {
                    var animator = actor.GetComponent<Animator>();
                    var animation = actor.GetComponent<PlayerAnimation>();
                    var combat = actor.GetComponent<PlayerCombat>();
                    var rig = actor.GetComponent<PlayerWeaponPose>();
                    var movement = actor.GetComponent<PlayerController>();
                    var health = actor.GetComponent<Health>();
                    health.ResetHealth();
                    Call(combat, "Awake");
                    Call(movement, "Awake");
                    Call(animation, "Awake");
                    Set(combat, "aimCamera", camera);
                    Set(combat, "hitMask", (LayerMask)0);
                    SetMovement(movement, PlayerMovementAnimation.Idle);
                    Action<int> step = frames =>
                    {
                        for (int frame = 0; frame < frames; frame++)
                        {
                            animation.StepLayerWeights(0.02f);
                            rig?.StepPose(0.02f);
                            animator.Update(0.02f);
                        }
                    };
                    Vector3 position = actor.transform.position;
                    Quaternion rotation = actor.transform.rotation;
                    using (var handler = new HumanPoseHandler(animator.avatar, actor.transform))
                    {
                        foreach (var mode in new[] { FireMode.Single, FireMode.Burst, FireMode.Auto })
                        {
                            string label = entry.id + "/" + mode;
                            animation.ResetForRun();
                            animation.PlayMovement(PlayerMovementAnimation.Idle);
                            step(30);
                            string idle = animation.MovementStateName(PlayerMovementAnimation.Idle);
                            check(
                                animator.GetLayerWeight(1) == 1f && animator.GetCurrentAnimatorStateInfo(1).IsName("Idle_Shoot_Ar") && (rig == null || rig.RightHandIKWeight == 1f && rig.LeftHandIKWeight == 1f),
                                label + " Original idle holding restored"
                            );
                            if (rig != null)
                            {
                                check(
                                    Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.LeftHand).position, rig.LeftHandGrip.position) < 0.03f && Vector3.Dot(rig.LeftHandGrip.parent.forward, actor.transform.forward) > 0.7f,
                                    label + " Idle gun stays in hands and faces forward"
                                );
                            }

                            if (animation.Profile != null)
                            {
                                check(
                                    animator.GetCurrentAnimatorClipInfo(0)[0].clip == animation.Profile.idle,
                                    label + " Configured character idle"
                                );
                            }

                            animation.PlayShot(mode);
                            rig?.ReleaseShotPose();
                            animator.Update(0f);
                            check(
                                animation.IsStandingFire && animation.IsWeaponFiring && animator.GetLayerWeight(1) == 1f && animator.GetCurrentAnimatorStateInfo(0).IsName(PlayerAnimation.StandingFireState),
                                label + " Full body on first firing frame"
                            );
                            Motion expectedShot = shotState.motion;
                            var configured = animator.runtimeAnimatorController as AnimatorController;
                            if (configured != null)
                            {
                                foreach (var child in configured.layers[0].stateMachine.states)
                                {
                                    if (child.state.name == PlayerAnimation.StandingFireState)
                                    {
                                        expectedShot = child.state.motion;
                                    }
                                }
                            }

                            check(
                                animator.GetCurrentAnimatorClipInfo(0)[0].clip == expectedShot,
                                label + " Configured full-body firing clip"
                            );
                            float gripError = 0f;
                            for (int frame = 0; frame < 16; frame++)
                            {
                                float time = 0.1f + frame / 16f;
                                if (rig != null)
                                {
                                    rig.enabled = false;
                                }

                                animator.Play(PlayerAnimation.StandingFireState, 0, time);
                                animator.Play(PlayerAnimation.StandingFireState, 1, time);
                                animator.Update(0f);
                                var raw = new HumanPose();
                                handler.GetHumanPose(ref raw);
                                if (rig != null)
                                {
                                    rig.enabled = true;
                                    rig.StepPose(1f);
                                }

                                animator.Play(PlayerAnimation.StandingFireState, 0, time);
                                animator.Play(PlayerAnimation.StandingFireState, 1, time);
                                animator.Update(0f);
                                var actual = new HumanPose();
                                handler.GetHumanPose(ref actual);
                                for (int muscle = 0; muscle < HumanTrait.MuscleCount; muscle++)
                                {
                                    string name = HumanTrait.MuscleName[muscle];
                                    if (name.StartsWith("Spine") || name.StartsWith("Chest") || name.StartsWith("Head") || name.StartsWith("Neck") || name.Contains("Leg") || name.Contains("Foot") || name.Contains("Toes"))
                                    {
                                        check(
                                            Mathf.Abs(raw.muscles[muscle] - actual.muscles[muscle]) < 0.003f,
                                            label + " Full clip owns " + name
                                        );
                                    }
                                }

                                if (rig != null)
                                {
                                    gripError = Mathf.Max(
                                        gripError,
                                        Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.LeftHand).position, rig.LeftHandGrip.position)
                                    );
                                }
                            }

                            check(gripError < 0.03f, label + " Left hand stays on grip " + gripError);
                            float before = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                            for (int frame = 0; frame < 20; frame++)
                            {
                                animation.PlayMovement(PlayerMovementAnimation.Idle);
                                step(1);
                            }

                            var advanced = animator.GetCurrentAnimatorStateInfo(0);
                            check(
                                advanced.normalizedTime > before + 0.3f / Mathf.Max(0.01f, advanced.length),
                                label + " Idle request does not restart firing each frame"
                            );
                            foreach (var state in new[] {
                                PlayerMovementAnimation.Walk,
                                PlayerMovementAnimation.Run,
                                PlayerMovementAnimation.Crouch,
                                PlayerMovementAnimation.Jump,
                                PlayerMovementAnimation.Fall
                            })
                            {
                                SetMovement(movement, state);
                                Set(movement, "isDucking", state == PlayerMovementAnimation.Crouch);
                                Set(
                                    movement,
                                    "planarVelocity",
                                    state == PlayerMovementAnimation.Walk || state == PlayerMovementAnimation.Run ? Vector3.forward : Vector3.zero
                                );
                                animation.PlayMovement(state);
                                step(30);
                                check(
                                    !animation.IsStandingFire && animator.GetCurrentAnimatorStateInfo(0).IsName(animation.MovementStateName(state)),
                                    label + " Exit to " + state
                                );
                                check(
                                    Mathf.Abs(animator.GetLayerWeight(1) - (movement.IsAirborne ? 0.5f : 1f)) < 0.001f,
                                    label + "/" + state + " Moving shooting layer"
                                );
                                SetMovement(movement, PlayerMovementAnimation.Idle);
                                Set(movement, "isDucking", false);
                                Set(movement, "planarVelocity", Vector3.zero);
                                animation.PlayMovement(PlayerMovementAnimation.Idle);
                                step(1);
                                check(
                                    animation.IsStandingFire && animator.GetLayerWeight(1) == 1f,
                                    label + " Return from " + state + " to full-body shooting"
                                );
                            }

                            animation.StopLayer(1);
                            animation.PlayMovement(PlayerMovementAnimation.Idle);
                            step(30);
                            check(
                                !animation.IsWeaponFiring && !animation.IsStandingFire && animator.GetLayerWeight(1) == 1f && (rig == null || rig.RightHandIKWeight == 1f) && animator.GetCurrentAnimatorStateInfo(0).IsName(idle) && animator.GetCurrentAnimatorStateInfo(1).IsName("Idle_Shoot_Ar"),
                                label + " Release restores original idle holding"
                            );
                            animation.PlayShot(mode);
                            Set(combat, "<IsReloading>k__BackingField", true);
                            animation.PlayForce("Reload", 1);
                            animation.PlayMovement(PlayerMovementAnimation.Idle);
                            step(30);
                            check(
                                !animation.IsStandingFire && !animation.IsWeaponFiring && animator.GetCurrentAnimatorStateInfo(1).IsName("Reload") && animator.GetLayerWeight(1) == 1f && animator.GetCurrentAnimatorStateInfo(0).IsName(idle),
                                label + " Reload interrupts full body"
                            );
                            Set(combat, "<IsReloading>k__BackingField", false);
                            animation.StopLayer(1);
                            step(30);
                            check(
                                animator.GetLayerWeight(1) == 1f && animator.GetCurrentAnimatorStateInfo(1).IsName("Idle_Shoot_Ar"),
                                label + " Reload finish restores original holding"
                            );
                            animation.PlayShot(mode);
                            health.TakeDamage(health.MaxHealth);
                            animation.PlayForce("Die", 0);
                            step(30);
                            check(
                                !animation.IsStandingFire && !animation.IsWeaponFiring && animator.GetCurrentAnimatorStateInfo(0).IsName("Die"),
                                label + " Death interrupts shooting"
                            );
                            health.ResetHealth();
                            animation.ResetForRun();
                            step(30);
                            check(
                                !animation.IsStandingFire && animator.GetLayerWeight(1) == 1f && animator.GetCurrentAnimatorStateInfo(1).IsName("Idle_Shoot_Ar"),
                                label + " Reset clears shooting and restores holding"
                            );
                            foreach (float side in new[] { -1f, 1f })
                            {
                                foreach (bool firing in new[] { false, true })
                                {
                                    foreach (bool running in new[] { false, true })
                                    {
                                        Set(movement, "planarVelocity", actor.transform.right * side * (running ? 5f : 2f));
                                        if (firing)
                                        {
                                            animation.PlayShot(mode);
                                            rig?.ReleaseShotPose();
                                        }
                                        else
                                        {
                                            animation.StopLayer(1);
                                        }

                                        if (running)
                                        {
                                            animation.PlayMovement(PlayerMovementAnimation.Run);
                                        }
                                        else
                                        {
                                            animation.PlayLocomotion(new Vector2(side, 0f));
                                        }

                                        step(30);
                                        check(
                                            !animation.IsStandingFire && animator.GetLayerWeight(1) == 1f,
                                            label + " Side movement uses original weapon layer"
                                        );
                                        if (rig != null)
                                        {
                                            check(
                                                Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.LeftHand).position, rig.LeftHandGrip.position) < 0.03f && Vector3.Dot(rig.LeftHandGrip.parent.forward, actor.transform.forward) > 0.7f,
                                                label + " Side=" + side + ", run=" + running + ", fire=" + firing + " gun stays in hands and in front"
                                            );
                                        }
                                    }
                                }
                            }

                            animation.StopLayer(1);
                            Set(movement, "planarVelocity", Vector3.zero);
                            animation.PlayMovement(PlayerMovementAnimation.Idle);
                            step(30);
                            check(
                                actor.transform.position == position && Quaternion.Angle(actor.transform.rotation, rotation) < 0.001f,
                                label + " Animation does not move physics root"
                            );
                            report.AppendLine(label + ": configured full-body clip; idle=" + (animation.Profile != null ? animation.Profile.idle.name : "Idle_Guard_AR") + "; grip=" + gripError.ToString("F5") + " m");
                        }
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(actor);
                }
            }

            return checks + " retained full-body/idle holding/side running/IK/state transition checks passed; three modes; real Animator in Edit Mode.\n" + report + "\n" + ValidateArmsOnly();
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    public static string ValidateArmsOnly()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        var scene = EditorSceneManager.NewPreviewScene();
        var report = new StringBuilder();
        int checks = 0;
        Action<bool, string> check = (valid, label) =>
        {
            if (!valid) throw new InvalidOperationException("Arms-only fire: " + label);
            checks++;
        };
        try
        {
            foreach (var source in BeachEditorAssets.CharacterSources)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BeachEditorAssets.CharacterFolder + "User_" + source.slug + "_Player.prefab");
                var profile = prefab.GetComponent<PlayerAnimation>().Profile;
                if (profile == null || !profile.armsOnlyFire) continue;
                var actor = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                try
                {
                    var a = actor.GetComponent<Animator>();
                    var animation = actor.GetComponent<PlayerAnimation>();
                    var combat = actor.GetComponent<PlayerCombat>();
                    var movement = actor.GetComponent<PlayerController>();
                    var rig = actor.GetComponent<PlayerWeaponPose>();
                    actor.GetComponent<Health>().ResetHealth();
                    Call(combat, "Awake");
                    Call(movement, "Awake");
                    Call(animation, "Awake");
                    check(animation.Profile.armsOnlyFire, source.slug + " uses arms-only fire");
                    var native = AssetDatabase.LoadAssetAtPath<PlayerAnimationProfile>("Assets/Gameplay/UserCharacters/AnimationProfiles/" + source.slug + ".asset");
                    check(
                        animation.Profile.idle == native.idle && animation.Profile.walk.humanMotion && animation.Profile.run.humanMotion,
                        source.slug + " uses character Idle and compatible body locomotion"
                    );
                    if (source.slug == "arisa" || source.slug == "souta" || source.slug == "yong")
                    {
                        check(
                            animation.Profile.walk == native.walk && animation.Profile.run == native.run,
                            source.slug + " retains own walking/running"
                        );
                    }

                    a.SetFloat("MoveX", 0);
                    a.SetFloat("MoveZ", 1);
                    using (var handler = new HumanPoseHandler(a.avatar, actor.transform))
                    {
                        foreach (var state in new[] {
                            PlayerMovementAnimation.Idle,
                            PlayerMovementAnimation.Walk,
                            PlayerMovementAnimation.Run,
                            PlayerMovementAnimation.Jump,
                            PlayerMovementAnimation.Fall,
                            PlayerMovementAnimation.Crouch
                        })
                        {
                            foreach (var mode in new[] { FireMode.Single, FireMode.Burst, FireMode.Auto })
                            {
                                animation.ResetForRun();
                                SetMovement(movement, state);
                                animation.PlayMovement(state, true);
                                a.SetFloat("MoveX", 0);
                                a.SetFloat("MoveZ", 1);
                                string bodyState = animation.MovementStateName(state);
                                string shot = mode == FireMode.Single ? "Shoot_SingleShot_AR" : mode == FireMode.Burst ? "Shoot_BurstShot_AR" : "Shoot_Autoshot_AR";
                                float worst = 0;
                                float grip = 0;
                                for (int sample = 0; sample < 8; sample++)
                                {
                                    float time = sample / 8f;
                                    rig.enabled = false;
                                    a.SetLayerWeight(1, 0);
                                    a.Play(bodyState, 0, time);
                                    a.Update(0);
                                    var basis = new HumanPose();
                                    handler.GetHumanPose(ref basis);
                                    var hips = a.GetBoneTransform(HumanBodyBones.Hips);
                                    Vector3 hipsPosition = actor.transform.InverseTransformPoint(hips.position);
                                    Quaternion hipsRotation = Quaternion.Inverse(actor.transform.rotation) * hips.rotation;
                                    rig.enabled = true;
                                    animation.PlayShot(mode);
                                    rig.ReleaseShotPose();
                                    animation.StepLayerWeights(1);
                                    rig.StepPose(1);
                                    a.Play(bodyState, 0, time);
                                    a.Play(shot, 1, time);
                                    a.Update(0);
                                    check(
                                        !animation.IsStandingFire && a.GetCurrentAnimatorStateInfo(0).IsName(bodyState),
                                        source.slug + "/" + state + " body state survives firing"
                                    );
                                    var firing = new HumanPose();
                                    handler.GetHumanPose(ref firing);
                                    for (int i = 0; i < HumanTrait.MuscleCount; i++)
                                    {
                                        string muscle = HumanTrait.MuscleName[i];
                                        if (muscle.StartsWith("Spine") || muscle.StartsWith("Chest") || muscle.StartsWith("UpperChest") || muscle.StartsWith("Neck") || muscle.StartsWith("Head") || muscle.Contains("Leg") || muscle.Contains("Foot") || muscle.Contains("Toes"))
                                        {
                                            float error = Mathf.Abs(basis.muscles[i] - firing.muscles[i]);
                                            worst = Mathf.Max(worst, error);
                                            check(
                                                error < 0.003f,
                                                source.slug + "/" + state + "/" + mode + " protected " + muscle + " changed by " + error
                                            );
                                        }
                                    }

                                    float hipOffset = Vector3.Distance(hipsPosition, actor.transform.InverseTransformPoint(hips.position));
                                    float hipAngle = Quaternion.Angle(hipsRotation, Quaternion.Inverse(actor.transform.rotation) * hips.rotation);
                                    check(
                                        hipOffset < 0.003f && hipAngle < 0.1f,
                                        source.slug + "/" + state + " hips offset=" + hipOffset + ", angle=" + hipAngle
                                    );
                                    grip = Mathf.Max(
                                        grip,
                                        Vector3.Distance(a.GetBoneTransform(HumanBodyBones.LeftHand).position, rig.LeftHandGrip.position)
                                    );
                                }

                                check(grip < (movement.IsAirborne ? 0.08f : 0.03f), source.slug + "/" + state + " grip=" + grip);
                                animation.StopLayer(1);
                                animation.PlayMovement(state);
                                for (int frame = 0; frame < 30; frame++)
                                {
                                    animation.StepLayerWeights(0.02f);
                                    rig.StepPose(0.02f);
                                    a.Update(0.02f);
                                }

                                check(
                                    !animation.IsStandingFire && !animation.IsWeaponFiring && a.GetCurrentAnimatorStateInfo(0).IsName(bodyState),
                                    source.slug + "/" + state + " firing release preserves body state"
                                );
                                report.AppendLine(source.slug + "/" + state + "/" + mode + ": body muscle delta=" + worst.ToString("F6") + "; grip=" + grip.ToString("F5"));
                            }
                        }
                    }

                    animation.PlayShot(FireMode.Auto);
                    Set(combat, "<IsReloading>k__BackingField", true);
                    animation.PlayForce("Reload", 1);
                    check(!animation.IsWeaponFiring, source.slug + " reload interrupts shot");
                    Set(combat, "<IsReloading>k__BackingField", false);
                    check(
                        animation.PlayGetHit() && animation.IsGettingHit && !animation.IsWeaponFiring,
                        source.slug + " hit interrupts shot"
                    );
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(actor);
                }
            }

            return checks + " arms-only shooting/body/head/locomotion/IK checks passed; real Animator in Edit Mode.\n" + report;
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    private static void Set(object target, string field, object value) => target.GetType().GetField(field, Hidden).SetValue(target, value);

    private static void SetMovement(PlayerController movement, PlayerMovementAnimation state)
    {
        var kind = typeof(PlayerController).GetNestedType("MovementState", BindingFlags.NonPublic);
        typeof(PlayerController).GetField("movementState", Hidden).SetValue(
            movement,
            Enum.Parse(
                kind,
                state == PlayerMovementAnimation.Jump ? "Jumping" : state == PlayerMovementAnimation.Fall ? "Falling" : "Grounded"
            )
        );
    }

    private static void Call(object target, string name) => target.GetType().GetMethod(name, Hidden).Invoke(target, null);

    private static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, Hidden).GetValue(target);

    private static float Motion(Vector3[] points)
    {
        float distance = 0f;
        for (int i = 0; i < points.Length; i++)
        {
            for (int j = i + 1; j < points.Length; j++)
            {
                distance = Mathf.Max(distance, Vector3.Distance(points[i], points[j]));
            }
        }

        return distance;
    }
}
