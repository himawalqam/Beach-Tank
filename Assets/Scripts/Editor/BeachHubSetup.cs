using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Authors a real standalone lobby scene and targeted battle-scene additions.
/// </summary>
public static class BeachHubSetup
{
    public const string HubPath = "Assets/Scenes/BeachMainMenu.unity";
    public const string DefaultsPath = "Assets/UI/Beach/ControlDefaults.asset";
    public const string CharactersPath = "Assets/Gameplay/BeachCharacters.asset";
    private static readonly Color Ink = new Color32(34, 76, 96, 255);
    private static readonly Color Sand = new Color32(255, 247, 223, 255);
    private static readonly Color Sea = new Color32(42, 145, 180, 255);
    private static readonly Color Coral = new Color32(242, 129, 116, 255);
    private static TMP_FontAsset font;
    private static Sprite rounded;
    private static Sprite circle;

    private static void AssetsReady()
    {
        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BeachGameSetup.FontPath);
        rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        circle = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        if (font == null) throw new InvalidOperationException("BeachSans is required.");
    }

    public static string InstallBattle()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only.");
        AssetsReady();
        var ui = UnityEngine.Object.FindObjectOfType<BeachRunUI>(true);
        if (ui == null || ui.gameObject.scene.path != "Assets/Scenes/SampleScene.unity")
        {
            throw new InvalidOperationException("Open SampleScene first.");
        }

        var safe = (RectTransform)ui.transform.Find("SafeArea");
        var hud = (RectTransform)safe.Find("GameplayHUD");
        var defaults = AssetDatabase.LoadAssetAtPath<BeachControlDefaults>(DefaultsPath);
        string[] ids = { "JoystickBase", "Fire", "Aim", "Jump", "Crouch", "Reload", "Run" };
        if (defaults == null)
        {
            defaults = ScriptableObject.CreateInstance<BeachControlDefaults>();
            defaults.titles = new[] { "移动摇杆", "开火", "瞄准", "跳跃", "蹲下", "换弹", "奔跑" };
            defaults.sizes = new float[] { 180, 130, 84, 82, 76, 76, 76 };
            defaults.poses = new BeachControlPose[ids.Length];
            // Existing authored layout, measured in the same 1600x900 reference space.
            float[] x = { 0.119f, 0.92625f, 0.93f, 0.835f, 0.83875f, 0.76875f, 0.0925f };
            float[] y = { 0.2f, 0.16222f, 0.34222f, 0.25778f, 0.12444f, 0.16667f, 0.36889f };
            for (int i = 0; i < ids.Length; i++)
            {
                defaults.poses[i] = new BeachControlPose {
                    id = ids[i],
                    x = x[i],
                    y = y[i],
                    scale = 1
                };
            }

            AssetDatabase.CreateAsset(defaults, DefaultsPath);
        }

        var layout = hud.GetComponent<BeachControlLayout>();
        if (layout == null)
        {
            layout = Undo.AddComponent<BeachControlLayout>(hud.gameObject);
        }

        var targets = new RectTransform[ids.Length];
        targets[0] = (RectTransform)hud.Find("MoveArea/JoystickBase");
        for (int i = 1; i < targets.Length; i++)
        {
            targets[i] = (RectTransform)hud.Find(ids[i]);
        }

        Set(layout, "safeArea", hud);
        Set(layout, "defaults", defaults);
        SetArray(layout, "targets", targets);
        Set(layout, "moveControl", hud.Find("MoveArea").GetComponent<BeachTouchControl>());
        var card = safe.Find("UpgradePanel/Card");
        var skip = card.Find("Skip");
        if (skip == null)
        {
            skip = Button("Skip", card, "暂不领取", new Vector2(0, -180), new Vector2(280, 48), Sea).transform;
        }

        Set(ui, "skipUpgradeButton", skip.GetComponent<UnityEngine.UI.Button>());
        card.Find("Subtitle").GetComponent<TextMeshProUGUI>().text = "观看广告领取强化 · 本局有效 · 或暂不领取";
        safe.Find("AdPlaceholderPanel/Card/Close/Label").GetComponent<TextMeshProUGUI>().text = "暂不领取";
        safe.Find("StartPanel").gameObject.SetActive(false);
        var boss = hud.Find("BossHUD");
        if (boss == null)
        {
            var panel = Image("BossHUD", hud, new Color(1, 0.97f, 0.88f, 0.94f), false, rounded);
            Place(panel.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -173), new Vector2(570, 80));
            boss = panel.transform;
            var title = Label("Title", boss, "海岸守卫 · BOSS", 22, Ink);
            Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(530, 42));
            var track = Image("Track", boss, new Color32(221, 210, 193, 255), false);
            Place(track.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(525, 12));
            var fill = Image("Fill", track.transform, Coral, false);
            Stretch(fill.rectTransform);
            fill.type = UnityEngine.UI.Image.Type.Filled;
            fill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fill.fillAmount = 1;
        }

        Set(ui, "bossHud", boss.gameObject);
        Set(ui, "bossTitle", boss.Find("Title").GetComponent<TextMeshProUGUI>());
        Set(ui, "bossFill", boss.Find("Track/Fill").GetComponent<UnityEngine.UI.Image>());
        boss.gameObject.SetActive(false);
        var ads = UnityEngine.Object.FindObjectOfType<BeachRewardedAds>();
        var adsSettings = new SerializedObject(ads);
        adsSettings.FindProperty("placeholderOnly").boolValue = true;
        adsSettings.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(ui.gameObject.scene);
        EditorSceneManager.SaveScene(ui.gameObject.scene);
        return "Battle wiring saved: adjustable seven controls, ad-gated rewards with skip, Boss HUD. No terrain/nav changes.";
    }

    public static string CreateHub()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only.");
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(HubPath) != null) return "Hub exists; not overwritten.";
        AssetsReady();
        var defaults = AssetDatabase.LoadAssetAtPath<BeachControlDefaults>(DefaultsPath);
        if (defaults == null) throw new InvalidOperationException("Install battle layout first.");
        if (!AssetDatabase.IsValidFolder("Assets/Gameplay"))
        {
            AssetDatabase.CreateFolder("Assets", "Gameplay");
        }

        var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(CharactersPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<BeachCharacterCatalog>();
            catalog.characters = new[] {
                new BeachCharacterCatalog.Entry {
                    id = "default",
                    title = "海岸小队 · 初始角色",
                    isDefault = true
                },
                new BeachCharacterCatalog.Entry {
                    id = "summer",
                    title = "夏日角色 · 等待素材"
                },
                new BeachCharacterCatalog.Entry {
                    id = "tide",
                    title = "潮汐角色 · 等待素材"
                }
            };
            AssetDatabase.CreateAsset(catalog, CharactersPath);
        }

        var importer = (TextureImporter)AssetImporter.GetAtPath("Assets/UI/Beach/BeachLobbyBackground.png");
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.maxTextureSize = 2048;
        importer.mipmapEnabled = false;
        importer.isReadable = false;
        importer.textureCompression = TextureImporterCompression.Compressed;
        importer.SaveAndReimport();
        var backgroundSprite = AssetDatabase.LoadAssetAtPath<Sprite>(importer.assetPath);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        var cameraGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        cameraGo.tag = "MainCamera";
        var camera = cameraGo.GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Sea;
        camera.transform.position = new Vector3(0, 0, -10);
        var sun = new GameObject("Lobby Sun", typeof(Light));
        var light = sun.GetComponent<Light>();
        light.type = LightType.Directional;
        light.color = new Color(1, 0.93f, 0.79f);
        light.intensity = 0.9f;
        sun.transform.rotation = Quaternion.Euler(35, -25, 0);
        var root = new GameObject(
            "BeachLobbyUI",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(UnityEngine.UI.CanvasScaler),
            typeof(UnityEngine.UI.GraphicRaycaster)
        );
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = root.GetComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.matchWidthOrHeight = 0.5f;
        var art = Image("BeachBackground", root.transform, Color.white, false, backgroundSprite);
        Stretch(art.rectTransform);
        art.type = UnityEngine.UI.Image.Type.Simple;
        var safe = Rect("SafeArea", root.transform);
        Stretch(safe);
        safe.gameObject.AddComponent<BeachSafeArea>();
        var home = Rect("Home", safe);
        Stretch(home);
        home.gameObject.AddComponent<CanvasGroup>();
        var title = Label("Title", home, "海岸小队", 76, Ink);
        title.alignment = TextAlignmentOptions.Left;
        Place(title.rectTransform, new Vector2(0, 1), new Vector2(90, -95), new Vector2(610, 105), new Vector2(0, 1));
        var subtitle = Label("Subtitle", home, "BEACH SQUAD  /  清凉夏日 · 轻松出击", 23, Ink);
        subtitle.alignment = TextAlignmentOptions.Left;
        Place(subtitle.rectTransform, new Vector2(0, 1), new Vector2(98, -216), new Vector2(650, 42), new Vector2(0, 1));
        var badge = Image("WalletBadge", home, Sand, false, rounded);
        Place(badge.rectTransform, new Vector2(1, 1), new Vector2(-68, -52), new Vector2(390, 65), new Vector2(1, 1));
        var wallet = Label("Wallet", badge.transform, "金币 0   /   武器 Lv.0", 24, Ink);
        Stretch(wallet.rectTransform);
        var welcome = Label("Welcome", home, "欢迎回到海岛\n<size=70%>选择你的节奏，出海闯一关。</size>", 33, Ink);
        Place(welcome.rectTransform, new Vector2(0, 0), new Vector2(300, 322), new Vector2(490, 100));
        var controlButton = Button("Controls", home, "操作布局", Vector2.zero, new Vector2(210, 66), Sea);
        Place((RectTransform)controlButton.transform, Vector2.zero, new Vector2(193, 103), new Vector2(210, 66));
        var charactersButton = Button("Characters", home, "角色收藏", Vector2.zero, new Vector2(210, 66), Sea);
        Place((RectTransform)charactersButton.transform, Vector2.zero, new Vector2(425, 103), new Vector2(210, 66));
        var right = Image("VoyageCard", home, new Color(1, 0.97f, 0.88f, 0.97f), false, rounded);
        Place(right.rectTransform, new Vector2(1, 0), new Vector2(-70, 72), new Vector2(600, 455), new Vector2(1, 0));
        var cardTitle = Label("VoyageTitle", right.transform, "夏日出海计划", 34, Ink);
        Place(cardTitle.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -45), new Vector2(550, 55));
        var detail = Label("ChapterDetail", right.transform, "第 1 章 · 初夏海岸\n三关一轮 · 第 3 关迎战 Boss\n首领单独出战 · 熟悉走位", 24, Ink);
        Place(detail.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -127), new Vector2(548, 125));
        var chapters = new UnityEngine.UI.Button[3];
        for (int i = 0; i < 3; i++)
        {
            chapters[i] = Button(
                "Chapter" + (i + 1),
                right.transform,
                "第 " + (i + 1) + " 章\n<size=80%>" + (i == 0 ? "当前出击" : "通关上一章开启") + "</size>",
                new Vector2((i - 1) * 176, -4),
                new Vector2(162, 70),
                i == 0 ? Sea : new Color32(130, 153, 157, 255)
            );
        }

        var start = Button("StartGame", right.transform, "马上出击", new Vector2(0, -107), new Vector2(526, 78), Coral);
        start.GetComponentInChildren<TextMeshProUGUI>().fontSize = 33;
        var upgrade = Button("WeaponReward", right.transform, "观看广告 · 武器强化", new Vector2(0, -188), new Vector2(526, 55), Sea);
        var status = Label("SaveStatus", safe, "", 18, Ink);
        Place(status.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 28), new Vector2(1350, 45));
        var controls = CreateLayoutPanel(safe, defaults);
        var characterPanel = Modal("CharacterPanel", safe, "角色收藏", out RectTransform characterCard);
        var characterButtons = new UnityEngine.UI.Button[3];
        for (int i = 0; i < 3; i++)
        {
            characterButtons[i] = Button(
                "Character" + i,
                characterCard,
                i == 0 ? "初始角色\n<size=80%>已解锁</size>" : "新角色\n<size=80%>等待素材</size>",
                new Vector2((i - 1) * 265, 30),
                new Vector2(245, 145),
                i == 0 ? Sea : new Color32(139, 159, 163, 255)
            );
        }

        var characterDetail = Label("Detail", characterCard, "海岸小队 · 初始角色\n现在沿用原角色", 24, Ink);
        Place(characterDetail.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -110), new Vector2(800, 80));
        var unlock = Button("Unlock", characterCard, "使用此角色", new Vector2(-200, -225), new Vector2(350, 65), Coral);
        var closeCharacters = Button("Close", characterCard, "返回大厅", new Vector2(200, -225), new Vector2(350, 65), Sea);
        var adPanel = Modal("AdPlaceholderPanel", safe, "此处有广告", out RectTransform adCard);
        var adDetail = Label("Detail", adCard, "未接入真实广告 SDK\n暂不领取不发奖", 26, Ink);
        Place(adDetail.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 50), new Vector2(830, 150));
        var simulate = Button("SimulateCompleted", adCard, "Editor：模拟完整观看", new Vector2(0, -90), new Vector2(500, 70), Coral);
        var skipAd = Button("Skip", adCard, "暂不领取", new Vector2(0, -193), new Vector2(380, 58), Sea);
        var owner = root.AddComponent<BeachMainMenu>();
        var ads = root.AddComponent<BeachRewardedAds>();
        Set(owner, "characters", catalog);
        Set(owner, "ads", ads);
        Set(owner, "layoutEditor", controls);
        Set(owner, "home", home.gameObject);
        Set(owner, "characterPanel", characterPanel.gameObject);
        Set(owner, "adPanel", adPanel.gameObject);
        Set(owner, "wallet", wallet);
        Set(owner, "chapterDetail", detail);
        Set(owner, "status", status);
        Set(owner, "characterDetail", characterDetail);
        Set(owner, "adDetail", adDetail);
        Set(owner, "startButton", start);
        Set(owner, "layoutButton", controlButton);
        Set(owner, "charactersButton", charactersButton);
        Set(owner, "closeCharacters", closeCharacters);
        Set(owner, "unlockCharacter", unlock);
        Set(owner, "skipAd", skipAd);
        Set(owner, "simulateAd", simulate);
        Set(owner, "weaponReward", upgrade);
        SetArray(owner, "chapters", chapters);
        SetArray(owner, "characterButtons", characterButtons);
        controls.gameObject.SetActive(false);
        characterPanel.gameObject.SetActive(false);
        adPanel.gameObject.SetActive(false);
        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        Canvas.ForceUpdateCanvases();
        EditorSceneManager.SaveScene(scene, HubPath);
        var scenes = new List<EditorBuildSettingsScene> {
            new EditorBuildSettingsScene(HubPath, true),
            new EditorBuildSettingsScene("Assets/Scenes/SampleScene.unity", true)
        };
        foreach (var s in EditorBuildSettings.scenes)
        {
            if (s.path != HubPath && s.path != "Assets/Scenes/SampleScene.unity")
            {
                scenes.Add(s);
            }
        }

        EditorBuildSettings.scenes = scenes.ToArray();
        AssetDatabase.SaveAssets();
        return "Created independent BeachMainMenu scene; Build Settings menu first, battle second. Platform unchanged.";
    }

    private static BeachLayoutEditor CreateLayoutPanel(Transform safe, BeachControlDefaults defaults)
    {
        var panel = Image("ControlLayoutPanel", safe, new Color(0.055f, 0.22f, 0.3f, 0.98f), true);
        Stretch(panel.rectTransform);
        var preview = Rect("PreviewArea", panel.transform);
        Stretch(preview);
        var help = Label("Help", preview, "操作布局 · 拖动按钮", 34, Sand);
        Place(help.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -55), new Vector2(950, 65));
        var crosshair = Label("Crosshair", preview, "+", 40, new Color(1, 1, 1, 0.2f));
        Place(crosshair.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(50, 50));
        var previews = new RectTransform[defaults.poses.Length];
        for (int i = 0; i < previews.Length; i++)
        {
            var image = Image(defaults.poses[i].id, preview, Sea, true, circle);
            previews[i] = image.rectTransform;
            Place(
                image.rectTransform,
                new Vector2(defaults.poses[i].x, defaults.poses[i].y),
                Vector2.zero,
                Vector2.one * defaults.sizes[i]
            );
            var text = Label("Label", image.transform, defaults.titles[i], i == 0 ? 24 : 22, Sand);
            Stretch(text.rectTransform);
            image.gameObject.AddComponent<BeachControlDrag>();
        }

        var toolbar = Image("Toolbar", panel.transform, Sand, true, rounded);
        Place(toolbar.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -174), new Vector2(1040, 146));
        var selected = Label("Selected", toolbar.transform, "开火 · 100%", 25, Ink);
        Place(selected.rectTransform, new Vector2(0, 0.5f), new Vector2(145, 30), new Vector2(255, 42));
        var slider = Slider("Size", toolbar.transform);
        Place((RectTransform)slider.transform, new Vector2(0.5f, 0.5f), new Vector2(-46, 30), new Vector2(340, 36));
        var save = Button("Save", toolbar.transform, "保存", new Vector2(338, 31), new Vector2(122, 52), Coral);
        var cancel = Button("Cancel", toolbar.transform, "取消", new Vector2(452, 31), new Vector2(112, 52), Sea);
        var reset = Button("Reset", toolbar.transform, "恢复默认", new Vector2(-356, -35), new Vector2(222, 46), Sea);
        var status = Label("Status", toolbar.transform, "拖动圆形按钮 · 大小 65%—160% · 保存后下次出击生效", 20, Ink);
        Place(status.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(118, -35), new Vector2(684, 54));
        var editor = panel.gameObject.AddComponent<BeachLayoutEditor>();
        Set(editor, "defaults", defaults);
        Set(editor, "previewArea", preview);
        SetArray(editor, "previews", previews);
        Set(editor, "sizeSlider", slider);
        Set(editor, "saveButton", save);
        Set(editor, "cancelButton", cancel);
        Set(editor, "resetButton", reset);
        Set(editor, "selectedLabel", selected);
        Set(editor, "statusLabel", status);
        return editor;
    }

    public static string ImproveEnvironment()
    {
        if (SceneManager.GetActiveScene().path != "Assets/Scenes/SampleScene.unity")
        {
            throw new InvalidOperationException("Open battle scene first.");
        }

        var water = GameObject.Find("Geometry/water");
        if (water == null)
        {
            foreach (var renderer in UnityEngine.Object.FindObjectsOfType<Renderer>())
            {
                if (renderer.name == "water")
                {
                    water = renderer.gameObject;
                    break;
                }
            }
        }

        if (water == null) throw new InvalidOperationException("Existing water mesh was not found.");
        var shader = Shader.Find("Beach/Cartoon Water");
        if (shader == null || ShaderUtil.ShaderHasError(shader))
        {
            throw new InvalidOperationException("Water shader has compilation errors.");
        }

        var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/BeachCartoonWater.mat");
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, "Assets/Materials/BeachCartoonWater.mat");
        }

        Undo.RecordObject(water.GetComponent<Renderer>(), "Apply gentle cartoon water");
        water.GetComponent<Renderer>().sharedMaterial = material;
        var terrain = UnityEngine.Object.FindObjectOfType<Terrain>();
        if (terrain != null)
        {
            var layers = terrain.terrainData.terrainLayers;
            for (int i = 0; i < layers.Length; i++)
            {
                string path = "Assets/Materials/BeachSand" + i + ".terrainlayer";
                var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
                if (layer == null)
                {
                    layer = UnityEngine.Object.Instantiate(layers[i]);
                    layer.name = "BeachSand" + i;
                    AssetDatabase.CreateAsset(layer, path);
                }

                layer.smoothness = 0.03f;
                layer.metallic = 0;
                layer.normalScale = 0.35f;
                layer.diffuseRemapMax = i == 1 ? new Vector4(1.06f, 1.02f, 0.9f, 1) : new Vector4(0.85f, 1.02f, 1.05f, 1);
                EditorUtility.SetDirty(layer);
                layers[i] = layer;
            }

            Undo.RecordObject(terrain.terrainData, "Warm beach layer colors only");
            terrain.terrainData.terrainLayers = layers;
            EditorUtility.SetDirty(terrain.terrainData);
        }

        foreach (var light in UnityEngine.Object.FindObjectsOfType<Light>())
        {
            if (light.type == LightType.Directional)
            {
                Undo.RecordObject(light, "Warm soft beach sun");
                light.color = new Color(1f, 0.93f, 0.79f);
                light.intensity = 1.05f;
                light.shadows = LightShadows.Soft;
            }
        }

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.79f, 0.91f);
        RenderSettings.ambientEquatorColor = new Color(0.64f, 0.78f, 0.76f);
        RenderSettings.ambientGroundColor = new Color(0.63f, 0.56f, 0.44f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.66f, 0.83f, 0.89f);
        RenderSettings.fogStartDistance = 80;
        RenderSettings.fogEndDistance = 190;
        var camera = Camera.main;
        var data = camera.GetComponent<UniversalAdditionalCameraData>();
        if (data == null)
        {
            data = Undo.AddComponent<UniversalAdditionalCameraData>(camera.gameObject);
        }

        Undo.RecordObject(data, "Depth texture for shoreline foam");
        data.requiresDepthTexture = true;
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        return "New URP water/shore foam, private sand layer copies and warm lighting. Terrain heights, trees, colliders and baked navigation untouched.";
    }

    private static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    private static void Place(RectTransform r, Vector2 anchor, Vector2 position, Vector2 size, Vector2? pivot = null)
    {
        r.anchorMin = r.anchorMax = anchor;
        r.pivot = pivot ?? new Vector2(0.5f, 0.5f);
        r.anchoredPosition = position;
        r.sizeDelta = size;
    }

    private static UnityEngine.UI.Image Image(string name, Transform parent, Color tint, bool hit, Sprite sprite = null)
    {
        var r = Rect(name, parent);
        var image = r.gameObject.AddComponent<UnityEngine.UI.Image>();
        image.color = tint;
        image.raycastTarget = hit;
        image.sprite = sprite;
        if (sprite == rounded)
        {
            image.type = UnityEngine.UI.Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 0.2f;
        }

        return image;
    }

    private static TextMeshProUGUI Label(string name, Transform parent, string text, float size, Color tint)
    {
        var r = Rect(name, parent);
        var label = r.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.text = text;
        label.fontSize = size;
        label.color = tint;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        label.enableAutoSizing = false;
        return label;
    }

    private static UnityEngine.UI.Button Button(string name, Transform parent, string text, Vector2 pos, Vector2 size, Color tint)
    {
        var image = Image(name, parent, tint, true, rounded);
        Place(image.rectTransform, new Vector2(0.5f, 0.5f), pos, size);
        var button = image.gameObject.AddComponent<UnityEngine.UI.Button>();
        button.targetGraphic = image;
        var shadow = image.gameObject.AddComponent<UnityEngine.UI.Shadow>();
        shadow.effectColor = new Color(0.1f, 0.3f, 0.4f, 0.15f);
        shadow.effectDistance = new Vector2(0, -4);
        var label = Label("Label", image.transform, text, 25, Sand);
        Stretch(label.rectTransform);
        label.rectTransform.offsetMin = new Vector2(8, 5);
        label.rectTransform.offsetMax = new Vector2(-8, -5);
        return button;
    }

    private static RectTransform Modal(string name, Transform parent, string title, out RectTransform card)
    {
        var shade = Image(name, parent, new Color(0.09f, 0.29f, 0.37f, 0.75f), true);
        Stretch(shade.rectTransform);
        var body = Image("Card", shade.transform, Sand, true, rounded);
        card = body.rectTransform;
        Place(card, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(980, 610));
        var heading = Label("Title", card, title, 42, Ink);
        Place(heading.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -65), new Vector2(850, 66));
        return shade.rectTransform;
    }

    private static UnityEngine.UI.Slider Slider(string name, Transform parent)
    {
        var r = Rect(name, parent);
        var slider = r.gameObject.AddComponent<UnityEngine.UI.Slider>();
        slider.minValue = 0.65f;
        slider.maxValue = 1.6f;
        slider.value = 1;
        var track = Image("Track", r, new Color32(206, 226, 223, 255), false, rounded);
        Stretch(track.rectTransform);
        track.rectTransform.offsetMin = new Vector2(0, 10);
        track.rectTransform.offsetMax = new Vector2(0, -10);
        var handleArea = Rect("HandleArea", r);
        Stretch(handleArea);
        handleArea.offsetMin = new Vector2(16, 0);
        handleArea.offsetMax = new Vector2(-16, 0);
        var handle = Image("Handle", handleArea, Coral, true, circle);
        handle.rectTransform.sizeDelta = new Vector2(32, -4);
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        return slider;
    }

    private static void Set(UnityEngine.Object target, string name, UnityEngine.Object value)
    {
        Undo.RecordObject(target, "Wire Beach hub");
        var so = new SerializedObject(target);
        so.FindProperty(name).objectReferenceValue = value;
        so.ApplyModifiedProperties();
    }

    private static void SetArray(UnityEngine.Object target, string name, UnityEngine.Object[] values)
    {
        var so = new SerializedObject(target);
        var p = so.FindProperty(name);
        p.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        so.ApplyModifiedProperties();
    }
}
