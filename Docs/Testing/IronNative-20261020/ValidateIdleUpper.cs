using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;

public static class ValidateIdleUpper
{
    private static readonly List<string> log = new List<string>();

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
        log.Add("PASS " + message);
    }

    private static void Call(object target, string method) => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        log.Clear();
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        AnimatorOverrideController expectedController = null;
        try
        {
            SceneManager.SetActiveScene(scene);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/Adventure/Polyart_Player.prefab");
            var actor = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var reference = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            actor.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            reference.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var a = actor.GetComponent<Animator>();
            var b = reference.GetComponent<Animator>();
            var controller = (AnimatorController)a.runtimeAnimatorController;
            var walk = controller.layers[0].stateMachine.states.Single(s => s.state.name == "WalkFront_Shoot_AR").state.motion;
            var state = controller.layers[1].stateMachine.states.Single(s => s.state.name == PlayerAnimation.NativeIdleFireState).state;
            Check(state.motion == walk, "Stationary upper state uses native walking-shoot clip");
            Check(
                controller.layers[1].avatarMask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm) && !controller.layers[1].avatarMask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg) && !controller.layers[1].avatarMask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.RightLeg),
                "Native mask applies arms while preserving lower-body animation"
            );
            expectedController = new AnimatorOverrideController(controller);
            expectedController["Shoot_Autoshot_AR"] = (AnimationClip)walk;
            b.runtimeAnimatorController = expectedController;
            a.applyRootMotion = b.applyRootMotion = false;
            a.cullingMode = b.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            a.Rebind();
            b.Rebind();
            a.Update(0);
            b.Update(0);
            var pairs = reference.GetComponentsInChildren<Transform>(true).Where(t => t != reference.transform).Select(t => new { expected = t, actual = actor.GetComponentsInChildren<Transform>(true).Single(x => x.name == t.name) }).ToArray();
            foreach (float time in new[] { 0f, 0.25f, 0.5f, 0.75f, 0.99f })
            {
                a.Play("Idle_Guard_AR", 0, time);
                a.Play(PlayerAnimation.NativeIdleFireState, 1, time);
                a.SetLayerWeight(1, 1);
                a.Update(0);
                b.Play("Idle_Guard_AR", 0, time);
                b.Play("Shoot_Autoshot_AR", 1, time);
                b.SetLayerWeight(1, 1);
                b.Update(0);
                foreach (var pair in pairs)
                {
                    Check(
                        Vector3.Distance(pair.expected.position, pair.actual.position) < 0.003f && Quaternion.Angle(pair.expected.rotation, pair.actual.rotation) < 0.15f,
                        "Walking upper/idle lower sample " + time + ": " + pair.actual.name
                    );
                }

                var legRotations = new[] {
                    HumanBodyBones.LeftUpperLeg,
                    HumanBodyBones.RightUpperLeg,
                    HumanBodyBones.LeftLowerLeg,
                    HumanBodyBones.RightLowerLeg,
                    HumanBodyBones.LeftFoot,
                    HumanBodyBones.RightFoot
                }.Select(bone => a.GetBoneTransform(bone).localRotation).ToArray();
                a.SetLayerWeight(1, 0);
                a.Update(0);
                var bones = new[] {
                    HumanBodyBones.LeftUpperLeg,
                    HumanBodyBones.RightUpperLeg,
                    HumanBodyBones.LeftLowerLeg,
                    HumanBodyBones.RightLowerLeg,
                    HumanBodyBones.LeftFoot,
                    HumanBodyBones.RightFoot
                };
                for (int i = 0; i < bones.Length; i++)
                {
                    Check(
                        Quaternion.Angle(legRotations[i], a.GetBoneTransform(bones[i]).localRotation) < 0.15f,
                        "Leg remains idle " + time + ": " + bones[i]
                    );
                }
            }

            var animation = actor.GetComponent<PlayerAnimation>();
            actor.GetComponent<Health>().ResetHealth();
            Call(actor.GetComponent<PlayerCombat>(), "Awake");
            Call(actor.GetComponent<PlayerController>(), "Awake");
            Call(animation, "Awake");
            foreach (FireMode mode in new[] { FireMode.Single, FireMode.Burst, FireMode.Auto })
            {
                animation.ResetForRun();
                animation.PlayMovement(PlayerMovementAnimation.Idle, true);
                animation.PlayShot(mode);
                animation.StepLayerWeights(0.3f);
                a.Update(0.3f);
                Check(
                    a.GetCurrentAnimatorStateInfo(1).IsName(PlayerAnimation.NativeIdleFireState) && animation.IsWeaponFiring,
                    "Idle " + mode + " uses walking upper and keeps firing status"
                );
                float before = a.GetCurrentAnimatorStateInfo(1).normalizedTime;
                animation.PlayMovement(PlayerMovementAnimation.Idle);
                a.Update(0.1f);
                Check(a.GetCurrentAnimatorStateInfo(1).normalizedTime > before, "Idle update does not restart " + mode + " animation");
                animation.PlayLocomotion(Vector2.right);
                a.Update(0.25f);
                string movingState = mode == FireMode.Single ? "Shoot_SingleShot_AR" : mode == FireMode.Burst ? "Shoot_BurstShot_AR" : "Shoot_Autoshot_AR";
                Check(
                    a.GetCurrentAnimatorStateInfo(1).IsName(movingState) && a.GetCurrentAnimatorStateInfo(0).IsName("WalkRight_Shoot_AR"),
                    "Starting to walk restores native moving " + mode
                );
                animation.PlayMovement(PlayerMovementAnimation.Idle);
                a.Update(0.25f);
                Check(
                    a.GetCurrentAnimatorStateInfo(1).IsName(PlayerAnimation.NativeIdleFireState) && a.GetCurrentAnimatorStateInfo(0).IsName("Idle_Guard_AR"),
                    "Stopping walk restores walking upper over idle lower: " + mode
                );
                animation.StopLayer(1);
                animation.StepLayerWeights(0.5f);
                a.Update(0.3f);
                Check(a.GetLayerWeight(1) < 0.001f, "Release " + mode + " returns to idle");
            }

            typeof(PlayerCombat).GetField("<IsReloading>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(actor.GetComponent<PlayerCombat>(), true);
            animation.PlayForce("Reload", 1, 0);
            animation.StepLayerWeights(0.3f);
            a.Update(0.25f);
            Check(a.GetCurrentAnimatorStateInfo(1).IsName("Reload"), "Native reload remains separate");
            typeof(PlayerCombat).GetField("<IsReloading>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(actor.GetComponent<PlayerCombat>(), false);
            animation.PlayForce("Die", 0, 0);
            animation.StepLayerWeights(0.3f);
            a.Update(0.25f);
            Check(a.GetCurrentAnimatorStateInfo(0).IsName("Die") && a.GetLayerWeight(1) < 0.001f, "Native death disables shooting upper");
            UnityEngine.Object.DestroyImmediate(reference);
            animation.ResetForRun();
            animation.PlayMovement(PlayerMovementAnimation.Idle, true);
            animation.PlayShot(FireMode.Auto);
            animation.StepLayerWeights(0.3f);
            a.Update(0.35f);
            animation.AlignNativeIdleUpperBody(
                actor.GetComponentsInChildren<Transform>().Single(t => t.name == "ArmPosition_Right"),
                actor.GetComponentsInChildren<Transform>().Single(t => t.name == "ArmPosition_Left")
            );
            Capture(actor);
            Check(
                actor.GetComponent<PlayerWeaponPose>() == null && actor.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r => r.name == "AssaultRifle").enabled,
                "Native skinned rifle retained without generic IK"
            );
            string report = log.Count + " stationary shooting checks passed.\n" + string.Join("\n", log);
            File.WriteAllText("Docs/Testing/IronNative-20261020/IdleUpperValidation.txt", report);
            return report.Split('\n')[0];
        }
        catch (Exception e)
        {
            File.WriteAllText("Docs/Testing/IronNative-20261020/IdleUpperFailure.txt", e + "\n" + string.Join("\n", log));
            throw;
        }
        finally
        {
            if (expectedController != null)
            {
                UnityEngine.Object.DestroyImmediate(expectedController);
            }

            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static void Capture(GameObject actor)
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = Color.gray;
        foreach (var t in actor.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.layer = 30;
        }

        foreach (var renderer in actor.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            renderer.updateWhenOffscreen = true;
            renderer.enabled = false;
            renderer.enabled = true;
        }

        var cam = new GameObject("Preview camera").AddComponent<Camera>();
        cam.cullingMask = 1 << 30;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.12f, 0.18f, 0.23f);
        cam.orthographic = true;
        cam.orthographicSize = 1.2f;
        cam.transform.position = new Vector3(2, 1.8f, 3);
        cam.transform.LookAt(new Vector3(0, 1.1f, 0.1f));
        var light = new GameObject("Preview light").AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.5f;
        light.transform.rotation = Quaternion.Euler(40, -20, 0);
        light.cullingMask = 1 << 30;
        var rt = new RenderTexture(1100, 900, 24);
        var pic = new Texture2D(1100, 900, TextureFormat.RGB24, false);
        var previous = RenderTexture.active;
        try
        {
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            pic.ReadPixels(new Rect(0, 0, 1100, 900), 0, 0);
            pic.Apply();
            File.WriteAllBytes("Docs/Testing/IronNative-20261020/Idle-Walking-Upper.png", pic.EncodeToPNG());
        }
        finally
        {
            cam.targetTexture = null;
            RenderTexture.active = previous;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(pic);
        }
    }
}
