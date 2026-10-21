using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Isolated editor-only physics checks; no Play Mode or gameplay scene edits.
/// </summary>
public static class HitscanValidation
{
    [MenuItem("Tools/Combat/Validate Hitscan (No Play Mode)")]
    private static void RunMenu() => Debug.Log(Run());

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException("Run these checks outside Play Mode.");
        }

        Scene original = SceneManager.GetActiveScene();
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        int passed = 0;
        Vector3 origin = new Vector3(10000f, 10000f, 10000f);
        const int mask = 1 << 29;
        Ray ray = new Ray(origin, Vector3.forward);
        var weapon = new HitscanWeapon();
        var feedbackMeshes = new System.Collections.Generic.HashSet<Mesh>();
        try
        {
            var owner = new GameObject("Shooter");
            owner.transform.position = origin;
            var self = Box("ShooterCollider", origin + Vector3.forward, owner.transform);
            var target = Box("TargetCollider", origin + Vector3.forward * 5f);
            Physics.SyncTransforms();
            RaycastHit hit;
            Check(weapon.TryGetHit(ray, 20f, mask, owner.transform, out hit) && hit.collider == target, "Ignore owner's child collider");
            passed++;
            Check(!weapon.TryGetHit(ray, 2f, mask, owner.transform, out hit), "Range limit");
            passed++;
            Check(!weapon.TryGetHit(ray, 20f, 0, owner.transform, out hit), "Layer filtering");
            passed++;
            Check(!weapon.TryGetHit(new Ray(origin, Vector3.right), 20f, mask, owner.transform, out hit), "Miss does not hit anything");
            passed++;
            var wall = Box("Wall", origin + Vector3.forward * 3f);
            Physics.SyncTransforms();
            Check(weapon.TryGetHit(ray, 20f, mask, owner.transform, out hit) && hit.collider == wall, "Nearest wall blocks target");
            passed++;
            Check(!HitscanWeapon.ApplyDamage(hit, 20f), "Wall is not damageable");
            passed++;
            wall.isTrigger = true;
            Physics.SyncTransforms();
            Check(weapon.TryGetHit(ray, 20f, mask, owner.transform, out hit) && hit.collider == target, "Triggers do not block shots");
            passed++;
            var receiver = new GameObject("DamageReceiver");
            var health = receiver.AddComponent<Health>();
            // Health.Awake normally runs in Play Mode; initialize only this synthetic receiver.
            // SendMessage invokes Unity's play-only behaviour dispatch and can assert
            // in Edit Mode. Call just the synthetic receiver's initializer directly.
            typeof(Health).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(health, null);
            target.transform.SetParent(receiver.transform, true);
            Check(
                HitscanWeapon.ApplyDamage(hit, 23f) && Mathf.Approximately(health.CurrentHealth, 77f),
                "Child collider resolves parent damage + aiming bonus"
            );
            passed++;
            Check(
                !HitscanWeapon.ApplyDamage(hit, 20f, owner.transform) && Mathf.Approximately(health.CurrentHealth, 77f),
                "Enemy cannot damage an intercepted ally"
            );
            passed++;
            Check(
                HitscanWeapon.ApplyDamage(hit, 20f, receiver.transform) && Mathf.Approximately(health.CurrentHealth, 57f),
                "Enemy can damage its player target"
            );
            passed++;
            for (int i = 0; i < 70; i++)
            {
                Box("FarCollider" + i, origin + Vector3.forward * (7f + i));
            }

            Physics.SyncTransforms();
            Check(
                weapon.TryGetHit(ray, 100f, mask, owner.transform, out hit) && hit.collider == target,
                "Saturated NonAlloc buffer still returns nearest hit"
            );
            passed++;
            Check(weapon.TryGetHit(ray, 100f, mask, owner.transform, out hit) && hit.collider == target, "Expanded buffer is reusable");
            passed++;
            var schedule = new EnemyShotSchedule();
            Vector3 lockedPoint = target.bounds.center;
            schedule.Reset(0.4f);
            Check(!schedule.TryBegin(0f, 2f, 0.45f, lockedPoint), "First enemy attack is delayed");
            passed++;
            Check(schedule.TryBegin(0.4f, 2f, 0.45f, lockedPoint), "Enemy attack starts after delay");
            passed++;
            Check(!schedule.TryBegin(0.4f, 2f, 0.45f, lockedPoint), "Cannot stack attacks during windup");
            passed++;
            Vector3 aimPoint;
            Check(!schedule.TryRelease(0.5f, out aimPoint), "Warning does not apply early damage");
            passed++;
            target.transform.position += Vector3.right * 3f;
            Physics.SyncTransforms();
            Check(schedule.TryRelease(1f, out aimPoint) && aimPoint == lockedPoint, "Aim is locked before player moves");
            passed++;
            Check(!schedule.TryRelease(1f, out aimPoint), "One attack releases only once");
            passed++;
            Check(!schedule.TryBegin(1f, 2f, 0.45f, lockedPoint), "Cooldown prevents extra shots");
            passed++;
            Check(
                !weapon.TryGetHit(new Ray(origin, lockedPoint - origin), 6f, mask, owner.transform, out hit),
                "Player can dodge the locked ray"
            );
            passed++;
            Check(schedule.TryBegin(2.5f, 2f, 0.45f, lockedPoint), "Attack resumes after cooldown");
            passed++;
            schedule.CancelPending();
            Check(!schedule.TryRelease(3f, out aimPoint), "Interrupted attack cannot deal damage");
            passed++;
            schedule.DelayUntil(10f);
            Check(!schedule.TryBegin(4f, 2f, 0.45f, lockedPoint), "Hit stun delays following attack");
            passed++;
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/HitscanFeedback.mat");
            Check(material != null && material.shader.isSupported, "Shot effect material is available");
            passed++;
            var visualOwner = new GameObject("VisualOnlyWeapon");
            var feedback = visualOwner.AddComponent<ShotFeedback>();
            var visualSettings = new SerializedObject(feedback);
            visualSettings.FindProperty("effectMaterial").objectReferenceValue = material;
            visualSettings.ApplyModifiedPropertiesWithoutUndo();
            feedback.Initialize();
            foreach (var filter in visualOwner.GetComponentsInChildren<MeshFilter>())
            {
                feedbackMeshes.Add(filter.sharedMesh);
            }

            int transformCount = visualOwner.GetComponentsInChildren<Transform>(true).Length;
            float healthBeforeVisuals = health.CurrentHealth;
            for (int i = 0; i < 100; i++)
            {
                feedback.ShowShot(owner.transform, lockedPoint, true, true);
            }

            Check(
                visualOwner.GetComponentsInChildren<Transform>(true).Length == transformCount && visualOwner.GetComponentsInChildren<Renderer>(true).Length == 5,
                "100 shots reuse the same visual objects"
            );
            passed++;
            Check(
                visualOwner.GetComponentsInChildren<Collider>(true).Length == 0 && visualOwner.GetComponentsInChildren<Rigidbody>(true).Length == 0 && Mathf.Approximately(health.CurrentHealth, healthBeforeVisuals),
                "Visuals do not simulate bullets or apply damage"
            );
            passed++;
            feedback.BeginCharge(owner.transform, lockedPoint, 0.45f);
            feedback.CancelCharge();
            typeof(ShotFeedback).GetMethod(
                "LateUpdate",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
            ).Invoke(feedback, null);
            foreach (var renderer in visualOwner.GetComponentsInChildren<Renderer>(true))
            {
                Check(!renderer.enabled, "Cancelled warning stays hidden on following frame");
            }

            passed++;
            return "Hitscan: " + passed + " editor checks passed; no Play Mode.";
        }
        finally
        {
            foreach (Mesh mesh in feedbackMeshes)
            {
                if (mesh != null)
                {
                    UnityEngine.Object.DestroyImmediate(mesh);
                }
            }

            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
            Physics.SyncTransforms();
        }
    }

    private static BoxCollider Box(string name, Vector3 position, Transform parent = null)
    {
        var go = new GameObject(name);
        go.layer = 29;
        go.transform.SetParent(parent, true);
        go.transform.position = position;
        return go.AddComponent<BoxCollider>();
    }

    private static void Check(bool condition, string description)
    {
        if (!condition) throw new InvalidOperationException("Hitscan check failed: " + description);
    }
}
