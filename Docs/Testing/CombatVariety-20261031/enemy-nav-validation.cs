// External, in-memory Editor fixture. No Play Mode, scene saving, asset changes or saves.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public static class BeachEliteNavValidation
{
    private static readonly BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private static int checks;
    private static List<string> report;

    private static void Check(bool value, string message)
    {
        checks++;
        if (!value) throw new Exception(message);
    }

    private static object Call(object target, string name, params object[] arguments)
    {
        return target.GetType().GetMethod(name, Hidden).Invoke(target, arguments);
    }

    private static void Set(object target, string name, object value)
    {
        target.GetType().GetField(name, Hidden).SetValue(target, value);
    }

    private static T Get<T>(object target, string name)
    {
        return (T)target.GetType().GetField(name, Hidden).GetValue(target);
    }

    private static EnemyAI Create(BeachEnemyKind model, Transform host, Vector3 position)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/TacticalEnemies/" + model + ".prefab");
        Check(prefab != null, "Authored model " + model);
        var root = UnityEngine.Object.Instantiate(prefab);
        root.transform.SetParent(host, true);
        var agent = root.GetComponent<NavMeshAgent>();
        agent.enabled = false;
        root.transform.position = position;
        var ai = root.GetComponent<EnemyAI>();
        Call(ai, "Awake");
        Call(ai, "OnEnable");
        Call(root.GetComponent<BeachEnemyArchetype>(), "Awake");
        var status = root.GetComponent<BeachEnemyStatus>();
        if (status != null) Call(status, "Awake");
        root.GetComponent<Health>().ResetHealth();
        var animator = root.GetComponent<Animator>();
        animator.Rebind();
        animator.Update(0f);
        return ai;
    }

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Edit Mode required");
        checks = 0;
        report = new List<string>();
        Scene original = SceneManager.GetActiveScene();
        foreach (string path in new[] { BeachEditorAssets.BattleScene, BeachEditorAssets.KingdomScene })
        {
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            GameObject host = null;
            EnemyAI ai = null;
            try
            {
                host = new GameObject("Temporary actual NavMesh Hunter validation");
                var playerObject = new GameObject("Temporary Hunter target");
                playerObject.transform.SetParent(host.transform, false);
                var water = playerObject.AddComponent<PlayerWaterRefuge>();
                var player = playerObject.GetComponent<Health>();
                player.SetEncounterMaxHealth(100f);
                var zone = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<WaterRefugeZone>(true)).FirstOrDefault();
                var arena = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ArenaBoundary>(true)).FirstOrDefault();
                water.BindEnvironment(zone, arena);
                var layout = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachTownLayout>(true)).FirstOrDefault();
                var candidatePoints = new List<Vector3>();
                if (layout != null) foreach (var region in layout.Regions) candidatePoints.AddRange(region.objectivePoints);
                var mesh = NavMesh.CalculateTriangulation();
                for (int v = 0; v < mesh.vertices.Length; v += Math.Max(1, mesh.vertices.Length / 180)) candidatePoints.Add(mesh.vertices[v]);
                ai = Create(BeachEnemyKind.Leaper, host.transform, candidatePoints[0]);
                var agent = ai.GetComponent<NavMeshAgent>();
                var elite = ai.gameObject.AddComponent<BeachEliteController>();
                Call(elite, "Awake");
                Call(elite, "OnEnable");
                ai.ConfigureTarget(player.transform, water);
                ai.GetComponent<BeachEnemyArchetype>().ConfigureRuntimeKind(BeachEnemyKind.BurrowHunter);
                elite.Configure(BeachEnemyKind.BurrowHunter, null, water);
                agent.enabled = true;
                Vector3 start = Vector3.zero, targetPoint = Vector3.zero, endpoint = Vector3.zero;
                bool found = false;
                int attempts = 0;
                int sampled = 0, allowed = 0, warped = 0;
                foreach (var desired in candidatePoints)
                {
                    NavMeshHit source;
                    if (!NavMesh.SamplePosition(desired, out source, 2f, agent.areaMask)) continue;
                    sampled++;
                    if (!ai.HabitatSettings.Allows(source.position, zone, arena)) continue;
                    allowed++;
                    if (!agent.Warp(source.position)) continue;
                    warped++;
                    for (int angle = 0; angle < 8; angle++)
                    {
                        attempts++;
                        float radians = angle * Mathf.PI / 4f;
                        NavMeshHit targetGround;
                        Vector3 desiredTarget = source.position + new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians)) * 9f;
                        if (!NavMesh.SamplePosition(desiredTarget, out targetGround, 2f, agent.areaMask) || !ai.HabitatSettings.Allows(targetGround.position, zone, arena)) continue;
                        player.transform.position = targetGround.position;
                        Physics.SyncTransforms();
                        object[] arguments = { player, Vector3.zero };
                        if (!(bool)Call(elite, "TryBurrowPoint", arguments)) continue;
                        start = source.position;
                        targetPoint = targetGround.position;
                        endpoint = (Vector3)arguments[1];
                        found = true;
                        break;
                    }
                    if (found) break;
                }

                report.Add(path + " diagnostic vertices=" + mesh.vertices.Length + " candidates=" + candidatePoints.Count + " samples=" + sampled + " allowed=" + allowed + " warped=" + warped + " agentEnabled=" + agent.enabled + " nativeBound=" + agent.isOnNavMesh);
                if (!found && allowed > 0 && warped == 0)
                {
                    CheckUnboundMode(path, candidatePoints, ai, elite, player, water, zone, arena);
                    report.Add(path + " NOT_VALIDATED native TryBurrowPoint/Warp: enabled Editor agent never binds to scene NavMesh outside Play Mode.");
                    continue;
                }
                Check(found, path + " has an actual viable TryBurrowPoint landing; attempts=" + attempts);
                Check(agent.isOnNavMesh && ai.HabitatSettings.Allows(endpoint, zone, arena), "Hunter source and endpoint use actual dry scene NavMesh");
                var originalRenderers = ai.GetComponentsInChildren<Renderer>().Where(r => r.GetComponentInParent<BeachAttackWarning>() == null).ToArray();
                var originalVisibility = originalRenderers.Select(r => r.enabled).ToArray();
                var originalColliders = ai.GetComponentsInChildren<Collider>();
                var originalCollision = originalColliders.Select(c => c.enabled).ToArray();
                Action restored = () =>
                {
                    Check(originalRenderers.Select((r, i) => r.enabled == originalVisibility[i]).All(v => v), "Body renderers restore after transit or cancellation");
                    Check(originalColliders.Select((c, i) => c.enabled == originalCollision[i]).All(v => v), "Body colliders restore after transit or cancellation");
                };
                Action reset = () =>
                {
                    ai.SetEncounterActive(true);
                    Set(ai, "stunUntil", 0f);
                    Set(ai, "currentState", EnemyAI.AIState.Patrol);
                    player.RestoreChapterHealth(100f, 100f);
                    player.transform.position = targetPoint;
                    agent.Warp(start);
                    ai.ConfigureTarget(player.transform, water);
                    Set(ai, "visible", true);
                    Set(ai, "lastSeenPoint", targetPoint);
                    Set(ai, "lastSeenAt", Time.time);
                    elite.Configure(BeachEnemyKind.BurrowHunter, null, water);
                    Physics.SyncTransforms();
                    elite.Tick(2f, false);
                    Check(elite.Phase == BeachEliteCycle.Windup && elite.WarningActive, "Hunter begins its visible endpoint windup");
                };
                reset();
                Vector3 locked = Get<Vector3>(elite, "lockedPoint");
                elite.Tick(1.29f, false);
                Check(elite.Phase == BeachEliteCycle.Windup && Vector3.Distance(ai.transform.position, start) < 0.15f, "1.3s windup does not move or release early");
                elite.Tick(0.02f, false);
                Check(elite.Phase == BeachEliteCycle.Travelling && elite.WarningActive, "Windup transitions to marked underground travel");
                Check(!originalRenderers.Any(r => r.enabled) && !originalColliders.Any(c => c.enabled), "Underground transit hides real body and collision");
                elite.Tick(0.54f, false);
                Check(elite.Phase == BeachEliteCycle.Travelling, "0.55s underground travel cannot erupt early");
                elite.Tick(0.02f, false);
                Check(elite.Phase == BeachEliteCycle.Recovery && !elite.WarningActive, "Eruption clears warning and opens recovery");
                Vector3 landed = ai.transform.position; landed.y = locked.y;
                Check(Vector3.Distance(landed, locked) < 0.15f && agent.isOnNavMesh, "Actual NavMeshAgent.Warp reaches the locked endpoint");
                Check(player.CurrentHealth == 80f, "One actual eruption applies20damage to a target in its warning radius");
                elite.Tick(0.2f, false);
                Check(player.CurrentHealth == 80f, "Recovery cannot duplicate eruption damage");
                restored();

                reset();
                locked = Get<Vector3>(elite, "lockedPoint");
                player.transform.position = start;
                Physics.SyncTransforms();
                elite.Tick(1.31f, false);
                elite.Tick(0.56f, false);
                landed = ai.transform.position; landed.y = locked.y;
                Check(Vector3.Distance(landed, locked) < 0.15f, "Moving target cannot drag the locked destination");
                Check(player.CurrentHealth == 100f, "Leaving the locked danger circle avoids actual eruption damage");
                restored();

                reset();
                elite.Tick(1.31f, false);
                ai.InterruptAttack(0.7f);
                elite.Tick(100f, false);
                Check(!elite.WarningActive && player.CurrentHealth == 100f && Vector3.Distance(ai.transform.position, start) < 0.15f, "Interrupting underground transit cancels relocation and damage");
                restored();

                reset();
                elite.Tick(1.31f, false);
                ai.SetEncounterActive(false);
                elite.Tick(100f, false);
                Check(!elite.WarningActive && player.CurrentHealth == 100f, "Field-rest suspension cancels underground action");
                restored();

                reset();
                elite.Tick(1.31f, false);
                elite.enabled = false;
                Call(elite, "OnDisable");
                elite.Tick(100f, false);
                Check(!elite.WarningActive && player.CurrentHealth == 100f, "Disabling specialist cancels underground action");
                restored();
                report.Add(path + " PASS actual source=" + start + " target=" + targetPoint + " endpoint=" + endpoint + " searchAttempts=" + attempts);
            }
            catch (Exception exception)
            {
                report.Add(path + " FAIL " + exception.GetBaseException());
            }
            finally
            {
                if (ai != null) Call(ai, "OnDisable");
                if (host != null) UnityEngine.Object.DestroyImmediate(host);
                SceneManager.SetActiveScene(original);
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }
        report.Add(checks + " actual NavMesh/Health/warning/cleanup checks; failures=" + report.Count(r => r.Contains(" FAIL ")));
        File.WriteAllLines("Docs/Testing/CombatVariety-20261031/enemy-nav-results.txt", report.ToArray());
        return string.Join("\n", report.ToArray());
    }

    private static void CheckUnboundMode(string path, List<Vector3> candidates, EnemyAI ai, BeachEliteController elite, Health player, PlayerWaterRefuge water, WaterRefugeZone zone, ArenaBoundary arena)
    {
        // Native agent registration does not run in Edit Mode. Independently exercise real
        // scene geometry, then seed the action at its already-locked windup boundary.
        // This cannot substitute for successful runtime TryBurrowPoint/Warp execution.
        var agent = ai.GetComponent<NavMeshAgent>();
        Vector3 start = Vector3.zero, target = Vector3.zero, endpoint = Vector3.zero;
        bool found = false;
        foreach (var desired in candidates)
        {
            NavMeshHit source;
            if (!NavMesh.SamplePosition(desired, out source, 2f, agent.areaMask) || !ai.HabitatSettings.Allows(source.position, zone, arena)) continue;
            for (int direction = 0; direction < 8 && !found; direction++)
            {
                float angle = direction * Mathf.PI / 4f;
                NavMeshHit targetGround;
                Vector3 to = source.position + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * 9f;
                if (!NavMesh.SamplePosition(to, out targetGround, 1f, agent.areaMask) || !ai.HabitatSettings.Allows(targetGround.position, zone, arena)) continue;
                Vector3 side = Vector3.Cross(Vector3.up, targetGround.position - source.position).normalized;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    NavMeshHit landing;
                    if (!NavMesh.SamplePosition(targetGround.position + side * sign * 1.3f, out landing, 1f, agent.areaMask)) continue;
                    if (!(bool)Call(elite, "LegalBurrowGround", landing.position)) continue;
                    if (Physics.CheckCapsule(landing.position + Vector3.up * 0.6f, landing.position + Vector3.up * 1.4f, 0.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    var route = new NavMeshPath();
                    if (!NavMesh.CalculatePath(source.position, landing.position, NavMesh.AllAreas, route) || route.status != NavMeshPathStatus.PathComplete) continue;
                    start = source.position;
                    target = targetGround.position;
                    endpoint = landing.position;
                    found = true;
                    break;
                }
            }
            if (found) break;
        }
        Check(found, path + " has independent real scene geometry with legal clear endpoint and complete NavMesh route");
        agent.enabled = false;
        ai.transform.position = start;
        player.transform.position = target;
        ai.ConfigureTarget(player.transform, water);
        var body = ai.GetComponentsInChildren<Renderer>().Where(r => r.GetComponentInParent<BeachAttackWarning>() == null).ToArray();
        var visible = body.Select(r => r.enabled).ToArray();
        var colliders = ai.GetComponentsInChildren<Collider>();
        var collision = colliders.Select(c => c.enabled).ToArray();
        Action restored = () =>
        {
            Check(body.Select((r, i) => r.enabled == visible[i]).All(v => v), "Unbound/canceled transit restores actual renderer states");
            Check(colliders.Select((c, i) => c.enabled == collision[i]).All(v => v), "Unbound/canceled transit restores actual collider states");
        };
        Action seedWindup = () =>
        {
            ai.SetEncounterActive(true);
            Set(ai, "currentState", EnemyAI.AIState.Patrol);
            Set(ai, "stunUntil", 0f);
            player.RestoreChapterHealth(100f, 100f);
            player.transform.position = target;
            ai.transform.position = start;
            elite.enabled = true;
            elite.Configure(BeachEnemyKind.BurrowHunter, null, water);
            Set(elite, "lockedTarget", player);
            Set(elite, "lockedPoint", endpoint);
            Get<BeachEliteCycle>(elite, "cycle").Begin(BeachEliteCycle.Windup, 1.3f);
            var warning = Get<BeachAttackWarning>(elite, "warning");
            BeachAttackWarning.Show(ref warning, elite.transform, endpoint, 2.7f, true);
            Set(elite, "warning", warning);
            var origin = Get<BeachAttackWarning>(elite, "originWarning");
            BeachAttackWarning.Show(ref origin, elite.transform, start, 1f, false);
            Set(elite, "originWarning", origin);
        };
        seedWindup();
        elite.Tick(1.29f, false);
        Check(elite.Phase == BeachEliteCycle.Windup && elite.WarningActive && ai.transform.position == start, "Production1.3s windup stays visible and stationary before release");
        elite.Tick(0.02f, false);
        Check(elite.Phase == BeachEliteCycle.Travelling && elite.WarningActive && !body.Any(r => r.enabled) && !colliders.Any(c => c.enabled), "Production transit hides actual body while danger warning stays visible");
        player.transform.position = start;
        elite.Tick(0.54f, false);
        Check(elite.Phase == BeachEliteCycle.Travelling && Get<Vector3>(elite, "lockedPoint") == endpoint, "Production0.55s transit retains its locked endpoint after target moves");
        elite.Tick(0.02f, false);
        Check(elite.Phase == BeachEliteCycle.Recovery && !elite.WarningActive && ai.transform.position == start && player.CurrentHealth == 100f, "Production native-agent guard cancels unbound relocation without false eruption damage");
        restored();
        seedWindup();
        elite.Tick(1.31f, false);
        ai.InterruptAttack(0.7f);
        elite.Tick(100f, false);
        Check(!elite.WarningActive && ai.transform.position == start && player.CurrentHealth == 100f, "Real EnemyAI interruption cancels hidden transit without movement or damage");
        restored();
        seedWindup();
        elite.Tick(1.31f, false);
        ai.SetEncounterActive(false);
        elite.Tick(100f, false);
        Check(!elite.WarningActive && player.CurrentHealth == 100f, "Real encounter suspension clears hidden transit");
        restored();
        seedWindup();
        elite.Tick(1.31f, false);
        elite.enabled = false;
        Call(elite, "OnDisable");
        elite.Tick(100f, false);
        Check(!elite.WarningActive && player.CurrentHealth == 100f, "Disabled specialist cannot preserve hidden transit or damage");
        restored();
        report.Add(path + " PASS real geometry and production guarded/canceled action states source=" + start + " target=" + target + " endpoint=" + endpoint);
    }
}
