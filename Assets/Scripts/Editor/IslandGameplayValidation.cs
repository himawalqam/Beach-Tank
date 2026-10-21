using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Deterministic Edit Mode checks. Never runs or modifies the live player's health.
/// </summary>
public static class IslandGameplayValidation
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [MenuItem("Tools/Combat/Validate Island Gameplay (No Play Mode)")]
    private static void MenuRun() => Debug.Log(Run());

    public static string Run()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Edit Mode required");
        var original = SceneManager.GetActiveScene();
        var zone = UnityEngine.Object.FindObjectOfType<WaterRefugeZone>();
        var arena = UnityEngine.Object.FindObjectOfType<ArenaBoundary>();
        Check(zone != null && arena != null, "Environment bindings");
        Physics.SyncTransforms();
        Vector3 wet = Vector3.zero;
        Vector3 dry = Vector3.zero;
        bool hasWet = false;
        bool hasDry = false;
        foreach (Vector3 point in NavMesh.CalculateTriangulation().vertices)
        {
            if (!arena.Contains(point, 2f)) continue;
            if (zone.ContainsFeet(point + Vector3.up * 0.08f))
            {
                wet = point + Vector3.up * 0.08f;
                hasWet = true;
            }
            else
            {
                dry = point + Vector3.up * 0.08f;
                hasDry = true;
            }
        }

        Check(hasWet && hasDry, "Actual water mesh distinguishes wet / dry NavMesh");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var ownedMeshes = new List<Mesh>();
        var enemies = new List<EnemyAI>();
        var randomState = UnityEngine.Random.state;
        int checks = 2;
        try
        {
            SceneManager.SetActiveScene(scene);
            var player = new GameObject("SyntheticPlayer");
            player.layer = 29;
            var controller = player.AddComponent<CharacterController>();
            var health = player.AddComponent<Health>();
            Invoke(health, "Awake");
            var refuge = player.AddComponent<PlayerWaterRefuge>();
            var settings = new SerializedObject(refuge);
            settings.FindProperty("waterZone").objectReferenceValue = zone;
            settings.FindProperty("arena").objectReferenceValue = arena;
            settings.ApplyModifiedPropertiesWithoutUndo();
            Invoke(refuge, "Awake");
            Invoke(refuge, "OnEnable");
            Check(!refuge.RecoveryUnlocked, "Water recovery starts locked");
            checks++;
            refuge.UnlockRecoveryForRun();
            health.TakeDamage(50f);
            float testTime = Time.time + 100f;
            refuge.TickRecovery(wet, testTime, 1f);
            Check(refuge.IsHidden && !refuge.IsHealing && health.CurrentHealth == 50f, "Entry delay / cover");
            checks++;
            refuge.TickRecovery(wet, testTime + 1f, 1f);
            Check(!refuge.IsHealing && health.CurrentHealth == 50f, "No immediate heal");
            checks++;
            refuge.TickRecovery(wet, testTime + 2f, 1f);
            Check(refuge.IsHealing && Mathf.Approximately(health.CurrentHealth, 50.5f), "0.5 percent max health per second");
            checks++;
            float value = health.CurrentHealth;
            refuge.TickRecovery(dry, testTime + 3f, 10f);
            Check(!refuge.IsHidden && !refuge.IsHealing && health.CurrentHealth == value, "Leave water stops healing");
            checks++;
            refuge.TickRecovery(wet, testTime + 4f, 1f);
            Check(!refuge.IsHealing, "Re-entry starts new delay");
            checks++;
            // Use actual Time.time for a damage callback followed by deterministic ticks.
            refuge.TickRecovery(dry, Time.time, 0f);
            refuge.TickRecovery(wet, Time.time, 0f);
            health.TakeDamage(1f);
            value = health.CurrentHealth;
            refuge.TickRecovery(wet, Time.time + 3f, 1f);
            Check(!refuge.IsHealing && health.CurrentHealth == value, "Damage pauses healing for 4 seconds");
            checks++;
            refuge.TickRecovery(wet, Time.time + 4.1f, 1f);
            Check(refuge.IsHealing, "Recovery resumes after damage delay");
            checks++;
            health.Heal(1000f);
            Check(health.CurrentHealth == health.MaxHealth, "Healing capped at max");
            checks++;
            refuge.TickRecovery(wet, Time.time + 5f, 1f);
            Check(refuge.IsHidden && !refuge.IsHealing, "Full HP retains cover but hides healing FX");
            checks++;
            Check(health.Heal(-10f) == 0f && health.Heal(float.NaN) == 0f, "Invalid healing rejected");
            checks++;
            var surface = zone.SurfaceProbe;
            RaycastHit surfaceHit;
            Check(
                surface.Raycast(
                    new Ray(new Vector3(wet.x, surface.bounds.max.y + 2f, wet.z), Vector3.down),
                    out surfaceHit,
                    20f
                ),
                "Surface probe raycast"
            );
            checks++;
            Vector3 atSurface = new Vector3(wet.x, surfaceHit.point.y, wet.z);
            Check(!zone.ContainsFeet(atSurface + Vector3.up * 0.2f), "Above water is not hidden");
            checks++;
            Check(
                !zone.ContainsFeet(atSurface - Vector3.up * 0.02f) && zone.ContainsFeet(atSurface - Vector3.up * 0.02f, true),
                "Shoreline hysteresis"
            );
            checks++;
            Check(Physics.GetIgnoreCollision(controller, surface), "Water probe cannot support / block player");
            checks++;
            Check((Physics.DefaultRaycastLayers & (1 << surface.gameObject.layer)) == 0, "Water probe excluded from shots");
            checks++;
            Vector3 origin = new Vector3(10000f, 10000f, 10000f);
            player.transform.position = origin + Vector3.forward * 6f;
            // A synthetic CharacterController has bounds but is not queryable until Play Mode.
            // A child hitbox validates perception without changing the live player's controller.
            var hitbox = new GameObject("SyntheticPlayerHitbox").AddComponent<BoxCollider>();
            hitbox.gameObject.layer = 29;
            hitbox.transform.SetParent(player.transform, false);
            hitbox.size = new Vector3(1f, 2f, 1f);
            Physics.SyncTransforms();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemy/Swarm08.prefab");
            Check(prefab != null, "Enemy prefab available");
            checks++;
            for (int i = 0; i < 9; i++)
            {
                var go = UnityEngine.Object.Instantiate(prefab, origin + Vector3.right * i * 3f, Quaternion.identity);
                var enemy = go.GetComponent<EnemyAI>();
                Invoke(go.GetComponent<Health>(), "Awake");
                Invoke(enemy, "Awake");
                Invoke(enemy, "OnEnable");
                enemy.ConfigureTarget(player.transform, refuge);
                // The user's serialized combat mask deliberately excludes test layer 29.
                // Expand only the synthetic enemy's mask, never the actual prefab.
                var enemySettings = new SerializedObject(enemy);
                enemySettings.FindProperty("hitMask").intValue |= 1 << 29;
                enemySettings.ApplyModifiedPropertiesWithoutUndo();
                typeof(EnemyAI).GetField("playerCollider", Private).SetValue(enemy, hitbox);
                enemies.Add(enemy);
            }

            Check(
                enemies[0].TacticalRole != enemies[1].TacticalRole && enemies[1].TacticalRole != enemies[2].TacticalRole,
                "Three tactical roles distributed"
            );
            checks++;
            var first = enemies[0].GetComponent<NavMeshAgent>();
            var second = enemies[1].GetComponent<NavMeshAgent>();
            Check(first.baseOffset < 2f && second.baseOffset < 2f, "Serialized 5m flight override removed");
            checks++;
            Check(
                !Mathf.Approximately(first.baseOffset, second.baseOffset) && !Mathf.Approximately(first.speed, second.speed),
                "Per-instance height and speed variation"
            );
            checks++;
            Check(first.avoidancePriority != second.avoidancePriority, "Independent avoidance priorities");
            checks++;
            Vector3 slotA = EnemyTactics.Slot(Vector3.zero, 0, 6f, 0f);
            Vector3 slotB = EnemyTactics.Slot(Vector3.zero, 1, 6f, 0f);
            Check(Vector3.Distance(slotA, slotB) > 5f, "Distinct approach slots instead of player-centered stack");
            checks++;
            Vector3 separation = EnemyTactics.Separation(Vector3.zero, Vector3.right, 1, 2, 2.4f);
            Check(separation.x < 0f, "Neighbor repulsion direction");
            checks++;
            Check(EnemyTactics.Separation(Vector3.zero, Vector3.right * 5f, 1, 2, 2.4f) == Vector3.zero, "Distant enemies do not repel");
            checks++;
            Check(
                (EnemyTactics.Separation(Vector3.zero, Vector3.zero, 1, 2, 2.4f) + EnemyTactics.Separation(Vector3.zero, Vector3.zero, 2, 1, 2.4f)).sqrMagnitude < 0.0001f,
                "Coincident enemies choose opposite separation"
            );
            checks++;
            var ai = enemies[0];
            // Use a synthetic fire point to isolate perception from prefab muzzle geometry.
            var muzzle = new GameObject("TestMuzzle").transform;
            muzzle.SetParent(ai.transform, false);
            muzzle.position = origin + Vector3.up;
            typeof(EnemyAI).GetField("firePoint", Private).SetValue(ai, muzzle);
            refuge.TickRecovery(dry, 200f, 0f);
            Physics.SyncTransforms();
            var see = typeof(EnemyAI).GetMethod("CanSeePlayer", Private);
            RaycastHit sightHit;
            int sightMask = (LayerMask)typeof(EnemyAI).GetField("hitMask", Private).GetValue(ai);
            bool rayFound = new HitscanWeapon().TryGetHit(
                new Ray(muzzle.position, hitbox.bounds.center - muzzle.position),
                20f,
                sightMask,
                ai.transform,
                out sightHit
            );
            Check(
                (bool)see.Invoke(ai, new object[] { false }),
                "Unobstructed land player visible: hidden=" + refuge.IsHidden + " bounds=" + controller.bounds + " mask=" + sightMask + " ray=" + rayFound + " collider=" + (rayFound ? sightHit.collider.name : "none")
            );
            checks++;
            Vector3 allyPosition = enemies[1].transform.position;
            enemies[1].transform.position = origin + Vector3.forward * 3f;
            Physics.SyncTransforms();
            Check((bool)see.Invoke(ai, new object[] { false }), "Ally does not erase acquired target");
            checks++;
            Check(
                (bool)typeof(EnemyAI).GetMethod("AllyBlocksFire", Private).Invoke(ai, null),
                "Ally blocks shooting and requests flank reposition"
            );
            checks++;
            enemies[1].transform.position = allyPosition;
            Physics.SyncTransforms();
            var wall = new GameObject("LOSBlocker").AddComponent<BoxCollider>();
            wall.transform.position = origin + Vector3.forward * 3f + Vector3.up;
            wall.size = new Vector3(3f, 3f, 0.5f);
            Physics.SyncTransforms();
            Check(!(bool)see.Invoke(ai, new object[] { false }), "Opaque walls block enemy vision");
            checks++;
            wall.enabled = false;
            Physics.SyncTransforms();
            refuge.TickRecovery(wet, 201f, 0f);
            Check(refuge.IsInWater && (bool)see.Invoke(ai, new object[] { false }), "Water enemy sees player in water with clear LOS");
            checks++;
            var schedule = (EnemyShotSchedule)typeof(EnemyAI).GetField("attackSchedule", Private).GetValue(ai);
            schedule.Reset(Time.time);
            schedule.TryBegin(Time.time, 2f, 10f, hitbox.bounds.center);
            typeof(EnemyAI).GetField("nextThink", Private).SetValue(ai, float.PositiveInfinity);
            Invoke(ai, "Update");
            Check(schedule.IsPending, "Water enemy keeps its pending attack after player enters water");
            checks++;
            var fire = typeof(EnemyAI).GetMethod("FireAtLockedPoint", Private);
            value = health.CurrentHealth;
            fire.Invoke(ai, new object[] { hitbox.bounds.center });
            foreach (var filter in ai.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh != null && !AssetDatabase.Contains(filter.sharedMesh) && !ownedMeshes.Contains(filter.sharedMesh))
                {
                    ownedMeshes.Add(filter.sharedMesh);
                }
            }

            Check(Mathf.Approximately(health.CurrentHealth, value - 10f), "Water enemy applies one configured shot of damage in water");
            checks++;
            refuge.TickRecovery(wet, Time.time + 3f, 1f);
            Check(!refuge.IsHealing, "Water enemy damage still interrupts recovery");
            checks++;
            wall.enabled = true;
            Physics.SyncTransforms();
            Check(!(bool)see.Invoke(ai, new object[] { false }), "Water enemy still needs unobstructed line of sight");
            checks++;
            wall.enabled = false;
            Physics.SyncTransforms();
            // Exercise the same AI with the real land prefab's habitat configuration.
            var landHabitat = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemy/Swarm09PA.prefab").GetComponent<EnemyHabitat>();
            var habitatField = typeof(EnemyAI).GetField("habitat", Private);
            var waterHabitat = (EnemyHabitat)habitatField.GetValue(ai);
            habitatField.SetValue(ai, landHabitat);
            Check(!(bool)see.Invoke(ai, new object[] { false }), "Water still conceals player from land enemy");
            checks++;
            value = health.CurrentHealth;
            fire.Invoke(ai, new object[] { hitbox.bounds.center });
            Check(health.CurrentHealth == value, "Land enemy cannot release damage through water cover");
            checks++;
            Invoke(ai, "Update");
            Check(!schedule.IsPending, "Land enemy cancels pending attack on water entry");
            checks++;
            refuge.TickRecovery(dry, Time.time + 4f, 0f);
            Check((bool)see.Invoke(ai, new object[] { false }), "Land enemy reacquires player after leaving water");
            checks++;
            refuge.TickRecovery(wet, Time.time + 5f, 0f);
            habitatField.SetValue(ai, waterHabitat);
            var director = new GameObject("SyntheticDirector").AddComponent<EnemyDirector>();
            var waterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemy/Swarm08.prefab");
            var landPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemy/Swarm09PA.prefab");
            typeof(EnemyDirector).GetField("enemyPrefabs", Private).SetValue(director, new[] { waterPrefab, landPrefab });
            typeof(EnemyDirector).GetField("habitatSettings", Private).SetValue(director, new[] { waterHabitat, landHabitat });
            typeof(EnemyDirector).GetField("refuge", Private).SetValue(director, refuge);
            foreach (var enemy in enemies)
            {
                Invoke(enemy, "OnDisable");
            }

            var canSpawn = typeof(EnemyDirector).GetMethod("CanSpawn", Private);
            Check(
                (bool)canSpawn.Invoke(director, new object[] { 0 }) && !(bool)canSpawn.Invoke(director, new object[] { 1 }),
                "While in water, water spawning continues and land spawning pauses"
            );
            checks++;
            refuge.TickRecovery(dry, Time.time + 6f, 0f);
            Check(
                (bool)canSpawn.Invoke(director, new object[] { 0 }) && (bool)canSpawn.Invoke(director, new object[] { 1 }),
                "Both habitats can spawn after leaving water"
            );
            checks++;
            Vector3 outside = arena.PlayableBounds.max + new Vector3(10f, 0f, 10f);
            Check(!arena.Contains(outside) && arena.Contains(arena.Clamp(outside, 2f)), "Navigation / spawn boundary clamp");
            checks++;
            var boundaryRoot = arena.transform;
            int walls = 0;
            foreach (var collider in boundaryRoot.GetComponentsInChildren<BoxCollider>())
            {
                if (!collider.name.StartsWith("Boundary")) continue;
                Check(!collider.isTrigger && collider.size.y > 10f, "Solid tall wall");
                walls++;
            }

            Check(walls == 4, "Four scene boundary walls");
            checks++;
            RaycastHit boundaryHit;
            var bounds = arena.PlayableBounds;
            Check(
                Physics.Raycast(
                    new Ray(new Vector3(bounds.center.x, bounds.max.y + 1f, bounds.center.z), Vector3.right),
                    out boundaryHit,
                    bounds.size.x,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                ) && boundaryHit.collider.name == "BoundaryEast",
                "Boundary physically blocks outward ray"
            );
            checks++;
            health.TakeDamage(1000f);
            Check(health.IsDead && health.Heal(100f) == 0f, "Dead player cannot be resurrected by water");
            checks++;
            refuge.TickRecovery(wet, 1000f, 10f);
            Check(!refuge.IsHealing && !refuge.IsHidden, "Death clears recovery / cover");
            checks++;
            var visual = player.AddComponent<RegenerationFeedback>();
            var vs = new SerializedObject(visual);
            vs.FindProperty("effectMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/HitscanFeedback.mat");
            vs.ApplyModifiedPropertiesWithoutUndo();
            visual.Initialize();
            ownedMeshes.Add(player.GetComponentInChildren<MeshFilter>(true).sharedMesh);
            int count = player.GetComponentsInChildren<Transform>(true).Length;
            for (int i = 0; i < 100; i++)
            {
                visual.SetHealing(true, origin);
            }

            Check(
                player.GetComponentsInChildren<Transform>(true).Length == count && player.GetComponentsInChildren<Renderer>(true).Length == 4,
                "Recovery reuses four renderers"
            );
            checks++;
            visual.SetHealing(false, origin);
            Check(!player.transform.Find("RecoveryVisuals").gameObject.activeSelf, "Recovery visuals stop immediately");
            checks++;
            return "Island gameplay: " + checks + " editor checks passed; no Play Mode. Live navigation / pacing still require player test.";
        }
        finally
        {
            foreach (EnemyAI enemy in enemies)
            {
                if (enemy != null)
                {
                    Invoke(enemy, "OnDisable");
                }
            }

            foreach (Mesh mesh in ownedMeshes)
            {
                if (mesh != null)
                {
                    UnityEngine.Object.DestroyImmediate(mesh);
                }
            }

            UnityEngine.Random.state = randomState;
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
            Physics.SyncTransforms();
        }
    }

    private static void Invoke(object target, string method) => target.GetType().GetMethod(method, Private).Invoke(target, null);

    private static void Check(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException("Island check failed: " + label);
    }
}
