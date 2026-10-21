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

public static class BeachCampaignPilotValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static T Get<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);

    private static bool StageIsSafe(Health hp)
    {
        float before = hp.CurrentHealth;
        hp.TakeDamage(1f);
        return hp.CurrentHealth == before;
    }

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

    public static string Run() => BeachValidationStorageScope.Run(Validate);

    private static string Validate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        var log = new List<string>();
        Action<bool, string> check = (valid, label) =>
        {
            if (!valid) throw new InvalidOperationException(label);
            log.Add("PASS " + label);
        };
        var previous = SceneManager.GetActiveScene();
        Scene battle = default;
        Scene fixture = default;
        bool opened = false;
        GameObject host = null;
        GameObject avatar = null;
        BeachChapterMission mission = null;
        EnemyDirector director = null;
        var currentField = typeof(BeachChapterMission).GetField("current", BindingFlags.Static | BindingFlags.NonPublic);
        object previousCurrent = currentField.GetValue(null);
        var random = UnityEngine.Random.state;
        try
        {
            battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
            opened = !battle.isLoaded;
            if (opened)
            {
                battle = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
            }

            fixture = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(fixture);
            var source = battle.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachRunController>(true)).Single();
            var playerSource = Get<PlayerController>(source, "player");
            avatar = UnityEngine.Object.Instantiate(playerSource.gameObject);
            foreach (var script in avatar.GetComponentsInChildren<MonoBehaviour>())
            {
                script.enabled = false;
            }

            var cc = avatar.GetComponent<CharacterController>();
            var hp = avatar.GetComponent<Health>();
            host = new GameObject("Campaign route/cargo isolated fixture");
            director = host.AddComponent<EnemyDirector>();
            director.enabled = false;
            Copy(Get<EnemyDirector>(source, "director"), director);
            director.BindPlayer(avatar.transform);
            mission = host.AddComponent<BeachChapterMission>();
            mission.enabled = false;
            Copy(source.GetComponent<BeachChapterMission>(), mission);
            mission.Configure(
                director,
                avatar.transform,
                hp,
                Get<PlayerWaterRefuge>(source, "waterRefuge"),
                avatar.GetComponent<PlayerCombat>()
            );
            var walk = typeof(BeachOperationV2Validation).GetMethod("Walk", BindingFlags.Static | BindingFlags.NonPublic);
            Action<Vector3, string> approach = (destination, label) =>
            {
                walk.Invoke(null, new object[] { cc, destination, check, label });
                Physics.SyncTransforms();
            };
            Action<int, int> begin = (chapter, wave) =>
            {
                mission.End();
                director.ClearEncounter();
                hp.ResetHealth();
                cc.enabled = false;
                avatar.transform.position = playerSource.transform.position;
                cc.enabled = true;
                director.SetStage(chapter, wave);
                mission.Begin(chapter, wave);
                Physics.SyncTransforms();
                check(string.IsNullOrEmpty(mission.FailureReason), "Required authored pilot points are reachable " + chapter + "/" + wave);
            };
            begin(1, 1);
            var points = Get<List<Transform>>(mission, "taskPoints");
            var gate = Get<Transform>(mission, "pilotRouteGate");
            check(
                gate != null && gate.gameObject.activeSelf && gate.GetComponent<Collider>() != null,
                "Route preparation begins with a real closed passage body"
            );
            approach(points[0].position, "route signal");
            mission.Tick(4.1f);
            check(
                mission.ObjectiveComplete && !gate.gameObject.activeSelf && StageIsSafe(hp),
                "Occupying the clear signal opens the actual gate and immediately ends danger"
            );
            begin(1, 2);
            var cargo = Get<List<GameObject>>(mission, "objectiveObjects");
            check(cargo.Count == 1, "Prepared route requires one cargo journey");
            var root = Get<GameObject>(mission, "missionRoot");
            var cover = root.GetComponentsInChildren<NavMeshObstacle>().Where(o => o.name.Contains("侧翼掩体")).ToArray();
            check(cover.Length > 0 && cover.All(o => o.carving), "Following stage reconstructs solid side cover beside the opened route");
            approach(cargo[0].transform.position, "single prepared cargo");
            mission.Tick(0.1f);
            check(Get<bool>(mission, "cargoCarried"), "Prepared cargo proximity pickup remains automatic");
            approach(Get<Vector3>(mission, "depotPosition"), "prepared return route");
            mission.Tick(0.1f);
            check(mission.ObjectiveComplete, "One prepared cargo return completes the second stage");
            begin(1, 3);
            points = Get<List<Transform>>(mission, "taskPoints");
            approach(points[0].position, "automatic exit");
            mission.Tick(35f);
            check(
                !mission.ObjectiveComplete && mission.ProtectedFacility == null && mission.OperationAction == null,
                "Exit starts automatically without a vulnerable facility or extra action button"
            );
            mission.Tick(1.1f);
            check(mission.ObjectiveComplete && StageIsSafe(hp), "Automatic exit needs completion and actual arrival, then clears danger");
            begin(3, 1);
            var targets = Get<List<GameObject>>(mission, "objectiveObjects");
            check(
                targets.Count == 1 && BeachThreatPlan.Create(3, 1).Count(k => k == BeachEnemyKind.Shield) == 1,
                "First shield lesson uses one facility and one initial shield guardian"
            );
            var target = targets[0];
            var health = target.GetComponent<Health>();
            var body = target.GetComponent<Collider>();
            var stand = typeof(BeachOperationV2Validation).GetMethod("LegalStand", BindingFlags.Static | BindingFlags.NonPublic);
            Vector3 destination = (Vector3)stand.Invoke(null, new object[] { body.bounds, avatar.transform.position, cc.radius });
            approach(destination, "shield facility gun approach");
            var query = new HitscanWeapon();
            var muzzle = Get<Transform>(avatar.GetComponent<PlayerCombat>(), "firePoint");
            int shots = 0;
            while (!health.IsDead && shots++ < 50)
            {
                Vector3 aim = body.bounds.center - muzzle.position;
                RaycastHit hit;
                check(
                    query.TryGetHit(new Ray(muzzle.position, aim.normalized), aim.magnitude + 0.2f, ~0, avatar.transform, out hit) && hit.collider.GetComponentInParent<Health>() == health,
                    "Initial-gun ray reaches shield facility " + shots
                );
                HitscanWeapon.ApplyDamage(hit, 10f);
            }

            check(
                health.IsDead && mission.ObjectiveComplete && StageIsSafe(hp),
                "Ordinary gun damage clears shield lesson and stops danger"
            );
            begin(3, 1);
            target = Get<List<GameObject>>(mission, "objectiveObjects")[0];
            health = target.GetComponent<Health>();
            var powder = Get<List<BeachInteractiveProp>>(mission, "props").Last(p => p.PropKind == BeachInteractiveProp.Kind.PowderBarrel);
            float beforeBlast = health.CurrentHealth;
            powder.TakeDamage(40f);
            check(
                health.CurrentHealth < beforeBlast,
                "Authored nearby barrel and chain damage visibly change the defended facility without requiring a skill"
            );
            begin(3, 2);
            points = Get<List<Transform>>(mission, "taskPoints");
            approach(points[0].position, "cargo window pickup");
            mission.Tick(0.1f);
            check(Get<bool>(mission, "taskStarted") && !points[0].gameObject.activeSelf, "Cargo window picks up its free mainline item");
            check(mission.TryInteract(), "Carried cargo may be placed down for combat");
            mission.Tick(2f);
            check(
                !Get<bool>(mission, "taskStarted") && points[0].gameObject.activeSelf,
                "Placed cargo stays available and does not auto-pick while clearing nearby threats"
            );
            check(mission.TryInteract() && Get<bool>(mission, "taskStarted"), "Placed mainline cargo can be freely retrieved");
            Vector3 legalDrop = Get<Vector3>(mission, "pilotCargoGround");
            Vector3 previousPosition = avatar.transform.position;
            cc.enabled = false;
            avatar.transform.position = new Vector3(1000f, -100f, 1000f);
            cc.enabled = true;
            check(
                mission.TryInteract() && points[0].position == legalDrop,
                "A drop outside legal ground returns cargo to its last reachable dry-ground position"
            );
            cc.enabled = false;
            avatar.transform.position = previousPosition;
            cc.enabled = true;
            Physics.SyncTransforms();
            check(mission.TryInteract() && Get<bool>(mission, "taskStarted"), "Recovered fallback cargo remains free to retrieve");
            approach(points[1].position, "cargo window delivery");
            mission.Tick(0.1f);
            check(mission.ObjectiveComplete && StageIsSafe(hp), "Recoverable cargo delivery completes without any skill activation");
            begin(3, 3);
            targets = Get<List<GameObject>>(mission, "objectiveObjects");
            for (int i = 0; i < targets.Count; i++)
            {
                approach(targets[i].transform.position, "side exit " + i);
                mission.Tick(0.1f);
            }

            check(mission.ObjectiveComplete, "Side withdrawal progresses by movement instead of repeating an alarm-return task");
            check(!EditorApplication.isPlaying, "Pilot validation stayed out of Play Mode");
            log.Add("NOT MEASURED: live combat success, mobile reaction, runtime NavMesh carving, visual composition or fun. These are isolated Edit Mode controller, ray and task checks.");
            Directory.CreateDirectory("Docs/Testing/CampaignFun-20261013");
            File.WriteAllLines("Docs/Testing/CampaignFun-20261013/Pilots.txt", log);
            return log.Count + " actual-town early pilot checks passed; no Play Mode.";
        }
        catch (Exception error)
        {
            Directory.CreateDirectory("Docs/Testing/CampaignFun-20261013");
            log.Add("FAIL " + error);
            File.WriteAllLines("Docs/Testing/CampaignFun-20261013/Pilots.txt", log);
            throw;
        }
        finally
        {
            try
            {
                if (mission != null)
                {
                    mission.End();
                }

                if (director != null)
                {
                    director.ClearEncounter();
                }
            }
            finally
            {
                try
                {
                    if (avatar != null)
                    {
                        UnityEngine.Object.DestroyImmediate(avatar);
                    }

                    if (host != null)
                    {
                        UnityEngine.Object.DestroyImmediate(host);
                    }

                    if (fixture.IsValid() && fixture.isLoaded)
                    {
                        EditorSceneManager.CloseScene(fixture, true);
                    }

                    if (opened && battle.IsValid() && battle.isLoaded)
                    {
                        EditorSceneManager.CloseScene(battle, true);
                    }
                }
                finally
                {
                    if (previous.IsValid() && previous.isLoaded)
                    {
                        SceneManager.SetActiveScene(previous);
                    }

                    currentField.SetValue(null, previousCurrent);
                    UnityEngine.Random.state = random;
                }
            }
        }
    }
}
