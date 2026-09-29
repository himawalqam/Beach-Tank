using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Repairs existing UI in place; never enters Play Mode or rebuilds the hierarchy.</summary>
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
                throw new InvalidOperationException("Could not back up " + scene.name);
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.GetComponent<BeachMainMenu>() != null) ApplyLobby(root.transform);
                if (root.GetComponent<BeachRunUI>() != null) ApplyBattle(root.transform);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            count++;
        }
        AssetDatabase.SaveAssets();
        return "Repaired anchors, modal bounds, HUD text space and responsive rows in " + count + " scenes. Edit Mode only.";
    }
    private static void Prepare(Transform root)
    {
        foreach (var rect in root.GetComponentsInChildren<RectTransform>(true)) Undo.RecordObject(rect, "Repair UI anchors");
        foreach (var label in root.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            Undo.RecordObject(label, "Fit UI text");
            float maximum = label.enableAutoSizing ? label.fontSizeMax : label.fontSize;
            label.enableAutoSizing = true;
            label.fontSizeMax = Mathf.Max(18f, maximum);
            label.fontSizeMin = Mathf.Min(18f, label.fontSizeMax);
            label.overflowMode = TextOverflowModes.Ellipsis;
            if (label.name == "Label") Region(label.transform, 0.04f, 0.06f, 0.96f, 0.94f);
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
        Region(hud, "WaveBackdrop", 0.32f, 0.73f, 0.73f, 0.985f);
        Region(hud, "Wave", 0.33f, 0.92f, 0.72f, 0.978f);
        Region(hud, "Encounter", 0.335f, 0.748f, 0.715f, 0.91f);
        Region(hud, "HealthPanel", 0.018f, 0.84f, 0.205f, 0.985f);
        Region(hud, "HealthPanel/HealthIcon", 0.05f, 0.55f, 0.20f, 0.90f);
        Region(hud, "HealthPanel/HealthTitle", 0.25f, 0.79f, 0.93f, 0.94f);
        Region(hud, "HealthPanel/HealthTMP", 0.25f, 0.49f, 0.93f, 0.78f);
        Region(hud, "HealthPanel/RecoveryStatus", 0.25f, 0.31f, 0.93f, 0.46f);
        Region(hud, "HealthPanel/HealthTrack", 0.06f, 0.15f, 0.94f, 0.25f);
        Region(hud, "HealthPanel/HealthTrail", 0.06f, 0.15f, 0.94f, 0.25f);
        Region(hud, "HealthPanel/HealthFill", 0.06f, 0.15f, 0.94f, 0.25f);
        Region(hud, "Pause", 0.915f, 0.843f, 0.98f, 0.90f);
        Region(hud, "BossHUD", 0.34f, 0.61f, 0.71f, 0.72f);
        Region(hud, "BossHUD/Title", 0.04f, 0.25f, 0.96f, 0.95f);
        Region(hud, "BossHUD/Track", 0.05f, 0.10f, 0.95f, 0.22f);
        Region(hud, "SupplyHint", 0.34f, 0.29f, 0.68f, 0.37f);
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
        Region(hintBackground, 0.33f, 0.28f, 0.69f, 0.38f);
        Region(hud, "EditorHint", 0.22f, 0.015f, 0.78f, 0.045f);
        hud.Find("EditorHint").GetComponent<TextMeshProUGUI>().text = "WASD / 鼠标 / R / B / 空格 / Shift / Ctrl · E 领取补给 · Esc 暂停 · F1 触摸预览";
        Region(hud, "CombatHUD", 0.34f, 0.05f, 0.66f, 0.205f);
        Region(hud, "CombatHUD/WeaponSpinner", 0.025f, 0.30f, 0.20f, 0.87f);
        Region(hud, "CombatHUD/AmmoValue", 0.23f, 0.50f, 0.97f, 0.95f);
        Region(hud, "CombatHUD/FireMode", 0.23f, 0.28f, 0.97f, 0.49f);
        Region(hud, "CombatHUD/ReloadTrack", 0.23f, 0.21f, 0.97f, 0.26f);
        Region(hud, "CombatHUD/ReloadLabel", 0.23f, 0.10f, 0.97f, 0.20f);
        Region(hud, "CombatHUD/Hint", 0.04f, 0.005f, 0.96f, 0.10f);
        Region(hud, "CombatHUD/ReloadRadial", 0.025f, 0.30f, 0.20f, 0.87f);
        Region(safe, "WalletBackdrop", 0.78f, 0.923f, 0.98f, 0.982f);
        Region(safe, "Wallet", 0.79f, 0.928f, 0.97f, 0.977f);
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
        Region(collect, 0.40f, 0.22f, 0.62f, 0.28f);
        settings.FindProperty("collectSupplyButton").objectReferenceValue = collect.GetComponent<UnityEngine.UI.Button>();
        settings.ApplyModifiedProperties();
        collect.gameObject.SetActive(false);
        foreach (string name in new[] { "StartPanel", "UpgradePanel", "PausePanel", "ResultPanel", "SupplyPanel", "AdPlaceholderPanel" })
        {
            var card = safe.Find(name + "/Card");
            Region(card, 0.16f, 0.13f, 0.84f, 0.88f);
            Region(card, "IllustratedFrame", 0f, 0f, 1f, 1f);
            Region(card, "Title", 0.12f, 0.83f, 0.90f, 0.96f);
            Region(card, "Subtitle", 0.07f, 0.69f, 0.93f, 0.81f);
            Region(card, "Sun", 0.025f, 0.86f, 0.09f, 0.94f);
        }
        var upgrade = safe.Find("UpgradePanel/Card");
        upgrade.Find("Subtitle").GetComponent<TextMeshProUGUI>().text = "选择一项强化 · 本局有效 · 无需观看广告";
        Row(upgrade, "Choice", 1, 3, new Rect(0.07f, 0.22f, 0.86f, 0.45f));
        Region(upgrade, "Skip", 0.32f, 0.07f, 0.68f, 0.17f);
        upgrade.Find("Skip/Label").GetComponent<TextMeshProUGUI>().text = "跳过强化";
        var supply = safe.Find("SupplyPanel/Card");
        Row(supply, "Supply", 0, 3, new Rect(0.07f, 0.22f, 0.86f, 0.45f));
        Region(supply, "Skip", 0.32f, 0.07f, 0.68f, 0.17f);
        var pause = safe.Find("PausePanel/Card");
        Region(pause, "Resume", 0.29f, 0.43f, 0.71f, 0.59f);
        Region(pause, "Restart", 0.08f, 0.20f, 0.48f, 0.36f);
        Region(pause, "Menu", 0.52f, 0.20f, 0.92f, 0.36f);
        var result = safe.Find("ResultPanel/Card");
        Region(result, "ResultDetail", 0.07f, 0.46f, 0.93f, 0.68f);
        Region(result, "Restart", 0.08f, 0.27f, 0.48f, 0.41f);
        Region(result, "Menu", 0.52f, 0.27f, 0.92f, 0.41f);
        Region(result, "WeaponUpgrade", 0.20f, 0.08f, 0.80f, 0.21f);
        if (result.Find("Advertisement") != null) result.Find("Advertisement").gameObject.SetActive(false);
        var start = safe.Find("StartPanel/Card");
        Region(start, "Detail", 0.07f, 0.46f, 0.93f, 0.68f);
        Region(start, "StartGame", 0.27f, 0.26f, 0.73f, 0.41f);
        Region(start, "WeaponUpgrade", 0.20f, 0.08f, 0.80f, 0.21f);
        if (start.Find("Advertisement") != null) start.Find("Advertisement").gameObject.SetActive(false);
        var ad = safe.Find("AdPlaceholderPanel/Card");
        Region(ad, "Subtitle", 0.08f, 0.56f, 0.92f, 0.79f);
        Region(ad, "AdMark", 0.37f, 0.41f, 0.63f, 0.54f);
        Region(ad, "SimulateCompleted", 0.22f, 0.25f, 0.78f, 0.37f);
        Region(ad, "Close", 0.30f, 0.08f, 0.70f, 0.21f);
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
            if (child != null) buttons.Add(child.GetComponent<UnityEngine.UI.Button>());
        }
        BeachUILayout.Row(buttons.ToArray(), area);
    }
    private static void Region(Transform parent, string path, float x0, float y0, float x1, float y1)
    {
        if (parent != null) Region(parent.Find(path), x0, y0, x1, y1);
    }
    private static void Region(Transform item, float x0, float y0, float x1, float y1)
    {
        if (item != null) BeachUILayout.Region(item as RectTransform, new Vector2(x0, y0), new Vector2(x1, y1));
    }
}
