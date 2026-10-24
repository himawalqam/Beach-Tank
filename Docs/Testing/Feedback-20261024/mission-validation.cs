using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class MissionFeedbackValidation
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly List<string> Results = new List<string>();

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only.");
        Results.Clear();
        Scene original = SceneManager.GetActiveScene();
        bool dirty = original.isDirty;
        Scene preview = EditorSceneManager.NewPreviewScene();
        var owner = new GameObject("MissionPromptValidation");
        owner.SetActive(false);
        SceneManager.MoveGameObjectToScene(owner, preview);
        var mission = owner.AddComponent<BeachChapterMission>();
        var controller = owner.AddComponent<BeachRunController>();
        Set(controller, "chapterMission", mission);
        try
        {
            Check(mission.Prompt.Action == null, "Unstarted mission has no fabricated objective");
            for (int chapter = 1; chapter <= 25; chapter++)
            {
                for (int wave = 1; wave <= 3; wave++)
                {
                    Configure(mission, BeachStageCatalog.Get(chapter, wave), chapter);
                    BeachMissionPrompt prompt = mission.Prompt;
                    Check(!string.IsNullOrEmpty(prompt.Action) && !string.IsNullOrEmpty(prompt.Target), "Action and named target " + chapter + "/" + wave);
                    Check(prompt.Action.Length <= 23 && prompt.Target.Length <= 12, "Concise action and marker " + chapter + "/" + wave);
                }
            }

            Configure(mission, new BeachStageDefinition(BeachMissionType.Deliver, "carry", 2, deadline: 90));
            BeachMissionPrompt before = mission.Prompt;
            Set(mission, "cargoCarried", true);
            BeachMissionPrompt carrying = mission.Prompt;
            Check(carrying.Action.Contains("送回") && carrying.Target == "转运仓库" && carrying.Step != before.Step, "Pickup switches action, destination and cue step");
            Set(mission, "objectiveClock", 31f);
            Check(mission.Prompt.Progress.Contains("59秒") && mission.Prompt.Step == carrying.Step, "Deadline remains visible without retriggering the cue");

            Configure(mission, new BeachStageDefinition(BeachMissionType.Secure, "relay", task: BeachTaskKind.RelayTransfer), 2);
            before = mission.Prompt;
            Set(mission, "taskIndex", 1);
            Check(mission.Prompt.Action.Contains("按住安装") && mission.Prompt.Target == "浮标供电站" && mission.Prompt.Step != before.Step, "Battery transfer names its next installation target");
            int installStep = mission.Prompt.Step;
            Set(mission, "taskWorking", true);
            Set(mission, "taskAdvancing", true);
            Set(mission, "taskHold", 0.5f);
            Check(mission.Prompt.Progress.Contains("50%") && mission.Prompt.Step == installStep, "Hold progress is factual and does not repeat the target cue");
            Set(mission, "taskIndex", 2);
            Check(mission.Prompt.Progress.Contains("1/2") && mission.Prompt.Target == "供电电池", "Finishing one station shows the next battery and remaining count");

            Configure(mission, new BeachStageDefinition(BeachMissionType.Secure, "secure", 2, 6f));
            before = mission.Prompt;
            Set(mission, "contested", true);
            Check(mission.Prompt.Action.Contains("清除") && mission.Prompt.Step == before.Step, "Contested circle explains the blocker without repeatedly cueing");
            Set(mission, "zoneClock", 3.5f);
            Check(mission.Prompt.Progress.Contains("3秒"), "Circle countdown uses actual mission time");
            Set(mission, "<ObjectiveComplete>k__BackingField", true);
            Check(mission.Prompt.Action == "目标完成", "Completed objective stops directing the player to old props");

            Configure(mission, new BeachStageDefinition(BeachMissionType.Secure, "exit", seconds: 10f, task: BeachTaskKind.AutomaticExit));
            Set(mission, "taskStarted", true);
            Set(mission, "taskLaunch", 8f);
            before = mission.Prompt;
            Set(mission, "taskLaunch", 9f);
            Check(mission.Prompt.Step == before.Step && mission.Prompt.Progress.Contains("1秒"), "Automatic exit countdown stays quiet");
            Check(mission.Prompt.Action.Contains("蓝色撤离区内"), "Automatic exit explains the required waiting area");
            Set(mission, "taskLaunch", 10f);
            Check(mission.Prompt.Step != before.Step && mission.Prompt.Action.Contains("出口已开"), "Opening an exit produces one meaningful task change");

            Configure(mission, new BeachStageDefinition(BeachMissionType.Secure, "courier", operation: BeachOperationKind.Courier));
            var operation = (BeachOperationState)Get(mission, "operation");
            before = mission.Prompt;
            operation.RecordCommanderDeath();
            Check(mission.Prompt.Target == "掉落情报" && mission.Prompt.Action.Contains("回收") && mission.Prompt.Step != before.Step, "Courier death redirects the player to dropped intel");

            Configure(mission, new BeachStageDefinition(BeachMissionType.Secure, "intercept", operation: BeachOperationKind.Intercept));
            operation = (BeachOperationState)Get(mission, "operation");
            before = mission.Prompt;
            operation.ResolveSaboteur(true);
            Check(mission.Prompt.Action == before.Action && mission.Prompt.Target == before.Target && mission.Prompt.Step == before.Step
                && mission.Prompt.Progress.Contains("1/2"), "Ordinary interception count updates progress without a new-target cue");

            ValidateUI(preview, mission, controller);
            ValidateWiring("Assets/Scenes/SampleScene.unity");
            ValidateWiring("Assets/Scenes/KingdomBattle.unity");
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }

        Check(SceneManager.GetActiveScene() == original && original.isDirty == dirty, "Active scene and its dirty flag remain unchanged");
        string report = string.Join("\n", Results) + "\nTOTAL " + Results.Count + " PASS\n";
        File.WriteAllText("Docs/Testing/Feedback-20261024/mission-results.txt", report);
        return report;
    }

    private static void ValidateUI(Scene preview, BeachChapterMission mission, BeachRunController controller)
    {
        var root = new GameObject("MissionCanvas", typeof(RectTransform), typeof(Canvas));
        root.SetActive(false);
        SceneManager.MoveGameObjectToScene(root, preview);
        root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var safe = Rect("SafeArea", root.transform);
        Stretch(safe);
        var hud = Rect("GameplayHUD", safe);
        Stretch(hud);
        var board = Rect("WaveBackdrop", hud);
        var heading = Label("Wave", hud);
        var objective = Label("Encounter", hud);
        var guidance = Label("Guidance", hud);
        var view = root.AddComponent<BeachRunUI>();
        Set(view, "controller", controller);
        Set(view, "waveLabel", heading);
        Set(view, "encounterLabel", objective);
        Set(view, "guidanceLabel", guidance);
        Set(view, "gameplayHud", hud.gameObject);
        Invoke(view, "ConfigureMissionText");
        var guide = Rect("ObjectiveGuide", hud).gameObject.AddComponent<BeachObjectiveGuide>();
        var pointer = Rect("Pointer", guide.transform);
        pointer.sizeDelta = new Vector2(144, 88);
        var distance = Label("Distance", pointer);
        Stretch(distance.rectTransform);
        Set(guide, "pointer", pointer);
        Set(guide, "distanceLabel", distance);
        Set(guide, "upperPanels", new[] { board });
        Set(view, "objectiveGuide", guide);
        var cameraObject = new GameObject("PromptCamera", typeof(Camera));
        SceneManager.MoveGameObjectToScene(cameraObject, preview);
        var camera = cameraObject.GetComponent<Camera>();
        camera.enabled = false;
        Set(guide, "view", camera);
        var avatar = Rect("Avatar", root.transform);
        var layout = root.AddComponent<BeachHUDLayout>();
        root.SetActive(true);
        var run = new BeachRunModel();
        run.Begin(2);

        Configure(mission, new BeachStageDefinition(BeachMissionType.Secure, "relay", task: BeachTaskKind.RelayTransfer), 2);
        Set(mission, "taskIndex", 1);
        view.UpdateEncounter(run, "安装电池 0/2", new Vector3(12, 0, 0), true, 4, 2, false, null, avatar);
        float cueUntil = (float)Get(view, "missionCueUntil");
        Check(heading.text.Contains("新目标") && objective.text.Contains("现在") && objective.text.Contains("按住安装") && objective.text.Contains("0/2"), "HUD leads with action, progress and a brief new-target cue");
        view.UpdateEncounter(run, "安装电池 0/2", new Vector3(12, 0, 0), true, 4, 2, false, null, avatar);
        Check((float)Get(view, "missionCueUntil") == cueUntil, "Unchanged refresh does not restart the target cue");
        Invoke(guide, "LateUpdate");
        Check(distance.text == "浮标供电站\n12m", "Marker shows the actual destination name and planar distance");
        string previousText = distance.text;
        Invoke(guide, "LateUpdate");
        Check(object.ReferenceEquals(previousText, distance.text), "Stationary marker does not rewrite TMP text every frame");
        previousText = objective.text;
        view.UpdateEncounter(run, "安装电池 0/2", new Vector3(12, 0, 0), true, 4, 2, false, null, avatar);
        Check(object.ReferenceEquals(previousText, objective.text), "Unchanged HUD text retains its existing string instance");
        Set(view, "missionCueUntil", Time.unscaledTime - 1f);
        Invoke(view, "Update");
        Check(!heading.text.Contains("新目标") && objective.text.Contains("按住安装"), "Brief attention cue ends while the action remains visible");

        Configure(mission, new BeachStageDefinition(BeachMissionType.Eliminate, "eliminate", 0));
        view.UpdateEncounter(run, "清除本阶段全部敌人", Vector3.zero, false, 4, 2, false, avatar, avatar);
        Check(objective.text.Contains("清除") && objective.text.Contains("剩余敌人 6") && !pointer.gameObject.activeSelf, "Elimination without a world target still shows action and remaining enemies");
        view.ResetStageGuidance();
        view.UpdateEncounter(run, "清除本阶段全部敌人", Vector3.zero, false, 4, 2, false, avatar, avatar);
        Check(heading.text.Contains("新目标"), "Restarting the same stage presents its objective again");
        guide.Track(false, Vector3.zero, null);
        Check(!pointer.gameObject.activeSelf, "Explicitly hiding the guide clears the marker");

        var source = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/UI/Beach/BeachSans.asset");
        Check(source != null && source.sourceFontFile != null, "Layout verification uses a separate copy of the actual CJK font source");
        TMP_FontAsset font = null;
        if (source != null && source.sourceFontFile != null)
        {
            font = TMP_FontAsset.CreateFontAsset(source.sourceFontFile, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
            heading.font = objective.font = guidance.font = distance.font = font;
        }
        try
        {
            Check(font != null, "Text fit checks use an independent live CJK font asset");
            foreach (Vector2 size in new[] { new Vector2(1920, 1080), new Vector2(2400, 1080), new Vector2(1440, 1080), new Vector2(960, 540) })
            {
                // World-space fixture dimensions do not change the Editor's Game view or resolution.
                ((RectTransform)root.transform).sizeDelta = size;
                ((RectTransform)root.transform).ForceUpdateRectTransforms();
                layout.Refresh();
                Check(Mathf.Abs(board.rect.height - 116f) < 0.1f && objective.rectTransform.rect.height >= 62f, "Persistent two-row mission space " + size);
                foreach (BeachTaskKind task in Enum.GetValues(typeof(BeachTaskKind)))
                {
                    if (task == BeachTaskKind.None) continue;
                    Configure(mission, new BeachStageDefinition(BeachMissionType.Secure, "task", task: task));
                    for (int step = 0; step < 2; step++)
                    {
                        Set(mission, "taskIndex", step);
                        Set(mission, "taskStarted", step > 0);
                        view.UpdateEncounter(run, "task", new Vector3(125, 0, 0), true, 4, 2, false, null, avatar);
                        objective.ForceMeshUpdate();
                        Check(!objective.isTextOverflowing, "Action and progress fit " + task + "/" + step + " " + size);
                    }
                }

                view.UpdateGuidance(null, "普通战斗提示");
                layout.Refresh();
                Check(Mathf.Abs(board.rect.height - 150f) < 0.1f, "Temporary guidance has its own space " + size);
                Set(view, "guidanceUntil", Time.unscaledTime - 1f);
                Invoke(view, "Update");
                layout.Refresh();
                Check(guidance.text == "" && Mathf.Abs(board.rect.height - 116f) < 0.1f, "Expired guidance folds without hiding action or progress " + size);
                view.UpdateGuidance(null, null);
            }
        }
        finally
        {
            if (font != null)
            {
                foreach (Texture2D texture in font.atlasTextures) UnityEngine.Object.DestroyImmediate(texture);
                UnityEngine.Object.DestroyImmediate(font.material);
                UnityEngine.Object.DestroyImmediate(font);
            }
        }
    }

    private static void ValidateWiring(string path)
    {
        string source = File.ReadAllText(path);
        foreach (string field in new[] { "waveLabel", "encounterLabel", "guidanceLabel", "objectiveGuide", "pointer", "distanceLabel" })
        {
            Match match = Regex.Match(source, @"(?m)^  " + field + @": \{fileID: ([0-9]+)\}");
            Check(match.Success && match.Groups[1].Value != "0" && Regex.IsMatch(source, @"(?m)^--- !u![0-9]+ &" + match.Groups[1].Value + @"\r?$"), "Serialized " + field + " resolves in " + path);
        }
        Check(Regex.IsMatch(source, @"(?m)^  upperPanels:\r?\n  - \{fileID: [1-9][0-9]+\}"), "Marker avoids the wired upper HUD panels in " + path);
    }

    private static void Configure(BeachChapterMission mission, BeachStageDefinition stage, int chapter = 1)
    {
        Set(mission, "stage", stage);
        Set(mission, "chapter", BeachChapterCatalog.Get(chapter));
        Set(mission, "missionType", stage.Mission);
        Set(mission, "objectiveGoal", stage.Mission == BeachMissionType.Defend || stage.Mission == BeachMissionType.Survive ? Mathf.CeilToInt(stage.Seconds) : stage.Count);
        Set(mission, "objectiveCount", 0);
        Set(mission, "objectiveClock", 0f);
        Set(mission, "zoneClock", 0f);
        Set(mission, "taskIndex", 0);
        Set(mission, "taskHold", 0f);
        Set(mission, "taskLaunch", 0f);
        Set(mission, "taskStarted", false);
        Set(mission, "taskWorking", false);
        Set(mission, "cargoCarried", false);
        Set(mission, "pilotCargoDropped", false);
        Set(mission, "contested", false);
        Set(mission, "<ObjectiveComplete>k__BackingField", false);
        Set(mission, "operation", stage.Operation == BeachOperationKind.None ? null : new BeachOperationState(stage.Operation));
    }

    private static RectTransform Rect(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static TextMeshProUGUI Label(string name, Transform parent)
    {
        var label = Rect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        label.raycastTarget = false;
        label.fontSize = label.fontSizeMax = name == "Wave" ? 28f : 22f;
        label.text = "";
        return label;
    }

    private static object Get(object owner, string name) => owner.GetType().GetField(name, Flags).GetValue(owner);
    private static void Set(object owner, string name, object value) => owner.GetType().GetField(name, Flags).SetValue(owner, value);
    private static void Invoke(object owner, string name) => owner.GetType().GetMethod(name, Flags).Invoke(owner, null);

    private static void Check(bool valid, string message)
    {
        if (!valid) throw new InvalidOperationException(message);
        Results.Add("PASS " + message);
    }
}
