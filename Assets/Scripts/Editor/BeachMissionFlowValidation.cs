using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class BeachMissionFlowValidation
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

    private static T Get<T>(object owner, string name) => (T)owner.GetType().GetField(name, Flags).GetValue(owner);

    private static void Field(object owner, string name, object value) => owner.GetType().GetField(name, Flags).SetValue(owner, value);

    public static string Run()
    {
        var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        bool opened = !battle.isLoaded;
        if (opened)
        {
            battle = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", UnityEditor.SceneManagement.OpenSceneMode.Additive);
        }

        try
        {
            return BeachValidationStorageScope.Run(Isolated);
        }
        finally
        {
            if (opened)
            {
                UnityEditor.SceneManagement.EditorSceneManager.CloseScene(battle, true);
            }
        }
    }

    private static string Isolated()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("No Play Mode");
        int count = 0;
        Action<bool, string> check = (pass, label) =>
        {
            if (!pass) throw new InvalidOperationException("Mission/checkpoint check: " + label);
            count++;
        };
        for (int chapter = 1; chapter <= 25; chapter++)
        {
            var definition = BeachChapterCatalog.Get(chapter);
            check(
                Enumerable.Range(1, 3).All(w => definition.MissionForWave(w) == BeachStageCatalog.Get(chapter, w).Mission),
                "Authored three-stage mission flow: " + chapter
            );
            check(definition.ObjectiveCount <= 5 && definition.ObjectiveSeconds <= 40, "Bounded objective budget: " + chapter);
            check(definition.LandCount(2) <= 7 && definition.LandCount(3) <= 7, "Shorter follow-up encounters: " + chapter);
            check(
                BeachRuntimeCapabilities.ChapterLimit(false, chapter) == chapter && BeachRuntimeCapabilities.ChapterLimit(true, chapter) == 25,
                "Release/developer chapter access: " + chapter
            );
        }

        check(
            BeachRuntimeCapabilities.ChapterLimit(false, 0) == 1 && !BeachRuntimeCapabilities.CanRecordCompletion(true, 15, 3) && BeachRuntimeCapabilities.CanRecordCompletion(true, 3, 3),
            "Developer jumping does not unlock normal progression"
        );
        var run = new BeachRunModel();
        run.Begin(11);
        run.AddKillReward(10);
        run.ClearWave();
        var checkpoint = run.CaptureCheckpoint();
        checkpoint.level = 3;
        checkpoint.experience = 12;
        var restored = new BeachRunModel();
        check(
            restored.Restore(checkpoint) && restored.Phase == BeachRunPhase.Upgrade && restored.CompletedWaves == 1 && restored.EarnedCoins == 18,
            "Upgrade-screen checkpoint restores without paying rewards"
        );
        check(restored.Choose(BeachUpgrade.Movement) && restored.Wave == 2, "Resume advances exactly once after choice");
        checkpoint = restored.CaptureCheckpoint();
        var profile = new BeachProfile();
        profile.PutCheckpoint(checkpoint);
        BeachProfile decoded;
        bool future;
        check(
            BeachProfileRepository.Decode(BeachProfileRepository.Encode(profile), out decoded, out future) && decoded.FindCheckpoint(11).upgrades[4] == 1,
            "Checkpoint in profile snapshot and reload"
        );
        profile.PutCheckpoint(new BeachChapterCheckpoint { chapter = 12 });
        check(profile.checkpoints.Count == 2, "Independent per-chapter saves");
        profile.ClearCheckpoint(11);
        check(profile.FindCheckpoint(11) == null && profile.FindCheckpoint(12) != null, "Completion/restart clears only selected chapter");
        checkpoint.wave = 4;
        check(!checkpoint.Valid, "Invalid phase rejected");
        checkpoint.wave = 2;
        checkpoint.holdSeconds = float.NaN;
        check(!checkpoint.Valid, "Invalid time rejected");
        profile = new BeachProfile();
        // Actual v1 profiles carry ownership; v3 defaults no longer serialize that retired field.
        var legacy = JsonUtility.ToJson(profile).Replace(",\"checkpoints\":[]", "");
        legacy = legacy.Substring(0, legacy.Length - 1) + ",\"unlockedCharacters\":[\"default\",\"casual\"]}";
        var hash = typeof(BeachProfileRepository).GetMethod("Hash", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { legacy });
        // JsonUtility supplies JSON escaping; keep the envelope shape exact.
        string escaped = JsonUtility.ToJson(new Wrapper { value = legacy });
        escaped = escaped.Substring(9, escaped.Length - 10);
        string envelope = "{\"version\":1,\"data\":" + escaped + ",\"checksum\":\"" + hash + "\"}";
        check(
            BeachProfileRepository.Decode(envelope, out decoded, out future) && decoded.checkpoints.Count == 0 && decoded.unlockedChapter == 1,
            "Legacy profile defaults to empty checkpoints"
        );
        var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        var owner = battle.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachRunController>(true)).Single();
        var original = owner.GetComponent<BeachChapterMission>();
        var player = Get<PlayerController>(owner, "player");
        var host = new GameObject("Mission validation fixture");
        var avatar = new GameObject("Mission validation avatar");
        var mission = host.AddComponent<BeachChapterMission>();
        var hp = avatar.AddComponent<Health>();
        hp.ResetHealth();
        avatar.transform.position = player.transform.position;
        mission.Configure(Get<EnemyDirector>(owner, "director"), avatar.transform, hp, Get<PlayerWaterRefuge>(owner, "waterRefuge"));
        foreach (string name in new[] { "escortRoutes", "escortMarkerMaterial", "objectiveMarkerMaterial", "objectiveFont" })
        {
            Field(mission, name, original.GetType().GetField(name, Flags).GetValue(original));
        }

        try
        {
            mission.Begin(11, 1);
            check(
                mission.HasObjectiveMarker && mission.ObjectiveStatus.Contains("占领信标 0/3") && Get<int>(mission, "objectiveGoal") == 3,
                "Chapter 11 has an explicit three-beacon objective starting at zero completed"
            );
            var origin = avatar.transform.position;
            NavMeshHit start;
            check(NavMesh.SamplePosition(origin, out start, 8, NavMesh.AllAreas), "Avatar begins on authored navigation");
            var objectives = Get<List<GameObject>>(mission, "objectiveObjects");
            foreach (var objective in objectives)
            {
                var path = new NavMeshPath();
                check(
                    NavMesh.CalculatePath(start.position, objective.transform.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete,
                    "Objective is reachable on original terrain"
                );
            }

            avatar.transform.position = mission.ObjectivePosition;
            mission.Tick(6.1f);
            checkpoint = new BeachChapterCheckpoint {
                chapter = 11
            };
            mission.CaptureProgress(checkpoint);
            check(checkpoint.objectiveDone == 1 && !mission.ObjectiveComplete, "Holding actual blue circle completes one objective");
            avatar.transform.position = origin;
            mission.Begin(11, 1);
            mission.RestoreProgress(checkpoint);
            check(
                Get<int>(mission, "objectiveCount") == 1 && Get<List<GameObject>>(mission, "objectiveObjects")[1].activeSelf,
                "Resume highlights next beacon and preserves completed first beacon"
            );
            for (int i = 0; i < 2; i++)
            {
                avatar.transform.position = mission.ObjectivePosition;
                mission.Tick(6.1f);
            }

            check(mission.ObjectiveComplete, "Three beacon captures finish core mission");
            mission.Begin(11, 2);
            var tidalPoints = Get<List<Transform>>(mission, "taskPoints");
            check(
                mission.IsObjectiveMission && mission.HasObjectiveMarker && tidalPoints.Count == 3 && tidalPoints[0].gameObject.activeSelf && tidalPoints[1].gameObject.activeSelf && !tidalPoints[2].gameObject.activeSelf,
                "Stage 2 offers two tidal bridges before a shared exit"
            );
            avatar.transform.position = tidalPoints[0].position;
            mission.Tick(0.1f);
            check(
                !mission.ObjectiveComplete && tidalPoints[2].gameObject.activeSelf && !tidalPoints[1].gameObject.activeSelf,
                "Choosing one bridge opens the exit without requiring both routes"
            );
            avatar.transform.position = tidalPoints[2].position;
            mission.Tick(0.1f);
            check(mission.ObjectiveComplete, "Reaching the shared exit completes tidal fork");
            avatar.transform.position = origin;
            mission.Begin(12, 1);
            objectives = Get<List<GameObject>>(mission, "objectiveObjects");
            typeof(BeachChapterMission).GetMethod("RegisterPickup", Flags).Invoke(mission, new object[] { objectives[2].GetComponent<BeachMissionPickup>() });
            checkpoint = new BeachChapterCheckpoint {
                chapter = 12
            };
            mission.CaptureProgress(checkpoint);
            check(checkpoint.objectiveDone == 1 && checkpoint.objectiveMask == 4, "Nonsequential pickup identity saved");
            mission.Begin(12, 1);
            mission.RestoreProgress(checkpoint);
            objectives = Get<List<GameObject>>(mission, "objectiveObjects");
            check(
                !objectives[2].activeSelf && objectives[0].activeSelf && Get<int>(mission, "objectiveCount") == 1,
                "Pickup restore keeps actual collected box hidden"
            );
            mission.Begin(9, 1);
            check(mission.Escort != null, "Escort still has authored ship and route");
            mission.Escort.RestoreStops(1);
            checkpoint = new BeachChapterCheckpoint {
                chapter = 9
            };
            mission.CaptureProgress(checkpoint);
            mission.Begin(9, 1);
            mission.RestoreProgress(checkpoint);
            check(mission.Escort.CompletedStops == 1 && !mission.Escort.Complete, "Escort resumes at completed dock");
        }
        finally
        {
            mission.End();
            UnityEngine.Object.DestroyImmediate(host);
            UnityEngine.Object.DestroyImmediate(avatar);
        }

        var hub = SceneManager.GetSceneByPath(BeachHubSetup.HubPath);
        var source = hub.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachMainMenu>(true)).Single();
        var clone = UnityEngine.Object.Instantiate(source.gameObject);
        bool development = EditorUserBuildSettings.development;
        try
        {
            clone.GetComponent<Canvas>().enabled = false;
            EditorUserBuildSettings.development = true;
            profile = BeachProfileStore.Load();
            BeachProgressStore.Load(profile, source.Characters);
            profile.PutCheckpoint(new BeachChapterCheckpoint { chapter = 11, objectiveDone = 1 });
            check(BeachProfileStore.Save(profile), "Fixture profile ownership migration completed before checkpoint save");
            var menu = clone.GetComponent<BeachMainMenu>();
            typeof(BeachMainMenu).GetMethod("Start", Flags).Invoke(menu, null);
            Field(menu, "chapter", 11);
            typeof(BeachMainMenu).GetMethod("Launch", Flags).Invoke(menu, null);
            check(
                Get<GameObject>(menu, "resumePanel").activeSelf && Get<TextMeshProUGUI>(menu, "checkpointDetail").text.Contains("阶段 1/3"),
                "Compact stage checkpoint opens real continue/restart prompt"
            );
            Get<Button>(menu, "cancelContinue").onClick.Invoke();
            check(
                !Get<GameObject>(menu, "resumePanel").activeSelf && menu.Profile.FindCheckpoint(11) != null,
                "Cancel keeps saved chapter"
            );
            EditorUserBuildSettings.development = false;
            typeof(BeachMainMenu).GetMethod("Launch", Flags).Invoke(menu, null);
            check(
                !Get<GameObject>(menu, "resumePanel").activeSelf && Get<TextMeshProUGUI>(menu, "status").text.Contains("解锁"),
                "Release denies locked developer chapter"
            );
            check(Get<GameObject>(menu, "resumePanel").GetComponent<BeachUITransition>() != null, "Resume modal uses DOTween transition");
        }
        finally
        {
            EditorUserBuildSettings.development = development;
            UnityEngine.Object.DestroyImmediate(clone);
        }

        check(!EditorApplication.isPlaying, "Never entered Play Mode");
        return count + " mission/checkpoint/developer checks passed in Edit Mode";
    }

    [Serializable]
    private sealed class Wrapper
    {
        public string value;
    }
}
