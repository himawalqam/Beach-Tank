using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>One-time, Undoable scene wiring. Existing environment, enemy prefabs and legacy Canvas settings are untouched.</summary>
public static class BeachGameSetup
{
    public const string FontPath = "Assets/UI/Beach/BeachSans.asset";
    private static readonly Color Ink = new Color32(34, 76, 96, 255);
    private static readonly Color Sand = new Color32(255, 247, 223, 255);
    private static readonly Color Sea = new Color32(42, 145, 180, 255);
    private static readonly Color Coral = new Color32(242, 129, 116, 255);
    private static TMP_FontAsset font;
    private static Sprite rounded, circle;

    [MenuItem("Tools/Beach Game/Install Basic Mobile Loop (No Play Mode)")]
    public static void InstallMenu() => Debug.Log(Install());

    public static string Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Install outside Play Mode.");
        if (UnityEngine.Object.FindObjectOfType<BeachRunController>(true) != null)
            return "Beach loop already installed; existing objects preserved.";
        var player = UnityEngine.Object.FindObjectOfType<PlayerController>();
        var combat = UnityEngine.Object.FindObjectOfType<PlayerCombat>();
        var director = UnityEngine.Object.FindObjectOfType<EnemyDirector>();
        var camera = UnityEngine.Object.FindObjectOfType<CameraFollow>();
        var oldHud = UnityEngine.Object.FindObjectOfType<CombatHUD>(true);
        var healthPanel = GameObject.Find("Canvas/HealthPanel");
        var crosshair = GameObject.Find("Canvas/Crosshair");
        if (player == null || combat == null || director == null || camera == null || oldHud == null || healthPanel == null || crosshair == null)
            throw new InvalidOperationException("Expected player, director, camera and existing HUD were not found. Nothing changed.");
        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (font == null) throw new InvalidOperationException("Create BeachSans before installing UI.");
        rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        circle = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        Undo.IncrementCurrentGroup();
        int undo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Install Beach Mobile Loop");

        var root = new GameObject("BeachGameLoop");
        Undo.RegisterCreatedObjectUndo(root, "Create game loop");
        var controller = Undo.AddComponent<BeachRunController>(root);
        var input = Undo.AddComponent<PlayerInputRouter>(player.gameObject);
        var canvasGo = new GameObject("BeachGameUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(canvasGo, "Create responsive UI");
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        var safe = Rect("SafeArea", canvasGo.transform);
        Stretch(safe);
        safe.gameObject.AddComponent<BeachSafeArea>();
        var view = canvasGo.AddComponent<BeachRunUI>();
        var hud = Rect("GameplayHUD", safe);
        Stretch(hud);

        // Transparent touch regions are below HUD controls in sibling order.
        var lookArea = Image("LookArea", hud, Color.clear, false);
        Stretch(lookArea.rectTransform, new Vector2(0.35f, 0f), Vector2.one);
        lookArea.raycastTarget = true;
        lookArea.gameObject.AddComponent<BeachTouchControl>().Configure(input, BeachTouchAction.Look);
        var moveArea = Image("MoveArea", hud, Color.clear, false);
        Stretch(moveArea.rectTransform, Vector2.zero, new Vector2(0.35f, 0.6f));
        moveArea.raycastTarget = true;
        var baseImage = Image("JoystickBase", moveArea.transform, new Color(0.18f, 0.56f, 0.7f, 0.25f), false, circle);
        Anchor(baseImage.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-90, -90), new Vector2(180, 180));
        var knob = Image("JoystickKnob", baseImage.transform, new Color(1f, 0.97f, 0.88f, 0.8f), false, circle);
        Anchor(knob.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(76, 76));
        moveArea.gameObject.AddComponent<BeachTouchControl>().Configure(input, BeachTouchAction.Move, knob.rectTransform);
        TouchButton("Fire", "开火", hud, input, BeachTouchAction.Fire, new Vector2(1, 0), new Vector2(-118, 146), 130, Coral);
        TouchButton("Aim", "瞄准", hud, input, BeachTouchAction.Aim, new Vector2(1, 0), new Vector2(-112, 308), 84, Sea);
        TouchButton("Jump", "跳跃", hud, input, BeachTouchAction.Jump, new Vector2(1, 0), new Vector2(-264, 232), 82, Sea);
        TouchButton("Crouch", "蹲下", hud, input, BeachTouchAction.Crouch, new Vector2(1, 0), new Vector2(-258, 112), 76, Sea);
        TouchButton("Reload", "换弹", hud, input, BeachTouchAction.Reload, new Vector2(1, 0), new Vector2(-370, 150), 76, Sea);
        TouchButton("Run", "奔跑", hud, input, BeachTouchAction.Run, new Vector2(0, 0), new Vector2(148, 332), 76, Sea);

        MoveExisting(oldHud.transform, hud);
        Anchor((RectTransform)oldHud.transform, new Vector2(0.5f, 0), new Vector2(0, 25), new Vector2(320, 92), new Vector2(0.5f, 0));
        var oldBg = oldHud.GetComponent<UnityEngine.UI.Image>();
        if (oldBg != null) { Undo.RecordObject(oldBg, "Style ammo HUD"); oldBg.sprite = rounded; oldBg.type = UnityEngine.UI.Image.Type.Sliced; oldBg.color = new Color(0.12f, 0.37f, 0.49f, 0.9f); oldBg.raycastTarget = false; }
        foreach (var t in oldHud.GetComponentsInChildren<TextMeshProUGUI>(true))
        { Undo.RecordObject(t, "Style ammo text"); t.font = font; t.raycastTarget = false; t.enableAutoSizing = false; }
        var ammo = oldHud.transform.Find("AmmoValue") as RectTransform;
        Anchor(ammo, new Vector2(0.5f, 0.5f), new Vector2(24, 12), new Vector2(230, 43));
        ammo.GetComponent<TextMeshProUGUI>().fontSize = 32;
        var mode = oldHud.transform.Find("FireMode") as RectTransform;
        Anchor(mode, new Vector2(0.5f, 0.5f), new Vector2(24, -23), new Vector2(230, 24));
        mode.GetComponent<TextMeshProUGUI>().fontSize = 18;
        foreach (string name in new[] { "ReloadTrack", "ReloadLabel", "Hint" })
        { var child = oldHud.transform.Find(name); if (child != null) { Undo.RecordObject(child.gameObject, "Hide obsolete keyboard decoration"); child.gameObject.SetActive(false); } }
        var soHud = new SerializedObject(oldHud);
        var radial = soHud.FindProperty("reloadFill").objectReferenceValue as UnityEngine.UI.Image;
        if (radial != null)
        {
            MoveExisting(radial.transform, oldHud.transform);
            Anchor(radial.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, 45), new Vector2(58, 58));
            Undo.RecordObject(radial, "Style one radial reload image");
            radial.color = Coral;
            radial.raycastTarget = false;
        }
        MoveExisting(healthPanel.transform, hud);
        Anchor((RectTransform)healthPanel.transform, new Vector2(0, 1), new Vector2(25, -25), new Vector2(285, 110), new Vector2(0, 1));
        var healthBg = healthPanel.GetComponent<UnityEngine.UI.Image>();
        if (healthBg != null) { Undo.RecordObject(healthBg, "Style health"); healthBg.color = Sand; healthBg.sprite = rounded; healthBg.type = UnityEngine.UI.Image.Type.Sliced; healthBg.raycastTarget = false; }
        foreach (var t in healthPanel.GetComponentsInChildren<TextMeshProUGUI>(true))
        { Undo.RecordObject(t, "Style health text"); t.font = font; t.color = Ink; t.raycastTarget = false; t.enableAutoSizing = false; }
        healthPanel.transform.Find("HealthTitle").GetComponent<TextMeshProUGUI>().text = "生命";
        MoveExisting(crosshair.transform, hud);
        Anchor((RectTransform)crosshair.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10));
        foreach (var g in crosshair.GetComponentsInChildren<Graphic>(true)) { Undo.RecordObject(g, "Crosshair touch passthrough"); g.raycastTarget = false; }
        var legacyCanvas = GameObject.Find("Canvas");
        foreach (string name in new[] { "AmmoTMP", "Image" })
        { var child = legacyCanvas.transform.Find(name); if (child != null) { Undo.RecordObject(child.gameObject, "Hide duplicate legacy HUD"); child.gameObject.SetActive(false); } }

        var waveLabel = Label("Wave", hud, "海岸挑战 1 / 3", 27, Ink);
        Anchor(waveLabel.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(520, 42));
        var encounterLabel = Label("Encounter", hud, "剩余敌人", 20, Ink);
        Anchor(encounterLabel.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -82), new Vector2(560, 36));
        var pause = Button("Pause", "暂停", hud, Sea);
        Anchor((RectTransform)pause.transform, new Vector2(1, 1), new Vector2(-24, -24), new Vector2(118, 54), new Vector2(1, 1));
        var hint = Label("EditorHint", hud, "Editor: WASD / 鼠标 / R / B / 空格 / Shift / Ctrl · Esc 暂停 · F1 触摸预览", 16, Ink);
        Anchor(hint.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(1020, 22), new Vector2(0.5f, 0));

        var wallet = Label("Wallet", safe, "金币 0", 23, Ink);
        Anchor(wallet.rectTransform, new Vector2(1, 1), new Vector2(-178, -48), new Vector2(260, 42), new Vector2(1, 0.5f));
        var menu = Panel("StartPanel", safe, "海岸小队", "BEACH SQUAD · 轻松出击", out RectTransform menuCard);
        var menuDetail = Label("Detail", menuCard, "三波挑战", 25, Ink);
        Anchor(menuDetail.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 28), new Vector2(730, 95));
        var start = ButtonAt("StartGame", "开始游戏", menuCard, new Vector2(0, -65), new Vector2(350, 70), Coral);
        var menuUpgrade = ButtonAt("WeaponUpgrade", "升级武器", menuCard, new Vector2(-185, -155), new Vector2(330, 62), Sea);
        var menuAd = ButtonAt("Advertisement", "广告占位 · 再来一份", menuCard, new Vector2(185, -155), new Vector2(330, 62), Sea);

        var upgrades = Panel("UpgradePanel", safe, "海风补给", "免费选一项 · 强化持续到本局结束 · 弹匣补满", out RectTransform upgradeCard);
        var upgradeButtons = new UnityEngine.UI.Button[3];
        var upgradeLabels = new TextMeshProUGUI[3];
        for (int i = 0; i < 3; i++)
        {
            upgradeButtons[i] = ButtonAt("Choice" + (i + 1), "强化", upgradeCard, new Vector2((i - 1) * 248, -22), new Vector2(230, 220), i == 1 ? Coral : Sea);
            upgradeLabels[i] = upgradeButtons[i].GetComponentInChildren<TextMeshProUGUI>();
            upgradeLabels[i].fontSize = 30;
        }
        var pausePanel = Panel("PausePanel", safe, "海风休息站", "战斗已暂停", out RectTransform pauseCard);
        var resume = ButtonAt("Resume", "继续游戏", pauseCard, new Vector2(0, 0), new Vector2(350, 70), Coral);
        var pauseRestart = ButtonAt("Restart", "重新开始", pauseCard, new Vector2(-185, -105), new Vector2(330, 64), Sea);
        var pauseMenu = ButtonAt("Menu", "返回主页", pauseCard, new Vector2(185, -105), new Vector2(330, 64), Sea);
        var result = Panel("ResultPanel", safe, "海岛挑战完成！", "每次出击都有收获", out RectTransform resultCard);
        var resultTitle = resultCard.Find("Title").GetComponent<TextMeshProUGUI>();
        var resultDetail = Label("ResultDetail", resultCard, "完成 0 / 3 波", 27, Ink);
        Anchor(resultDetail.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 45), new Vector2(720, 110));
        var restart = ButtonAt("Restart", "再来一局", resultCard, new Vector2(-185, -55), new Vector2(330, 66), Coral);
        var resultMenu = ButtonAt("Menu", "返回主页", resultCard, new Vector2(185, -55), new Vector2(330, 66), Sea);
        var resultUpgrade = ButtonAt("WeaponUpgrade", "升级武器", resultCard, new Vector2(-185, -145), new Vector2(330, 62), Sea);
        var resultAd = ButtonAt("Advertisement", "广告占位 · 再来一份", resultCard, new Vector2(185, -145), new Vector2(330, 62), Sea);
        var ad = Panel("AdPlaceholderPanel", safe, "此处有广告", "仅作界面占位 · 未接入广告 SDK · 不发放奖励", out RectTransform adCard);
        var adMark = Label("AdMark", adCard, "AD", 88, Sea);
        Anchor(adMark.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(360, 115));
        var closeAd = ButtonAt("Close", "关闭并返回", adCard, new Vector2(0, -145), new Vector2(350, 70), Coral);

        Set(view, "gameplayHud", hud.gameObject); Set(view, "menuPanel", menu.gameObject); Set(view, "upgradePanel", upgrades.gameObject);
        Set(view, "pausePanel", pausePanel.gameObject); Set(view, "resultPanel", result.gameObject); Set(view, "adPanel", ad.gameObject);
        Set(view, "walletLabel", wallet); Set(view, "waveLabel", waveLabel); Set(view, "encounterLabel", encounterLabel);
        Set(view, "resultTitle", resultTitle); Set(view, "resultDetail", resultDetail); Set(view, "menuDetail", menuDetail);
        Set(view, "editorHint", hint.gameObject);
        Set(view, "startButton", start); Set(view, "pauseButton", pause); Set(view, "resumeButton", resume);
        Set(view, "pauseRestartButton", pauseRestart); Set(view, "pauseMenuButton", pauseMenu);
        Set(view, "restartButton", restart); Set(view, "resultMenuButton", resultMenu); Set(view, "menuUpgradeButton", menuUpgrade);
        Set(view, "resultUpgradeButton", resultUpgrade); Set(view, "menuAdButton", menuAd); Set(view, "resultAdButton", resultAd); Set(view, "closeAdButton", closeAd);
        SetArray(view, "upgradeButtons", upgradeButtons); SetArray(view, "upgradeLabels", upgradeLabels);
        Set(player, "inputSource", input); Set(combat, "inputSource", input); Set(camera, "inputSource", input);
        Set(controller, "player", player); Set(controller, "combat", combat); Set(controller, "playerHealth", player.GetComponent<Health>());
        Set(controller, "waterRefuge", player.GetComponent<PlayerWaterRefuge>()); Set(controller, "input", input);
        Set(controller, "cameraFollow", camera); Set(controller, "director", director); Set(controller, "view", view);
        if (UnityEngine.Object.FindObjectOfType<EventSystem>() == null)
        {
            var events = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            Undo.RegisterCreatedObjectUndo(events, "Create EventSystem");
        }
        hud.gameObject.SetActive(false);
        upgrades.gameObject.SetActive(false); pausePanel.gameObject.SetActive(false); result.gameObject.SetActive(false); ad.gameObject.SetActive(false);
        Canvas.ForceUpdateCanvases();
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Undo.CollapseUndoOperations(undo);
        PolishHeader();
        return "Installed Beach loop: 3 finite waves, touch controls, center-bottom ammo, menus and non-rewarding ad placeholder.";
    }

    private static void MoveExisting(Transform child, Transform parent) => Undo.SetTransformParent(child, parent, "Move existing HUD without rebuilding");
    private static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }
    private static void Stretch(RectTransform rect) => Stretch(rect, Vector2.zero, Vector2.one);
    private static void Stretch(RectTransform rect, Vector2 minimum, Vector2 maximum)
    { rect.anchorMin = minimum; rect.anchorMax = maximum; rect.pivot = new Vector2(0.5f, 0.5f); rect.offsetMin = rect.offsetMax = Vector2.zero; }
    private static void Anchor(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size, Vector2? pivot = null)
    {
        Undo.RecordObject(rect, "Position UI");
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = pivot ?? new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size; rect.anchoredPosition = position;
        rect.localScale = Vector3.one; rect.localRotation = Quaternion.identity;
    }
    private static UnityEngine.UI.Image Image(string name, Transform parent, Color color, bool interactive, Sprite sprite = null)
    {
        var rect = Rect(name, parent);
        var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
        image.color = color; image.sprite = sprite; image.raycastTarget = interactive;
        if (sprite == rounded) { image.type = UnityEngine.UI.Image.Type.Sliced; image.pixelsPerUnitMultiplier = 0.2f; }
        return image;
    }
    private static TextMeshProUGUI Label(string name, Transform parent, string text, float size, Color color)
    {
        var rect = Rect(name, parent);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font; label.fontSize = size; label.color = color;
        label.text = text; label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false; label.enableAutoSizing = false;
        label.enableWordWrapping = true;
        return label;
    }
    private static UnityEngine.UI.Button Button(string name, string text, Transform parent, Color color)
    {
        var image = Image(name, parent, color, true, rounded);
        var button = image.gameObject.AddComponent<UnityEngine.UI.Button>();
        button.targetGraphic = image;
        var colors = button.colors; colors.highlightedColor = new Color(1f, 1f, 1f, 1f); colors.pressedColor = new Color(0.8f, 0.88f, 0.92f); colors.disabledColor = new Color(0.6f, 0.65f, 0.68f); button.colors = colors;
        var shadow = image.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0.12f, 0.3f, 0.4f, 0.18f); shadow.effectDistance = new Vector2(0, -4);
        var label = Label("Label", image.transform, text, 26, Sand);
        Stretch(label.rectTransform); label.rectTransform.offsetMin = new Vector2(8, 6); label.rectTransform.offsetMax = new Vector2(-8, -6);
        return button;
    }
    private static UnityEngine.UI.Button ButtonAt(string name, string text, Transform parent, Vector2 position, Vector2 size, Color color)
    {
        var button = Button(name, text, parent, color);
        Anchor((RectTransform)button.transform, new Vector2(0.5f, 0.5f), position, size);
        return button;
    }
    private static void TouchButton(string name, string text, Transform parent, PlayerInputRouter input, BeachTouchAction action, Vector2 anchor, Vector2 position, float size, Color color)
    {
        var image = Image(name, parent, color, true, circle);
        Anchor(image.rectTransform, anchor, position, new Vector2(size, size));
        var label = Label("Label", image.transform, text, action == BeachTouchAction.Fire ? 28 : 22, Sand);
        Stretch(label.rectTransform);
        image.gameObject.AddComponent<BeachTouchControl>().Configure(input, action);
    }
    private static RectTransform Panel(string name, Transform parent, string title, string subtitle, out RectTransform card)
    {
        var shade = Image(name, parent, new Color(0.14f, 0.44f, 0.58f, 0.68f), true);
        Stretch(shade.rectTransform);
        var background = Image("Card", shade.transform, Sand, true, rounded);
        card = background.rectTransform;
        Anchor(card, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(840, 490));
        var shadow = card.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0.08f, 0.26f, 0.34f, 0.24f); shadow.effectDistance = new Vector2(0, -8);
        var sun = Image("Sun", card, new Color32(255, 210, 119, 255), false, circle);
        Anchor(sun.rectTransform, new Vector2(0, 1), new Vector2(75, -68), new Vector2(52, 52));
        var titleLabel = Label("Title", card, title, 42, Ink);
        Anchor(titleLabel.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -66), new Vector2(710, 64));
        var subtitleLabel = Label("Subtitle", card, subtitle, 22, Sea);
        Anchor(subtitleLabel.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -120), new Vector2(730, 44));
        return shade.rectTransform;
    }
    private static void Set(UnityEngine.Object target, string name, UnityEngine.Object value)
    {
        Undo.RecordObject(target, "Wire Beach loop");
        var so = new SerializedObject(target); so.FindProperty(name).objectReferenceValue = value; so.ApplyModifiedProperties();
    }
    private static void SetArray(UnityEngine.Object target, string name, UnityEngine.Object[] values)
    {
        var so = new SerializedObject(target); var property = so.FindProperty(name); property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        so.ApplyModifiedProperties();
    }

    public static string CreateFontAssets()
    {
        var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (existing != null)
        {
            UnityEngine.TextCore.LowLevel.FontEngine.UnloadAllFontFaces();
            existing.atlasPopulationMode = AtlasPopulationMode.Dynamic;
            var settings = new SerializedObject(existing);
            settings.FindProperty("m_AtlasWidth").intValue = 2048;
            settings.FindProperty("m_AtlasHeight").intValue = 2048;
            settings.ApplyModifiedPropertiesWithoutUndo();
            // Subsetting changes source glyph indices. Rebuild the atlas in place, retaining its GUID.
            existing.ClearFontAssetData();
            AddFontCharacters(existing);
            existing.atlasPopulationMode = AtlasPopulationMode.Static;
            EditorUtility.SetDirty(existing);
            foreach (var texture in existing.atlasTextures) EditorUtility.SetDirty(texture);
            AssetDatabase.SaveAssets();
            return "Updated BeachSans: " + existing.characterTable.Count + " glyphs.";
        }
        var source = AssetDatabase.LoadAssetAtPath<Font>("Assets/UI/Beach/BeachSansSubset.otf");
        if (source == null) throw new InvalidOperationException("Import BeachSansSubset.otf first.");
        var asset = TMP_FontAsset.CreateFontAsset(source, 40, 4, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, false);
        asset.name = "BeachSans";
        AddFontCharacters(asset);
        asset.atlasPopulationMode = AtlasPopulationMode.Static;
        AssetDatabase.CreateAsset(asset, FontPath);
        asset.material.name = "BeachSans Material";
        AssetDatabase.AddObjectToAsset(asset.material, asset);
        foreach (var texture in asset.atlasTextures) { texture.name = "BeachSans Atlas"; AssetDatabase.AddObjectToAsset(texture, asset); }
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
        return "Static BeachSans: " + asset.characterTable.Count + " glyphs / one 2048 atlas.";
    }

    private static void AddFontCharacters(TMP_FontAsset asset)
    {
        string characters = System.IO.File.ReadAllText("Assets/UI/Beach/BeachFontCharacters.txt");
        for (int c = 32; c <= 126; c++) characters += (char)c;
        string missing;
        if (!asset.TryAddCharacters(characters.Replace("\n", "").Replace("\r", ""), out missing, false))
            throw new InvalidOperationException("Font missing glyphs or atlas full: " + missing);
    }

    public static string PolishHeader()
    {
        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        var root = GameObject.Find("BeachGameUI");
        var hud = root.transform.Find("SafeArea/GameplayHUD");
        var wave = hud.Find("Wave");
        var header = hud.Find("WaveBackdrop");
        if (header == null)
        {
            var image = Image("WaveBackdrop", hud, new Color(1f, 0.97f, 0.88f, 0.86f), false, rounded);
            Undo.RegisterCreatedObjectUndo(image.gameObject, "Add readable wave header");
            Anchor(image.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(580, 104), new Vector2(0.5f, 1));
            image.transform.SetSiblingIndex(wave.GetSiblingIndex());
        }
        var encounter = (RectTransform)hud.Find("Encounter");
        Anchor(encounter, new Vector2(0.5f, 1), new Vector2(0, -84), new Vector2(560, 58));
        foreach (var image in root.GetComponentsInChildren<UnityEngine.UI.Image>(true))
        {
            if (image.sprite != rounded || image.type != UnityEngine.UI.Image.Type.Sliced) continue;
            Undo.RecordObject(image, "Soften rounded UI corners");
            image.pixelsPerUnitMultiplier = 0.2f;
        }
        var safe = root.transform.Find("SafeArea");
        var walletBackdrop = safe.Find("WalletBackdrop");
        if (walletBackdrop == null)
        {
            var image = Image("WalletBackdrop", safe, Sand, false, rounded);
            Undo.RegisterCreatedObjectUndo(image.gameObject, "Add readable wallet badge");
            Anchor(image.rectTransform, new Vector2(1, 1), new Vector2(-170, -48), new Vector2(276, 60), new Vector2(1, 0.5f));
            walletBackdrop = image.transform;
        }
        walletBackdrop.SetAsLastSibling();
        safe.Find("Wallet").SetAsLastSibling();
        safe.Find("AdPlaceholderPanel").SetAsLastSibling();
        var combat = UnityEngine.Object.FindObjectOfType<PlayerCombat>();
        if (combat != null)
        {
            var ammo = hud.Find("CombatHUD/AmmoValue").GetComponent<TextMeshProUGUI>();
            var mode = hud.Find("CombatHUD/FireMode").GetComponent<TextMeshProUGUI>();
            Undo.RecordObject(ammo, "Preview actual magazine size");
            Undo.RecordObject(mode, "Preview authored fire mode");
            ammo.text = combat.MaxAmmo + " / " + combat.MaxAmmo;
            mode.text = combat.CurrentFireMode == FireMode.Auto ? "全自动" : combat.CurrentFireMode == FireMode.Burst ? "三连发" : "单发";
        }
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        return "Wave header contrast, rounded panels and visible wallet updated.";
    }
}
