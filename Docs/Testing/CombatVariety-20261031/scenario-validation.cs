// External validation source, intentionally outside Assets. Run in the Editor's
// existing C# execution/validation host after root imports runtime code. It never
// opens/saves scenes, enters Play Mode or writes assets. Supply five real stage points.
using System;
using System.Collections.Generic;
using UnityEngine;

public static class BeachCombatScenarioValidation
{
    public static string Run(Vector3[] points)
    {
        int checks = 0;
        Action<bool, string> check = (ok, message) => { checks++; if (!ok) throw new Exception(message); };
        Func<string, Vector3, Quaternion, GameObject> factory = (name, position, rotation) =>
        {
            var prefab = Resources.Load<GameObject>("BeachOverhaul/" + name) ?? Resources.Load<GameObject>("BeachCampaign/Models/" + name);
            return prefab != null ? UnityEngine.Object.Instantiate(prefab, position, rotation) : null;
        };
        var container = new GameObject("Scenario validation temporary");
        var avatar = new GameObject("Scenario validation player");
        avatar.transform.SetParent(container.transform, false);
        var player = avatar.AddComponent<Health>();
        player.SetEncounterMaxHealth(100f);
        BeachCombatScenario scenario = null;
        try
        {
            Func<int, Vector3> point = i => points[i % points.Length];
            scenario = new BeachCombatScenario(BeachCombatObjectiveKind.DualRelayDefense, container.transform, player, null, point, factory);
            check(!scenario.HasFailed, "Relay deployment must succeed on the supplied real stage points.");
            check(scenario.Targets.Count == 2, "Two independent native Health relays exist.");
            check(scenario.FacilityTargetFor(0) != scenario.FacilityTargetFor(1), "Enemies can target both relays simultaneously.");
            Health relayA = scenario.Targets[0], relayB = scenario.Targets[1];
            relayA.TakeDamage(30f);
            check(relayA.CurrentHealth == 320f, "Arrival grace rejects damage.");
            scenario.Tick(4f);
            relayA.TakeDamage(80f);
            relayB.TakeDamage(40f);
            check(relayA.CurrentHealth == 240f && relayB.CurrentHealth == 280f, "Each relay receives actual Health damage.");
            scenario.SetActive(false);
            float clock = scenario.Elapsed;
            scenario.Tick(100f);
            relayA.TakeDamage(100f);
            check(scenario.Elapsed == clock && relayA.CurrentHealth == 240f, "Pause freezes mission time and objective damage.");
            scenario.SetActive(true);
            player.TakeDamage(100f);
            scenario.Tick(100f);
            relayA.TakeDamage(100f);
            check(scenario.Elapsed == clock && relayA.CurrentHealth == 240f, "Player death freezes mission time and objective damage.");
            player.Revive(100f, 0f);
            avatar.transform.position = relayA.transform.position;
            check(scenario.TryInteract(), "Optional close repair works.");
            check(relayA.CurrentHealth == 310f, "Repair restores native Health.");
            check(!scenario.TryInteract(), "Repair cooldown prevents repeated repair.");
            check(!scenario.ObjectiveComplete, "Touching or repairing a relay never completes defense.");
            scenario.Tick(scenario.Remaining - 0.1f);
            check(!scenario.ObjectiveComplete, "Defense cannot complete before its real timer.");
            scenario.Tick(0.2f);
            check(scenario.ObjectiveComplete, "Defense completes with both relays alive after 75 seconds.");
            scenario.Dispose();
            scenario = null;
            check(relayA == null && relayB == null, "Stage cleanup destroys both relay Health objects.");

            scenario = new BeachCombatScenario(BeachCombatObjectiveKind.DualRelayDefense, container.transform, player, null, point, factory);
            scenario.Tick(4f);
            scenario.Targets[1].TakeDamage(1000f);
            check(scenario.HasFailed && !scenario.ObjectiveComplete, "Losing either relay immediately fails the mission.");
            scenario.Dispose();

            var route = new List<Vector3>();
            float routeDistance;
            check(BeachCombatScenario.TryBuildConvoyRoute(points, route, out routeDistance), "Loaded scene supplies a complete NavMesh route.");
            check(route.Count >= 2 && routeDistance >= 16f, "Transport route has real corners and meaningful length.");
            scenario = new BeachCombatScenario(BeachCombatObjectiveKind.ConvoyIntercept, container.transform, player, null, point, factory);
            check(!scenario.HasFailed && scenario.Targets.Count == 3, "Real transport plus two engine Health targets exist.");
            Health hull = scenario.Targets[0];
            scenario.Tick(4f);
            Vector3 start = hull.transform.position;
            scenario.Tick(2f);
            check((hull.transform.position - start).sqrMagnitude > 0.01f, "Transport moves along the loaded scene's NavMesh route.");
            scenario.SetActive(false);
            Vector3 stopped = hull.transform.position;
            scenario.Tick(20f);
            check(hull.transform.position == stopped, "Paused transport stops moving.");
            scenario.SetActive(true);
            scenario.Targets[1].TakeDamage(40f);
            scenario.Targets[2].TakeDamage(40f);
            check(hull.CurrentHealth == 260f, "Destroying engines damages the actual hull.");
            check(!scenario.ObjectiveComplete, "Destroying engines alone does not auto-complete interception.");
            Collider body = hull.GetComponent<Collider>();
            Physics.SyncTransforms();
            RaycastHit hit;
            Ray gun = new Ray(body.bounds.center + Vector3.up * (body.bounds.extents.y + 2f), Vector3.down);
            check(body.Raycast(gun, out hit, body.bounds.size.y + 4f), "The transport has a hittable physical body.");
            check(HitscanWeapon.ApplyDamage(hit, 20f) && hull.CurrentHealth == 240f, "The existing gun damage path damages the native hull Health.");
            hull.TakeDamage(1000f);
            check(scenario.ObjectiveComplete && !scenario.HasFailed, "Only destroying the moving hull completes interception.");
            scenario.Dispose();

            scenario = new BeachCombatScenario(BeachCombatObjectiveKind.ConvoyIntercept, container.transform, player, null, point, factory);
            scenario.Tick(60f);
            check(scenario.HasFailed && !scenario.ObjectiveComplete, "Ignoring an unbroken convoy lets it reach the exit and fail.");
            scenario.Dispose();

            scenario = new BeachCombatScenario(BeachCombatObjectiveKind.BatterySiege, container.transform, player, null, point, factory);
            check(!scenario.HasFailed && scenario.Targets.Count == 5, "Siege creates a friendly relay, two cores and two weakpoints.");
            Health cannonA = scenario.Targets[1], weakA = scenario.Targets[2];
            Health cannonB = scenario.Targets[3], weakB = scenario.Targets[4];
            scenario.Tick(4f);
            cannonA.TakeDamage(40f);
            check(cannonA.CurrentHealth == 200f, "Closed armor rejects core damage.");
            weakA.TakeDamage(30f);
            check(weakA.IsDead && cannonA.CurrentHealth == 165f, "A real weakpoint kill interrupts the volley and opens the core.");
            cannonA.TakeDamage(165f);
            check(cannonA.IsDead && !scenario.ObjectiveComplete, "One destroyed battery cannot complete the two-battery siege.");
            scenario.Tick(6f);
            weakB.TakeDamage(30f);
            cannonB.TakeDamage(165f);
            check(scenario.ObjectiveComplete && scenario.ProtectedFacility.CurrentHealth == 120f, "Interrupting both windups and shooting both cores wins without a volley.");
            scenario.Dispose();

            scenario = new BeachCombatScenario(BeachCombatObjectiveKind.BatterySiege, container.transform, player, null, point, factory);
            scenario.Tick(20f);
            check(scenario.ProtectedFacility.CurrentHealth == 60f, "Ignoring the first two telegraphs causes two actual 30 HP volleys.");
            scenario.SetActive(false);
            scenario.Tick(100f);
            check(scenario.ProtectedFacility.CurrentHealth == 60f, "Paused artillery cannot damage the relay.");
            scenario.SetActive(true);
            scenario.Tick(12f);
            check(scenario.ProtectedFacility.IsDead && scenario.HasFailed, "Four ignored volleys destroy the relay and fail the siege.");
            scenario.Dispose();
            scenario = null;
            return "Combat scenarios: " + checks + " real Health/state/NavMesh checks passed.";
        }
        finally
        {
            if (scenario != null) scenario.Dispose();
            UnityEngine.Object.DestroyImmediate(container);
        }
    }
}
