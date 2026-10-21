using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Real-town controller/ray checks and isolated runtime carving/arrival checks are separate evidence.
/// </summary>
public static class BeachTacticalPrototypeValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private const string Key = "BeachTacticalPrototypeValidation.";

    private static T Get<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);

    private static void Set(object owner, string name, object value) => owner.GetType().GetField(name, Hidden).SetValue(owner, value);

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

    [MenuItem("Tools/Beach Game/Validate Tactical Prototype (No Play Mode)")]
    private static void Menu() => Debug.Log(Run());

    public static string Run() => BeachValidationStorageScope.Run(Validate);

    private static string Validate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required.");
        var log = new List<string>();
        Action<bool, string> check = (ok, label) =>
        {
            if (!ok) throw new InvalidOperationException(label);
            log.Add("PASS " + label);
        };
        foreach (int mask in new[] { 0, 1, 2, 3 })
        {
            var state = new BeachOperationState(BeachOperationKind.TacticalMedicine);
            check(!state.DestroyFacility(1), "Shooting cannot activate the crane");
            if ((mask & 1) != 0)
            {
                state.DestroyFacility(0);
            }

            if ((mask & 2) != 0)
            {
                state.DeployTacticalCrane();
            }

            check(!state.Complete && !state.DeliverMedicine(), "Optional actions never complete the mission without medicine: " + mask);
            check(!state.ReinforcementsStopped, "Optional actions never stop ordinary reinforcement: " + mask);
            check(
                state.ToggleCargo() && state.DeliverMedicine() && state.Complete && !state.DeliverMedicine(),
                "One delivery completes each optional-action combination once: " + mask
            );
            var run = new BeachRunModel();
            run.BeginTacticalPrototype();
            check(
                run.CompleteTacticalPrototype() && run.CompletedWaves == 1 && run.EarnedCoins == 0 && !run.CompleteTacticalPrototype(),
                "Sample victory is a single stage with no campaign payout"
            );
            run.Begin(6);
            check(
                !run.IsTacticalPrototype && run.ClearWave() == 8 && run.Phase == BeachRunPhase.Upgrade,
                "Ordinary chapter six retains its three-stage progression"
            );
        }

        for (int cycle = 0; cycle < 18; cycle++)
        {
            check(
                BeachTacticalPlan.Reinforcements(cycle, true).All(k => !BeachTacticalPlan.IsElite(k)) && BeachTacticalPlan.Reinforcements(cycle, true).Length == 2,
                "Disabled command still supplies two ordinary defenders: " + cycle
            );
        }

        check(
            Enumerable.Range(0, 18).SelectMany(i => BeachTacticalPlan.Reinforcements(i, false)).Any(BeachTacticalPlan.IsElite),
            "Active command includes elite pressure"
        );
        var original = SceneManager.GetActiveScene();
        var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        bool opened = !battle.isLoaded;
        if (opened)
        {
            battle = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
        }

        var fixture = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(fixture);
        var host = new GameObject("Tactical sample validation");
        GameObject avatar = null;
        BeachChapterMission mission = null;
        EnemyDirector director = null;
        try
        {
            var source = battle.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachRunController>(true)).Single();
            avatar = UnityEngine.Object.Instantiate(Get<PlayerController>(source, "player").gameObject);
            foreach (var behaviour in avatar.GetComponentsInChildren<MonoBehaviour>())
            {
                behaviour.enabled = false;
            }

            var hp = avatar.GetComponent<Health>();
            hp.ResetHealth();
            var cc = avatar.GetComponent<CharacterController>();
            director = host.AddComponent<EnemyDirector>();
            Copy(Get<EnemyDirector>(source, "director"), director);
            director.BindPlayer(avatar.transform);
            mission = host.AddComponent<BeachChapterMission>();
            Copy(source.GetComponent<BeachChapterMission>(), mission);
            mission.Configure(director, avatar.transform, hp, Get<PlayerWaterRefuge>(source, "waterRefuge"));
            mission.BeginTacticalPrototype();
            Physics.SyncTransforms();
            check(string.IsNullOrEmpty(mission.FailureReason), "Real-town sample has no unreachable required point");
            var cargo = Get<Transform>(mission, "operationCargo");
            var station = Get<Transform>(mission, "operationStation");
            var console = Get<Transform>(mission, "craneConsole");
            var box = Get<BoxCollider>(mission, "craneBody");
            check(box != null && !box.enabled && console.gameObject.activeSelf, "Real town has a clear optional crane landing");
            check(mission.OperationTargets.Count == 1, "Only the optional command station is a damage target");
            var target = mission.OperationTargets[0];
            var walk = typeof(BeachOperationV2Validation).GetMethod("Walk", BindingFlags.Static | BindingFlags.NonPublic);
            var stand = typeof(BeachOperationV2Validation).GetMethod("LegalStand", BindingFlags.Static | BindingFlags.NonPublic);
            Action<Transform, string> approach = (point, label) =>
            {
                var body = point.GetComponent<Collider>();
                Vector3 destination = body != null ? (Vector3)stand.Invoke(null, new object[] { body.bounds, cc.transform.position, cc.radius }) : point.position + Vector3.back;
                walk.Invoke(null, new object[] { cc, destination, check, label });
                Physics.SyncTransforms();
            };
            approach(target.transform, "command station");
            var query = new HitscanWeapon();
            var muzzle = Get<Transform>(avatar.GetComponent<PlayerCombat>(), "firePoint");
            RaycastHit hit;
            Vector3 aim = target.BodyBounds.center - muzzle.position;
            check(
                query.TryGetHit(new Ray(muzzle.position, aim), aim.magnitude + 0.2f, ~0, avatar.transform, out hit) && hit.collider.GetComponentInParent<BeachOperationTarget>() == target,
                "Actual muzzle reaches the command station"
            );
            HitscanWeapon.ApplyDamage(hit, 1000f);
            check(
                mission.TacticalCommandDisabled && !mission.ObjectiveComplete,
                "Command station accepts weapon damage without completing the objective"
            );
            approach(console, "crane console");
            check(mission.OperationAction == "操作起重机" && mission.TryInteract(), "Real controller can operate the optional console");
            mission.Tick(1f);
            hp.TakeDamage(1f);
            check(!mission.OperationRepairing, "Damage cancels console operation");
            check(mission.TryInteract(), "Interrupted console can be retried");
            mission.Tick(3.1f);
            mission.Tick(2f);
            var landing = Get<Vector3>(mission, "craneLanding");
            string blockers = string.Join(
                ",",
                Physics.OverlapBox(
                    landing + Vector3.up * 1.2f,
                    new Vector3(2.8f, 1f, 1.5f),
                    box.transform.rotation,
                    ~0,
                    QueryTriggerInteraction.Ignore
                ).Select(c => c.name)
            );
            check(
                mission.Operation.TacticalCraneDeployed && box.enabled && Get<NavMeshObstacle>(mission, "craneObstacle").enabled,
                "Real-town box deploys a solid body and carving obstacle; landing=" + landing + "; blockers=" + blockers
            );
            Vector3 across = box.transform.forward;
            Vector3 center = box.bounds.center;
            check(
                Physics.Raycast(center - across * 4f, across, out hit, 8f, ~0, QueryTriggerInteraction.Ignore) && hit.collider == box,
                "Deployed box blocks a horizontal bullet ray"
            );
            approach(cargo, "medicine warehouse");
            mission.Tick(0.1f);
            check(mission.Operation.Carrying && !mission.ObjectiveComplete, "Picking up medicine changes the objective to delivery");
            approach(station, "aid station");
            mission.Tick(0.1f);
            check(mission.ObjectiveComplete, "Actual controller route can finish medicine delivery after both optional actions");
            mission.End();
            cc.enabled = false;
            avatar.transform.position = Get<PlayerController>(source, "player").transform.position;
            cc.enabled = true;
            mission.BeginTacticalPrototype();
            Physics.SyncTransforms();
            approach(Get<Transform>(mission, "operationCargo"), "direct medicine route");
            mission.Tick(0.1f);
            approach(Get<Transform>(mission, "operationStation"), "direct delivery route");
            mission.Tick(0.1f);
            check(
                mission.ObjectiveComplete && !mission.Operation.TacticalCommandDisabled && !mission.Operation.TacticalCraneDeployed,
                "Actual controller can finish directly without either optional action"
            );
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

        System.IO.Directory.CreateDirectory("Logs/TacticalPrototype");
        System.IO.File.WriteAllText("Logs/TacticalPrototype/editmode.txt", string.Join("\n", log));
        return log.Count + " tactical state / real-town controller / ray checks passed.";
    }

    private static IEnumerator running;
    private static int frame;
    private static bool background;

    [Serializable]
    private sealed class SavedScenes
    {
        public SceneSetup[] scenes;
    }

    [InitializeOnLoadMethod]
    private static void Hook()
    {
        EditorApplication.playModeStateChanged -= ModeChanged;
        EditorApplication.playModeStateChanged += ModeChanged;
    }

    public static string BeginRuntime()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Start from Edit Mode");
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Preserve unsaved scene edits first");
        }

        SessionState.SetString(Key + "Scenes", JsonUtility.ToJson(new SavedScenes { scenes = EditorSceneManager.GetSceneManagerSetup() }));
        SessionState.SetString(Key + "Start", AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
        SessionState.SetBool(Key + "Active", true);
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scripts/Editor/Fixtures/EnemyMissionSmoke.unity");
        EditorApplication.isPlaying = true;
        return "Isolated tactical runtime check started; user scenes and saves are preserved.";
    }

    private static void ModeChanged(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(Key + "Active", false)) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            EditorApplication.delayCall += () =>
            {
                background = Application.runInBackground;
                Application.runInBackground = true;
                running = Runtime();
                frame = -1;
                EditorApplication.update += Tick;
            };
        }

        if (state == PlayModeStateChange.ExitingPlayMode)
        {
            Stop();
        }

        if (state != PlayModeStateChange.EnteredEditMode) return;
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SessionState.GetString(Key + "Start", ""));
        var saved = JsonUtility.FromJson<SavedScenes>(SessionState.GetString(Key + "Scenes", ""));
        if (saved != null)
        {
            EditorSceneManager.RestoreSceneManagerSetup(saved.scenes);
        }

        SessionState.SetBool(Key + "Active", false);
    }

    private static void Tick()
    {
        EditorApplication.QueuePlayerLoopUpdate();
        if (Time.frameCount == frame) return;
        frame = Time.frameCount;
        try
        {
            if (running.MoveNext()) return;
        }
        catch (Exception error)
        {
            Report("FAILED: " + error);
        }

        Stop();
        EditorApplication.isPlaying = false;
    }

    private static void Stop()
    {
        EditorApplication.update -= Tick;
        var disposable = running as IDisposable;
        running = null;
        if (disposable != null)
        {
            try
            {
                disposable.Dispose();
            }
            finally
            {
                Application.runInBackground = background;
            }
        }
    }

    private static void Report(string text)
    {
        System.IO.Directory.CreateDirectory("Logs/TacticalPrototype");
        System.IO.File.WriteAllText("Logs/TacticalPrototype/runtime.txt", text);
        Debug.Log(text);
    }

    private static IEnumerator Runtime()
    {
        var log = new List<string>();
        Action<bool, string> check = (ok, label) =>
        {
            if (!ok) throw new InvalidOperationException(label);
            log.Add("PASS " + label);
        };
        var host = new GameObject("Isolated tactical runtime");
        NavMeshData data = null;
        NavMeshDataInstance navigation = default;
        var poolField = typeof(ObjectPoolManager).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic);
        object previousPool = poolField.GetValue(null);
        BeachChapterMission mission = null;
        EnemyDirector director = null;
        try
        {
            var source = new NavMeshBuildSource {
                shape = NavMeshBuildSourceShape.Box,
                size = new Vector3(160, 0.2f, 160),
                transform = Matrix4x4.TRS(new Vector3(40, -0.1f, -20), Quaternion.identity, Vector3.one)
            };
            data = NavMeshBuilder.BuildNavMeshData(
                NavMesh.GetSettingsByID(0),
                new List<NavMeshBuildSource> { source },
                new Bounds(new Vector3(40, 0, -20), new Vector3(164, 8, 164)),
                Vector3.zero,
                Quaternion.identity
            );
            check(data != null, "Runtime fixture builds a real NavMesh");
            navigation = NavMesh.AddNavMeshData(data);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(host.transform);
            floor.transform.position = new Vector3(40, -0.1f, -20);
            floor.transform.localScale = new Vector3(160, 0.2f, 160);
            var pool = new GameObject("Fixture pool");
            pool.transform.SetParent(host.transform);
            pool.AddComponent<ObjectPoolManager>();
            var avatar = new GameObject("Fixture player");
            avatar.transform.SetParent(host.transform);
            avatar.transform.position = new Vector3(27, 0, -77);
            var hp = avatar.AddComponent<Health>();
            hp.ResetHealth();
            director = host.AddComponent<EnemyDirector>();
            director.enabled = false;
            director.UseEncounterControl();
            director.BindPlayer(avatar.transform);
            var prefabs = Enum.GetValues(typeof(BeachEnemyKind)).Cast<BeachEnemyKind>().Select(k => AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/TacticalEnemies/" + k + ".prefab")).ToArray();
            Set(director, "enemyPrefabs", new[] { prefabs[0] });
            Set(director, "tacticalEnemyPrefabs", prefabs);
            var layout = host.AddComponent<BeachTownLayout>();
            var region = new BeachTownLayout.Region {
                title = "Test port",
                center = new Vector3(27, 0, -40),
                objectivePoints = new[] {
                    new Vector3(25, 0, -43),
                    new Vector3(40, 0, -38),
                    new Vector3(27, 0, -23),
                    new Vector3(50, 0, -30),
                    new Vector3(15, 0, -25),
                    new Vector3(33, 0, -54),
                    new Vector3(13, 0, -52),
                    new Vector3(48, 0, -50)
                },
                gates = Array.Empty<BeachSpawnGate>()
            };
            layout.Configure(new[] { region, region, region }, null);
            Set(director, "townLayout", layout);
            mission = host.AddComponent<BeachChapterMission>();
            Set(mission, "townLayout", layout);
            mission.Configure(director, avatar.transform, hp, null);
            int arrivals = 0;
            int elites = 0;
            int cleared = 0;
            director.MissionEnemySpawned += (ai, role) =>
            {
                ai.SetEncounterActive(false);
                arrivals++;
                if (BeachTacticalPlan.IsElite(ai.GetComponent<BeachEnemyArchetype>().Kind))
                {
                    elites++;
                }
            };
            director.EncounterCleared += () => cleared++;
            director.SetStage(6, 1);
            mission.BeginTacticalPrototype();
            director.BeginEncounter(4, 0);
            var box = Get<BoxCollider>(mission, "craneBody");
            var console = Get<Transform>(mission, "craneConsole");
            var cargo = Get<Transform>(mission, "operationCargo");
            var station = Get<Transform>(mission, "operationStation");
            check(box != null, "Runtime crane has a clear landing");
            avatar.transform.position = console.position + Vector3.back * 2.5f;
            Physics.SyncTransforms();
            check(mission.TryInteract(), "Runtime console accepts interaction");
            mission.Tick(1f);
            hp.TakeDamage(1f);
            check(!mission.OperationRepairing, "Runtime damage interrupts operation");
            check(mission.TryInteract(), "Runtime console retries");
            mission.Tick(3.1f);
            for (int i = 0; i < 20 && !mission.Operation.TacticalCraneDeployed; i++)
            {
                mission.Tick(0.2f);
                yield return null;
            }

            check(mission.Operation.TacticalCraneDeployed && box.enabled, "Runtime box lands with collision");
            for (int i = 0; i < 5; i++)
            {
                yield return null;
            }

            Vector3 from = box.transform.position - box.transform.forward * 5f;
            Vector3 to = box.transform.position + box.transform.forward * 5f;
            var path = new NavMeshPath();
            check(
                NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete && path.corners.Length > 2,
                "Runtime carving routes around the deployed box"
            );
            float now = Time.time;
            for (int i = 0; i < 14; i++)
            {
                now += 1f;
                director.TickEncounter(now, 1f);
                yield return null;
            }

            check(arrivals > 0 && elites > 0, "Active command creates real elite arrivals");
            mission.OperationTargets[0].TakeDamage(1000f);
            int eliteAtDisable = elites;
            for (int cycle = 0; cycle < 12; cycle++)
            {
                foreach (var enemy in EnemyAI.ActiveEnemies.ToArray())
                {
                    if (enemy != null)
                    {
                        enemy.GetComponent<Health>().TakeDamage(10000);
                        director.RemoveMissionEnemy(enemy.gameObject, BeachEnemyExitReason.MissionReset);
                    }
                }

                int before = arrivals;
                for (int tick = 0; tick < 25 && arrivals == before; tick++)
                {
                    now += 1f;
                    director.TickEncounter(now, 1f);
                    yield return null;
                }

                check(
                    arrivals > before && elites == eliteAtDisable && cleared == 0,
                    "Disabled command continues ordinary arrivals without elites: " + cycle
                );
                check(
                    director.LivingCount <= 6 && director.LivingThreat <= director.ThreatLimit,
                    "Runtime population/threat remain capped"
                );
            }

            mission.SetOperationActive(false);
            float seconds = Get<float>(mission, "tacticalElapsed");
            mission.Tick(10f);
            check(Get<float>(mission, "tacticalElapsed") == seconds, "Suspension freezes mission time");
            mission.SetOperationActive(true);
            avatar.transform.position = cargo.position + Vector3.back;
            Physics.SyncTransforms();
            mission.Tick(0.1f);
            check(mission.Operation.Carrying, "Runtime medicine pickup works");
            avatar.transform.position = station.position + Vector3.back * 2.6f;
            Physics.SyncTransforms();
            mission.Tick(0.1f);
            check(mission.ObjectiveComplete, "Runtime delivery completes with continuous enemies present");
            int final = arrivals;
            now += 100f;
            director.TickEncounter(now, 100f);
            check(arrivals == final && director.PendingCount == 0, "Completed objective stops queued arrivals");
            var obstacle = Get<NavMeshObstacle>(mission, "craneObstacle");
            mission.End();
            director.ClearEncounter();
            yield return null;
            check(obstacle == null, "Ending the mission destroys its runtime carving obstacle");
            Report(log.Count + " isolated tactical runtime checks passed; arrivals=" + arrivals + ".\n" + string.Join("\n", log));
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

            if (navigation.valid)
            {
                navigation.Remove();
            }

            if (data != null)
            {
                UnityEngine.Object.Destroy(data);
            }

            UnityEngine.Object.Destroy(host);
            poolField.SetValue(null, previousPool);
        }
    }
}
