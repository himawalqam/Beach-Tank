using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Exercises real shot and rotation methods in disposable fixtures, without Play Mode or scene writes.
public static class BeachFiringRotationValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static void Set(object target, string name, object value) => target.GetType().GetField(name, Hidden).SetValue(target, value);

    private static void Call(object target, string name) => target.GetType().GetMethod(name, Hidden).Invoke(target, null);

    [MenuItem("Tools/Beach/Validate Firing Rotation (Edit Mode)")]
    private static void Menu() => Debug.Log(Validate());

    public static string Validate(bool enforce = true)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer || Time.deltaTime <= 0f)
        {
            throw new InvalidOperationException("Firing rotation validation requires idle Edit Mode with a positive frame delta.");
        }

        int checks = 0;
        int avatars = 0;
        var failures = new List<string>();
        Action<bool, string> check = (valid, label) =>
        {
            checks++;
            if (!valid) failures.Add(label);
        };
        var scene = EditorSceneManager.NewPreviewScene();
        var randomState = UnityEngine.Random.state;
        try
        {
            var cameraObject = new GameObject("Temporary firing rotation camera", typeof(Camera));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraObject, scene);
            var camera = cameraObject.GetComponent<Camera>();
            camera.enabled = false;
            var paths = BeachEditorAssets.CharacterSources.Select(source => BeachEditorAssets.CharacterFolder + "User_" + source.slug + "_Player.prefab")
                .Concat(new[] { "Assets/Gameplay/Adventure/Polyart_Player.prefab" });
            foreach (string path in paths)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) throw new InvalidOperationException("Missing player prefab: " + path);
                var actor = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                try
                {
                    var movement = actor.GetComponent<PlayerController>();
                    var combat = actor.GetComponent<PlayerCombat>();
                    var animation = actor.GetComponent<PlayerAnimation>();
                    actor.GetComponent<Health>().ResetHealth();
                    Call(combat, "Awake");
                    Call(movement, "Awake");
                    Call(animation, "Awake");
                    Set(movement, "mainCamera", camera);
                    Set(movement, "cameraFollow", null);
                    Set(combat, "aimCamera", camera);
                    Set(combat, "shotFeedback", null);
                    Set(combat, "hitMask", (LayerMask)0);
                    Set(combat, "inputSource", null);
                    Set(combat, "fireKey", KeyCode.None);
                    Set(combat, "reloadKey", KeyCode.None);
                    // Match the real single-shot weapon so action expiry cannot switch fire modes.
                    Set(combat, "equippedWeapon", 3);
                    Set(combat, "currentFireMode", FireMode.Single);
                    foreach (float yaw in new[] { 0f, 90f, 180f })
                    {
                        camera.transform.SetPositionAndRotation(new Vector3(0f, 2f, -6f), Quaternion.Euler(45f, yaw, 0f));
                        foreach (bool crouching in new[] { false, true })
                        {
                            string label = actor.name + "/" + yaw + "/" + (crouching ? "crouch" : "standing");
                            combat.CancelActions();
                            movement.ResetForRun(Vector3.zero, Quaternion.Euler(0f, yaw + 180f, 0f));
                            Set(movement, "isDucking", crouching);
                            Set(movement, "moveDirection", Quaternion.Euler(0f, yaw + 180f, 0f) * Vector3.forward);
                            combat.RestoreAmmo(30, 150);
                            int shots = combat.ShotsFired;
                            Call(combat, "Shoot");
                            check(combat.ShotsFired == shots + 1 && combat.CurrentAmmo == 29 && !combat.IsShooting, label + " immediate single round finishes its coroutine");
                            int frames = Mathf.Max(12, Mathf.CeilToInt(0.22f / Time.deltaTime));
                            for (int frame = 0; frame < frames; frame++)
                            {
                                Call(movement, "HandleRotation");
                            }

                            check(Mathf.Abs(Mathf.DeltaAngle(actor.transform.eulerAngles.y, yaw)) < 1f, label + " single shot turns a backwards-facing body toward camera yaw (actual " + actor.transform.eulerAngles.y + ")");
                            check(Vector3.Dot(actor.transform.up, Vector3.up) > 0.9999f, label + " camera pitch never tilts the body");

                            combat.CancelActions();
                            movement.ResetForRun(Vector3.zero, Quaternion.Euler(0f, yaw + 180f, 0f));
                            Set(movement, "isDucking", crouching);
                            Set(movement, "isAiming", true);
                            for (int frame = 0; frame < frames; frame++)
                            {
                                Call(movement, "HandleRotation");
                            }

                            check(Mathf.Abs(Mathf.DeltaAngle(actor.transform.eulerAngles.y, yaw)) < 1f, label + " aim turns the body toward camera yaw (actual " + actor.transform.eulerAngles.y + ")");
                        }
                    }

                    combat.CancelActions();
                    movement.ResetForRun(Vector3.zero, Quaternion.identity);
                    Set(movement, "moveDirection", Vector3.right);
                    for (int frame = 0; frame < Mathf.Max(12, Mathf.CeilToInt(0.5f / Time.deltaTime)); frame++)
                    {
                        Call(movement, "HandleRotation");
                    }

                    check(Mathf.Abs(Mathf.DeltaAngle(actor.transform.eulerAngles.y, 90f)) < 1f, actor.name + " action cancellation restores movement facing");
                    movement.ResetForRun(Vector3.zero, Quaternion.identity);
                    Set(movement, "moveDirection", Vector3.right);
                    Set(combat, "shootActionTimer", Time.deltaTime * 0.5f);
                    Call(combat, "Update");
                    for (int frame = 0; frame < Mathf.Max(12, Mathf.CeilToInt(0.5f / Time.deltaTime)); frame++)
                    {
                        Call(movement, "HandleRotation");
                    }

                    check(Mathf.Abs(Mathf.DeltaAngle(actor.transform.eulerAngles.y, 90f)) < 1f, actor.name + " shot action expiry restores movement facing");
                    movement.ResetForRun(Vector3.zero, Quaternion.identity);
                    Set(movement, "isDucking", true);
                    Set(movement, "moveDirection", Vector3.right);
                    Call(movement, "HandleRotation");
                    check(Quaternion.Angle(actor.transform.rotation, Quaternion.identity) < 0.001f, actor.name + " idle crouch keeps its heading");
                    avatars++;
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(actor);
                }
            }
        }
        finally
        {
            UnityEngine.Random.state = randomState;
            EditorSceneManager.ClosePreviewScene(scene);
        }

        string report = checks + " firing rotation checks across " + avatars + " player prefabs: " + failures.Count + " failures.\n" + string.Join("\n", failures);
        if (enforce && failures.Count > 0) throw new InvalidOperationException(report);
        return report;
    }
}
