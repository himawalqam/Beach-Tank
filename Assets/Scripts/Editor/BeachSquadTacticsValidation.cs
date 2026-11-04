using System;
using System.Collections.Generic;
using UnityEngine;

public static class BeachSquadTacticsValidation
{
    private static int checks;
    public static string RunRuntime()
    {
        checks = 0;
        var failures = new List<string>();
        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        var first = new EnemySquadCoordinator(12);
        var second = new EnemySquadCoordinator(12);
        var objects = new List<GameObject>();
        try
        {
            var target = new GameObject("Squad validation target");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(target, scene);
            objects.Add(target);
            Func<BeachEnemyKind, EnemySquadCoordinator, EnemyAI> make = (kind, squad) =>
            {
                var go = new GameObject("Squad validation " + kind);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
                objects.Add(go);
                var archetype = go.AddComponent<BeachEnemyArchetype>();
                archetype.ConfigureRuntimeKind(kind);
                var ai = go.AddComponent<EnemyAI>();
                var hp = go.GetComponent<Health>();
                hp.ResetHealth();
                typeof(EnemyAI).GetField("health", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(ai, hp);
                ai.ConfigureTarget(target.transform, null);
                squad.Register(ai);
                return ai;
            };
            var shooter = make(BeachEnemyKind.Shooter, first);
            var charge = make(BeachEnemyKind.Charge, first);
            var shield = make(BeachEnemyKind.Shield, first);
            var healer = make(BeachEnemyKind.Healer, first);
            Check(first.Duty(shooter, 100000f) == EnemySquadRules.Duty.Flank, "runtime shooter flank", failures);
            Check(first.Duty(charge, 100000f) == EnemySquadRules.Duty.Front, "runtime melee front", failures);
            Check(first.Duty(shield, 100000f) == EnemySquadRules.Duty.Protect, "runtime shield protection", failures);
            Check(first.Duty(healer, 100000f) == EnemySquadRules.Duty.Support, "runtime healer support", failures);
            first.ReportSight(shooter, target.transform, new Vector3(2f, 0f, 3f), 10f);
            Vector3 observed;
            Check(first.TryKnown(target.transform, 12f, out observed) && observed == new Vector3(2f, 0f, 3f), "shared actual observation", failures);
            target.transform.position = Vector3.one * 100f;
            Check(first.TryKnown(target.transform, 13f, out observed) && observed == new Vector3(2f, 0f, 3f), "hidden target does not update shared point", failures);
            Check(!first.TryKnown(target.transform, 16f, out observed), "runtime lost sight expires", failures);
            var rival = make(BeachEnemyKind.SiegeBomber, second);
            Check(first.TrySpecial(charge, 20f, 2f), "runtime first squad lease", failures);
            Check(!second.TrySpecial(rival, 20f, 2f), "runtime other squad queues", failures);
            first.MemberDied(charge, 20.1f);
            Check(second.TrySpecial(rival, 20.1f, 2f), "runtime death releases global pressure", failures);
            second.Unregister(rival);
            second.Register(rival);
            Check(second.TrySpecial(rival, 20.2f, 2f), "runtime re-register has no stale reservation", failures);
            var mission = shooter.gameObject.AddComponent<BeachOperationEnemy>();
            typeof(BeachOperationEnemy).GetField("<Role>k__BackingField", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(mission, BeachEncounterRole.Saboteur);
            Check(first.Duty(shooter, 100002f) == EnemySquadRules.Duty.Mission, "runtime mission priority retained", failures);
            first.MemberDied(healer, 100003f);
            Check(!first.Coordinated(100003.5f), "runtime support loss disrupts", failures);
            var conduit = make(BeachEnemyKind.ConduitWarden, first);
            var elite = conduit.gameObject.AddComponent<BeachEliteController>();
            var node = new GameObject("Squad validation conduit node");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(node, scene);
            objects.Add(node);
            var nodeHealth = node.AddComponent<Health>();
            nodeHealth.ResetHealth();
            var privateFields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(BeachEliteController).GetField("kind", privateFields).SetValue(elite, BeachEnemyKind.ConduitWarden);
            typeof(BeachEliteController).GetField("nodeHealth", privateFields).SetValue(elite, nodeHealth);
            first.Duty(conduit, 100010f);
            typeof(Health).GetField("isDead", privateFields).SetValue(nodeHealth, true);
            first.Duty(conduit, 100012f);
            Check(!first.Coordinated(100012.5f), "runtime conduit node loss disrupts living squad", failures);
            Vector3 ordinary = new Vector3(3f, 0f, 4f);
            first.GoalBlocked(shield, 100004f);
            Check(first.Formation(shield, observed, ordinary, false, 100004.5f) == shield.transform.position, "runtime blocked goal cooldown", failures);
            first.Clear();
            Check(!first.TrySpecial(shield, 100005f, 1f), "runtime clear releases membership", failures);
            Check(EnemyTactics.SegmentsOverlapLane(new Vector3(-4f, 0f, 5f), new Vector3(4f, 0f, 5f), Vector3.zero, Vector3.forward * 10f, 2f), "crossing fire yields charge lane", failures);
            return Report(failures);
        }
        finally
        {
            first.Clear();
            second.Clear();
            foreach (var go in objects)
            {
                if (go != null)
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    public static string Run()
    {
        checks = 0;
        var failures = new List<string>();
        var assembly = typeof(EnemyAI).Assembly;
        Type rules = assembly.GetType("EnemySquadRules");
        Type budget = assembly.GetType("EnemySquadAttackBudget");
        Check(rules != null, "capability and mission rules exist", failures);
        Check(budget != null, "shared reservation rules exist", failures);
        if (rules == null || budget == null) return Report(failures);

        Func<BeachEnemyKind, bool, bool, bool, int, int, int, string> duty = (kind, mission, hurt, organized, count, chapter, flanks) =>
            rules.GetMethod("ChooseDuty").Invoke(null, new object[] { kind, mission, hurt, organized, count, chapter, flanks }).ToString();
        Check(duty(BeachEnemyKind.Charge, false, false, true, 6, 12, 0) == "Front", "melee fronts", failures);
        Check(duty(BeachEnemyKind.Shooter, false, false, true, 6, 12, 0) == "Flank", "one bounded shooter flank", failures);
        Check(duty(BeachEnemyKind.Shooter, false, false, true, 6, 12, 1) == "Crossfire", "remaining shooters crossfire", failures);
        Check(duty(BeachEnemyKind.Shield, false, false, true, 6, 12, 0) == "Protect", "shield protects", failures);
        Check(duty(BeachEnemyKind.Healer, false, false, true, 6, 12, 0) == "Support", "healer supports", failures);
        Check(duty(BeachEnemyKind.ConduitWarden, false, false, true, 6, 12, 0) == "Support", "conduit supports", failures);
        Check(duty(BeachEnemyKind.SiegeBomber, true, true, false, 6, 12, 0) == "Mission", "mission before retreat/flank", failures);
        Check(duty(BeachEnemyKind.Shooter, false, true, true, 6, 12, 0) == "Retreat", "hurt unit retreats", failures);
        Check(duty(BeachEnemyKind.Shooter, false, false, false, 6, 12, 0) == "Regroup", "support loss regroups", failures);
        Check(duty(BeachEnemyKind.Shooter, false, false, true, 1, 12, 0) == "Crossfire", "lone member degrades", failures);
        Check(duty(BeachEnemyKind.Shooter, false, false, true, 6, 4, 0) == "Crossfire", "chapter four preserves simple tactics", failures);
        Check(!(bool)rules.GetMethod("MemoryFresh").Invoke(null, new object[] { 5f, 9f, 3f }), "lost sight expires", failures);
        Check(!(bool)rules.GetMethod("MemoryFresh").Invoke(null, new object[] { 5f, 4f, 3f }), "clock reset invalidates sight", failures);
        foreach (BeachEnemyKind kind in Enum.GetValues(typeof(BeachEnemyKind)))
        {
            Check(!string.IsNullOrEmpty(duty(kind, false, false, true, 6, 20, 1)), "coverage " + kind, failures);
        }

        object leases = Activator.CreateInstance(budget);
        Func<int, float, float, bool> acquire = (owner, now, duration) =>
            (bool)budget.GetMethod("TryAcquire").Invoke(leases, new object[] { owner, now, duration });
        Check(acquire(1, 10f, 2f), "first heavy attack", failures);
        Check(!acquire(2, 10f, 2f), "second heavy waits across squads", failures);
        budget.GetMethod("Release").Invoke(leases, new object[] { 1 });
        Check(acquire(2, 10.1f, 2f), "death releases reservation", failures);
        Check(acquire(3, 13f, 2f), "expiry releases reservation", failures);
        Check(!acquire(2, 13f, 2f), "reused identity has no old lease", failures);
        Check(!(bool)rules.GetMethod("WaterReady").Invoke(null, new object[] { 10f, 10.4f, 4 }), "water entry grace", failures);
        Check((bool)rules.GetMethod("WaterReady").Invoke(null, new object[] { 10f, 12f, 4 }), "water grace ends", failures);
        Vector3 p = (Vector3)rules.GetMethod("WaterApproach").Invoke(null, new object[] { Vector3.zero, Vector3.forward, 1, 8f });
        Check(p.z > 4f && Mathf.Abs(p.x) < 7f, "water approach leaves opposite semicircle open", failures);
        return Report(failures);
    }

    private static void Check(bool condition, string name, List<string> failures)
    {
        checks++;
        if (!condition)
        {
            failures.Add(name);
        }
    }

    private static string Report(List<string> failures)
    {
        return failures.Count == 0 ? "PASS squad deterministic checks (" + checks + ")" : "FAIL: " + string.Join("; ", failures);
    }
}
