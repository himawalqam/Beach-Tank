using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Repairs existing UI in place; never enters Play Mode or rebuilds the hierarchy.
/// </summary>
public static class BeachUIRepair
{
    [MenuItem("Tools/Beach Game/Repair UI Layout")]
    public static void RepairMenu() => Debug.Log(RepairLoadedScenes());

    public static string RepairLoadedScenes()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only.");
        System.IO.Directory.CreateDirectory("Temp/CodexUI/SceneBackups");
        int count = 0;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (scene.path != BeachHubSetup.HubPath && scene.path != "Assets/Scenes/SampleScene.unity") continue;
            string backup = "Temp/CodexUI/SceneBackups/" + scene.name + ".unity";
            if (!System.IO.File.Exists(backup) && !EditorSceneManager.SaveScene(scene, backup, true))
            {
                throw new InvalidOperationException("Could not back up " + scene.name);
            }

            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.GetComponent<BeachMainMenu>() != null)
                {
                    ApplyLobby(root.transform);
                }

                if (root.GetComponent<BeachRunUI>() != null)
                {
                    ApplyBattle(root.transform);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            count++;
        }

        AssetDatabase.SaveAssets();
        if (count == 2)
        {
            BeachPhoneUISetup.Install();
        }

        return "Repaired anchors, modal bounds, HUD text space and responsive rows in " + count + " scenes. Edit Mode only.";
    }

    private static void Prepare(Transform root)
    {
        var scaler = root.GetComponent<UnityEngine.UI.CanvasScaler>();
        if (scaler != null)
        {
            Undo.RecordObject(scaler, "Scale UI to screen height");
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = 1f;
        }

        foreach (var rect in root.GetComponentsInChildren<RectTransform>(true))
        {
            Undo.RecordObject(rect, "Repair UI anchors");
            if (rect.transform != root)
            {
                rect.localScale = Vector3.one;
            }
        }

        foreach (var label in root.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            Undo.RecordObject(label, "Fit UI text");
            float maximum = label.enableAutoSizing ? label.fontSizeMax : label.fontSize;
            label.enableAutoSizing = true;
            label.fontSizeMax = Mathf.Max(18f, maximum);
            label.fontSizeMin = Mathf.Min(18f, label.fontSizeMax);
            label.overflowMode = TextOverflowModes.Ellipsis;
            if (label.name == "Label")
            {
                Region(label.transform, 0.04f, 0.06f, 0.96f, 0.94f);
            }
        }
    }

    private static void ApplyLobby(Transform root)
    {
        Prepare(root);
        var safe = root.Find("SafeArea");
        var home = safe.Find("Home");
        Region(home, "Title", 0.05f, 0.78f, 0.49f, 0.93f);
        Region(home, "Subtitle", 0.05f, 0.71f, 0.49f, 0.77f);
        Region(home, "WalletBadge", 0.70f, 0.91f, 0.96f, 0.98f);
        Region(home, "Welcome", 0.05f, 0.31f, 0.48f, 0.44f);
        Region(home, "Controls", 0.05f, 0.09f, 0.21f, 0.17f);
        Region(home, "Characters", 0.23f, 0.09f, 0.39f, 0.17f);
        Region(home, "VoyageCard", 0.52f, 0.10f, 0.95f, 0.75f);
        var voyage = home.Find("VoyageCard");
        Region(voyage, "VoyageTitle", 0.06f, 0.86f, 0.94f, 0.97f);
        Region(voyage, "ChapterDetail", 0.06f, 0.52f, 0.94f, 0.84f);
        var first = BeachChapterCatalog.Get(1);
        voyage.Find("ChapterDetail").GetComponent<TextMeshProUGUI>().text = "第 1 章 · " + first.Title + "\n" + first.Briefing;
        Region(voyage, "ChooseChapters", 0.06f, 0.38f, 0.94f, 0.49f);
        Region(voyage, "StartGame", 0.06f, 0.20f, 0.94f, 0.34f);
        Region(voyage, "WeaponReward", 0.06f, 0.06f, 0.94f, 0.16f);
        Region(safe, "SaveStatus", 0.08f, 0.015f, 0.92f, 0.07f);
        var body = safe.Find("ChapterPanel/Body");
        var menu = safe.Find("ChapterPanel").GetComponent<BeachChapterMenu>();
        var chapters = new SerializedObject(menu).FindProperty("entries");
        chapters.arraySize = BeachChapterCatalog.ChapterCount;
        for (int i = 0; i < chapters.arraySize; i++)
        {
            var definition = BeachChapterCatalog.Get(i + 1);
            var entry = chapters.GetArrayElementAtIndex(i);
            entry.FindPropertyRelative("id").intValue = definition.Id;
            entry.FindPropertyRelative("title").stringValue = definition.Title;
            entry.FindPropertyRelative("description").stringValue = definition.Briefing;
        }

        chapters.serializedObject.ApplyModifiedProperties();
        menu.Open(BeachChapterCatalog.ChapterCount, 1, null);
        menu.Close();
        Region(body, 0.04f, 0.05f, 0.96f, 0.95f);
        Region(body, "Heading", 0.05f, 0.88f, 0.69f, 0.97f);
        Region(body, "Close", 0.78f, 0.89f, 0.96f, 0.97f);
        Region(body, "Page", 0.05f, 0.80f, 0.95f, 0.87f);
        Row(body, "ChapterSlot", 1, 5, new Rect(0.05f, 0.46f, 0.90f, 0.29f));
        Region(body, "Detail", 0.07f, 0.24f, 0.93f, 0.43f);
        Region(body, "Previous", 0.05f, 0.10f, 0.25f, 0.20f);
        Region(body, "Confirm", 0.34f, 0.10f, 0.66f, 0.20f);
        Region(body, "Next", 0.75f, 0.10f, 0.95f, 0.20f);
        Region(body, "Note", 0.07f, 0.025f, 0.93f, 0.085f);
        body.Find("Note").GetComponent<TextMeshProUGUI>().text = "选择后返回大厅 · 通关上一章开启下一章";
        var character = safe.Find("CharacterPanel/Card");
        Region(character, 0.10f, 0.09f, 0.90f, 0.91f);
        Region(character, "Title", 0.08f, 0.85f, 0.92f, 0.96f);
        Row(character, "Character", 0, 4, new Rect(0.055f, 0.40f, 0.89f, 0.41f));
        for (int i = 0; i < 4; i++)
        {
            var item = character.Find("Character" + i);
            Region(item, "Portrait", 0.07f, 0.38f, 0.93f, 0.96f);
            Region(item, "Label", 0.04f, 0.03f, 0.96f, 0.35f);
        }

        Region(character, "Detail", 0.06f, 0.25f, 0.94f, 0.36f);
        Region(character, "Unlock", 0.07f, 0.09f, 0.48f, 0.20f);
        Region(character, "Close", 0.52f, 0.09f, 0.93f, 0.20f);
        var ad = safe.Find("AdPlaceholderPanel/Card");
        Region(ad, 0.18f, 0.16f, 0.82f, 0.84f);
        Region(ad, "Title", 0.07f, 0.82f, 0.93f, 0.95f);
        Region(ad, "Detail", 0.08f, 0.45f, 0.92f, 0.77f);
        Region(ad, "SimulateCompleted", 0.18f, 0.23f, 0.82f, 0.36f);
        Region(ad, "Skip", 0.25f, 0.08f, 0.75f, 0.18f);
        ad.Find("SimulateCompleted/Label").GetComponent<TextMeshProUGUI>().text = "模拟完整观看";
        var controls = safe.Find("ControlLayoutPanel");
        Region(controls, "PreviewArea/Help", 0.15f, 0.90f, 0.85f, 0.98f);
        var toolbar = controls.Find("Toolbar");
        Region(toolbar, 0.08f, 0.70f, 0.92f, 0.87f);
        Region(toolbar, "Selected", 0.025f, 0.54f, 0.28f, 0.95f);
        Region(toolbar, "Size", 0.30f, 0.62f, 0.61f, 0.88f);
        Region(toolbar, "Save", 0.65f, 0.54f, 0.79f, 0.92f);
        Region(toolbar, "Cancel", 0.81f, 0.54f, 0.97f, 0.92f);
        Region(toolbar, "Reset", 0.025f, 0.08f, 0.25f, 0.42f);
        Region(toolbar, "Status", 0.28f, 0.02f, 0.97f, 0.47f);
    }

    private static void ApplyBattle(Transform root)
    {
        Prepare(root);
        var safe = root.Find("SafeArea");
        var hud = safe.Find("GameplayHUD");
        Box(hud.Find("WaveBackdrop"), new Vector2(0.5f, 1f), new Vector2(0f, -57f), new Vector2(600f, 78f));
        Box(hud.Find("Wave"), new Vector2(0.5f, 1f), new Vector2(0f, -39f), new Vector2(570f, 28f));
        Box(hud.Find("Encounter"), new Vector2(0.5f, 1f), new Vector2(0f, -73f), new Vector2(570f, 26f));
        Font(hud.Find("Wave"), 24f);
        Font(hud.Find("Encounter"), 21f);
        Box(hud.Find("HealthPanel"), new Vector2(0f, 1f), new Vector2(145f, -59f), new Vector2(250f, 78f));
        Region(hud, "HealthPanel/HealthIcon", 0.05f, 0.33f, 0.20f, 0.85f);
        Region(hud, "HealthPanel/HealthTitle", 0.25f, 0.69f, 0.93f, 0.96f);
        Region(hud, "HealthPanel/HealthTMP", 0.25f, 0.28f, 0.93f, 0.70f);
        Font(hud.Find("HealthPanel/HealthTitle"), 18f);
        Font(hud.Find("HealthPanel/HealthTMP"), 28f);
        hud.Find("HealthPanel/RecoveryStatus").gameObject.SetActive(false);
        Region(hud, "HealthPanel/HealthTrack", 0.06f, 0.15f, 0.94f, 0.25f);
        Region(hud, "HealthPanel/HealthTrail", 0.06f, 0.15f, 0.94f, 0.25f);
        Region(hud, "HealthPanel/HealthFill", 0.06f, 0.15f, 0.94f, 0.25f);
        Box(hud.Find("Pause"), Vector2.one, new Vector2(-46f, -98f), new Vector2(52f, 44f));
        Box(hud.Find("BossHUD"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(230f, 40f));
        Region(hud, "BossHUD/Title", 0.02f, 0.35f, 0.98f, 1f);
        Region(hud, "BossHUD/Track", 0.03f, 0.08f, 0.97f, 0.26f);
        Font(hud.Find("BossHUD/Title"), 20f);
        Box(hud.Find("SupplyHint"), new Vector2(0.5f, 0f), new Vector2(0f, 210f), new Vector2(400f, 26f));
        Font(hud.Find("SupplyHint"), 19f);
        var hintBackground = hud.Find("SupplyHintBackdrop");
        if (hintBackground == null)
        {
            var plate = UnityEngine.Object.Instantiate(hud.Find("WaveBackdrop").gameObject, hud);
            plate.name = "SupplyHintBackdrop";
            Undo.RegisterCreatedObjectUndo(plate, "Improve supply hint contrast");
            plate.GetComponent<UnityEngine.UI.Image>().color = new Color(0.05f, 0.17f, 0.22f, 0.85f);
            plate.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
            plate.transform.SetSiblingIndex(hud.Find("SupplyHint").GetSiblingIndex());
            hintBackground = plate.transform;
        }

        hintBackground.gameObject.SetActive(false);
        Region(hud, "EditorHint", 0.22f, 0.015f, 0.78f, 0.045f);
        hud.Find("EditorHint").GetComponent<TextMeshProUGUI>().text = "WASD / 鼠标 / R / B / 空格 / Shift / Ctrl · E 领取补给 · Esc 暂停 · F1 触摸预览";
        hud.Find("EditorHint").gameObject.SetActive(false);
        Box(hud.Find("CombatHUD"), new Vector2(0.5f, 0f), new Vector2(0f, 80f), new Vector2(300f, 74f));
        Box(hud.Find("CombatHUD/WeaponSpinner"), new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(36f, 36f));
        Box(hud.Find("CombatHUD/ReloadRadial"), new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(36f, 36f));
        Region(hud, "CombatHUD/AmmoValue", 0.19f, 0.35f, 0.96f, 0.94f);
        Region(hud, "CombatHUD/FireMode", 0.19f, 0.07f, 0.60f, 0.34f);
        Region(hud, "CombatHUD/ReloadLabel", 0.60f, 0.07f, 0.96f, 0.34f);
        Region(hud, "CombatHUD/ReloadTrack", 0.19f, 0.015f, 0.96f, 0.05f);
        Font(hud.Find("CombatHUD/AmmoValue"), 30f);
        Font(hud.Find("CombatHUD/FireMode"), 18f);
        Font(hud.Find("CombatHUD/ReloadLabel"), 18f);
        hud.Find("CombatHUD/Hint").gameObject.SetActive(false);
        Box(safe.Find("WalletBackdrop"), Vector2.one, new Vector2(-116f, -40f), new Vector2(192f, 44f));
        Box(safe.Find("Wallet"), Vector2.one, new Vector2(-116f, -40f), new Vector2(174f, 36f));
        Font(safe.Find("Wallet"), 22f);
        Region(safe, "SaveStatus", 0.26f, 0.015f, 0.74f, 0.05f);
        var defaults = AssetDatabase.LoadAssetAtPath<BeachControlDefaults>(BeachHubSetup.DefaultsPath);
        var move = hud.Find("MoveArea") as RectTransform;
        move.anchorMin = move.anchorMax = new Vector2(defaults.poses[0].x, defaults.poses[0].y);
        move.pivot = new Vector2(0.5f, 0.5f);
        move.anchoredPosition = Vector2.zero;
        move.sizeDelta = Vector2.one * 324f;
        string[] controls = { "MoveArea/JoystickBase", "Fire", "Aim", "Jump", "Crouch", "Reload", "Run" };
        for (int i = 0; i < controls.Length; i++)
        {
            var control = hud.Find(controls[i]) as RectTransform;
            control.anchorMin = control.anchorMax = i == 0 ? new Vector2(0.5f, 0.5f) : new Vector2(defaults.poses[i].x, defaults.poses[i].y);
            control.pivot = new Vector2(0.5f, 0.5f);
            control.anchoredPosition = Vector2.zero;
            control.sizeDelta = Vector2.one * defaults.sizes[i];
        }

        var view = root.GetComponent<BeachRunUI>();
        var settings = new SerializedObject(view);
        var collect = hud.Find("CollectSupply");
        if (collect == null)
        {
            var template = hud.Find("Pause").GetComponent<UnityEngine.UI.Button>();
            var button = UnityEngine.Object.Instantiate(template, hud);
            button.name = "CollectSupply";
            Undo.RegisterCreatedObjectUndo(button.gameObject, "Add explicit supply interaction");
            button.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
            button.GetComponentInChildren<TextMeshProUGUI>().text = "领取补给";
            collect = button.transform;
        }

        Box(collect, new Vector2(0.5f, 0f), new Vector2(0f, 170f), new Vector2(220f, 42f));
        Font(collect.Find("Label"), 22f);
        settings.FindProperty("collectSupplyButton").objectReferenceValue = collect.GetComponent<UnityEngine.UI.Button>();
        settings.ApplyModifiedProperties();
        collect.gameObject.SetActive(false);
        foreach (string name in new[] { "StartPanel", "UpgradePanel", "PausePanel", "ResultPanel", "SupplyPanel", "AdPlaceholderPanel" })
        {
            var card = safe.Find(name + "/Card");
            Box(card, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860f, 560f));
            Region(card, "IllustratedFrame", 0f, 0f, 1f, 1f);
            Region(card, "Title", 0.12f, 0.73f, 0.90f, 0.85f);
            Region(card, "Subtitle", 0.07f, 0.60f, 0.93f, 0.72f);
            Font(card.Find("Title"), 36f);
            Font(card.Find("Subtitle"), 22f);
            Region(card, "Sun", 0.025f, 0.86f, 0.09f, 0.94f);
        }

        var upgrade = safe.Find("UpgradePanel/Card");
        upgrade.Find("Subtitle").GetComponent<TextMeshProUGUI>().text = "选择一项强化 · 本局有效 · 无需观看广告";
        Row(upgrade, "Choice", 1, 3, new Rect(0.07f, 0.22f, 0.86f, 0.35f));
        Region(upgrade, "Skip", 0.32f, 0.07f, 0.68f, 0.17f);
        upgrade.Find("Skip/Label").GetComponent<TextMeshProUGUI>().text = "跳过强化";
        var supply = safe.Find("SupplyPanel/Card");
        Row(supply, "Supply", 0, 3, new Rect(0.07f, 0.22f, 0.86f, 0.35f));
        Region(supply, "Skip", 0.32f, 0.07f, 0.68f, 0.17f);
        var pause = safe.Find("PausePanel/Card");
        Region(pause, "Resume", 0.29f, 0.38f, 0.71f, 0.55f);
        Region(pause, "Restart", 0.08f, 0.15f, 0.48f, 0.30f);
        Region(pause, "Menu", 0.52f, 0.15f, 0.92f, 0.30f);
        var result = safe.Find("ResultPanel/Card");
        Region(result, "ResultDetail", 0.07f, 0.36f, 0.93f, 0.58f);
        Region(result, "Restart", 0.08f, 0.21f, 0.48f, 0.33f);
        Region(result, "Menu", 0.52f, 0.21f, 0.92f, 0.33f);
        Region(result, "WeaponUpgrade", 0.20f, 0.08f, 0.80f, 0.19f);
        if (result.Find("Advertisement") != null)
        {
            result.Find("Advertisement").gameObject.SetActive(false);
        }

        var start = safe.Find("StartPanel/Card");
        Region(start, "Detail", 0.07f, 0.36f, 0.93f, 0.58f);
        Region(start, "StartGame", 0.27f, 0.21f, 0.73f, 0.33f);
        Region(start, "WeaponUpgrade", 0.20f, 0.08f, 0.80f, 0.19f);
        if (start.Find("Advertisement") != null)
        {
            start.Find("Advertisement").gameObject.SetActive(false);
        }

        var ad = safe.Find("AdPlaceholderPanel/Card");
        Region(ad, "Subtitle", 0.08f, 0.52f, 0.92f, 0.70f);
        Region(ad, "AdMark", 0.37f, 0.36f, 0.63f, 0.48f);
        Region(ad, "SimulateCompleted", 0.22f, 0.22f, 0.78f, 0.34f);
        Region(ad, "Close", 0.30f, 0.08f, 0.70f, 0.20f);
        ad.Find("SimulateCompleted/Label").GetComponent<TextMeshProUGUI>().text = "模拟完整观看";
        foreach (var director in view.gameObject.scene.GetRootGameObjects())
        {
            var supplies = director.GetComponentInChildren<BeachSupplyDirector>(true);
            if (supplies == null) continue;
            Undo.RecordObject(supplies, "Reduce supply invitation frequency");
            var so = new SerializedObject(supplies);
            so.FindProperty("firstDelay").floatValue = 45f;
            so.FindProperty("repeatDelay").vector2Value = new Vector2(60f, 90f);
            so.ApplyModifiedProperties();
        }
    }

    private static void Row(Transform parent, string prefix, int first, int count, Rect area)
    {
        var buttons = new List<UnityEngine.UI.Button>();
        for (int i = first; i < first + count; i++)
        {
            var child = parent.Find(prefix + i);
            if (child != null)
            {
                buttons.Add(child.GetComponent<UnityEngine.UI.Button>());
            }
        }

        BeachUILayout.Row(buttons.ToArray(), area);
    }

    private static void Box(Transform item, Vector2 anchor, Vector2 position, Vector2 size)
    {
        if (item == null) return;
        var rect = item as RectTransform;
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        rect.localScale = Vector3.one;
    }

    private static void Font(Transform item, float size)
    {
        if (item == null) return;
        var label = item.GetComponent<TextMeshProUGUI>();
        label.enableAutoSizing = true;
        label.fontSizeMin = 16f;
        label.fontSizeMax = size;
        label.fontSize = size;
        label.enableWordWrapping = false;
    }

    private static void Region(Transform parent, string path, float x0, float y0, float x1, float y1)
    {
        if (parent != null)
        {
            Region(parent.Find(path), x0, y0, x1, y1);
        }
    }

    private static void Region(Transform item, float x0, float y0, float x1, float y1)
    {
        if (item != null)
        {
            BeachUILayout.Region(item as RectTransform, new Vector2(x0, y0), new Vector2(x1, y1));
        }
    }
}
