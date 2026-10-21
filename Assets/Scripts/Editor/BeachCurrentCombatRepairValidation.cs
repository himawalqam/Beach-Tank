using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using DG.Tweening;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Disposable Edit Mode fixtures for the current repair; never starts Play Mode.
/// </summary>
public static class BeachCurrentCombatRepairValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
    private static int checks;
    private static float maxGripError;

    private static void Check(bool value, string label)
    {
        if (!value) throw new InvalidOperationException("Current combat repair: " + label);
        checks++;
    }

    private static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, Hidden).GetValue(target);

    private static void Set(object target, string name, object value) => target.GetType().GetField(name, Hidden).SetValue(target, value);

    private static void Call(object target, string name) => target.GetType().GetMethod(name, Hidden).Invoke(target, null);

    private static void KillPreview(Tween tween)
    {
        if (tween == null || !tween.active) return;
        // DOTween's public Kill is guarded by runtime initialization (false in Edit Mode).
        // Use the same core despawn/callback path without starting the Editor preview loop or Play Mode.
        typeof(DOTween).Assembly.GetType("DG.Tweening.Core.TweenManager").GetMethod("Despawn", Static | BindingFlags.Public).Invoke(null, new object[] { tween, true });
    }

    private sealed class Fixture : IDisposable
    {
        private readonly Scene original;
        private readonly Scene scene;
        public readonly Camera Camera;

        public Fixture()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit Mode only");
            original = SceneManager.GetActiveScene();
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            Camera = new GameObject("Repair preview camera", typeof(Camera)).GetComponent<Camera>();
            Camera.enabled = false;
            var light = new GameObject("Repair preview light", typeof(Light)).GetComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(30, 145, 0);
        }

        public void Dispose()
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    public static string FeedbackAndButtons()
    {
        checks = 0;
        using (var fixture = new Fixture())
        {
            var host = new GameObject("Shot fixture");
            var feedback = host.AddComponent<ShotFeedback>();
            Set(feedback, "effectMaterial", AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/HitscanFeedback.mat"));
            feedback.Initialize();
            var impact = host.transform.Find("ShotVisuals/ImpactFlash").GetComponent<Renderer>();
            var initialMeshes = host.GetComponentsInChildren<MeshFilter>().Select(m => m.sharedMesh.GetInstanceID()).ToArray();
            Vector3 hit = new Vector3(0, 0, 8);
            float now = Time.time;
            foreach (bool damaged in new[] { true, false })
            {
                feedback.ShowShot(host.transform, hit, true, damaged, Vector3.back);
                feedback.TickVisuals(now + 0.1f);
                Check(impact.enabled, "Enemy and WorldHit fallback visible " + damaged);
                Check(Vector3.Distance(impact.transform.position, hit + Vector3.back * 0.04f) < 0.001f, "Outside the hit surface");
                host.transform.position += Vector3.right;
                feedback.TickVisuals(now + 0.15f);
                Check(
                    Vector3.Distance(impact.transform.position, hit + Vector3.back * 0.04f) < 0.001f,
                    "Flash anchored while weapon moves"
                );
                feedback.TickVisuals(now + 1f);
                Check(!impact.enabled, "Flash expires");
            }

            for (int i = 0; i < 100; i++)
            {
                feedback.ShowShot(host.transform, hit, true, i % 2 == 0, Vector3.back);
                feedback.TickVisuals(Time.time + 0.12f);
            }

            Check(
                host.GetComponentsInChildren<Renderer>().Length == 5 && host.GetComponentsInChildren<MeshFilter>().Select(m => m.sharedMesh.GetInstanceID()).SequenceEqual(initialMeshes),
                "100 shots reuse the same renderers and meshes"
            );
            Call(feedback, "OnDisable");
            feedback.TickVisuals(Time.time + 0.2f);
            Check(!impact.enabled, "Disable cannot replay a pending hit");
            feedback.ShowShot(host.transform, hit, false, false);
            feedback.TickVisuals(Time.time + 0.1f);
            Check(!impact.enabled, "Miss has no impact");
            foreach (var scale in new[] {
                new Vector3(0.7f, 0.7f, 0.7f),
                new Vector3(0.8f, 1.35f, 0.6f)
            })
            {
                var button = new GameObject("Authored button", typeof(RectTransform), typeof(Button));
                button.transform.localScale = scale;
                var motion = button.AddComponent<BeachButtonMotion>();
                Call(motion, "Awake");
                Call(motion, "OnEnable");
                for (int i = 0; i < 25; i++)
                {
                    KillPreview(Get<Tween>(motion, "motion"));
                    motion.OnPointerDown(null);
                    Get<Tween>(motion, "motion").Goto(0.08f, true);
                    Check(Vector3.Distance(button.transform.localScale, scale * 0.94f) < 0.0001f, "Held button retains pressed feedback");
                    KillPreview(Get<Tween>(motion, "motion"));
                    motion.OnPointerUp(null);
                    Get<Tween>(motion, "motion").Goto(0.18f, true);
                    Check(button.transform.localScale == scale, "Release restores authored scale");
                }

                KillPreview(Get<Tween>(motion, "motion"));
                motion.OnPointerDown(null);
                Get<Tween>(motion, "motion").Goto(0.04f, true);
                KillPreview(Get<Tween>(motion, "motion"));
                Check(button.transform.localScale == scale, "Killed press restores authored scale");
                motion.OnPointerDown(null);
                KillPreview(Get<Tween>(motion, "motion"));
                motion.OnPointerExit(null);
                Get<Tween>(motion, "motion").Goto(0.18f, true);
                Check(button.transform.localScale == scale, "Pointer interruption restores authored scale");
                KillPreview(Get<Tween>(motion, "motion"));
                motion.OnPointerDown(null);
                var pending = Get<Tween>(motion, "motion");
                Call(motion, "OnDisable");
                KillPreview(pending);
                Call(motion, "OnEnable");
                Check(button.transform.localScale == scale, "Disable/enable retains authored scale");
                Vector3 changed = scale * 0.8f;
                motion.SetBaseScale(changed);
                motion.OnPointerDown(null);
                KillPreview(Get<Tween>(motion, "motion"));
                motion.OnPointerUp(null);
                Get<Tween>(motion, "motion").Goto(0.18f, true);
                Check(button.transform.localScale == changed, "Layout edits update the cached baseline");
                KillPreview(Get<Tween>(motion, "motion"));
                Call(motion, "OnDisable");
                UnityEngine.Object.DestroyImmediate(button);
            }
        }

        return checks + " shot arrival/world anchoring/fade/reuse/button scale checks; no Play Mode";
    }

    public static string Effects()
    {
        checks = 0;
        var pool = (IList)typeof(BeachVfx).GetField("pool", Static).GetValue(null);
        Check(pool.Count == 0 || pool.Cast<BeachVfx>().All(v => v == null), "No live user effects in the Editor pool");
        pool.Clear();
        using (var fixture = new Fixture())
        {
            try
            {
                typeof(BeachVfx).GetMethod("WarmPool", Static).Invoke(null, null);
                Check(pool.Count == 36, "Prewarm stays within the fixed 36-object budget");
                var ids = pool.Cast<BeachVfx>().Select(v => v.GetInstanceID()).ToArray();
                var play = typeof(BeachVfx).GetMethod("PlayAt", Static);
                for (int i = 0; i < 1000; i++)
                {
                    Check(
                        (bool)play.Invoke(null, new object[] { BeachVfx.Cue.Impact, Vector3.zero, Vector3.back, 10f }),
                        "Saturated impact still presented"
                    );
                }

                Check(
                    pool.Count == 36 && pool.Cast<BeachVfx>().Select(v => v.GetInstanceID()).SequenceEqual(ids),
                    "1000 impacts create no additional pooled objects"
                );
                typeof(BeachVfx).GetMethod("WarmPool", Static).Invoke(null, null);
                Check(pool.Count == 36, "Repeated prewarm does not grow the pool");
                var actor = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("BeachAnime/Impact"));
                actor.transform.rotation = Quaternion.LookRotation(Vector3.back);
                foreach (var t in actor.GetComponentsInChildren<Transform>())
                {
                    t.gameObject.layer = 31;
                }

                foreach (var ps in actor.GetComponentsInChildren<ParticleSystem>())
                {
                    ps.Simulate(0.05f, false, true, true);
                    var renderer = ps.GetComponent<ParticleSystemRenderer>();
                    Check(
                        ps.particleCount > 0 && renderer.enabled && renderer.sharedMaterial.shader.isSupported,
                        "Visible compatible particle layer " + ps.name
                    );
                    if (ps.name.Contains("Ricochet"))
                    {
                        Check(ps.shape.shapeType == ParticleSystemShapeType.Cone, "Ricochets emit outward, not into the surface");
                    }
                }

                var camera = fixture.Camera;
                camera.cullingMask = 1 << 31;
                camera.orthographic = true;
                camera.orthographicSize = 1.5f;
                camera.transform.position = new Vector3(0, 0, -4);
                camera.transform.LookAt(Vector3.zero);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.65f, 0.79f, 0.84f);
                Capture(camera, ".utmp/current-combat-repair/impact-after.png", 480, 480);
            }
            finally
            {
                foreach (var effect in pool.Cast<BeachVfx>().ToArray())
                {
                    if (effect != null)
                    {
                        UnityEngine.Object.DestroyImmediate(effect.gameObject);
                    }
                }

                pool.Clear();
            }
        }

        return checks + " bounded/prewarmed/saturated VFX and actual particle simulation checks; no Play Mode";
    }

    public static string Players()
    {
        checks = 0;
        maxGripError = 0;
        using (var fixture = new Fixture())
        {
            var c = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animations/PlayerGameplay.controller");
            Check(
                !c.layers[0].iKPass && c.layers[1].iKPass && AssetDatabase.GetAssetPath(c.layers[1].avatarMask) == "Assets/Animations/UpperBodyWeaponNoHead.mask" && !c.layers[1].avatarMask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.Head),
                "Layer 1 owns weapon IK while Base owns Head/Neck"
            );
            foreach (var source in BeachUserCharactersSetup.Sources)
            {
                var actor = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BeachUserCharactersSetup.Output + "User_" + source.slug + "_Player.prefab"));
                try
                {
                    var a = actor.GetComponent<Animator>();
                    var animation = actor.GetComponent<PlayerAnimation>();
                    var rig = actor.GetComponent<PlayerWeaponPose>();
                    var combat = actor.GetComponent<PlayerCombat>();
                    var movement = actor.GetComponent<PlayerController>();
                    actor.GetComponent<Health>().ResetHealth();
                    Call(combat, "Awake");
                    Call(animation, "Awake");
                    Call(movement, "Awake");
                    a.Rebind();
                    a.Update(0);
                    rig.StepPose(1);
                    Check(
                        animation.Profile != null && a.isHuman && a.avatar.isValid && !a.applyRootMotion,
                        "Valid profiled Humanoid " + source.slug
                    );
                    Check(
                        Get<float>(movement, "walkSpeed") == 2f && Get<float>(movement, "runSpeed") == 6f && Get<float>(movement, "jumpHeight") == 1.5f,
                        "Authored prefab movement physics preserved " + source.slug
                    );
                    var p = animation.Profile;
                    var runtime = a.runtimeAnimatorController as AnimatorOverrideController;
                    foreach (var clip in new[] { p.idle, p.walk, p.run, p.jump, p.fall, p.crouch })
                    {
                        Check(clip != null && clip.humanMotion, "Valid locomotion clip " + source.slug);
                    }

                    if (new[] { "arisa", "souta", "yong" }.Contains(source.slug))
                    {
                        Check(
                            p.idle.name == "NewIdle" && p.walk.name == "NewWalk" && p.run.name == "NewRun" && AssetDatabase.GetAssetPath(p.jump) == "Assets/Gameplay/UserCharacters/AnimationProfiles/" + source.slug + "_NativeJump.anim" && !p.jump.isLooping && Mathf.Abs(p.jump.length - Mathf.Sqrt(-2f * Get<float>(movement, "jumpHeight") / Get<float>(movement, "gravity"))) < 0.001f && p.fall.name == "NewFall",
                            "Native locomotion and same-character Jump takeoff aligned to existing physics " + source.slug
                        );
                    }

                    if (runtime != null)
                    {
                        var pairs = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<AnimationClip, AnimationClip>>();
                        runtime.GetOverrides(pairs);
                        Check(
                            pairs.Single(pair => pair.Key.name == "PlayerFallFallback").Value == p.fall || p.fall.name == "PlayerFallFallback",
                            "Fall override distinct from Jump " + source.slug
                        );
                    }

                    foreach (PlayerMovementAnimation state in Enum.GetValues(typeof(PlayerMovementAnimation)))
                    {
                        foreach (string upper in new[] { "Idle_Shoot_Ar", "Shoot_Autoshot_AR" })
                        {
                            for (int sample = 1; sample <= 4; sample++)
                            {
                                string name = p.State(state);
                                Check(a.HasState(0, Animator.StringToHash(name)), "Profile state exists " + source.slug + "/" + name);
                                a.Play(name, 0, sample * 0.2f);
                                a.Play(upper, 1, sample * 0.2f);
                                a.SetLayerWeight(1, 1);
                                a.Update(0);
                                Grip(a, rig, source.slug + "/" + name);
                            }
                        }
                    }

                    Vector3 position = actor.transform.position;
                    foreach (var state in new[] {
                        PlayerMovementAnimation.Idle,
                        PlayerMovementAnimation.Walk,
                        PlayerMovementAnimation.Run,
                        PlayerMovementAnimation.Jump,
                        PlayerMovementAnimation.Fall,
                        PlayerMovementAnimation.Crouch,
                        PlayerMovementAnimation.Idle
                    })
                    {
                        Set(
                            movement,
                            "movementState",
                            Enum.Parse(
                                typeof(PlayerController).GetNestedType("MovementState", BindingFlags.NonPublic),
                                state == PlayerMovementAnimation.Jump ? "Jumping" : state == PlayerMovementAnimation.Fall ? "Falling" : "Grounded"
                            )
                        );
                        Set(movement, "isDucking", state == PlayerMovementAnimation.Crouch);
                        Set(movement, "isRunning", state == PlayerMovementAnimation.Run);
                        Set(
                            movement,
                            "planarVelocity",
                            state == PlayerMovementAnimation.Walk || state == PlayerMovementAnimation.Run ? Vector3.forward * 2 : Vector3.zero
                        );
                        Call(movement, "UpdateAnimation");
                        for (int f = 0; f < 20; f++)
                        {
                            rig.StepPose(0.016f);
                            a.Update(0.016f);
                            Grip(a, rig, source.slug + "/transition " + state);
                        }

                        Check(
                            a.GetCurrentAnimatorStateInfo(0).shortNameHash == Animator.StringToHash(p.State(state)),
                            "Actual movement-to-animation routing " + source.slug + "/" + state
                        );
                    }

                    Check(actor.transform.position == position, "Animator never moves the player root " + source.slug);
                    Set(combat, "<IsReloading>k__BackingField", true);
                    rig.StepPose(0.09f);
                    Check(rig.GripWeight > 0 && rig.GripWeight < 1, "Reload blends out " + source.slug);
                    rig.StepPose(1);
                    a.Play("Reload", 1, 0.5f);
                    a.Update(0.01f);
                    Check(rig.GripWeight == 0, "Reload releases grip " + source.slug);
                    Set(combat, "<IsReloading>k__BackingField", false);
                    animation.StopLayer(1);
                    rig.StepPose(0.09f);
                    Check(rig.GripWeight > 0 && rig.GripWeight < 1, "Reload blends back " + source.slug);
                    rig.StepPose(1);
                    a.Play(p.runState, 0, 0.3f);
                    a.Play("Idle_Shoot_Ar", 1, 0.3f);
                    a.Update(0.01f);
                    Grip(a, rig, source.slug + "/reload restored");
                    foreach (var t in actor.GetComponentsInChildren<Transform>())
                    {
                        t.gameObject.layer = 31;
                    }

                    var bounds = BeachUserCharactersSetup.BakedBounds(actor);
                    var camera = fixture.Camera;
                    camera.orthographic = true;
                    camera.orthographicSize = bounds.extents.y * 1.25f;
                    camera.cullingMask = 1 << 31;
                    camera.transform.position = bounds.center + new Vector3(-3, 1, 5).normalized * 8;
                    camera.transform.LookAt(bounds.center);
                    camera.clearFlags = CameraClearFlags.SolidColor;
                    camera.backgroundColor = new Color(0.65f, 0.79f, 0.84f);
                    Capture(camera, ".utmp/current-combat-repair/" + source.slug + "-run.png", 480, 640);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(actor);
                }
            }
        }

        return checks + " native/profile/movement/IK/reload checks; maximum left wrist error " + maxGripError.ToString("F6") + " m; no Play Mode";
    }

    private static void Grip(Animator a, PlayerWeaponPose rig, string label)
    {
        float error = Vector3.Distance(a.GetBoneTransform(HumanBodyBones.LeftHand).position, rig.LeftHandGrip.position);
        maxGripError = Mathf.Max(maxGripError, error);
        Check(error < 0.005f, "Real layer-1 IK keeps wrist on grip " + label + " error=" + error);
        Check(
            Quaternion.Angle(a.GetBoneTransform(HumanBodyBones.LeftHand).rotation, rig.LeftHandGrip.rotation) < 0.5f,
            "Real wrist rotation matches grip " + label
        );
    }

    private static void Capture(Camera camera, string path, int width, int height)
    {
        var previous = RenderTexture.active;
        var texture = new RenderTexture(width, height, 24);
        var image = new Texture2D(width, height, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = texture;
            camera.Render();
            RenderTexture.active = texture;
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            System.IO.File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = previous;
            texture.Release();
            UnityEngine.Object.DestroyImmediate(texture);
            UnityEngine.Object.DestroyImmediate(image);
        }
    }
}
