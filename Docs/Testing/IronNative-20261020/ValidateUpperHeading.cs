using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

public static class ValidateUpperHeading
{
    private static readonly List<string> log = new List<string>();

    private static void Check(bool ok, string name)
    {
        if (!ok) throw new InvalidOperationException(name);
        log.Add("PASS " + name);
    }

    private static void Call(object o, string name) => o.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(o, null);

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        log.Clear();
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/Adventure/Polyart_Player.prefab");
            var actor = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var reference = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var a = actor.GetComponent<Animator>();
            var b = reference.GetComponent<Animator>();
            var animation = actor.GetComponent<PlayerAnimation>();
            actor.GetComponent<Health>().ResetHealth();
            Call(actor.GetComponent<PlayerCombat>(), "Awake");
            Call(animation, "Awake");
            a.SetBool("GraphEnabled", false);
            var right = actor.GetComponentsInChildren<Transform>().Single(t => t.name == "ArmPosition_Right");
            var left = actor.GetComponentsInChildren<Transform>().Single(t => t.name == "ArmPosition_Left");
            var muzzle = right.Find("NativeFirePoint");
            var referenceMuzzle = reference.GetComponentsInChildren<Transform>().Single(t => t.name == "NativeFirePoint");
            a.cullingMode = b.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            a.applyRootMotion = b.applyRootMotion = false;
            var legs = new[] {
                HumanBodyBones.Hips,
                HumanBodyBones.LeftUpperLeg,
                HumanBodyBones.RightUpperLeg,
                HumanBodyBones.LeftLowerLeg,
                HumanBodyBones.RightLowerLeg,
                HumanBodyBones.LeftFoot,
                HumanBodyBones.RightFoot
            };
            var upper = new[] {
                HumanBodyBones.Spine,
                HumanBodyBones.Chest,
                HumanBodyBones.Head,
                HumanBodyBones.LeftUpperArm,
                HumanBodyBones.RightUpperArm,
                HumanBodyBones.LeftHand,
                HumanBodyBones.RightHand
            };
            foreach (float yaw in new[] { 0f, 90f, -165f })
            {
                foreach (float time in new[] { 0.01f, 0.15f, 0.173f, 0.3f, 0.5f, 0.5139f, 0.7f, 0.8123f, 0.9f, 0.99f })
                {
                    actor.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0, yaw, 0));
                    reference.transform.SetPositionAndRotation(Vector3.zero, actor.transform.rotation);
                    a.Rebind();
                    b.Rebind();
                    a.Update(0);
                    b.Update(0);
                    a.Play("Idle_Guard_AR", 0, time);
                    a.Play(PlayerAnimation.NativeIdleFireState, 1, time);
                    a.SetLayerWeight(1, 1);
                    a.Update(0.001f);
                    b.Play("WalkFront_Shoot_AR", 0, time);
                    b.Play(PlayerAnimation.NativeIdleFireState, 1, time);
                    b.SetLayerWeight(1, 1);
                    b.Update(0.001f);
                    float before = Vector3.Angle(muzzle.forward, referenceMuzzle.forward);
                    var legRotations = legs.Select(bone => a.GetBoneTransform(bone).rotation).ToArray();
                    var legPositions = legs.Select(bone => a.GetBoneTransform(bone).position).ToArray();
                    animation.AlignNativeIdleUpperBody(right, left);
                    float after = Vector3.Angle(muzzle.forward, referenceMuzzle.forward);
                    Check(
                        before > 30f && after < 0.15f,
                        "Gun matches actual walking upper: yaw=" + yaw + " time=" + time + " before=" + before.ToString("F3") + " after=" + after.ToString("F3")
                    );
                    for (int i = 0; i < legs.Length; i++)
                    {
                        Check(
                            Quaternion.Angle(legRotations[i], a.GetBoneTransform(legs[i]).rotation) < 0.02f && Vector3.Distance(legPositions[i], a.GetBoneTransform(legs[i]).position) < 0.0001f,
                            "Idle lower body preserved: " + yaw + "/" + time + "/" + legs[i]
                        );
                    }

                    Vector3 pivot = a.GetBoneTransform(HumanBodyBones.Hips).position;
                    Vector3 referencePivot = b.GetBoneTransform(HumanBodyBones.Hips).position;
                    foreach (var bone in upper)
                    {
                        float angle = Quaternion.Angle(a.GetBoneTransform(bone).rotation, b.GetBoneTransform(bone).rotation);
                        float distance = Vector3.Distance(a.GetBoneTransform(bone).position - pivot, b.GetBoneTransform(bone).position - referencePivot);
                        Check(
                            angle < 0.15f && distance < 0.003f,
                            "Upper matches walking: " + yaw + "/" + time + "/" + bone + " angle=" + angle.ToString("F3") + " distance=" + distance.ToString("F5")
                        );
                    }
                }
            }

            actor.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            reference.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            a.Rebind();
            b.Rebind();
            a.Update(0);
            b.Update(0);
            a.Play("Idle_Guard_AR", 0, 0);
            a.Play(PlayerAnimation.NativeIdleFireState, 1, 0);
            a.SetLayerWeight(1, 1);
            b.Play("WalkFront_Shoot_AR", 0, 0);
            b.Play(PlayerAnimation.NativeIdleFireState, 1, 0);
            b.SetLayerWeight(1, 1);
            for (int frame = 0; frame < 240; frame++)
            {
                a.Update(1f / 60);
                b.Update(1f / 60);
                animation.AlignNativeIdleUpperBody(right, left);
                if (frame % 15 != 0) continue;
                Vector3 pivot = a.GetBoneTransform(HumanBodyBones.Hips).position;
                Vector3 referencePivot = b.GetBoneTransform(HumanBodyBones.Hips).position;
                foreach (var bone in upper)
                {
                    Check(
                        Quaternion.Angle(a.GetBoneTransform(bone).rotation, b.GetBoneTransform(bone).rotation) < 0.15f && Vector3.Distance(a.GetBoneTransform(bone).position - pivot, b.GetBoneTransform(bone).position - referencePivot) < 0.003f,
                        "Continuous shooting upper does not drift: " + frame + "/" + bone
                    );
                }
            }

            a.Rebind();
            b.Rebind();
            a.Update(0);
            b.Update(0);
            a.Play("Idle_Guard_AR", 0, 0.3f);
            a.Play(PlayerAnimation.NativeIdleFireState, 1, 0.3f);
            a.SetLayerWeight(1, 1);
            a.Update(0.001f);
            b.Play("WalkFront_Shoot_AR", 0, 0.3f);
            b.Play(PlayerAnimation.NativeIdleFireState, 1, 0.3f);
            b.SetLayerWeight(1, 1);
            b.Update(0.001f);
            Capture(actor, "Heading-Before.png");
            animation.AlignNativeIdleUpperBody(right, left);
            Capture(actor, "Heading-After.png");
            actor.SetActive(false);
            Capture(reference, "Heading-WalkingReference.png");
            actor.SetActive(true);
            var aim = new GameObject("Pitch camera").AddComponent<Camera>();
            aim.enabled = false;
            var combat = actor.GetComponent<PlayerCombat>();
            var referenceCombat = reference.GetComponent<PlayerCombat>();
            reference.GetComponent<Health>().ResetHealth();
            Call(referenceCombat, "Awake");
            Call(reference.GetComponent<PlayerAnimation>(), "Awake");
            b.SetBool("GraphEnabled", false);
            var hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            foreach (float pitch in new[] { -45f, 0f, 55f })
            {
                a.Play("Idle_Guard_AR", 0, 0.3f);
                a.Play(PlayerAnimation.NativeIdleFireState, 1, 0.3f);
                a.SetLayerWeight(1, 1);
                a.Update(0.001f);
                b.Play("WalkFront_Shoot_AR", 0, 0.3f);
                b.Play(PlayerAnimation.NativeIdleFireState, 1, 0.3f);
                b.SetLayerWeight(1, 1);
                b.Update(0.001f);
                aim.transform.rotation = Quaternion.Euler(pitch, 0, 0);
                foreach (var owner in new[] { combat, referenceCombat })
                {
                    typeof(PlayerCombat).GetField("aimCamera", hidden).SetValue(owner, aim);
                    typeof(PlayerCombat).GetField("spineBendWeight", hidden).SetValue(owner, 1f);
                    typeof(PlayerCombat).GetField("<IsShooting>k__BackingField", hidden).SetValue(owner, true);
                    Call(owner, "HandleSpineBending");
                }

                Check(
                    Vector3.Angle(muzzle.forward, referenceMuzzle.forward) < 0.15f,
                    "Combat aim keeps corrected gun aligned at pitch " + pitch
                );
                foreach (var bone in upper)
                {
                    Check(
                        Quaternion.Angle(a.GetBoneTransform(bone).rotation, b.GetBoneTransform(bone).rotation) < 0.15f,
                        "Combat keeps native upper aligned at pitch " + pitch + ": " + bone
                    );
                }
            }

            foreach (var state in new[] { "Shoot_Autoshot_AR", "Reload", "Empty" })
            {
                a.Play("WalkFront_Shoot_AR", 0, 0.3f);
                a.Play(state, 1, 0.3f);
                a.SetLayerWeight(1, state == "Empty" ? 0 : 1);
                a.Update(0.001f);
                Vector3 point = muzzle.position;
                Quaternion rotation = muzzle.rotation;
                animation.AlignNativeIdleUpperBody(right, left);
                Check(
                    Vector3.Distance(point, muzzle.position) < 0.0001f && Quaternion.Angle(rotation, muzzle.rotation) < 0.02f,
                    "Other native state unchanged: " + state
                );
            }

            Check(
                !File.ReadAllBytes("Docs/Testing/IronNative-20261020/Heading-Before.png").SequenceEqual(File.ReadAllBytes("Docs/Testing/IronNative-20261020/Heading-After.png")),
                "Rendered before/after poses differ"
            );
            string report = log.Count + " native idle/walking heading checks passed.\n" + string.Join("\n", log);
            File.WriteAllText("Docs/Testing/IronNative-20261020/UpperHeadingValidation.txt", report);
            return report.Split('\n')[0];
        }
        catch (Exception e)
        {
            File.WriteAllText("Docs/Testing/IronNative-20261020/UpperHeadingFailure.txt", e + "\n" + string.Join("\n", log));
            throw;
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static void Capture(GameObject actor, string file)
    {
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

        var cam = new GameObject("Heading preview").AddComponent<Camera>();
        cam.cullingMask = 1 << 30;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.12f, 0.18f, 0.23f);
        cam.orthographic = true;
        cam.orthographicSize = 1.2f;
        cam.transform.position = new Vector3(-1.4f, 1.9f, -3f);
        cam.transform.LookAt(new Vector3(0, 1.1f, 0.15f));
        var light = new GameObject("Heading light").AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.5f;
        light.transform.rotation = Quaternion.Euler(40, -20, 0);
        light.cullingMask = 1 << 30;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = Color.gray;
        var rt = new RenderTexture(900, 900, 24);
        var pic = new Texture2D(900, 900, TextureFormat.RGB24, false);
        var previous = RenderTexture.active;
        try
        {
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            pic.ReadPixels(new Rect(0, 0, 900, 900), 0, 0);
            pic.Apply();
            File.WriteAllBytes("Docs/Testing/IronNative-20261020/" + file, pic.EncodeToPNG());
        }
        finally
        {
            cam.targetTexture = null;
            RenderTexture.active = previous;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(pic);
            UnityEngine.Object.DestroyImmediate(cam.gameObject);
            UnityEngine.Object.DestroyImmediate(light.gameObject);
        }
    }
}
