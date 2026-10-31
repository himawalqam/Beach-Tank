// External Edit Mode validation source. Compile/invoke with the existing C# host;
// keep this outside Assets. It creates only an additive temporary scene, never saves,
// never loads a production scene, never enters Play Mode, never touches player saves.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BeachEliteValidation
{
    private static void Call(object target, string name)
    {
        target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(target, null);
    }

    private static void Set(object target, string name, object value)
    {
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        int checks = 0;
        Action<bool, string> check = (ok, message) => { checks++; if (!ok) throw new Exception(message); };
        Scene original = SceneManager.GetActiveScene();
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        float timeScale = Time.timeScale;
        var enemies = new List<EnemyAI>();
        try
        {
            SceneManager.SetActiveScene(scene);
            Vector3 center = new Vector3(12000f, 0f, 12000f);
            var avatar = new GameObject("Isolated target");
            avatar.transform.position = center + Vector3.forward * 12f;
            Health player = avatar.AddComponent<Health>();
            player.SetEncounterMaxHealth(100f);
            Func<BeachEnemyKind, Vector3, EnemyAI> create = (model, position) =>
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/TacticalEnemies/" + model + ".prefab");
                check(prefab != null, "Compatible authored base model exists: " + model);
                GameObject body = UnityEngine.Object.Instantiate(prefab);
                body.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false;
                body.transform.position = position;
                EnemyAI ai = body.GetComponent<EnemyAI>();
                Call(ai, "Awake");
                Call(ai, "OnEnable");
                Call(body.GetComponent<BeachEnemyArchetype>(), "Awake");
                var status = body.GetComponent<BeachEnemyStatus>();
                if (status != null) Call(status, "Awake");
                body.GetComponent<Health>().ResetHealth();
                ai.ConfigureTarget(avatar.transform, null);
                body.GetComponent<Animator>().Rebind();
                body.GetComponent<Animator>().Update(0f);
                enemies.Add(ai);
                return ai;
            };

            EnemyAI warden = create(BeachEnemyKind.Healer, center);
            EnemyAI allyA = create(BeachEnemyKind.Shooter, center + Vector3.right * 4f);
            EnemyAI allyB = create(BeachEnemyKind.Shooter, center + Vector3.left * 4f);
            EnemyAI allyC = create(BeachEnemyKind.Shooter, center + Vector3.back * 6f);
            var elite = warden.gameObject.AddComponent<BeachEliteController>();
            Call(elite, "Awake");
            Call(elite, "OnEnable");
            warden.GetComponent<BeachEnemyArchetype>().ConfigureRuntimeKind(BeachEnemyKind.ConduitWarden);
            elite.Configure(BeachEnemyKind.ConduitWarden, null, null);
            Physics.SyncTransforms();
            check(elite.NodeHealth != null && elite.NodeHealth.CurrentHealth == 38f, "Conduit has a separate live external Health target");
            check(elite.NodeHealth.GetComponent<Collider>().enabled, "External node is hittable before its death callback");
            elite.Tick(2f, false);
            check(elite.SupportCount == 2, "Conduit supports at most two nearby same-squad enemies");
            Health first = allyA.GetComponent<Health>();
            float before = first.CurrentHealth;
            first.TakeDamage(20f);
            check(Mathf.Abs(first.CurrentHealth - (before - 13f)) < 0.01f, "Ally protection reduces damage by35percent");
            player.TakeDamage(20f);
            check(player.CurrentHealth == 80f, "Conduit never protects the player");
            var relayObject = new GameObject("Isolated friendly relay");
            relayObject.transform.position = center + Vector3.back * 12f;
            var relay = relayObject.AddComponent<Health>();
            relay.SetEncounterMaxHealth(100f);
            var relayCollider = relayObject.AddComponent<BoxCollider>();
            relayCollider.center = Vector3.up;
            relayCollider.size = Vector3.one * 2f;
            relay.TakeDamage(20f);
            check(relay.CurrentHealth == 80f, "Conduit never protects a facility Health object");
            allyC.ConfigureTarget(relay.transform, null);
            Physics.SyncTransforms();
            typeof(EnemyAI).GetMethod("FireAtLockedPoint", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(allyC, new object[] { relayCollider.bounds.center });
            bool realProjectile = false;
            foreach (var bolt in UnityEngine.Object.FindObjectsOfType<BeachEnemyBolt>())
            {
                var targetField = typeof(BeachEnemyBolt).GetField("target", BindingFlags.Instance | BindingFlags.NonPublic);
                if ((Transform)targetField.GetValue(bolt) != relay.transform) continue;
                realProjectile = true;
                bolt.Tick(1f);
            }

            check(realProjectile && relay.CurrentHealth < 80f, "EnemyAI fires a real swept projectile that damages the assigned native relay");
            Collider node = elite.NodeHealth.GetComponent<Collider>();
            RaycastHit hit;
            Ray shot = new Ray(node.bounds.center + Vector3.up * 3f, Vector3.down);
            check(node.Raycast(shot, out hit, 5f), "Real weapon ray intersects external node");
            check(HitscanWeapon.ApplyDamage(hit, 100f), "Existing gun damage path reaches node Health");
            check(elite.NodeHealth.IsDead && elite.SupportCount == 0 && !node.enabled, "Node death clears links and exposes the owner");
            check(warden.OperationInterrupted, "Node kill interrupts and stuns the actual EnemyAI");
            before = first.CurrentHealth;
            first.TakeDamage(20f);
            check(Mathf.Abs(first.CurrentHealth - (before - 20f)) < 0.01f, "Breaking node immediately removes ally reduction");

            Set(warden, "stunUntil", 0f);
            elite.Configure(BeachEnemyKind.ConduitWarden, null, null);
            check(elite.NodeHealth.CurrentHealth == 38f && node.enabled, "Runtime reuse restores a fresh hittable node");
            warden.GetComponent<Health>().TakeDamage(1f);
            elite.NodeHealth.TakeDamage(1f);
            check(elite.NodeHealth.CurrentHealth == 37f, "Body hit stun never grants the external node accidental invulnerability");
            Set(warden, "stunUntil", 0f);
            elite.Configure(BeachEnemyKind.ConduitWarden, null, null);
            elite.Tick(2f, false);
            warden.SetEncounterActive(false);
            check(elite.SupportCount == 0 && !elite.WarningActive, "Encounter suspension immediately clears support and warnings");
            warden.SetEncounterActive(true);
            elite.Tick(3f, false);
            Time.timeScale = 0f;
            elite.Tick(100f, false);
            check(elite.SupportCount == 0 && !elite.WarningActive, "Pause cannot preserve support or release attacks even with a supplied delta");
            Time.timeScale = timeScale;
            elite.Configure(BeachEnemyKind.Healer, null, null);
            check(!elite.enabled && !elite.OwnsMovement, "Reusing the model for an ordinary enemy releases specialist ownership");

            EnemyAI bomber = create(BeachEnemyKind.Artillery, center + Vector3.back * 8f);
            var siege = bomber.gameObject.AddComponent<BeachEliteController>();
            Call(siege, "Awake");
            Call(siege, "OnEnable");
            bomber.GetComponent<BeachEnemyArchetype>().ConfigureRuntimeKind(BeachEnemyKind.SiegeBomber);
            siege.Configure(BeachEnemyKind.SiegeBomber, null, null);
            elite.enabled = false;
            foreach (var enemy in enemies)
            {
                if (enemy != bomber) enemy.gameObject.SetActive(false);
            }

            Physics.SyncTransforms();
            siege.Tick(2f, false);
            check(siege.Phase == BeachEliteCycle.Windup && siege.WarningActive, "Bomber starts a visible locked windup");
            Vector3 safe = avatar.transform.position;
            avatar.transform.position += Vector3.right * 8f;
            float hp = player.CurrentHealth;
            siege.Tick(1.7f, false);
            check(player.CurrentHealth == hp && !siege.WarningActive, "Moving out of locked circle avoids the actual blast");
            avatar.transform.position = safe;
            siege.Configure(BeachEnemyKind.SiegeBomber, null, null);
            siege.Tick(2f, false);
            siege.Cancel();
            siege.Tick(2f, false);
            check(player.CurrentHealth == hp && !siege.WarningActive, "Interrupted bomber cannot release its canceled shot");
            siege.Configure(BeachEnemyKind.SiegeBomber, null, null);
            siege.Tick(2f, false);
            bomber.SetEncounterActive(false);
            siege.Tick(100f, false);
            check(player.CurrentHealth == hp && !siege.WarningActive, "Inactive encounter cannot release a pending bomber attack");
            bomber.SetEncounterActive(true);
            siege.Configure(BeachEnemyKind.SiegeBomber, null, null);
            siege.Tick(2f, false);
            siege.enabled = false;
            check(siege.Tick(100f, false) && player.CurrentHealth == hp && !siege.WarningActive, "Disabled specialist retains ownership and cannot fall through into ordinary gunfire");
            siege.enabled = true;
            siege.Configure(BeachEnemyKind.SiegeBomber, null, null);
            siege.Tick(2f, false);
            Time.timeScale = 0f;
            siege.Tick(100f, false);
            check(player.CurrentHealth == hp && !siege.WarningActive, "Paused pending bomber attack clears without release");
            Time.timeScale = timeScale;
            siege.Configure(BeachEnemyKind.SiegeBomber, null, null);
            siege.Tick(2f, false);
            bomber.GetComponent<Health>().RestoreChapterHealth(110f, 0f);
            siege.Tick(100f, false);
            check(player.CurrentHealth == hp && !siege.WarningActive, "Dead owner Health cannot release a pending attack");
            return "Elite runtime: " + checks + " actual Health/ray/clock/cleanup checks passed. Burrow relocation and facility target priority need NavMesh scenario checks.";
        }
        finally
        {
            Time.timeScale = timeScale;
            foreach (var enemy in enemies) if (enemy != null) Call(enemy, "OnDisable");
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
        }
    }
}
