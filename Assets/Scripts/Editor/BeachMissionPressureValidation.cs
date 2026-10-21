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
/// Isolated runtime arrivals: task proximity, repeated reinforcement, caps and mission lifecycle.
/// </summary>
public static class BeachMissionPressureValidation
{
    private const string Key = "BeachMissionPressureValidation.";
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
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

    [MenuItem("Tools/Beach Game/Validate Objective Reinforcements")]
    private static void Menu() => Debug.Log(Begin());

    public static string Begin()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Start from Edit Mode");
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Preserve unsaved scene edits first");
        }

        SessionState.SetString(Key + "Scenes", JsonUtility.ToJson(new SavedScenes { scenes = EditorSceneManager.GetSceneManagerSetup() }));
        SessionState.SetString(Key + "Start", AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
        var original = SceneManager.GetActiveScene();
        var fixture = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        const string path = "Assets/Scripts/Editor/Fixtures/EnemyMissionSmoke.unity";
        try
        {
            new GameObject("Isolated validation camera").AddComponent<Camera>();
            new GameObject("Isolated validation light").AddComponent<Light>().type = LightType.Directional;
            System.IO.Directory.CreateDirectory("Assets/Scripts/Editor/Fixtures");
            EditorSceneManager.SaveScene(fixture, path);
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(fixture, true);
        }

        AssetDatabase.Refresh();
        SessionState.SetBool(Key + "Active", true);
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
        EditorApplication.isPlaying = true;
        return "Isolated mission reinforcement runtime check started; original editor scenes will be restored.";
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
                running = Run();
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
        System.IO.Directory.CreateDirectory("Logs/ObjectiveReinforcements-20261008");
        System.IO.File.WriteAllText("Logs/ObjectiveReinforcements-20261008/runtime.txt", text);
        Debug.Log(text);
    }

    private static void Set(object target, string field, object value) => target.GetType().GetField(field, Hidden).SetValue(target, value);

    private static T Get<T>(object target, string field) => (T)target.GetType().GetField(field, Hidden).GetValue(target);

    private static IEnumerator Run()
    {
        var evidence = new List<string>();
        Action<bool, string> check = (ok, label) =>
        {
            if (!ok) throw new InvalidOperationException(label);
            evidence.Add("PASS " + label);
        };
        var host = new GameObject("Isolated mission reinforcement fixture");
        NavMeshData data = null;
        NavMeshDataInstance navigation = default;
        var poolField = typeof(ObjectPoolManager).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic);
        object priorPool = poolField.GetValue(null);
        EnemyDirector director = null;
        BeachChapterMission mission = null;
        var arrivals = new List<EnemyAI>();
        int spawned = 0;
        int cleared = 0;
        float now = Time.time;
        try
        {
            var source = new NavMeshBuildSource {
                shape = NavMeshBuildSourceShape.Box,
                size = new Vector3(160, 0.2f, 120),
                transform = Matrix4x4.TRS(new Vector3(40, -0.1f, 0), Quaternion.identity, Vector3.one)
            };
            data = NavMeshBuilder.BuildNavMeshData(
                NavMesh.GetSettingsByID(0),
                new List<NavMeshBuildSource> { source },
                new Bounds(new Vector3(40, 0, 0), new Vector3(164, 8, 124)),
                Vector3.zero,
                Quaternion.identity
            );
            check(data != null, "Real flat NavMesh builds");
            navigation = NavMesh.AddNavMeshData(data);
            var pool = new GameObject("Fixture pool");
            pool.transform.SetParent(host.transform);
            pool.AddComponent<ObjectPoolManager>();
            var avatar = new GameObject("Fixture player");
            avatar.transform.SetParent(host.transform);
            var hp = avatar.AddComponent<Health>();
            hp.ResetHealth();
            director = host.AddComponent<EnemyDirector>();
            director.enabled = false;
            director.UseEncounterControl();
            var prefabs = Enum.GetValues(typeof(BeachEnemyKind)).Cast<BeachEnemyKind>().Select(k => AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/TacticalEnemies/" + k + ".prefab")).ToArray();
            Set(director, "enemyPrefabs", new[] { prefabs[0] });
            Set(director, "tacticalEnemyPrefabs", prefabs);
            director.BindPlayer(avatar.transform);
            var layout = host.AddComponent<BeachTownLayout>();
            var region = new BeachTownLayout.Region {
                title = "Test task",
                center = new Vector3(40, 0, 0),
                objectivePoints = new[] {
                    new Vector3(40, 0, 0),
                    new Vector3(80, 0, 0),
                    new Vector3(50, 0, 20)
                },
                gates = Array.Empty<BeachSpawnGate>()
            };
            layout.Configure(new[] { region, region, region }, null);
            Set(director, "townLayout", layout);
            mission = host.AddComponent<BeachChapterMission>();
            Set(mission, "townLayout", layout);
            mission.Configure(director, avatar.transform, hp, null);
            director.EncounterCleared += () => cleared++;
            director.MissionEnemySpawned += (ai, role) =>
            {
                Vector3 d = ai.transform.position - mission.EnemySpawnFocus;
                d.y = 0;
                check(
                    d.magnitude >= 7.99f && d.magnitude <= 24.01f,
                    "Arrival " + spawned + " is near the current task, rather than the distant player"
                );
                check(
                    Vector3.Distance(ai.transform.position, avatar.transform.position) >= 8.99f,
                    "Arrival is outside the player safety radius"
                );
                check(role == BeachEncounterRole.None, "Repeated defenders have no duplicate mission-critical role");
                var gate = Get<BeachSpawnGate>(director, "announcedGate");
                check(
                    gate != null && Vector3.Distance(gate.transform.position, ai.transform.position) < 4f,
                    "Arrival matches the telegraphed task entry"
                );
                ai.SetEncounterActive(false);
                arrivals.Add(ai);
                spawned++;
            };
            director.SetStage(3, 1);
            mission.Begin(3, 1);
            director.BeginEncounter(3, 0);
            Physics.SyncTransforms();
            check(Vector3.Distance(mission.EnemySpawnFocus, avatar.transform.position) > 30f, "Task is deliberately far from the player");
            for (int cycle = 0; cycle < 20; cycle++)
            {
                int before = spawned;
                for (int tick = 0; tick < 25 && spawned == before; tick++)
                {
                    now += 1f;
                    director.TickEncounter(now, 1f);
                    yield return null;
                }

                check(spawned > before, "Clear/reinforce cycle " + cycle + " produces another arrival");
                check(
                    director.LivingCount <= 6 && director.LivingThreat <= director.ThreatLimit,
                    "Living population and threat stay capped"
                );
                foreach (var ai in arrivals.ToArray())
                {
                    if (ai != null)
                    {
                        ai.GetComponent<Health>().TakeDamage(10000);
                        director.RemoveMissionEnemy(ai.gameObject, BeachEnemyExitReason.MissionReset);
                    }
                }

                arrivals.Clear();
                Physics.SyncTransforms();
                now += 1f;
                director.TickEncounter(now, 1f);
                check(
                    cleared == 0 && director.EncounterRunning && !mission.ObjectiveComplete,
                    "Clearing enemies never stops an unfinished task"
                );
            }

            check(spawned > 30, "Reinforcements continue beyond the original wave and old eight-pulse limit");
            Vector3 first = mission.EnemySpawnFocus;
            var pickups = Get<List<GameObject>>(mission, "objectiveObjects");
            typeof(BeachChapterMission).GetMethod("RegisterPickup", Hidden).Invoke(mission, new object[] { pickups[0].GetComponent<BeachMissionPickup>() });
            mission.Tick(0.01f);
            check(Vector3.Distance(first, mission.EnemySpawnFocus) > 30f, "Next unfinished task moves the spawn focus");
            int prior = spawned;
            for (int tick = 0; tick < 25 && spawned == prior; tick++)
            {
                now += 1f;
                director.TickEncounter(now, 1f);
                yield return null;
            }

            check(spawned > prior, "Moving the objective still permits legal arrivals");
            director.SetEncounterActive(false);
            int pending = director.PendingCount;
            prior = spawned;
            now += 50;
            director.TickEncounter(now, 50);
            check(spawned == prior && director.PendingCount == pending, "Suspension prevents both queue growth and spawning");
            director.SetEncounterActive(true);
            for (int tick = 0; tick < 60; tick++)
            {
                now += 1;
                director.TickEncounter(now, 1);
                yield return null;
            }

            int populationLimit = Mathf.Min(6, prefabs[0].GetComponent<EnemyHabitat>().PopulationLimit);
            check(
                director.LivingCount <= 6 && director.LivingThreat <= director.ThreatLimit && director.LivingCount >= populationLimit,
                "Leaving enemies alive fills the bounded encounter (alive=" + director.LivingCount + ", threat=" + director.LivingThreat + ", habitat cap=" + populationLimit + ")"
            );
            prior = spawned;
            pending = director.PendingCount;
            now += 100;
            director.TickEncounter(now, 100);
            check(
                spawned == prior && director.PendingCount == pending,
                "Saturated encounter neither accumulates enemies nor expands its queue"
            );
            foreach (var ai in arrivals.ToArray())
            {
                if (ai != null)
                {
                    ai.GetComponent<Health>().TakeDamage(10000);
                    director.RemoveMissionEnemy(ai.gameObject, BeachEnemyExitReason.MissionReset);
                }
            }

            arrivals.Clear();
            Physics.SyncTransforms();
            Vector3 focus = mission.EnemySpawnFocus;
            Set(mission, "<ObjectivePosition>k__BackingField", new Vector3(10000, 0, 10000));
            prior = spawned;
            now += 50;
            director.TickEncounter(now, 50);
            check(
                spawned == prior && director.PendingCount > 0,
                "Unreachable task retains its quota instead of falling back to arbitrary map positions"
            );
            Set(mission, "<ObjectivePosition>k__BackingField", focus);
            Set(mission, "<FailureReason>k__BackingField", "Isolated failure");
            pending = director.PendingCount;
            now += 50;
            director.TickEncounter(now, 50);
            check(spawned == prior && director.PendingCount == pending, "Failed tasks cannot spawn or refill");
            Set(mission, "<FailureReason>k__BackingField", null);
            hp.TakeDamage(10000);
            now += 50;
            director.TickEncounter(now, 50);
            check(spawned == prior && director.PendingCount == pending, "Player death prevents arrivals");
            hp.ResetHealth();
            director.ClearEncounter();
            now += 50;
            director.TickEncounter(now, 50);
            check(
                !director.EncounterRunning && director.PendingCount == 0 && mission.AwaitingObjective,
                "Explicit encounter cleanup cannot be restarted by a still-active mission"
            );
            director.BeginEncounter(3, 0);
            check(director.PendingCount > 0, "Restart queues a fresh initial encounter");
            foreach (var item in pickups)
            {
                if (item.activeSelf)
                {
                    typeof(BeachChapterMission).GetMethod("RegisterPickup", Hidden).Invoke(mission, new object[] { item.GetComponent<BeachMissionPickup>() });
                }
            }

            check(mission.ObjectiveComplete, "Actual pickups finish the task");
            prior = spawned;
            now += 100;
            director.TickEncounter(now, 100);
            check(spawned == prior && director.PendingCount == 0, "Completion cancels pending arrivals and stops reinforcement");
            director.ClearEncounter();
            mission.End();
            now += 100;
            director.TickEncounter(now, 100);
            check(
                director.LivingCount == 0 && director.PendingCount == 0 && !director.EncounterRunning && !mission.HasEnemySpawnFocus,
                "Ending clears the encounter and task focus"
            );
            Report(evidence.Count + " runtime checks passed; " + spawned + " real enemy arrivals, 20 clear/reinforce cycles, moving objectives, telegraphs, saturation, blocked navigation, pause, failure, death, cleanup and completion.\n" + string.Join("\n", evidence));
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

            UnityEngine.Object.DestroyImmediate(host);
            poolField.SetValue(null, priorPool);
            if (navigation.valid)
            {
                navigation.Remove();
            }

            if (data != null)
            {
                UnityEngine.Object.DestroyImmediate(data);
            }
        }
    }
}
