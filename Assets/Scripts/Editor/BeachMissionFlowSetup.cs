using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class BeachMissionFlowSetup
{
    private static TMP_FontAsset font;

    private static Sprite Art(string name) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Beach/Mobile/" + name + ".png");

    private static T One<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).Single();

    private static void Wire(UnityEngine.Object owner, string field, UnityEngine.Object value)
    {
        var so = new SerializedObject(owner);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static RectTransform Rect(string name, Transform parent)
    {
        var old = parent.Find(name) as RectTransform;
        if (old != null) return old;
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static void Region(Transform rect, float x0, float y0, float x1, float y1) => BeachUILayout.Region((RectTransform)rect, new Vector2(x0, y0), new Vector2(x1, y1));

    private static Image Picture(string name, Transform parent, string sprite, bool raycast = false)
    {
        var rect = Rect(name, parent);
        var image = rect.GetComponent<Image>() ?? rect.gameObject.AddComponent<Image>();
        image.sprite = Art(sprite);
        image.raycastTarget = raycast;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 2;
        return image;
    }

    private static TextMeshProUGUI Label(string name, Transform parent, string text, float max = 24)
    {
        var rect = Rect(name, parent);
        var label = rect.GetComponent<TextMeshProUGUI>() ?? rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.text = text;
        label.raycastTarget = false;
        label.enableAutoSizing = true;
        label.fontSizeMin = 14;
        label.fontSizeMax = max;
        label.color = new Color32(25, 55, 69, 255);
        label.alignment = TextAlignmentOptions.Center;
        return label;
    }

    private static Button Button(string name, Transform parent, string text, bool gold = false)
    {
        var image = Picture(name, parent, gold ? "GoldButton" : "TealButton", true);
        var b = image.GetComponent<Button>() ?? image.gameObject.AddComponent<Button>();
        b.targetGraphic = image;
        if (b.GetComponent<BeachButtonMotion>() == null)
        {
            b.gameObject.AddComponent<BeachButtonMotion>();
        }

        var label = Label("Label", b.transform, text);
        label.color = gold ? new Color32(25, 55, 69, 255) : new Color32(255, 247, 221, 255);
        Region(label.transform, 0.04f, 0.06f, 0.96f, 0.94f);
        return b;
    }

    private static void Box(Transform target, Vector2 position, Vector2 size)
    {
        var rect = (RectTransform)target;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    [MenuItem("Tools/Beach Game/Install Mission Flow and Checkpoints")]
    public static void Menu() => Debug.Log(Install());

    public static string Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        var hub = SceneManager.GetSceneByPath(BeachHubSetup.HubPath);
        var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        if (!hub.isLoaded || !battle.isLoaded || hub.isDirty || battle.isDirty)
        {
            throw new InvalidOperationException("Load and preserve both scenes before setup");
        }

        System.IO.Directory.CreateDirectory(".utmp/mission-flow/backups");
        foreach (var scene in new[] { hub, battle })
        {
            var path = ".utmp/mission-flow/backups/" + scene.name + ".unity";
            if (!System.IO.File.Exists(path))
            {
                EditorSceneManager.SaveScene(scene, path, true);
            }
        }

        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BeachGameSetup.FontPath);
        var menu = One<BeachMainMenu>(hub);
        var safe = menu.transform.Find("SafeArea");
        var shade = Picture("ResumePanel", safe, "OceanFrame", true);
        shade.color = new Color(0.02f, 0.08f, 0.12f, 0.85f);
        Region(shade.transform, 0, 0, 1, 1);
        if (shade.GetComponent<BeachUITransition>() == null)
        {
            shade.gameObject.AddComponent<BeachUITransition>();
        }

        var card = Picture("Card", shade.transform, "PaperFrame", true);
        Region(card.transform, 0.18f, 0.20f, 0.82f, 0.80f);
        var title = Label("Title", card.transform, "继续未完成章节？", 36);
        Region(title.transform, 0.05f, 0.78f, 0.95f, 0.94f);
        var detail = Label("Detail", card.transform, "保留目标进度、等级与强化 · 可继续或重开", 26);
        Region(detail.transform, 0.06f, 0.31f, 0.94f, 0.77f);
        var resume = Button("Continue", card.transform, "继续进度", true);
        Region(resume.transform, 0.04f, 0.08f, 0.33f, 0.25f);
        var restart = Button("Restart", card.transform, "重新开始");
        Region(restart.transform, 0.355f, 0.08f, 0.645f, 0.25f);
        var cancel = Button("Cancel", card.transform, "返回营地");
        Region(cancel.transform, 0.67f, 0.08f, 0.96f, 0.25f);
        Wire(menu, "resumePanel", shade.gameObject);
        Wire(menu, "checkpointDetail", detail);
        Wire(menu, "continueChapter", resume);
        Wire(menu, "restartChapter", restart);
        Wire(menu, "cancelContinue", cancel);
        Wire(menu, "buildVersionLabel", safe.Find("Home/CampTag").GetComponent<TextMeshProUGUI>());
        safe.Find("Home/CampTag").GetComponent<TextMeshProUGUI>().text = BeachRuntimeCapabilities.DeveloperVersion ? "开发者版本\n全章节开放" : "正式版本\n通关解锁章节";
        var chapterMenu = menu.GetComponentInChildren<BeachChapterMenu>(true);
        var entries = new SerializedObject(chapterMenu).FindProperty("entries");
        for (int i = 0; i < entries.arraySize; i++)
        {
            entries.GetArrayElementAtIndex(i).FindPropertyRelative("description").stringValue = BeachChapterCatalog.Get(i + 1).Briefing;
        }

        entries.serializedObject.ApplyModifiedPropertiesWithoutUndo();
        BeachUITransition.Set(shade.gameObject, false, true);
        var view = One<BeachRunUI>(battle);
        var hud = view.transform.Find("SafeArea/GameplayHUD");
        Box(hud.Find("WaveBackdrop"), new Vector2(0, -70), new Vector2(720, 126));
        Box(hud.Find("Wave"), new Vector2(0, -28), new Vector2(696, 36));
        Box(hud.Find("Encounter"), new Vector2(0, -85), new Vector2(696, 72));
        foreach (string name in new[] { "Wave", "Encounter" })
        {
            var text = hud.Find(name).GetComponent<TextMeshProUGUI>();
            text.enableAutoSizing = true;
            text.fontSizeMin = 14;
            text.fontSizeMax = name == "Wave" ? 22 : 21;
            text.color = new Color32(255, 247, 221, 255);
            text.overflowMode = TextOverflowModes.Overflow;
        }

        var guideRoot = Rect("ObjectiveGuide", hud);
        Region(guideRoot, 0, 0, 1, 1);
        var guide = guideRoot.GetComponent<BeachObjectiveGuide>() ?? guideRoot.gameObject.AddComponent<BeachObjectiveGuide>();
        var pointer = Picture("Pointer", guideRoot, "OceanFrame");
        Box(pointer.transform, new Vector2(0, -180), new Vector2(144, 88));
        var pointerTransition = pointer.GetComponent<BeachUITransition>() ?? pointer.gameObject.AddComponent<BeachUITransition>();
        var transitionSettings = new SerializedObject(pointerTransition);
        transitionSettings.FindProperty("fadeOnly").boolValue = true;
        transitionSettings.ApplyModifiedPropertiesWithoutUndo();
        var arrow = Label("Arrow", pointer.transform, "▲", 29);
        arrow.color = Color.cyan;
        Region(arrow.transform, 0.32f, 0.67f, 0.68f, 0.98f);
        var distance = Label("Distance", pointer.transform, "任务目标\n20m", 19);
        distance.color = new Color32(255, 247, 221, 255);
        Region(distance.transform, 0.06f, 0.03f, 0.94f, 0.70f);
        Wire(guide, "pointer", pointer.rectTransform);
        Wire(guide, "arrow", arrow.rectTransform);
        Wire(guide, "distanceLabel", distance);
        Wire(view, "objectiveGuide", guide);
        pointer.gameObject.SetActive(false);
        safe = view.transform.Find("SafeArea");
        var pauseHint = safe.Find("PausePanel/Card/Subtitle").GetComponent<TextMeshProUGUI>();
        Region(pauseHint.transform, 0.06f, 0.65f, 0.94f, 0.78f);
        Wire(view, "checkpointHint", pauseHint);
        var stageHint = safe.Find("UpgradePanel/Card/Subtitle").GetComponent<TextMeshProUGUI>();
        Region(stageHint.transform, 0.05f, 0.70f, 0.95f, 0.83f);
        Wire(view, "stageHint", stageHint);
        var mission = One<BeachChapterMission>(battle);
        const string materialPath = "Assets/Gameplay/Adventure/ObjectiveBlue.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            material.color = new Color(0.08f, 0.85f, 1f);
            AssetDatabase.CreateAsset(material, materialPath);
        }

        Wire(mission, "objectiveMarkerMaterial", material);
        Wire(mission, "objectiveFont", font);
        foreach (var scene in new[] { hub, battle })
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        BeachAndroidBuild.ConfigureAPK();
        AssetDatabase.SaveAssets();
        return "Mission guidance, chapter resume prompt and Android APK configuration installed; no Play Mode";
    }
}
