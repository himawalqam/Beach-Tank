using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// In-place typography and controls revision. No player storage is read or written.
/// </summary>
public static class BeachControlsRevisionSetup
{
    [MenuItem("Tools/Beach Game/Update Controls and Readable UI")]
    public static void Menu() => Debug.Log(Install());

    private static readonly Color Ink = new Color32(22, 63, 78, 255);
    private static TMP_FontAsset font;

    private static void Wire(UnityEngine.Object owner, string name, UnityEngine.Object value)
    {
        var so = new SerializedObject(owner);
        so.FindProperty(name).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Region(Transform target, float x0, float y0, float x1, float y1)
    {
        if (target == null) return;
        var r = (RectTransform)target;
        r.anchorMin = new Vector2(x0, y0);
        r.anchorMax = new Vector2(x1, y1);
        r.offsetMin = r.offsetMax = Vector2.zero;
        r.localScale = Vector3.one;
    }

    private static void Type(TextMeshProUGUI t, float size)
    {
        t.font = font;
        t.fontSharedMaterial = font.material;
        t.enableAutoSizing = false;
        t.fontSize = t.fontSizeMin = t.fontSizeMax = size;
        t.lineSpacing = 3;
        t.raycastTarget = false;
    }

    private static Button CopyButton(Transform parent, Button source, string name, string text)
    {
        var existing = parent.Find(name);
        var b = existing != null ? existing.GetComponent<Button>() : UnityEngine.Object.Instantiate(source, parent);
        b.name = name;
        b.onClick = new Button.ButtonClickedEvent();
        var t = b.GetComponentInChildren<TextMeshProUGUI>(true);
        t.text = text;
        Type(t, 32);
        Region(t.transform, 0.04f, 0.05f, 0.96f, 0.95f);
        return b;
    }

    public static string Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        var hub = SceneManager.GetSceneByPath(BeachHubSetup.HubPath);
        var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        if (!hub.isLoaded || !battle.isLoaded || hub.isDirty || battle.isDirty)
        {
            throw new InvalidOperationException("Load both saved scenes first");
        }

        System.IO.Directory.CreateDirectory(".utmp/controls-ui/backups");
        foreach (var scene in new[] { hub, battle })
        {
            var path = ".utmp/controls-ui/backups/" + scene.name + ".unity";
            if (!System.IO.File.Exists(path))
            {
                EditorSceneManager.SaveScene(scene, path, true);
            }
        }

        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BeachGameSetup.FontPath);
        var source = AssetDatabase.LoadAssetAtPath<Font>("Assets/UI/Beach/Fonts/BeachRound.ttf");
        if (source == null) throw new InvalidOperationException("Import BeachRound first");
        var fso = new SerializedObject(font);
        fso.FindProperty("m_SourceFontFile").objectReferenceValue = source;
        fso.FindProperty("m_SourceFontFile_EditorRef").objectReferenceValue = source;
        fso.FindProperty("m_SourceFontFileGUID").stringValue = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source));
        fso.ApplyModifiedPropertiesWithoutUndo();
        UnityEngine.TextCore.LowLevel.FontEngine.LoadFontFace(source, 40);
        font.faceInfo = UnityEngine.TextCore.LowLevel.FontEngine.GetFaceInfo();
        BeachGameSetup.CreateFontAssets();
        font.name = "BeachRound";
        font.material.name = "BeachRound Material";
        EditorUtility.SetDirty(font);
        var defaults = AssetDatabase.LoadAssetAtPath<BeachControlDefaults>(BeachHubSetup.DefaultsPath);
        if (!defaults.poses.Any(p => p.id == "FireLeft"))
        {
            defaults.poses = defaults.poses.Concat(new[] { new BeachControlPose { id = "FireLeft", x = 0.10f, y = 0.59f, scale = 1 } }).ToArray();
            defaults.titles = defaults.titles.Concat(new[] { "左侧开火 · 三指操作" }).ToArray();
        }

        defaults.sizes = new[] { 230f, 172f, 122f, 120f, 116f, 116f, 76f, 130f, 140f, 144f };
        defaults.titles[0] = "移动摇杆 · 推满奔跑";
        EditorUtility.SetDirty(defaults);
        var menu = hub.GetRootGameObjects().Single(r => r.GetComponent<BeachMainMenu>() != null);
        var view = battle.GetRootGameObjects().Single(r => r.GetComponent<BeachRunUI>() != null);
        foreach (var owner in new[] { menu, view })
        {
            Typography(owner);
        }

        Home(menu.transform.Find("SafeArea/Home"));
        var editor = menu.GetComponentInChildren<BeachLayoutEditor>(true);
        Settings(editor, defaults);
        var hud = view.transform.Find("SafeArea/GameplayHUD");
        Type(hud.Find("Wave").GetComponent<TextMeshProUGUI>(), 22);
        Type(hud.Find("Encounter").GetComponent<TextMeshProUGUI>(), 24);
        var left = hud.Find("FireLeft");
        if (left == null)
        {
            left = UnityEngine.Object.Instantiate(hud.Find("Fire").gameObject, hud).transform;
            left.name = "FireLeft";
        }

        left.GetComponentInChildren<TextMeshProUGUI>().text = "开火";
        var fireSettings = new SerializedObject(left.GetComponent<BeachTouchControl>());
        fireSettings.FindProperty("dragAim").boolValue = false;
        fireSettings.ApplyModifiedPropertiesWithoutUndo();
        var layout = hud.GetComponent<BeachControlLayout>();
        var lso = new SerializedObject(layout);
        var targets = lso.FindProperty("targets");
        targets.arraySize = 10;
        targets.GetArrayElementAtIndex(9).objectReferenceValue = left;
        lso.ApplyModifiedPropertiesWithoutUndo();
        layout.ApplyProfile(new BeachProfile());
        foreach (var t in hud.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (t.transform.parent.GetComponent<BeachTouchControl>() != null || t.transform.parent.name == "Dash" || t.transform.parent.name == "Nova")
            {
                Type(t, 24);
                Region(t.transform, 0.04f, 0.03f, 0.96f, 0.30f);
            }
        }

        var pause = view.transform.Find("SafeArea/PausePanel/Card");
        Region(pause.Find("Title"), 0.06f, 0.80f, 0.94f, 0.94f);
        Region(pause.Find("Subtitle"), 0.06f, 0.69f, 0.94f, 0.79f);
        Region(pause.Find("Resume"), 0.12f, 0.50f, 0.88f, 0.65f);
        var controls = CopyButton(pause, pause.Find("Resume").GetComponent<Button>(), "Controls", "操作设置 / 按键布局");
        Region(controls.transform, 0.12f, 0.31f, 0.88f, 0.46f);
        Region(pause.Find("Restart"), 0.12f, 0.10f, 0.48f, 0.25f);
        Region(pause.Find("Menu"), 0.52f, 0.10f, 0.88f, 0.25f);
        var clone = view.transform.Find("SafeArea/ControlLayoutPanel");
        if (clone == null)
        {
            clone = UnityEngine.Object.Instantiate(editor.gameObject, view.transform.Find("SafeArea")).transform;
            clone.name = "ControlLayoutPanel";
        }
        else
        {
            Settings(clone.GetComponent<BeachLayoutEditor>(), defaults);
        }

        Wire(view.GetComponent<BeachRunUI>(), "controlsEditor", clone.GetComponent<BeachLayoutEditor>());
        Wire(view.GetComponent<BeachRunUI>(), "controlsButton", controls);
        clone.SetAsLastSibling();
        ConfigureSettingsModal(clone, (RectTransform)view.transform.Find("SafeArea"));
        clone.gameObject.SetActive(false);
        foreach (var owner in new[] { menu, view })
        {
            foreach (var panel in owner.GetComponentsInChildren<BeachFullScreenModal>(true))
            {
                Popup(panel.transform);
                panel.Refresh();
            }

            foreach (var selectable in owner.GetComponentsInChildren<Selectable>(true))
            {
                if (selectable.GetComponent<Graphic>() == null)
                {
                    var hit = selectable.gameObject.AddComponent<Image>();
                    hit.color = Color.clear;
                } (selectable.GetComponent<BeachTouchHitArea>() ?? selectable.gameObject.AddComponent<BeachTouchHitArea>()).Refresh();
            }
        }

        var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachHubSetup.CharactersPath);
        foreach (var entry in catalog.characters)
        {
            var path = AssetDatabase.GetAssetPath(entry.playerPrefab);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Tune(root.GetComponent<PlayerCombat>());
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        foreach (var combat in battle.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlayerCombat>(true)))
        {
            Tune(combat);
        }

        foreach (var scene in new[] { hub, battle })
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        AssetDatabase.SaveAssets();
        return "Larger type/buttons, renamed rounded font, two settings tabs, optional left fire, pause layout editor and lower damage authored without Play Mode";
    }

    private static void Tune(PlayerCombat combat)
    {
        if (combat == null) return;
        var so = new SerializedObject(combat);
        so.FindProperty("shotDamage").floatValue = 10;
        so.FindProperty("aimDamageBonus").floatValue = 1;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Typography(GameObject owner)
    {
        foreach (var t in owner.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            t.text = t.text.Replace("<size=65%>", "<size=80%>").Replace("<size=60%>", "<size=80%>");
            float size = t.name == "Title" || t.name == "Heading" ? 42 : t.transform.parent.GetComponent<Button>() != null ? 32 : 27;
            if (t.name == "Title" && t.transform.parent.name == "Home")
            {
                size = 76;
            }

            if (t.name == "Countdown" || t.name == "AdMark")
            {
                size = 58;
            }

            Type(t, size);
            if (t.transform.parent.name.StartsWith("Character") && char.IsDigit(t.transform.parent.name.Last()) && t.transform.parent.GetComponent<Button>() != null)
            {
                bool shop = t.GetComponentsInParent<Transform>(true).Any(p => p.name == "ShopPanel");
                Type(t, 28);
                Region(t.transform, 0.04f, shop ? 0.50f : 0.62f, 0.96f, 0.98f);
                Region(t.transform.parent.Find("Portrait"), 0.08f, 0.02f, 0.92f, shop ? 0.47f : 0.59f);
            }
        }
    }

    private static void Home(Transform home)
    {
        string[] names = { "WeaponReward", "Characters", "Controls", "SupportAuthor", "ExitGame" };
        for (int i = 0; i < names.Length; i++)
        {
            float top = 0.68f - i * 0.132f;
            Region(home.Find(names[i]), 0.025f, top - 0.118f, 0.19f, top);
            var t = home.Find(names[i]).GetComponentInChildren<TextMeshProUGUI>();
            Type(t, 32);
            Region(t.transform, 0.04f, 0.05f, 0.96f, 0.95f);
            if (names[i] == "Controls")
            {
                t.text = "操作设置";
            }

            if (names[i] == "Characters")
            {
                t.text = "角色收藏";
            }

            if (names[i] == "WeaponReward")
            {
                t.text = "海岸商店";
            }
        }

        Region(home.Find("VoyageCard/StartGame"), 0.07f, 0.045f, 0.93f, 0.205f);
        Type(home.Find("VoyageCard/StartGame").GetComponentInChildren<TextMeshProUGUI>(), 40);
        Region(home.Find("VoyageCard/ChooseChapters"), 0.07f, 0.24f, 0.93f, 0.355f);
        Type(home.Find("VoyageCard/ChooseChapters").GetComponentInChildren<TextMeshProUGUI>(), 32);
        for (int i = 0; i < 3; i++)
        {
            var r = (RectTransform)home.Find("VoyageCard/Chapter" + (i + 1));
            r.sizeDelta = new Vector2(162, 84);
            r.anchoredPosition = new Vector2((i - 1) * 176, 18);
            Type(r.GetComponentInChildren<TextMeshProUGUI>(), 27);
        }

        Type(home.Find("VoyageCard/ChapterDetail").GetComponent<TextMeshProUGUI>(), 27);
        Region(home.Find("VoyageCard/CoastalChart"), 0.06f, 0.57f, 0.94f, 0.81f);
        Region(home.Find("VoyageCard/ChapterDetail"), 0.05f, 0.375f, 0.95f, 0.555f);
        home.Find("VoyageCard/ChapterDetail").GetComponent<TextMeshProUGUI>().enableWordWrapping = true;
        Region(home.Find("CampTag"), 0.025f, 0.715f, 0.19f, 0.785f);
        Region(home.Find("Welcome"), 0.23f, 0.075f, 0.58f, 0.17f);
        home.Find("Welcome").GetComponent<TextMeshProUGUI>().enableWordWrapping = true;
    }

    private static void ConfigureSettingsModal(Transform panel, RectTransform safe)
    {
        var modal = panel.GetComponent<BeachFullScreenModal>();
        var so = new SerializedObject(modal);
        so.FindProperty("safeRegions").arraySize = 0;
        so.ApplyModifiedPropertiesWithoutUndo();
        modal.Configure(safe, null, false);
    }

    private static void Settings(BeachLayoutEditor editor, BeachControlDefaults defaults)
    {
        var panel = editor.transform;
        var area = panel.Find("PreviewArea");
        var toolbar = panel.Find("Toolbar");
        var prefs = panel.Find("Sensitivity");
        Region(area, 0, 0, 1, 1);
        area.Find("Help").gameObject.SetActive(false);
        var left = area.Find("FireLeft");
        if (left == null)
        {
            left = UnityEngine.Object.Instantiate(area.Find("Fire").gameObject, area).transform;
            left.name = "FireLeft";
        }

        left.GetComponentInChildren<TextMeshProUGUI>().text = "左开火";
        left.gameObject.SetActive(false);
        var so = new SerializedObject(editor);
        var previews = so.FindProperty("previews");
        previews.arraySize = 10;
        previews.GetArrayElementAtIndex(9).objectReferenceValue = left;
        so.ApplyModifiedPropertiesWithoutUndo();
        for (int i = 0; i < 10; i++)
        {
            var r = (RectTransform)previews.GetArrayElementAtIndex(i).objectReferenceValue;
            BeachControlGeometry.Apply(r, (RectTransform)area, defaults.poses[i].Copy(), defaults.sizes[i]);
            if (i != 0)
            {
                Type(r.GetComponentInChildren<TextMeshProUGUI>(), 24);
                Region(r.GetComponentInChildren<TextMeshProUGUI>().transform, 0.04f, 0.03f, 0.96f, 0.30f);
            }
        }

        Region(toolbar, 0.21f, 0.76f, 0.80f, 0.91f);
        Region(toolbar.Find("Selected"), 0.02f, 0.52f, 0.43f, 0.96f);
        Type(toolbar.Find("Selected").GetComponent<TextMeshProUGUI>(), 27);
        Region(toolbar.Find("Size"), 0.46f, 0.51f, 0.96f, 0.96f);
        Region(toolbar.Find("Reset"), 0.02f, 0.04f, 0.30f, 0.46f);
        Region(toolbar.Find("Save"), 0.35f, 0.04f, 0.65f, 0.46f);
        Region(toolbar.Find("Cancel"), 0.70f, 0.04f, 0.98f, 0.46f);
        Region(toolbar.Find("Status"), 0.01f, -0.37f, 0.99f, -0.04f);
        Type(toolbar.Find("Status").GetComponent<TextMeshProUGUI>(), 24);
        toolbar.Find("Status").GetComponent<TextMeshProUGUI>().color = new Color32(246, 237, 210, 255);
        var layoutTab = CopyButton(panel, toolbar.Find("Save").GetComponent<Button>(), "LayoutTab", "按键布局");
        Region(layoutTab.transform, 0.21f, 0.925f, 0.48f, 0.995f);
        var prefsTab = CopyButton(panel, toolbar.Find("Save").GetComponent<Button>(), "PreferencesTab", "操作偏好");
        Region(prefsTab.transform, 0.52f, 0.925f, 0.80f, 0.995f);
        Region(prefs, 0.20f, 0.20f, 0.81f, 0.70f);
        Region(prefs.Find("Summary"), 0.04f, 0.85f, 0.96f, 0.98f);
        Type(prefs.Find("Summary").GetComponent<TextMeshProUGUI>(), 27);
        string[] fields = { "mouseSlider", "touchSlider", "aimSlider" };
        for (int i = 0; i < 3; i++)
        {
            float y = 0.66f - i * 0.185f;
            Region(prefs.Find(fields[i] + "Title"), 0.04f, y, 0.29f, y + 0.14f);
            Type(prefs.Find(fields[i] + "Title").GetComponent<TextMeshProUGUI>(), 30);
            Region(prefs.Find(fields[i]), 0.34f, y, 0.94f, y + 0.14f);
        }

        Region(prefs.Find("InvertY"), 0.035f, 0.04f, 0.485f, 0.18f);
        Type(prefs.Find("InvertY/Label").GetComponent<TextMeshProUGUI>(), 28);
        var dual = prefs.Find("DualFire");
        if (dual == null)
        {
            dual = UnityEngine.Object.Instantiate(prefs.Find("InvertY").gameObject, prefs).transform;
            dual.name = "DualFire";
        }

        Region(dual, 0.515f, 0.04f, 0.965f, 0.18f);
        dual.GetComponentInChildren<TextMeshProUGUI>().text = "双开火键";
        Type(dual.GetComponentInChildren<TextMeshProUGUI>(), 28);
        dual.GetComponent<Toggle>().onValueChanged = new Toggle.ToggleEvent();
        dual.GetComponent<Toggle>().SetIsOnWithoutNotify(false);
        Wire(editor, "dualFireToggle", dual.GetComponent<Toggle>());
        Wire(editor, "layoutTab", layoutTab);
        Wire(editor, "preferencesTab", prefsTab);
        Wire(editor, "preferencesPane", prefs.gameObject);
        Region(panel.Find("CloseSettings"), 0.91f, 0.88f, 0.985f, 0.99f);
        Type(panel.Find("CloseSettings").GetComponentInChildren<TextMeshProUGUI>(), 48);
        prefs.gameObject.SetActive(false);
        panel.Find("CloseSettings").SetAsLastSibling();
        ConfigureSettingsModal(panel, (RectTransform)panel.parent);
        panel.gameObject.SetActive(false);
    }

    private static void Popup(Transform panel)
    {
        var card = panel.Find("Card");
        if (card == null) return;
        if (panel.name == "AdPlaceholderPanel")
        {
            Region(card.Find("Title"), 0.07f, 0.83f, 0.93f, 0.95f);
            Region(card.Find("Detail"), 0.09f, 0.44f, 0.91f, 0.77f);
            Region(card.Find("Subtitle"), 0.09f, 0.48f, 0.91f, 0.77f);
            Region(card.Find("AdMark"), 0.39f, 0.33f, 0.61f, 0.45f);
            Region(card.Find("SimulateCompleted"), 0.20f, 0.20f, 0.80f, 0.32f);
            Region(card.Find("Skip"), 0.30f, 0.055f, 0.70f, 0.16f);
            Region(card.Find("Close"), 0.30f, 0.055f, 0.70f, 0.16f);
        }

        if (panel.name == "RevivePanel")
        {
            Region(card.Find("Title"), 0.05f, 0.82f, 0.95f, 0.97f);
            Region(card.Find("Countdown"), 0.05f, 0.59f, 0.95f, 0.81f);
            Region(card.Find("Subtitle"), 0.06f, 0.31f, 0.94f, 0.58f);
            Region(card.Find("Resume"), 0.04f, 0.08f, 0.67f, 0.26f);
            Region(card.Find("Restart"), 0.71f, 0.08f, 0.96f, 0.26f);
            card.Find("Menu").gameObject.SetActive(false);
        }

        if (panel.name == "UpgradePanel" || panel.name == "SupplyPanel")
        {
            Region(card.Find("Title"), 0.05f, 0.83f, 0.95f, 0.96f);
            Region(card.Find("Subtitle"), 0.05f, 0.68f, 0.95f, 0.81f);
        }

        foreach (var t in card.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (t.name == "Title")
            {
                Type(t, 42);
            }
            else if (t.name == "Detail" || t.name == "Subtitle")
            {
                Type(t, 28);
            }
        }
    }
}
