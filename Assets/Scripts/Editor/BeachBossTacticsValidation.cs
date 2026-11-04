using System;
using System.Reflection;
using System.Collections.Generic;

public static class BeachBossTacticsValidation
{
#if UNITY_EDITOR
    public static string RunRuntime() => BeachBossRuntimeValidation.Run();
#endif

    public static string Run()
    {
        var failures = new List<string>();
        Check(failures, "stuck route expires", "AbandonRoute", "True", false, 1.5f, 2f);
        Check(failures, "progressing route kept", "AbandonRoute", "False", false, 0.5f, 2f);
        Check(failures, "arrival is not failure", "AbandonRoute", "False", true, 3f, 6f);
        Check(failures, "long route times out", "AbandonRoute", "True", false, 0.1f, 5.1f);
        Check(failures, "distant nightmare approaches", "Move", "Approach", 0, 22f, true, false, false, 1f, false, false, false);
        Check(failures, "close caster retreats", "Move", "Retreat", 1, 3f, true, false, true, 1f, false, false, false);
        Check(failures, "control dragon crosses arena", "Move", "Strafe", 2, 13f, true, false, false, 1f, false, false, false);
        Check(failures, "stalled path replans", "Move", "Reposition", 0, 15f, true, false, false, 1f, true, false, false);
        Check(failures, "lost sight seeks position", "Move", "Reposition", 1, 14f, false, false, true, 1f, false, false, false);
        Check(failures, "nightmare uses valid charge", "Attack", "HornRush", 0, 15f, true, true, false, false, 1f, -1, 0, false);
        Check(failures, "blocked charge waits for route", "Attack", "None", 0, 15f, true, false, false, false, 1f, -1, 0, false);
        Check(failures, "close nightmare punishes rear", "Attack", "TailSweep", 0, 5f, true, true, true, false, 1f, -1, 0, false);
        Check(failures, "linked soul defends", "Attack", "Guard", 1, 13f, true, true, false, true, 0.7f, -1, 0, false);
        Check(failures, "broken link soul attacks", "Attack", "Fireballs", 1, 13f, true, true, false, false, 0.7f, -1, 0, false);
        Check(failures, "repeat guard suppressed", "Attack", "Fireballs", 1, 13f, true, true, false, true, 0.7f, 9, 0, false);
        Check(failures, "cooling skill excluded", "Attack", "None", 0, 15f, true, true, false, false, 1f, -1, 2, false);
        Check(failures, "tyrant opening pursuit", "Move", "Approach", 3, 13f, true, false, false, 0.9f, false, false, false);
        Check(failures, "tyrant command phase holds range", "Move", "Strafe", 3, 13f, true, false, false, 0.5f, false, false, false);
        Check(failures, "tyrant final phase pressure", "Attack", "AirRain", 3, 22f, true, true, false, false, 0.2f, -1, 0, false);
        Check(failures, "no blind attacks", "Attack", "None", 2, 12f, false, true, false, false, 1f, -1, 0, false);
        Check(failures, "chapter4 close lesson", "Attack", "Claw", 0, 5f, true, true, false, false, 1f, -1, 0, true);
        Check(failures, "chapter4 closes seven metre attack gap", "Move", "Approach", 0, 7.5f, true, false, false, 1f, false, false, true);
        Check(failures, "single feasible claw may repeat after cooldown", "Attack", "Claw", 0, 5f, true, false, false, false, 1f, 0, 0, true);
        Check(failures, "single feasible claw still respects cooldown", "Attack", "None", 0, 5f, true, false, false, false, 1f, 0, 1, true);
        Check(failures, "single feasible rush may repeat after cooldown", "Attack", "HornRush", 0, 15f, true, true, false, false, 1f, 1, 0, false);
        Check(failures, "repeated rush still respects cooldown", "Attack", "None", 0, 15f, true, true, false, false, 1f, 1, 2, false);
        Check(failures, "distinct feasible attack preferred to repeat", "Attack", "LeapSlam", 0, 5f, true, true, false, false, 1f, 0, 0, true);
        return failures.Count == 0 ? "PASS: 27 Boss tactic cases" : "FAIL: " + string.Join("; ", failures);
    }

    private static void Check(List<string> failures, string name, string method, string expected, params object[] args)
    {
        Type rules = typeof(BeachBossController).Assembly.GetType("BeachBossTactics");
        if (rules == null)
        {
            failures.Add(name + ": rules missing");
            return;
        }

        MethodInfo entry = rules.GetMethod(method, BindingFlags.Static | BindingFlags.Public);
        string actual = entry.Invoke(null, args).ToString();
        if (actual != expected)
        {
            failures.Add(name + ": expected " + expected + ", got " + actual);
        }
    }
}

#if UNITY_EDITOR
public static partial class BeachBossRuntimeValidation
{
    private const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

    private static void Set(object owner, string name, object value)
    {
        owner.GetType().GetField(name, Hidden).SetValue(owner, value);
    }

    private static object Call(object owner, string name, params object[] arguments)
    {
        return owner.GetType().GetMethod(name, Hidden).Invoke(owner, arguments);
    }

    private static void Check(bool condition, string message, System.Collections.Generic.List<string> report)
    {
        if (!condition) throw new System.InvalidOperationException(message);
        report.Add("PASS " + message);
    }

    public static string Run()
    {
        if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Edit Mode required");
        var report = new System.Collections.Generic.List<string>();
        var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var random = UnityEngine.Random.state;
        var fixture = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
            UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Additive);
        try
        {
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(fixture);
            foreach (string path in new[] { "Assets/Gameplay/AsianCoast/TownNavMesh.asset", "Assets/Gameplay/KingdomTown/KingdomNavMesh.asset" })
            {
                var data = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.AI.NavMeshData>(path);
                Check(data != null, path + " exists", report);
                var offset = new UnityEngine.Vector3(12000f, 0f, 12000f);
                var instance = UnityEngine.AI.NavMesh.AddNavMeshData(data, offset, UnityEngine.Quaternion.identity);
                try
                {
                    Check(instance.valid, path + " registers disposable copy", report);
                    var filter = new UnityEngine.AI.NavMeshQueryFilter
                    {
                        agentTypeID = UnityEngine.AI.NavMesh.GetSettingsByIndex(0).agentTypeID,
                        areaMask = UnityEngine.AI.NavMesh.AllAreas
                    };
                    UnityEngine.Vector3 origin;
                    UnityEngine.Vector3 far;
                    FindMapPoints(filter, out origin, out far, report, path);
                    foreach (string kind in new[] { "Nightmare", "SoulEater", "TerrorBringer", "Usurper" })
                    {
                        RunActor(kind, origin, far, fixture, report, path);
                    }
                }
                finally
                {
                    instance.Remove();
                }
            }
        }
        catch (System.Exception error)
        {
            report.Add("FAIL " + error);
            System.IO.File.WriteAllText("Docs/Testing/WeaponBossAI-20261103/Boss/runtime.txt", string.Join("\n", report));
            throw;
        }
        finally
        {
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
            UnityEditor.SceneManagement.EditorSceneManager.CloseScene(fixture, true);
            UnityEngine.Random.state = random;
        }

        string result = string.Join("\n", report);
        System.IO.File.WriteAllText("Docs/Testing/WeaponBossAI-20261103/Boss/runtime.txt", result);
        return "PASS " + report.Count + " Boss runtime/map checks; " + result;
    }

    private static void FindMapPoints(UnityEngine.AI.NavMeshQueryFilter filter, out UnityEngine.Vector3 origin,
        out UnityEngine.Vector3 far, System.Collections.Generic.List<string> report, string label)
    {
        var triangulation = UnityEngine.AI.NavMesh.CalculateTriangulation();
        var points = new System.Collections.Generic.List<UnityEngine.Vector3>();
        int stride = System.Math.Max(3, triangulation.indices.Length / 300 / 3 * 3);
        for (int i = 0; i + 2 < triangulation.indices.Length; i += stride)
        {
            UnityEngine.Vector3 center = (triangulation.vertices[triangulation.indices[i]]
                + triangulation.vertices[triangulation.indices[i + 1]] + triangulation.vertices[triangulation.indices[i + 2]]) / 3f;
            if (center.x < 10000f || center.z < 10000f) continue;
            UnityEngine.AI.NavMeshHit ground;
            if (UnityEngine.AI.NavMesh.SamplePosition(center, out ground, 1f, filter)) points.Add(ground.position);
        }

        Check(points.Count > 2, label + " actual-map triangles available at isolated offset", report);
        origin = points[0];
        far = points[0];
        bool foundRange = false;
        bool foundDetour = false;
        var route = new UnityEngine.AI.NavMeshPath();
        foreach (UnityEngine.Vector3 from in points)
        {
            foreach (UnityEngine.Vector3 to in points)
            {
                float distance = UnityEngine.Vector3.Distance(from, to);
                if (distance < 19f || distance > 28f || UnityEngine.Mathf.Abs(to.y - from.y) > 1f) continue;
                if (!UnityEngine.AI.NavMesh.CalculatePath(from, to, filter, route)
                    || route.status != UnityEngine.AI.NavMeshPathStatus.PathComplete) continue;
                UnityEngine.AI.NavMeshHit edge;
                bool blocked = UnityEngine.AI.NavMesh.Raycast(from, to, out edge, filter);
                if (!blocked && !foundRange)
                {
                    origin = from;
                    far = to;
                    foundRange = true;
                }

                if (blocked && route.corners.Length > 2) foundDetour = true;
                if (foundRange && foundDetour) break;
            }

            if (foundRange && foundDetour) break;
        }

        Check(foundRange, label + " reachable near/far runtime fixture positions", report);
        Check(foundDetour, label + " blocked direct corridor has a complete route around actual map geometry", report);
    }

    private static void RunActor(string kind, UnityEngine.Vector3 origin, UnityEngine.Vector3 far,
        UnityEngine.SceneManagement.Scene scene, System.Collections.Generic.List<string> report, string map)
    {
        string label = map + " / " + kind;
        var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/Gameplay/BossDragons/Dragon" + kind + "_Boss.prefab");
        Check(prefab != null, label + " authored prefab exists", report);
        var actor = (UnityEngine.GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(prefab, scene);
        var target = new UnityEngine.GameObject("Disposable observed player");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(target, scene);
        try
        {
            foreach (var behaviour in actor.GetComponentsInChildren<UnityEngine.MonoBehaviour>())
            {
                behaviour.enabled = false;
            }

            actor.transform.position = origin;
            actor.transform.rotation = UnityEngine.Quaternion.LookRotation(far - origin);
            var playerHealth = target.AddComponent<Health>();
            playerHealth.SetEncounterMaxHealth(100f);
            var capsule = target.AddComponent<UnityEngine.CapsuleCollider>();
            capsule.center = UnityEngine.Vector3.up;
            target.transform.position = far;
            var ai = actor.GetComponent<EnemyAI>();
            Call(ai, "Awake");
            ai.ConfigureTarget(target.transform, null);
            var boss = actor.GetComponent<BeachBossController>();
            var animator = (UnityEngine.Animator)typeof(BeachBossController).GetField("dragonAnimator", Hidden).GetValue(boss);
            animator.Rebind();
            animator.Update(0f);
            boss.Configure(kind == "Nightmare" ? 1 : kind == "SoulEater" ? 2 : 3, target.transform, null, null, 15);
            var agent = actor.GetComponent<UnityEngine.AI.NavMeshAgent>();
            agent.enabled = false;
            // Actual map topology is checked above; native agent frame simulation requires Play Mode.
            UnityEngine.Physics.SyncTransforms();
            Set(boss, "nextPulse", 1000f);
            boss.TickEncounter(10f, 0.2f);
            Check(boss.LastMovementDecision == BeachBossMove.Approach, label + " actual TickEncounter approaches distant target", report);
            target.transform.position = origin + (far - origin).normalized * (kind == "Nightmare" ? 5f : 3f);
            Set(boss, "nextTacticalThink", 0f);
            Set(boss, "tacticalRetryAt", 0f);
            UnityEngine.Physics.SyncTransforms();
            boss.TickEncounter(11f, 0.2f);
            Check(boss.LastMovementDecision == (kind == "Nightmare" ? BeachBossMove.Strafe : BeachBossMove.Retreat),
                label + " actual TickEncounter changes intent at close distance", report);
            Call(boss, "BeginDragonSkill", BeachDragonSkill.Claw);
            UnityEngine.Quaternion locked = actor.transform.rotation;
            target.transform.position = origin - (far - origin).normalized * 5f;
            boss.TickEncounter(12f, 0.2f);
            Check(boss.Telegraphing && UnityEngine.Quaternion.Angle(locked, actor.transform.rotation) < 0.01f,
                label + " committed warning keeps facing despite target moving behind", report);
            Call(boss, "BeginDragonRecovery");
            boss.TickEncounter(13f, 1f);
            Check(boss.DragonActionActive && boss.MovementIntent == BeachBossMove.Hold,
                label + " fixed recovery remains stationary before duration", report);
            boss.TickEncounter(13.6f, 0.6f);
            Check(!boss.DragonActionActive, label + " recovery releases after fixed duration", report);
            Call(boss, "BeginDragonSkill", BeachDragonSkill.Claw);
            boss.TickEncounter(14f, 0f);
            Check(!boss.Telegraphing && !boss.DragonActionActive, label + " pause cancels warning and commitment", report);
            Call(boss, "BeginDragonSkill", BeachDragonSkill.Claw);
            boss.Health.TakeDamage(boss.Health.MaxHealth + 1f);
            boss.TickEncounter(15f, 0.2f);
            Check(!boss.DragonActionActive && !boss.OwnsTacticalMovement, label + " death releases tactical ownership", report);
            boss.Configure(1, target.transform, null, null, 4);
            Check(boss.ArmorBreaks == 0 && boss.Health.MaxHealth == BeachBossController.MaxHealthFor(1, 4)
                && boss.DirectDamageFactor == 0.4f && boss.CanReceiveGuardHealing,
                label + " reset preserves chapter4 durability and uncapped relief healing", report);
            if (kind == "Nightmare")
            {
                target.transform.position = origin + (far - origin).normalized * 7.5f;
                actor.transform.rotation = UnityEngine.Quaternion.LookRotation(far - origin);
                Set(boss, "nextTacticalThink", 0f);
                Set(boss, "nextPulse", 1000f);
                UnityEngine.Physics.SyncTransforms();
                boss.TickEncounter(20f, 0.2f);
                Check(boss.LastMovementDecision == BeachBossMove.Approach,
                    label + " chapter4 runtime closes 7.5m gap instead of holding indefinitely", report);
                Set(boss, "tacticalObserved", origin + (far - origin).normalized * 5f);
                Set(boss, "tacticalVisible", true);
                Set(boss, "lastTacticalSkill", 0);
                Check((BeachBossAttack)Call(boss, "SelectTacticalAttack", 21f) == BeachBossAttack.Claw,
                    label + " runtime repeats only feasible claw after cooldown", report);
                var cooldowns = (float[])typeof(BeachBossController).GetField("tacticalSkillReady", Hidden).GetValue(boss);
                cooldowns[0] = 23f;
                Check((BeachBossAttack)Call(boss, "SelectTacticalAttack", 22f) == BeachBossAttack.None,
                    label + " runtime repeat cannot bypass claw cooldown", report);
                Check((BeachBossAttack)Call(boss, "SelectTacticalAttack", 23f) == BeachBossAttack.Claw,
                    label + " runtime resumes feasible claw when cooldown expires", report);
            }

            boss.Health.TakeDamage(boss.Health.MaxHealth * 0.26f);
            Check(boss.ArmorStunned && boss.ArmorStunRemaining == 4f && boss.DirectDamageFactor == 1f,
                label + " chapter4 threshold still opens full four-second window", report);
            boss.SetEncounterActive(false);
            Check(!boss.Telegraphing && !boss.DragonActionActive, label + " suspension clears pending skills", report);
            boss.Configure(2, target.transform, null, null, 15);
            if (kind == "SoulEater")
            {
                boss.Health.TakeDamage(boss.Health.MaxHealth * 0.3f);
                boss.Health.Heal(boss.Health.MaxHealth * 0.13f);
                Check(!boss.CanReceiveGuardHealing, label + " accumulated guard healing is bounded", report);
            }

            Check(ai.EffectiveBurstCount >= 1 && ai.EffectiveFireInterval > 0f,
                label + " existing ranged cadence remains configured", report);
            Set(boss, "usesDragonRig", false);
            Check(!boss.OwnsCombat, label + " legacy ranged Boss keeps ordinary combat ownership", report);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(actor);
            UnityEngine.Object.DestroyImmediate(target);
        }
    }
}
#endif
