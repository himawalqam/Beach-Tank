using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Actual charge hit and Humanoid reaction in disposable Edit Mode fixtures; no native movement simulation.
/// </summary>
public static class BeachChargeImpactValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static object Call(object owner, string name, params object[] args) => owner.GetType().GetMethod(name, Hidden).Invoke(owner, args);

    private static void Set(object owner, string name, object value) => owner.GetType().GetField(name, Hidden).SetValue(owner, value);

    private static T Get<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);

    public static string Run(string outputDirectory = "Docs/Testing/CrabImpact-20261013/")
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
        {
            throw new InvalidOperationException("Idle Edit Mode required");
        }

        int checks = 0;
        Action<bool, string> check = (ok, message) =>
        {
            if (!ok) throw new InvalidOperationException(message);
            checks++;
        };
        var original = SceneManager.GetActiveScene();
        var random = UnityEngine.Random.state;
        float scale = Time.timeScale;
        var scene = EditorSceneManager.NewPreviewScene();
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animations/PlayerGameplay.controller");
        var state = controller.layers[0].stateMachine.states.Single(item => item.state.name == PlayerAnimation.GetHitState).state;
        var clip = state.motion as AnimationClip;
        check(
            clip != null && clip.humanMotion && !clip.isLooping && clip.events.Length == 0,
            "Existing non-loop Humanoid reaction has no gameplay animation events"
        );
        check(
            AssetDatabase.GetAssetPath(clip).EndsWith("unitychan_DAMAGED00.fbx") && state.speed == 1.8f,
            "GetHit reuses the project native DAMAGED00 at a brief reaction speed"
        );
        check(
            !controller.layers[0].iKPass && controller.layers[1].iKPass && controller.layers.Length == 2,
            "Existing layer and IK configuration retained"
        );
        check(
            clip.length / state.speed <= PlayerAnimation.GetHitDuration && PlayerAnimation.GetHitDuration < 0.8f,
            "Reaction budget covers the full clip"
        );
        var impact = Resources.Load<GameObject>("BeachAnime/Impact");
        check(
            impact != null && impact.GetComponentsInChildren<ParticleSystem>(true).Length > 0,
            "Crab contact reuses the authored pooled impact effect"
        );
        var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>("Assets/Gameplay/BeachCharacters.asset");
        GameObject crabRoot = null;
        GameObject cameraRoot = null;
        try
        {
            cameraRoot = new GameObject("Isolated impact camera");
            SceneManager.MoveGameObjectToScene(cameraRoot, scene);
            var camera = cameraRoot.AddComponent<Camera>();
            camera.scene = scene;
            var follow = cameraRoot.AddComponent<CameraFollow>();
            follow.enabled = false;
            crabRoot = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/TacticalEnemies/Charge.prefab"),
                scene
            );
            foreach (var behaviour in crabRoot.GetComponentsInChildren<MonoBehaviour>())
            {
                behaviour.enabled = false;
            }

            crabRoot.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false;
            var ai = crabRoot.GetComponent<EnemyAI>();
            var crab = crabRoot.GetComponent<BeachEnemyArchetype>();
            Call(ai, "Awake");
            Call(crab, "Awake");
            crabRoot.GetComponent<Health>().ResetHealth();
            Set(crab, "chargeDirection", Vector3.forward);
            foreach (var entry in catalog.characters.Where(item => !item.Retired))
            {
                var actor = (GameObject)PrefabUtility.InstantiatePrefab(entry.playerPrefab, scene);
                try
                {
                    foreach (var behaviour in actor.GetComponentsInChildren<MonoBehaviour>())
                    {
                        behaviour.enabled = false;
                    }

                    var hp = actor.GetComponent<Health>();
                    hp.ResetHealth();
                    var animator = actor.GetComponent<Animator>();
                    var animation = actor.GetComponent<PlayerAnimation>();
                    var player = actor.GetComponent<PlayerController>();
                    var combat = actor.GetComponent<PlayerCombat>();
                    var rig = actor.GetComponent<PlayerWeaponPose>();
                    Call(combat, "Awake");
                    Call(player, "Awake");
                    Call(animation, "Awake");
                    animator.Rebind();
                    animator.Update(0f);
                    player.ResetForRun(Vector3.zero, Quaternion.identity);
                    Set(player, "cameraFollow", follow);
                    follow.BindPlayer(actor.transform, null);
                    Action died = () => Call(player, "HandleDeath");
                    hp.OnDeath += died;
                    check(
                        animator.HasState(0, Animator.StringToHash(PlayerAnimation.GetHitState)) && animator.isHuman && !animator.applyRootMotion,
                        entry.id + " inherits Humanoid GetHit without root motion"
                    );
                    animation.PlayMovement(PlayerMovementAnimation.Idle, true);
                    animator.Update(0.2f);
                    var spine = animator.GetBoneTransform(HumanBodyBones.Spine);
                    var arm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                    Quaternion spineBefore = spine.localRotation;
                    Quaternion armBefore = arm.localRotation;
                    Vector3 root = actor.transform.position;
                    combat.RestoreAmmo(7, 23);
                    Set(combat, "<IsReloading>k__BackingField", true);
                    ai.ConfigureTarget(actor.transform, null);
                    crabRoot.transform.position = actor.transform.position + Vector3.forward * 0.5f;
                    Set(crab, "chargePrevious", actor.transform.position - Vector3.forward * 2f);
                    Set(crab, "chargeHit", false);
                    Set(crab, "chargingUntil", Time.time + 5f);
                    crab.Tick(Time.time + 0.1f, 0.1f, false);
                    check(
                        hp.CurrentHealth == hp.MaxHealth - 16f && animation.IsGettingHit && player.IsStaggered,
                        entry.id + " actual charge tick damages and starts GetHit"
                    );
                    check(
                        !combat.IsReloading && !combat.IsShooting && combat.CurrentAmmo == 7 && combat.ReserveAmmo == 23,
                        entry.id + " impact cancels actions without changing ammunition"
                    );
                    check(Get<float>(follow, "impactRemaining") > 0f, entry.id + " impact starts transient camera feedback");
                    animation.StepLayerWeights(0.12f);
                    rig?.StepPose(0.12f);
                    animator.Update(0.12f);
                    check(
                        animator.GetCurrentAnimatorStateInfo(0).IsName(PlayerAnimation.GetHitState) && animator.GetLayerWeight(1) == 0f,
                        entry.id + " actual full-body GetHit owns the pose"
                    );
                    check(
                        (rig == null || rig.GripWeight == 0f && rig.RightHandIKWeight == 0f && rig.LeftHandIKWeight == 0f) && !animation.IsWeaponFiring,
                        entry.id + " weapon presentation yields to the hit animation"
                    );
                    check(
                        Mathf.Max(
                            Quaternion.Angle(spineBefore, spine.localRotation),
                            Quaternion.Angle(armBefore, arm.localRotation)
                        ) > 3f,
                        entry.id + " retargeted reaction visibly changes body pose"
                    );
                    check(actor.transform.position == root, entry.id + " animation does not teleport the gameplay root");
                    if (entry.id == "casual")
                    {
                        var renderers = crabRoot.GetComponentsInChildren<Renderer>();
                        var visibility = renderers.Select(item => item.enabled).ToArray();
                        try
                        {
                            foreach (var renderer in renderers)
                            {
                                renderer.enabled = false;
                            }

                            Capture(actor, camera, impact, outputDirectory);
                        }
                        finally
                        {
                            for (int i = 0; i < renderers.Length; i++)
                            {
                                renderers[i].enabled = visibility[i];
                            }
                        }
                    }

                    float remaining = Get<float>(animation, "hitRemaining");
                    animation.StepLayerWeights(0f);
                    check(
                        Get<float>(animation, "hitRemaining") == remaining && Call(player, "ConsumeChargeImpulse", 0f).Equals(Vector3.zero),
                        entry.id + " paused reaction and impulse do not advance"
                    );
                    animation.PlayLocomotion(Vector2.up);
                    animation.PlayShot(FireMode.Auto);
                    animation.PlayForce("Reload", 1);
                    animation.StepLayerWeights(0.02f);
                    rig?.StepPose(0.02f);
                    animator.Update(0.02f);
                    check(
                        animation.IsGettingHit && animator.GetCurrentAnimatorStateInfo(0).IsName(PlayerAnimation.GetHitState) && animator.GetLayerWeight(1) == 0f,
                        entry.id + " movement, shot and reload cannot overwrite GetHit"
                    );
                    crab.Tick(Time.time + 0.2f, 0.1f, false);
                    check(hp.CurrentHealth == hp.MaxHealth - 16f, entry.id + " one charge sweep cannot damage the player twice");
                    Vector3 distance = Vector3.zero;
                    for (int i = 0; i < 30; i++)
                    {
                        distance += (Vector3)Call(player, "ConsumeChargeImpulse", 1f / 60f);
                    }

                    check(
                        Mathf.Abs(distance.z - 0.99f) < 0.001f && distance.x == 0f && distance.y == 0f,
                        entry.id + " decaying horizontal impulse integrates to 0.99 metres"
                    );
                    player.ApplyChargeImpact(Vector3.forward);
                    var lowFrame = (Vector3)Call(player, "ConsumeChargeImpulse", 0.5f);
                    check(Mathf.Abs(lowFrame.z - distance.z) < 0.001f, entry.id + " low frame rates preserve bounded impulse distance");
                    animation.StepLayerWeights(1f);
                    animator.Update(0.25f);
                    rig?.StepPose(0.2f);
                    check(
                        !animation.IsGettingHit && !player.IsStaggered && animator.GetLayerWeight(1) > 0f && (rig == null || rig.GripWeight > 0f),
                        entry.id + " reaction ends and restores movement/weapon presentation"
                    );
                    hp.ResetHealth();
                    player.ResetForRun(root, Quaternion.identity);
                    Set(crab, "chargeHit", false);
                    hp.Protect(10f);
                    crab.Tick(Time.time + 0.3f, 0.1f, false);
                    check(
                        hp.CurrentHealth == hp.MaxHealth && !animation.IsGettingHit && Get<float>(player, "chargeImpulseRemaining") == 0f,
                        entry.id + " invulnerability prevents both damage and stagger"
                    );
                    hp.ResetHealth();
                    hp.GiveShield(20f, 10f);
                    Set(crab, "chargeHit", false);
                    crab.Tick(Time.time + 0.4f, 0.1f, false);
                    check(
                        hp.CurrentHealth == hp.MaxHealth && hp.Shield == 4f && animation.IsGettingHit,
                        entry.id + " a shield absorbs damage while retaining physical contact feedback"
                    );
                    player.ResetForRun(root, Quaternion.identity);
                    hp.ResetHealth();
                    hp.TakeDamage(hp.MaxHealth - 10f);
                    Set(crab, "chargeHit", false);
                    crab.Tick(Time.time + 0.5f, 0.1f, false);
                    animator.Update(0.2f);
                    check(
                        hp.IsDead && !animation.IsGettingHit && animator.GetCurrentAnimatorStateInfo(0).IsName("Die") && Get<float>(player, "chargeImpulseRemaining") == 0f,
                        entry.id + " lethal charge lets death override GetHit"
                    );
                    hp.ResetHealth();
                    player.ResetForRun(root, Quaternion.identity);
                    follow.ResetForRun();
                    check(
                        !animation.IsGettingHit && Get<float>(player, "chargeImpulseRemaining") == 0f && Get<float>(follow, "impactRemaining") == 0f,
                        entry.id + " restart clears all transient impact state"
                    );
                    check(
                        !player.ApplyChargeImpact(Vector3.zero) && !player.ApplyChargeImpact(new Vector3(float.NaN, 0f, 0f)),
                        entry.id + " invalid impulse input is rejected"
                    );
                    player.ApplyChargeImpact(Vector3.forward);
                    Call(animation, "OnDisable");
                    Call(player, "OnDisable");
                    check(
                        !animation.IsGettingHit && Get<float>(player, "chargeImpulseRemaining") == 0f,
                        entry.id + " disable clears reaction and impulse"
                    );
                    hp.OnDeath -= died;
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(actor);
                }
            }

            check(!EditorApplication.isPlayingOrWillChangePlaymode, "Validation remained in Edit Mode");
            string result = checks + " charge damage / nine Humanoid poses / priority / impulse / lifecycle checks passed; Edit Mode. Native CharacterController collision movement and live hit feel were not simulated.";
            Directory.CreateDirectory(outputDirectory);
            File.WriteAllText(Path.Combine(outputDirectory, "Validation.txt"), result);
            return result;
        }
        finally
        {
            if (crabRoot != null)
            {
                UnityEngine.Object.DestroyImmediate(crabRoot);
            }

            if (cameraRoot != null)
            {
                UnityEngine.Object.DestroyImmediate(cameraRoot);
            }

            EditorSceneManager.ClosePreviewScene(scene);
            SceneManager.SetActiveScene(original);
            UnityEngine.Random.state = random;
            Time.timeScale = scale;
        }
    }

    private static void Capture(GameObject actor, Camera camera, GameObject prefab, string outputDirectory)
    {
        var effect = UnityEngine.Object.Instantiate(prefab);
        SceneManager.MoveGameObjectToScene(effect, actor.scene);
        var light = new GameObject("Isolated hit preview light");
        SceneManager.MoveGameObjectToScene(light, actor.scene);
        var lamp = light.AddComponent<Light>();
        lamp.type = LightType.Directional;
        lamp.intensity = 2f;
        light.transform.rotation = Quaternion.Euler(35f, -25f, 0f);
        var previous = RenderTexture.active;
        var texture = new RenderTexture(960, 720, 24);
        var pixels = new Texture2D(960, 720, TextureFormat.RGB24, false);
        try
        {
            effect.transform.position = actor.transform.position + Vector3.up * 0.9f - Vector3.forward * 0.3f;
            foreach (var ps in effect.GetComponentsInChildren<ParticleSystem>(true))
            {
                ps.Simulate(0.07f, false, true, true);
            }

            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.07f, 0.13f, 0.18f);
            camera.fieldOfView = 38f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 30f;
            camera.transform.position = actor.transform.position + new Vector3(3f, 1.8f, 4.2f);
            camera.transform.LookAt(actor.transform.position + Vector3.up * 1f);
            camera.targetTexture = texture;
            camera.Render();
            RenderTexture.active = texture;
            pixels.ReadPixels(new Rect(0, 0, 960, 720), 0, 0);
            pixels.Apply();
            Directory.CreateDirectory(outputDirectory);
            File.WriteAllBytes(Path.Combine(outputDirectory, "Futaba-GetHit.png"), pixels.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = previous;
            texture.Release();
            UnityEngine.Object.DestroyImmediate(texture);
            UnityEngine.Object.DestroyImmediate(pixels);
            UnityEngine.Object.DestroyImmediate(effect);
            UnityEngine.Object.DestroyImmediate(light);
        }
    }
}
