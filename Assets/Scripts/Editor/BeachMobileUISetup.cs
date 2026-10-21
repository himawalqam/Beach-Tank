using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Restyle and extend the existing screens in place, entirely in Edit Mode.
/// </summary>
public static class BeachMobileUISetup
{
    private const string Art = "Assets/UI/Beach/Mobile/";
    private static readonly Color Ink = new Color32(25, 55, 69, 255);
    private static readonly Color Cream = new Color32(255, 247, 221, 255);
    private static TMP_FontAsset font;

    private static Sprite Sprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(Art + name + ".png");

    private static T Single<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).Single();

    [MenuItem("Tools/Beach Game/Install Mobile UI Revision")]
    public static void Menu() => Debug.Log(Install());

    public static string Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException("Edit Mode only; never enter Play Mode.");
        }

        var hub = SceneManager.GetSceneByPath(BeachHubSetup.HubPath);
        var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        if (!hub.isLoaded || !battle.isLoaded) throw new InvalidOperationException("Load both original scenes first.");
        System.IO.Directory.CreateDirectory(".utmp/mobile-ui/backups");
        foreach (var s in new[] { hub, battle })
        {
            string backup = ".utmp/mobile-ui/backups/" + s.name + ".unity";
            if (!System.IO.File.Exists(backup))
            {
                EditorSceneManager.SaveScene(s, backup, true);
            }
        }

        Undo.SetCurrentGroupName("Mobile UI revision");
        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BeachGameSetup.FontPath);
        foreach (string path in System.IO.Directory.GetFiles(Art, "*.png"))
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path.Replace('\\', '/'));
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.spriteBorder = path.Contains("Frame") || path.Contains("Button") ? Vector4.one * 28f : Vector4.zero;
            importer.SaveAndReimport();
        }

        InstallHub(hub);
        InstallBattle(battle);
        int fixes = RepairCollisions(battle);
        foreach (var s in new[] { hub, battle })
        {
            EditorSceneManager.MarkSceneDirty(s);
            EditorSceneManager.SaveScene(s);
        }

        AssetDatabase.SaveAssets();
        BeachPhoneUISetup.Install();
        return "Mobile UI installed in both existing scenes; 25 swipe cards, nine customizable controls, DOTween transitions/loading. Collision fixes: " + fixes + ". Play Mode was not entered.";
    }

    private static RectTransform Rect(string name, Transform parent)
    {
        var existing = parent.Find(name) as RectTransform;
        if (existing != null) return existing;
        var go = new GameObject(name, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(go, "Create mobile UI");
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static void Region(Transform target, float x0, float y0, float x1, float y1) => BeachUILayout.Region((RectTransform)target, new Vector2(x0, y0), new Vector2(x1, y1));

    private static void Box(Transform target, Vector2 anchor, Vector2 position, Vector2 size)
    {
        var r = (RectTransform)target;
        r.anchorMin = r.anchorMax = anchor;
        r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = position;
        r.sizeDelta = size;
    }

    private static Image Picture(string name, Transform parent, Sprite sprite, Color color)
    {
        var r = Rect(name, parent);
        var image = r.GetComponent<Image>() ?? Undo.AddComponent<Image>(r.gameObject);
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        image.type = Image.Type.Simple;
        return image;
    }

    private static TextMeshProUGUI Label(string name, Transform parent, string value, float size, Color color)
    {
        var r = Rect(name, parent);
        var label = r.GetComponent<TextMeshProUGUI>() ?? Undo.AddComponent<TextMeshProUGUI>(r.gameObject);
        label.font = font;
        label.text = value;
        label.fontSize = label.fontSizeMax = size;
        label.fontSizeMin = 14f;
        label.enableAutoSizing = true;
        label.color = color;
        label.raycastTarget = false;
        label.alignment = TextAlignmentOptions.Center;
        label.overflowMode = TextOverflowModes.Ellipsis;
        return label;
    }

    private static void Set(UnityEngine.Object target, string field, UnityEngine.Object value)
    {
        Undo.RecordObject(target, "Wire mobile UI");
        var so = new SerializedObject(target);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedProperties();
    }

    private static void Array(UnityEngine.Object target, string field, UnityEngine.Object[] values)
    {
        var so = new SerializedObject(target);
        var p = so.FindProperty(field);
        p.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        so.ApplyModifiedProperties();
    }

    private static void Skin(Image image, string sprite)
    {
        Undo.RecordObject(image, "Restyle existing UI");
        image.sprite = Sprite(sprite);
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 2f;
        image.color = Color.white;
        var depth = image.GetComponent<BeachPanelDepth>();
        if (depth != null)
        {
            Undo.RecordObject(depth, "Use authored shading");
            depth.enabled = false;
        }
    }

    private static void ButtonStyle(Button button, bool primary = false)
    {
        Skin(button.image, primary ? "GoldButton" : "TealButton");
        button.transition = Selectable.Transition.ColorTint;
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.97f, 0.85f);
        colors.pressedColor = new Color(0.76f, 0.85f, 0.87f);
        colors.disabledColor = new Color(0.60f, 0.65f, 0.66f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        if (button.GetComponent<BeachButtonMotion>() == null)
        {
            Undo.AddComponent<BeachButtonMotion>(button.gameObject);
        }

        foreach (var label in button.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            label.color = primary ? Ink : Cream;
        }
    }

    private static void Transition(GameObject go, bool fade = false)
    {
        var t = go.GetComponent<BeachUITransition>() ?? Undo.AddComponent<BeachUITransition>(go);
        var so = new SerializedObject(t);
        so.FindProperty("fadeOnly").boolValue = fade;
        so.ApplyModifiedProperties();
        if (go.GetComponent<CanvasGroup>() == null)
        {
            Undo.AddComponent<CanvasGroup>(go);
        }
    }

    private static void SharedScreens(Component root)
    {
        var safe = root.transform.Find("SafeArea");
        foreach (Transform child in safe)
        {
            if (!child.name.EndsWith("Panel") && child.name != "Home" && child.name != "GameplayHUD") continue;
            Transition(child.gameObject, child.name == "Home" || child.name == "GameplayHUD");
            var body = child.Find("Card") ?? child.Find("Body");
            if (body != null && body.GetComponent<Image>() != null)
            {
                Skin(body.GetComponent<Image>(), "PaperFrame");
            }
        }

        foreach (var button in root.GetComponentsInChildren<Button>(true))
        {
            ButtonStyle(button, button.name == "StartGame" || button.name == "Confirm" || button.name == "Resume" || button.name == "Save");
        }
    }

    private static void InstallHub(Scene scene)
    {
        var menu = Single<BeachMainMenu>(scene);
        SharedScreens(menu);
        var safe = menu.transform.Find("SafeArea");
        var home = safe.Find("Home");
        var voyage = home.Find("VoyageCard");
        Skin(voyage.GetComponent<Image>(), "OceanFrame");
        Region(voyage, 0.625f, 0.12f, 0.955f, 0.80f);
        var title = home.Find("Title").GetComponent<TextMeshProUGUI>();
        title.text = "海岸行动";
        title.color = Cream;
        title.fontSizeMax = 76;
        title.alignment = TextAlignmentOptions.Left;
        Region(title.transform, 0.035f, 0.825f, 0.59f, 0.975f);
        var shadow = title.GetComponent<Shadow>() ?? Undo.AddComponent<Shadow>(title.gameObject);
        shadow.effectColor = new Color(0.05f, 0.20f, 0.29f, 0.9f);
        shadow.effectDistance = new Vector2(3f, -4f);
        var logoMaterial = AssetDatabase.LoadAssetAtPath<Material>(Art + "LobbyTitle.mat");
        if (logoMaterial == null)
        {
            logoMaterial = new Material(font.material);
            logoMaterial.name = "LobbyTitle";
            logoMaterial.SetColor("_OutlineColor", new Color(0.025f, 0.14f, 0.21f, 1f));
            logoMaterial.SetFloat("_OutlineWidth", 0.18f);
            AssetDatabase.CreateAsset(logoMaterial, Art + "LobbyTitle.mat");
        }

        title.fontSharedMaterial = logoMaterial;
        title.UpdateMeshPadding();
        var subtitle = home.Find("Subtitle").GetComponent<TextMeshProUGUI>();
        subtitle.text = "SUMMER OPERATIONS  /  SEASON 01";
        subtitle.color = Cream;
        Region(subtitle.transform, 0.045f, 0.78f, 0.60f, 0.83f);
        subtitle.fontSizeMax = 22;
        var badge = home.Find("WalletBadge");
        Skin(badge.GetComponent<Image>(), "OceanFrame");
        Region(badge, 0.72f, 0.90f, 0.96f, 0.973f);
        badge.GetComponentInChildren<TextMeshProUGUI>().color = Cream;
        var previewProgress = BeachProgressStore.Load();
        badge.GetComponentInChildren<TextMeshProUGUI>().text = previewProgress.Coins.ToString("N0") + "  金币   ·   强化 " + previewProgress.Mastery(0);
        var coin = Picture("Coin", badge, Sprite("Coin"), Color.white);
        Region(coin.transform, 0.02f, 0.14f, 0.16f, 0.86f);
        coin.preserveAspect = true;
        Region(badge.Find("Wallet"), 0.17f, 0.07f, 0.96f, 0.93f);
        var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachHubSetup.CharactersPath);
        var halo = Picture("HeroHalo", home, Sprite("HeroHalo"), Color.white);
        Region(halo.transform, 0.19f, 0.14f, 0.60f, 0.77f);
        halo.preserveAspect = true;
        halo.transform.SetSiblingIndex(0);
        var portrait = Picture("HeroPortrait", home, catalog.characters[0].portrait, Color.white);
        portrait.preserveAspect = true;
        Region(portrait.transform, 0.21f, 0.18f, 0.60f, 0.79f);
        var namePlate = Picture("HeroPlate", home, Sprite("OceanFrame"), Color.white);
        Skin(namePlate, "OceanFrame");
        Region(namePlate.transform, 0.22f, 0.065f, 0.59f, 0.18f);
        var welcome = home.Find("Welcome").GetComponent<TextMeshProUGUI>();
        welcome.transform.SetAsLastSibling();
        welcome.text = catalog.characters[0].title + "\n<size=80%>海风步枪 · 已就绪</size>";
        welcome.color = Cream;
        welcome.fontSizeMax = 27;
        welcome.fontSizeMin = 11;
        welcome.lineSpacing = -8;
        Region(welcome.transform, 0.235f, 0.075f, 0.575f, 0.17f);
        Set(menu, "heroPortrait", portrait);
        Set(menu, "heroName", welcome);
        Region(home.Find("Controls"), 0.035f, 0.205f, 0.155f, 0.305f);
        home.Find("Controls").GetComponentInChildren<TextMeshProUGUI>().text = "操作设置\n<size=60%>CONTROL</size>";
        Region(home.Find("Characters"), 0.035f, 0.345f, 0.155f, 0.445f);
        home.Find("Characters").GetComponentInChildren<TextMeshProUGUI>().text = "角色收藏\n<size=60%>OPERATOR</size>";
        var ms = new SerializedObject(menu);
        var store = ((Button)ms.FindProperty("weaponReward").objectReferenceValue).transform;
        Undo.SetTransformParent(store, home, "Move store to lobby navigation");
        Region(store, 0.035f, 0.485f, 0.155f, 0.585f);
        store.GetComponentInChildren<TextMeshProUGUI>().text = "海岸商店\n<size=60%>SUPPLY</size>";
        var tag = Label("CampTag", home, "营地  /  晴", 20, Cream);
        Region(tag.transform, 0.035f, 0.625f, 0.16f, 0.69f);
        var heading = voyage.Find("VoyageTitle").GetComponent<TextMeshProUGUI>();
        heading.text = "航程任务  /  25";
        heading.color = Cream;
        Region(heading.transform, 0.08f, 0.84f, 0.92f, 0.95f);
        var chart = Picture("CoastalChart", voyage, Sprite("CoastChart0"), Color.white);
        Region(chart.transform, 0.06f, 0.49f, 0.94f, 0.81f);
        var detail = voyage.Find("ChapterDetail").GetComponent<TextMeshProUGUI>();
        detail.color = Cream;
        detail.fontSizeMax = 28;
        detail.fontSizeMin = 12;
        var previewProfile = BeachProfileStore.Load();
        var previewChapter = BeachChapterCatalog.Get(previewProfile.unlockedChapter);
        detail.text = "第 " + previewChapter.Id + " 章 · " + previewChapter.Title + "\n<size=75%>" + previewChapter.Briefing + "</size>";
        Region(detail.transform, 0.08f, 0.30f, 0.92f, 0.47f);
        Region(voyage.Find("ChooseChapters"), 0.08f, 0.205f, 0.92f, 0.285f);
        Region(voyage.Find("StartGame"), 0.08f, 0.055f, 0.92f, 0.18f);
        voyage.Find("StartGame").GetComponentInChildren<TextMeshProUGUI>().text = "出击  /  第 " + previewChapter.Id.ToString("00") + " 章";
        Region(safe.Find("SaveStatus"), 0.20f, 0.005f, 0.96f, 0.047f);
        var loader = Loading(menu);
        Set(menu, "sceneLoader", loader);
        InstallChapters(safe.Find("ChapterPanel"));
        InstallControlPreview(safe.Find("ControlLayoutPanel").GetComponent<BeachLayoutEditor>());
    }

    private static void InstallChapters(Transform panel)
    {
        var body = panel.Find("Body");
        Region(body, 0.04f, 0.065f, 0.96f, 0.94f);
        Region(body.Find("Heading"), 0.05f, 0.85f, 0.70f, 0.96f);
        body.Find("Heading").GetComponent<TextMeshProUGUI>().text = "选择航线";
        Region(body.Find("Page"), 0.07f, 0.77f, 0.93f, 0.84f);
        Region(body.Find("Close"), 0.80f, 0.87f, 0.96f, 0.95f);
        var root = Rect("ChapterScroll", body);
        Region(root, 0.08f, 0.35f, 0.92f, 0.74f);
        var scroll = root.GetComponent<BeachChapterScroll>() ?? Undo.AddComponent<BeachChapterScroll>(root.gameObject);
        var viewport = Picture("Viewport", root, null, new Color(0f, 0f, 0f, 0.001f));
        Region(viewport.transform, 0, 0, 1, 1);
        viewport.raycastTarget = true;
        if (viewport.GetComponent<RectMask2D>() == null)
        {
            Undo.AddComponent<RectMask2D>(viewport.gameObject);
        }

        var content = Rect("Content", viewport.transform);
        Box(content, new Vector2(0, 0.5f), Vector2.zero, new Vector2(6000, 300));
        content.pivot = new Vector2(0, 0.5f);
        scroll.viewport = viewport.rectTransform;
        scroll.content = content;
        scroll.horizontal = true;
        scroll.vertical = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.inertia = false;
        var menu = panel.GetComponent<BeachChapterMenu>();
        var buttons = new Button[BeachChapterCatalog.ChapterCount];
        var labels = new TextMeshProUGUI[buttons.Length];
        var template = body.Find("ChapterSlot1") ?? content.Find("ChapterSlot1");
        for (int i = 0; i < buttons.Length; i++)
        {
            string name = "ChapterSlot" + (i + 1);
            var existing = body.Find(name) ?? content.Find(name);
            if (existing == null)
            {
                var clone = UnityEngine.Object.Instantiate(template.gameObject, content);
                Undo.RegisterCreatedObjectUndo(clone, "Add chapter card");
                clone.name = name;
                existing = clone.transform;
            }
            else if (existing.parent != content)
            {
                Undo.SetTransformParent(existing, content, "Move chapter card to scroll strip");
            }

            buttons[i] = existing.GetComponent<Button>();
            labels[i] = buttons[i].GetComponentInChildren<TextMeshProUGUI>();
            Skin(buttons[i].image, "PaperFrame");
            labels[i].color = Ink;
            labels[i].fontSizeMax = 29;
            Region(labels[i].transform, 0.07f, 0.045f, 0.93f, 0.43f);
            var image = Picture("Chart", existing, Sprite("CoastChart" + i % 5), Color.white);
            Region(image.transform, 0.055f, 0.47f, 0.945f, 0.945f);
            existing.gameObject.SetActive(true);
            buttons[i].onClick = new Button.ButtonClickedEvent();
        }

        Array(menu, "cards", buttons);
        Array(menu, "cardLabels", labels);
        Set(menu, "scroll", scroll);
        Region(body.Find("Detail"), 0.09f, 0.205f, 0.91f, 0.32f);
        Region(body.Find("Confirm"), 0.32f, 0.08f, 0.68f, 0.18f);
        Region(body.Find("Note"), 0.08f, 0.015f, 0.92f, 0.065f);
        body.Find("Note").GetComponent<TextMeshProUGUI>().text = "滑动浏览航线 · 通关上一章解锁下一章";
        for (int i = 0; i < 2; i++)
        {
            var arrow = body.Find(i == 0 ? "Previous" : "Next").GetComponent<Button>();
            arrow.image.sprite = Sprite("SkillShell");
            arrow.image.type = Image.Type.Simple;
            arrow.image.preserveAspect = true;
            Region(arrow.transform, i == 0 ? 0.01f : 0.94f, 0.47f, i == 0 ? 0.06f : 0.99f, 0.60f);
            arrow.GetComponentInChildren<TextMeshProUGUI>().text = "";
            var icon = Picture("Arrow", arrow.transform, Sprite(i == 0 ? "Left" : "Right"), Color.white);
            Region(icon.transform, 0.16f, 0.16f, 0.84f, 0.84f);
            icon.preserveAspect = true;
        }

        menu.Rebind();
        menu.Open(3, 1, null);
        menu.Close();
    }

    private static BeachSceneLoader Loading(Component owner)
    {
        var loader = owner.GetComponent<BeachSceneLoader>() ?? Undo.AddComponent<BeachSceneLoader>(owner.gameObject);
        var arrival = Picture("ArrivalShade", owner.transform, null, new Color(0.02f, 0.07f, 0.10f, 1f));
        Region(arrival.transform, 0, 0, 1, 1);
        arrival.raycastTarget = true;
        arrival.transform.SetAsLastSibling();
        Transition(arrival.gameObject, true);
        arrival.gameObject.SetActive(false);
        Set(loader, "arrivalShade", arrival.gameObject);
        return BeachCrabLoadingSetup.Configure(loader);
    }

    private static void InstallBattle(Scene scene)
    {
        var view = Single<BeachRunUI>(scene);
        SharedScreens(view);
        var hud = view.transform.Find("SafeArea/GameplayHUD");
        var run = Single<BeachRunController>(scene);
        var adventure = run.GetComponent<BeachAdventure>();
        var defaults = AssetDatabase.LoadAssetAtPath<BeachControlDefaults>(BeachHubSetup.DefaultsPath);
        Undo.RecordObject(defaults, "Add customizable skills");
        string[] ids = { "JoystickBase", "Fire", "Aim", "Jump", "Crouch", "Reload", "Run", "Dash", "Nova" };
        defaults.titles = new[] { "移动摇杆", "开火", "瞄准", "跳跃", "蹲下", "换弹", "奔跑", "冲刺", "潮汐爆发" };
        defaults.sizes = new float[] { 180, 130, 84, 82, 76, 76, 76, 94, 104 };
        if (defaults.poses.Length != ids.Length)
        {
            var old = defaults.poses;
            defaults.poses = new BeachControlPose[ids.Length];
            for (int i = 0; i < old.Length; i++)
            {
                defaults.poses[i] = old[i];
            }

            defaults.poses[7] = new BeachControlPose {
                id = "Dash",
                x = 0.74f,
                y = 0.35f,
                scale = 1f
            };
            defaults.poses[8] = new BeachControlPose {
                id = "Nova",
                x = 0.825f,
                y = 0.45f,
                scale = 1f
            };
        }

        EditorUtility.SetDirty(defaults);
        var targets = new RectTransform[ids.Length];
        targets[0] = (RectTransform)hud.Find("MoveArea/JoystickBase");
        for (int i = 1; i < ids.Length; i++)
        {
            var item = hud.Find(ids[i]) ?? hud.Find("AdventureHUD/" + ids[i]);
            if (item.parent != hud)
            {
                Undo.SetTransformParent(item, hud, "Place skills in touch region");
            }

            targets[i] = (RectTransform)item;
            TouchStyle(item, ids[i]);
            BeachControlGeometry.Apply(targets[i], (RectTransform)hud, defaults.poses[i].Copy(), defaults.sizes[i]);
        }

        foreach (var label in hud.Find("HealthPanel").GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            label.color = Cream;
        }

        foreach (string name in new[] { "HealthPanel", "WaveBackdrop", "CombatHUD" })
        {
            var image = hud.Find(name).GetComponent<Image>();
            if (image != null)
            {
                Skin(image, "OceanFrame");
            }
        }

        var healthIcon = hud.Find("HealthPanel/HealthIcon").GetComponent<Image>();
        healthIcon.sprite = Sprite("Heart");
        healthIcon.preserveAspect = true;
        Skin(view.transform.Find("SafeArea/WalletBackdrop").GetComponent<Image>(), "OceanFrame");
        TouchStyle(hud.Find("Pause"), "Pause");
        hud.Find("Pause").GetComponentInChildren<TextMeshProUGUI>().text = "";
        var layout = hud.GetComponent<BeachControlLayout>();
        Array(layout, "targets", targets);
        Set(adventure, "dashCooldown", SkillCooldown(hud.Find("Dash")));
        Set(adventure, "novaCooldown", SkillCooldown(hud.Find("Nova")));
        var progress = hud.Find("AdventureHUD/Progression") as RectTransform;
        if (progress != null)
        {
            progress.GetComponent<TextMeshProUGUI>().fontSizeMax = 18;
        }

        Set(run, "sceneLoader", Loading(view));
        foreach (string name in new[] { "BossHUD", "EscortHUD", "CollectSupply", "SupplyHint", "SupplyHintBackdrop" })
        {
            if (hud.Find(name) != null)
            {
                Transition(hud.Find(name).gameObject, true);
            }
        }
    }

    private static void TouchStyle(Transform target, string iconName)
    {
        var image = target.GetComponent<Image>();
        if (image == null) return;
        image.sprite = Sprite("SkillShell");
        image.type = Image.Type.Simple;
        image.color = Color.white;
        image.raycastTarget = true;
        var icon = Picture("ActionIcon", target, Sprite(iconName), Color.white);
        Region(icon.transform, 0.25f, 0.30f, 0.75f, 0.80f);
        icon.preserveAspect = true;
        var label = target.GetComponentInChildren<TextMeshProUGUI>();
        if (label != null)
        {
            Region(label.transform, 0.10f, 0.08f, 0.90f, 0.32f);
            label.fontSizeMax = 18;
            label.fontSizeMin = 9;
            label.enableAutoSizing = true;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.color = Cream;
            if (iconName == "Dash")
            {
                label.text = "冲刺";
            }
            else if (iconName == "Nova")
            {
                label.text = "潮汐";
            }
        }

        var button = target.GetComponent<Button>();
        if (button != null)
        {
            button.transition = Selectable.Transition.ColorTint;
            if (target.GetComponent<BeachButtonMotion>() == null)
            {
                Undo.AddComponent<BeachButtonMotion>(target.gameObject);
            }
        }
    }

    private static Image SkillCooldown(Transform skill)
    {
        var ring = Picture("Cooldown", skill, Sprite("CooldownRing"), new Color32(163, 240, 255, 255));
        Region(ring.transform, 0, 0, 1, 1);
        ring.type = Image.Type.Filled;
        ring.fillMethod = Image.FillMethod.Radial360;
        ring.fillOrigin = (int)Image.Origin360.Top;
        ring.fillClockwise = true;
        ring.fillAmount = 0f;
        return ring;
    }

    private static void InstallControlPreview(BeachLayoutEditor editor)
    {
        var so = new SerializedObject(editor);
        var defaults = (BeachControlDefaults)so.FindProperty("defaults").objectReferenceValue;
        var area = (RectTransform)so.FindProperty("previewArea").objectReferenceValue;
        var list = so.FindProperty("previews");
        var targets = new RectTransform[9];
        for (int i = 0; i < list.arraySize && i < targets.Length; i++)
        {
            targets[i] = (RectTransform)list.GetArrayElementAtIndex(i).objectReferenceValue;
        }

        for (int i = 7; i < 9; i++)
        {
            var existing = area.Find(defaults.poses.Length > i ? defaults.poses[i].id : i == 7 ? "Dash" : "Nova");
            if (existing == null)
            {
                var go = UnityEngine.Object.Instantiate(targets[5].gameObject, area);
                go.name = i == 7 ? "Dash" : "Nova";
                Undo.RegisterCreatedObjectUndo(go, "Add skill layout preview");
                existing = go.transform;
            }

            targets[i] = (RectTransform)existing;
        }
        // Battle installation extends this shared defaults asset immediately afterwards.
        string[] ids = { "JoystickBase", "Fire", "Aim", "Jump", "Crouch", "Reload", "Run", "Dash", "Nova" };
        for (int i = 1; i < targets.Length; i++)
        {
            TouchStyle(targets[i], ids[i]);
        }

        Array(editor, "previews", targets);
    }

    private static int RepairCollisions(Scene battle)
    {
        int count = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Gameplay/FreeArt", "Assets/Prefabs/Enemy" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (source.GetComponent<EnemyAI>() == null) continue;
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Bounds b;
                if (!BeachCollisionGeometry.TryLocalBounds(root, out b)) continue;
                var capsule = root.GetComponent<CapsuleCollider>() ?? root.AddComponent<CapsuleCollider>();
                int axis = b.size.x > b.size.y && b.size.x > b.size.z ? 0 : b.size.z > b.size.y ? 2 : 1;
                float radius = axis == 0 ? Mathf.Max(b.extents.y, b.extents.z) : axis == 2 ? Mathf.Max(b.extents.x, b.extents.y) : Mathf.Max(b.extents.x, b.extents.z);
                capsule.center = b.center;
                capsule.direction = axis;
                capsule.radius = Mathf.Max(0.12f, radius * 0.86f);
                capsule.height = Mathf.Max(capsule.radius * 2f, b.size[axis] * 0.96f);
                capsule.enabled = true;
                capsule.isTrigger = false;
                PrefabUtility.SaveAsPrefabAsset(root, path);
                count++;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        foreach (var root in battle.GetRootGameObjects())
        {
            foreach (var mesh in root.GetComponentsInChildren<MeshCollider>(true))
            {
                if (mesh.sharedMesh != null) continue;
                var filter = mesh.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null)
                {
                    Undo.RecordObject(mesh, "Restore collision mesh");
                    mesh.sharedMesh = filter.sharedMesh;
                    count++;
                    continue;
                }

                Bounds bounds;
                if (!BeachCollisionGeometry.TryLocalBounds(mesh.gameObject, out bounds)) continue;
                Undo.RecordObject(mesh, "Disable empty collider");
                mesh.enabled = false;
                var body = mesh.transform.Find("CollisionBody");
                if (body == null)
                {
                    var go = new GameObject("CollisionBody");
                    Undo.RegisterCreatedObjectUndo(go, "Fit bag collision body");
                    go.transform.SetParent(mesh.transform, false);
                    body = go.transform;
                }

                var box = body.GetComponent<BoxCollider>();
                if (box == null)
                {
                    box = Undo.AddComponent<BoxCollider>(body.gameObject);
                }

                box.center = bounds.center;
                box.size = Vector3.Max(bounds.size, Vector3.one * 0.08f);
                box.enabled = true;
                box.isTrigger = false;
                count++;
            }
        }

        return count;
    }
}
