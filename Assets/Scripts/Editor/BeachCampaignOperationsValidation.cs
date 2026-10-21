using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Chapter-six preparation and chapter-eight local/main-grid effects, without Play Mode or real saves.
/// </summary>
public static class BeachCampaignOperationsValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static T Get<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);

    private static void Copy(object source, object target)
    {
        foreach (var field in source.GetType().GetFields(Hidden))
        {
            if (field.IsDefined(typeof(SerializeField), false))
            {
                field.SetValue(target, field.GetValue(source));
            }
        }
    }

    private static void Check(bool valid, string label, List<string> log)
    {
        if (!valid) throw new InvalidOperationException(label);
        log.Add("PASS " + label);
    }

    public static string Rules() => BeachValidationStorageScope.Run(ValidateRules);

    private static string ValidateRules()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        var log = new List<string>();
        foreach (int node in new[] { 0, 1 })
        {
            var state = new BeachOperationState(BeachOperationKind.TowerChoice);
            Check(
                state.DestroyFacility(0) && state.DestroyFacility(1) && !state.Complete && state.CampaignMask == 0,
                "Local gun destruction never consumes or grants a main-grid choice " + node,
                log
            );
            Check(
                state.DisableMainGrid(node) && state.Complete && state.CampaignMask == 1 << node && !state.DisableMainGrid(1 - node),
                "One successful intervention permanently disables exactly one main grid " + node,
                log
            );
            var street = new BeachOperationState(BeachOperationKind.RemainingTower, state.CampaignMask);
            Check(
                !street.Complete && street.MainGridChoiceMade && street.CampaignMask == state.CampaignMask,
                "Street encounter inherits only the chosen main grid " + node,
                log
            );
            Check(
                street.DestroyFacility(1 - node) && !street.Complete && street.CampaignMask == state.CampaignMask,
                "Local street damage does not expand the permanent choice " + node,
                log
            );
            var core = new BeachOperationState(BeachOperationKind.InstallationCore, state.CampaignMask);
            Check(
                core.DestroyFacility(1) && !core.Complete && core.DestroyFacility(0) && core.Complete,
                "Shooting a local cannon does not complete the core objective " + node,
                log
            );
            var checkpoint = new BeachChapterCheckpoint {
                chapter = 8,
                wave = 1
            };
            state.Capture(checkpoint, 81);
            var profile = new BeachProfile();
            profile.PutCheckpoint(checkpoint);
            BeachProfile restored;
            bool future;
            Check(
                BeachProfileRepository.Decode(BeachProfileRepository.Encode(profile), out restored, out future) && restored.FindCheckpoint(8).operationCampaign == 1 << node,
                "Main-grid choice survives actual compact profile encoding " + node,
                log
            );
        }

        foreach (int legacy in new[] { 1, 2, 3 })
        {
            var state = new BeachOperationState(BeachOperationKind.TowerChoice, legacy);
            Check(
                state.Complete && !state.DisableMainGrid(0) && !state.DisableMainGrid(1) && state.CampaignMask == legacy,
                "Existing one/two-grid decisions retain their exact advantages " + legacy,
                log
            );
        }

        foreach (int preparation in new[] { 0, 8, 16, 24 })
        {
            var medicine = new BeachOperationState(BeachOperationKind.TacticalMedicine, preparation);
            Check(
                !medicine.Complete && medicine.TacticalCommandDisabled == ((preparation & 8) != 0) && medicine.TacticalCraneDeployed == ((preparation & 16) != 0),
                "Persisted rescue preparation never bypasses medicine delivery " + preparation,
                log
            );
            Check(
                medicine.ToggleCargo() && medicine.DeliverMedicine() && medicine.Complete && !medicine.DeliverMedicine(),
                "Direct delivery works once with any optional preparation " + preparation,
                log
            );
        }

        var prepared = new BeachOperationState(BeachOperationKind.TacticalMedicine);
        Check(
            prepared.DestroyFacility(0) && prepared.DeployTacticalCrane() && prepared.CampaignMask == 24 && !prepared.ReinforcementsStopped,
            "Optional rescue actions persist without stopping ordinary defenders",
            log
        );
        var rescue = new BeachOperationState(BeachOperationKind.Intercept);
        rescue.ResolveSaboteur(false);
        Check(
            rescue.StationIntegrity == 66f && !rescue.Failed && rescue.RepairStation() && rescue.StationIntegrity == 100f,
            "Missed sabotage causes recoverable damage and free repair",
            log
        );
        rescue.RestoreStationIntegrity(0f);
        Check(rescue.Failed && !rescue.RepairStation(), "A destroyed rescue station is not silently revived by restoration", log);
        foreach (float integrity in new[] { 0f, 66f, 100f })
        {
            var checkpoint = new BeachChapterCheckpoint {
                chapter = 6,
                wave = 2,
                operationCampaign = 24,
                rescueIntegrityKnown = true,
                rescueIntegrity = integrity
            };
            var profile = new BeachProfile();
            profile.PutCheckpoint(checkpoint);
            BeachProfile restored;
            bool future;
            Check(
                BeachProfileRepository.Decode(BeachProfileRepository.Encode(profile), out restored, out future) && restored.FindCheckpoint(6).rescueIntegrityKnown && restored.FindCheckpoint(6).rescueIntegrity == integrity && restored.FindCheckpoint(6).operationCampaign == 24,
                "Known rescue integrity and optional outcomes survive JSON " + integrity,
                log
            );
        }

        Check(
            BeachOperationPlan.Encounter(BeachOperationKind.TacticalMedicine).All(e => BeachThreatPlan.Unlock(e.Kind) <= 6),
            "Formal chapter-six entry never requests a locked enemy",
            log
        );
        Check(
            BeachOperationPlan.Encounter(BeachOperationKind.TacticalMedicine, true).Any(e => e.Kind == BeachEnemyKind.Artillery),
            "Independent tactical sample retains its authored artillery test",
            log
        );
        Check(
            BeachOperationPlan.Encounter(BeachOperationKind.Intercept).Count(e => e.Kind == BeachEnemyKind.Healer) == 1 && BeachOperationPlan.Encounter(BeachOperationKind.Intercept, false, 8).All(e => e.Kind != BeachEnemyKind.Healer),
            "A finite rescue healer is removed by the prior command-suppression choice",
            log
        );
        Check(
            !BeachOperationPlan.Encounter(BeachOperationKind.RemainingTower, false, 1).Select(e => e.Kind).SequenceEqual(BeachOperationPlan.Encounter(BeachOperationKind.RemainingTower, false, 2).Select(e => e.Kind)),
            "Main-grid choice changes the later squad without increasing its size",
            log
        );
        return log.Count + " campaign operation rules/profile checks passed; no Play Mode.";
    }

    public static string Flow(string outputDirectory = "Docs/Testing/CampaignFun-20261013/Operations") => BeachValidationStorageScope.Run(() => ValidateFlow(outputDirectory));

    private static string ValidateFlow(string outputDirectory)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        var log = new List<string>();
        Action<bool, string> check = (valid, label) => Check(valid, label, log);
        var original = SceneManager.GetActiveScene();
        var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        bool opened = !battle.isLoaded;
        if (opened)
        {
            battle = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
        }

        var fixture = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(fixture);
        var host = new GameObject("Campaign operations isolated fixture");
        GameObject avatar = null;
        BeachChapterMission mission = null;
        EnemyDirector director = null;
        try
        {
            var source = battle.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachRunController>(true)).Single();
            var sourcePlayer = Get<PlayerController>(source, "player");
            avatar = UnityEngine.Object.Instantiate(sourcePlayer.gameObject);
            foreach (var behaviour in avatar.GetComponentsInChildren<MonoBehaviour>())
            {
                behaviour.enabled = false;
            }

            var hp = avatar.GetComponent<Health>();
            hp.ResetHealth();
            var cc = avatar.GetComponent<CharacterController>();
            director = host.AddComponent<EnemyDirector>();
            director.enabled = false;
            Copy(Get<EnemyDirector>(source, "director"), director);
            director.BindPlayer(avatar.transform);
            mission = host.AddComponent<BeachChapterMission>();
            mission.enabled = false;
            Copy(source.GetComponent<BeachChapterMission>(), mission);
            mission.Configure(director, avatar.transform, hp, Get<PlayerWaterRefuge>(source, "waterRefuge"));
            var walk = typeof(BeachOperationV2Validation).GetMethod("Walk", BindingFlags.Static | BindingFlags.NonPublic);
            var stand = typeof(BeachOperationV2Validation).GetMethod("LegalStand", BindingFlags.Static | BindingFlags.NonPublic);
            Action<Transform, string> approach = (point, label) =>
            {
                var body = point.GetComponent<Collider>();
                var bounds = body != null ? body.bounds : new Bounds(point.position + Vector3.up * 0.3f, Vector3.one);
                Vector3 destination = (Vector3)stand.Invoke(null, new object[] { bounds, avatar.transform.position, cc.radius });
                walk.Invoke(null, new object[] { cc, destination, check, label });
                Physics.SyncTransforms();
            };
            Action<int, int> begin = (chapter, wave) =>
            {
                mission.End();
                director.ClearEncounter();
                hp.ResetHealth();
                cc.enabled = false;
                avatar.transform.position = sourcePlayer.transform.position;
                cc.enabled = true;
                director.SetStage(chapter, wave);
                mission.Begin(chapter, wave);
                director.BeginEncounter(3, 0, 0);
                mission.ApplyOperationEncounterState();
                Physics.SyncTransforms();
                check(string.IsNullOrEmpty(mission.FailureReason), "Actual-town required points are reachable " + chapter + "/" + wave);
            };
            Action<BeachOperationTarget> shoot = target =>
            {
                approach(target.transform, target.name);
                var query = new HitscanWeapon();
                var muzzle = Get<Transform>(avatar.GetComponent<PlayerCombat>(), "firePoint");
                int shots = 0;
                while (target.gameObject.activeSelf && shots++ < 32)
                {
                    Vector3 aim = target.BodyBounds.center - muzzle.position;
                    RaycastHit hit;
                    check(
                        query.TryGetHit(new Ray(muzzle.position, aim.normalized), aim.magnitude + 0.2f, ~0, avatar.transform, out hit) && hit.collider.GetComponentInParent<BeachOperationTarget>() == target,
                        "Actual base-gun muzzle reaches visible operation target " + target.name + " shot " + shots
                    );
                    HitscanWeapon.ApplyDamage(hit, 10f);
                }

                check(!target.gameObject.activeSelf, "Ordinary gun damage destroys the visible target " + target.name);
            };
            mission.ResetOperationCampaign(6, null);
            begin(6, 1);
            check(
                mission.UsesTacticalMedicine && !mission.IsTacticalPrototype && mission.OperationTargets.Count == 1,
                "Formal chapter six uses preparation without becoming the no-reward sample"
            );
            approach(Get<Transform>(mission, "operationCargo"), "direct medicine pickup");
            mission.Tick(0.1f);
            check(mission.Operation.Carrying, "Formal direct route picks up medicine without a skill or extra button");
            approach(Get<Transform>(mission, "operationStation"), "direct medicine delivery");
            mission.Tick(0.1f);
            check(
                mission.ObjectiveComplete && !mission.TacticalCommandDisabled && !mission.TacticalCraneDeployed && !mission.HazardTelegraphing,
                "Strong direct delivery completes and relieves pressure without preparation"
            );
            mission.ResetOperationCampaign(6, null);
            begin(6, 1);
            shoot(mission.OperationTargets[0]);
            check(
                mission.TacticalCommandDisabled && !mission.ObjectiveComplete && !director.OperationReinforcementsStopped,
                "Command suppression is optional and ordinary reinforcements remain allowed"
            );
            var console = Get<Transform>(mission, "craneConsole");
            var box = Get<BoxCollider>(mission, "craneBody");
            check(console != null && console.gameObject.activeSelf && box != null, "Actual town supplies a legal optional crane landing");
            approach(console, "optional crane console");
            check(mission.TryInteract(), "Optional crane starts through the existing interact action");
            mission.Tick(1f);
            hp.TakeDamage(1f);
            check(
                !mission.OperationRepairing && !mission.TacticalCraneDeployed,
                "Real incoming damage interrupts crane preparation without consuming it"
            );
            check(mission.TryInteract(), "Interrupted crane remains free to retry");
            mission.Tick(3.1f);
            mission.Tick(2f);
            check(
                mission.TacticalCraneDeployed && box.enabled && Get<NavMeshObstacle>(mission, "craneObstacle").enabled,
                "Prepared crate supplies a real collider and carving configuration"
            );
            RaycastHit coverHit;
            check(
                Physics.Raycast(
                    box.bounds.center - box.transform.forward * 4f,
                    box.transform.forward,
                    out coverHit,
                    8f,
                    ~0,
                    QueryTriggerInteraction.Ignore
                ) && coverHit.collider == box,
                "Prepared crate blocks an actual horizontal bullet ray"
            );
            var prepared = new BeachChapterCheckpoint {
                chapter = 6,
                wave = 1
            };
            mission.CaptureOperation(prepared);
            check(
                prepared.operationCampaign == 24 && prepared.rescueIntegrityKnown,
                "Campaign capture retains both optional rescue choices"
            );
            begin(6, 2);
            check(
                mission.TacticalCommandDisabled && mission.TacticalCraneDeployed && Get<BoxCollider>(mission, "craneBody") != null && Get<BoxCollider>(mission, "craneBody").enabled,
                "Preparation changes the following rescue stage with visible cover"
            );
            mission.Operation.ResolveSaboteur(false);
            mission.Operation.ResolveSaboteur(true);
            mission.Operation.ResolveSaboteur(true);
            mission.Tick(0.01f);
            check(
                mission.ObjectiveComplete && mission.Operation.StationIntegrity == 66f,
                "One escaped saboteur leaves recoverable damage rather than instant failure"
            );
            begin(6, 3);
            check(
                mission.Operation.StationIntegrity == 66f && mission.TacticalCommandDisabled && mission.TacticalCraneDeployed,
                "Station damage and preparation carry into the final rescue stage"
            );
            var wounded = new BeachChapterCheckpoint {
                chapter = 6,
                wave = 3
            };
            mission.CaptureOperation(wounded);
            mission.ResetOperationCampaign(6, wounded);
            begin(6, 3);
            check(
                mission.Operation.StationIntegrity == 66f && Get<BoxCollider>(mission, "craneBody").enabled,
                "Resuming recreates known rescue integrity and the prepared cover"
            );
            foreach (int choice in new[] { 0, 1 })
            {
                mission.ResetOperationCampaign(8, null);
                begin(8, 1);
                foreach (var target in mission.OperationTargets.ToArray())
                {
                    shoot(target);
                }

                check(
                    !mission.ObjectiveComplete && mission.MainGridChargeAvailable && mission.Operation.CampaignMask == 0,
                    "Shooting both local towers leaves the unique remote choice available " + choice
                );
                var terminals = Get<Transform[]>(mission, "gridInterfaces");
                approach(terminals[choice], "main-grid interface " + choice);
                check(mission.TryInteract(), "Main-grid intervention begins through visible interface " + choice);
                mission.Tick(1f);
                hp.TakeDamage(1f);
                check(
                    !mission.OperationRepairing && mission.MainGridChargeAvailable && mission.Operation.CampaignMask == 0,
                    "Incoming damage cancels unfinished intervention without consuming its charge " + choice
                );
                check(mission.TryInteract(), "Main-grid intervention can restart " + choice);
                mission.SetOperationActive(false);
                mission.Tick(3f);
                check(
                    mission.Operation.CampaignMask == 0 && !mission.OperationRepairing,
                    "Pause cancels unfinished intervention and freezes its effect " + choice
                );
                mission.SetOperationActive(true);
                check(mission.TryInteract(), "Unspent intervention resumes after pause " + choice);
                mission.Tick(2.1f);
                check(
                    mission.ObjectiveComplete && !mission.HazardTelegraphing && mission.Operation.CampaignMask == 1 << choice && !mission.TryInteract(),
                    "One verified operation chooses exactly one main grid and stops the stage " + choice
                );
                begin(8, 2);
                approach(mission.OperationTargets[0].transform, "street combat area " + choice);
                mission.Tick(0.8f);
                check(
                    mission.OperationTargets.Count == 1 && mission.HazardTelegraphing == (choice == 1),
                    "Street combat recreates only the remaining local risk " + choice
                );
                shoot(mission.OperationTargets[0]);
                check(
                    !mission.ObjectiveComplete && mission.Operation.CampaignMask == 1 << choice && !mission.HazardTelegraphing,
                    "Shooting the surviving local device gives a stage-only advantage " + choice
                );
                begin(8, 3);
                check(
                    mission.OperationTargets.Count == (choice == 1 ? 2 : 1),
                    "Core combat retains the unchosen offshore source " + choice
                );
                if (choice == 1)
                {
                    shoot(mission.OperationTargets.Single(t => t.Node == 1));
                    check(!mission.ObjectiveComplete, "Destroying the local core-area cannon does not finish the objective");
                }

                shoot(mission.OperationTargets.Single(t => t.Node == 0));
                check(
                    mission.ObjectiveComplete && !mission.HazardTelegraphing,
                    "Core destruction immediately stops remaining danger " + choice
                );
            }

            var legacy = new BeachChapterCheckpoint {
                chapter = 8,
                wave = 2,
                operationVersion = 2,
                operationStageId = 82,
                operationCampaign = 3
            };
            mission.ResetOperationCampaign(8, legacy);
            begin(8, 2);
            check(
                mission.OperationTargets.Count == 0 && mission.Operation.CampaignMask == 3 && !mission.MainGridChargeAvailable,
                "Legacy double-grid shutdown preserves both advantages without granting another charge"
            );
            check(!EditorApplication.isPlaying, "Validation never entered Play Mode");
            log.Add("NOT MEASURED: touch input, combat difficulty, runtime carving, actual enemy decision loops and frame rate. Controller movement and rays were synchronous Edit Mode checks.");
            Directory.CreateDirectory(outputDirectory);
            File.WriteAllLines(Path.Combine(outputDirectory, "EditMode.txt"), log);
            return log.Count + " actual-town campaign operation checks passed; no Play Mode.";
        }
        catch (Exception error)
        {
            Directory.CreateDirectory(outputDirectory);
            log.Add("FAIL " + error);
            File.WriteAllLines(Path.Combine(outputDirectory, "EditMode.txt"), log);
            throw;
        }
        finally
        {
            if (mission != null)
            {
                mission.End();
            }

            if (director != null)
            {
                director.ClearEncounter();
            }

            if (avatar != null)
            {
                UnityEngine.Object.DestroyImmediate(avatar);
            }

            UnityEngine.Object.DestroyImmediate(host);
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(fixture, true);
            if (opened)
            {
                EditorSceneManager.CloseScene(battle, true);
            }
        }
    }
}
