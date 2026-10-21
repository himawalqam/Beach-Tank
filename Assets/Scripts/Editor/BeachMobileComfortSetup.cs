using System;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// In-place phone ergonomics and cartoon coast authoring; never reads player storage.
/// </summary>
public static class BeachMobileComfortSetup
{
    private const string Art = "Assets/UI/Beach/Mobile/";
    private static readonly Color Cream = new Color32(255, 247, 221, 255);
    private static readonly Color Ink = new Color32(26, 64, 82, 255);
    private static TMP_FontAsset font;
    private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    private static T One<T>(Scene s) where T : Component => s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).Single();

    private static Sprite Sprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(Art + name + ".png");

    private static void Wire(UnityEngine.Object owner, string field, UnityEngine.Object value)
    {
        var so = new SerializedObject(owner);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Region(Transform item, float x, float y, float x1, float y1)
    {
        if (item != null)
        {
            BeachUILayout.Region((RectTransform)item, new Vector2(x, y), new Vector2(x1, y1));
        }
    }

    private static void Type(TextMeshProUGUI text, float size, bool wrap = false)
    {
        if (text == null) return;
        text.font = font;
        text.fontSharedMaterial = font.material;
        text.fontSize = size;
        text.enableAutoSizing = false;
        text.lineSpacing = 4;
        text.enableWordWrapping = wrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
    }

    private static Transform Child(Transform parent, string name)
    {
        var old = parent.Find(name);
        if (old != null) return old;
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static void Box(Transform item, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        if (item == null) return;
        var r = (RectTransform)item;
        r.anchorMin = r.anchorMax = anchor;
        r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = pos;
        r.sizeDelta = size;
    }

    private static void Skin(Transform item, string sprite)
    {
        if (item == null) return;
        var image = item.GetComponent<UnityEngine.UI.Image>();
        if (image == null) return;
        image.sprite = Sprite(sprite);
        image.type = UnityEngine.UI.Image.Type.Sliced;
        image.color = Color.white;
        image.pixelsPerUnitMultiplier = 2;
        var depth = item.GetComponent<BeachPanelDepth>();
        if (depth != null)
        {
            depth.enabled = false;
        }

        foreach (string name in new[] { "LowerRim", "RaisedRim" })
        {
            var rim = item.Find(name);
            if (rim != null)
            {
                rim.gameObject.SetActive(false);
            }
        }
    }

    [MenuItem("Tools/Beach Game/Install Mobile Comfort Revision (Edit Mode)")]
    public static void Menu() => Debug.Log(Install());

    public static string Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BeachGameSetup.FontPath);
        var hub = SceneManager.GetSceneByPath(BeachHubSetup.HubPath);
        var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        if (!hub.isLoaded || !battle.isLoaded) throw new InvalidOperationException("Load both existing scenes");
        var defaults = AssetDatabase.LoadAssetAtPath<BeachControlDefaults>(BeachHubSetup.DefaultsPath);
        defaults.sizes = new[] { 258f, 244f, 168f, 166f, 160f, 168f, 76f, 164f, 180f, 176f };
        var centers = new[] {
            new Vector2(220, 230),
            new Vector2(1455, 225),
            new Vector2(1460, 515),
            new Vector2(1245, 365),
            new Vector2(1240, 145),
            new Vector2(1045, 278),
            new Vector2(160, 410),
            new Vector2(1030, 475),
            new Vector2(1255, 590),
            new Vector2(190, 590)
        };
        for (int i = 0; i < defaults.poses.Length; i++)
        {
            defaults.poses[i].x = centers[i].x / 1600f;
            defaults.poses[i].y = centers[i].y / 900f;
            defaults.poses[i].hidden = false;
            defaults.poses[i].scale = 1;
        }

        EditorUtility.SetDirty(defaults);
        foreach (var owner in new[] { One<BeachMainMenu>(hub).gameObject, One<BeachRunUI>(battle).gameObject })
        {
            if (owner.GetComponent<BeachMobilePanelLayout>() == null)
            {
                owner.AddComponent<BeachMobilePanelLayout>();
            }

            foreach (var panel in owner.GetComponentsInChildren<BeachFullScreenModal>(true))
            {
                var so = new SerializedObject(panel);
                so.FindProperty("fullPage").boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
                var card = panel.transform.Find("Card") ?? panel.transform.Find("Body");
                if (card != null)
                {
                    Skin(card, "PaperFrame");
                    Popup(panel.transform);
                }
            }

            foreach (var button in owner.GetComponentsInChildren<UnityEngine.UI.Button>(true))
            {
                if (button.transform.GetComponentsInParent<BeachControlDrag>(true).Length > 0) continue;
                if (button.GetComponentInParent<BeachRosterStrip>(true) != null)
                {
                    Skin(button.transform, "PaperFrame");
                    foreach (var label in button.GetComponentsInChildren<TextMeshProUGUI>(true))
                    {
                        Type(label, 30, true);
                        label.color = Ink;
                    }

                    continue;
                }

                Skin(
                    button.transform,
                    button.name == "Restart" && button.transform.parent.parent.name == "ResultPanel" || button.name == "StartGame" || button.name == "Confirm" || button.name == "Save" ? "GoldButton" : "TealButton"
                );
                foreach (var label in button.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    Type(label, button.name == "CloseSettings" ? 42 : 30, true);
                    label.color = button.image.sprite == Sprite("GoldButton") ? Ink : Cream;
                }
            }

            foreach (var editor in owner.GetComponentsInChildren<BeachLayoutEditor>(true))
            {
                Settings(editor, defaults);
            }

            var shop = owner.GetComponent<BeachShopUI>();
            if (shop != null)
            {
                typeof(BeachShopUI).GetMethod("Layout", Private).Invoke(shop, null);
            }

            var panels = owner.GetComponent<BeachMobilePanelLayout>();
            panels.enabled = false;
            panels.enabled = true;
            typeof(BeachMobilePanelLayout).GetMethod("LateUpdate", Private).Invoke(panels, null);
            foreach (var modal in owner.GetComponentsInChildren<BeachFullScreenModal>(true))
            {
                modal.Refresh();
            }
        }

        StyleHud(One<BeachRunUI>(battle));
        var layout = One<BeachRunUI>(battle).transform.Find("SafeArea/GameplayHUD").GetComponent<BeachControlLayout>();
        var previous = typeof(BeachControlLayout).GetField("profile", Private).GetValue(layout);
        try
        {
            layout.ApplyProfile(new BeachProfile());
        }
        finally
        {
            typeof(BeachControlLayout).GetField("profile", Private).SetValue(layout, previous);
        }

        CartoonCoast();
        BeachAndroidBuild.ConfigureAPK();
        foreach (var scene in new[] { hub, battle })
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        AssetDatabase.SaveAssets();
        return "Cartoon sand, larger thumb arcs, held feedback, optional control visibility, taller panels and both landscape directions authored without Play Mode";
    }

    public static void CartoonCoast()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        foreach (int index in new[] { 0, 1 })
        {
            string path = "Assets/Gameplay/Overhaul/CartoonSand" + index + ".png";
            var tex = new Texture2D(256, 256, TextureFormat.RGB24, false);
            Color baseColor = index == 0 ? new Color(0.96f, 0.80f, 0.50f) : new Color(0.94f, 0.77f, 0.48f);
            for (int y = 0; y < 256; y++)
            {
                for (int x = 0; x < 256; x++)
                {
                    // Quiet painted colour variation, no realistic wave or grit photograph.
                    float soft = (Mathf.PerlinNoise(x * 0.035f, y * 0.035f) - 0.5f) * 0.035f;
                    float grain = (Mathf.PerlinNoise(x * 0.6f, y * 0.6f) - 0.5f) * 0.012f;
                    tex.SetPixel(x, y, baseColor + new Color(soft + grain, soft + grain, soft + grain, 0));
                }
            }

            tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.maxTextureSize = 256;
            importer.SaveAndReimport();
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(BeachOverhaulSetup.Art + (index == 0 ? "CoastalDrySand" : "CoastalWetSand") + ".terrainlayer");
            layer.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            layer.normalMapTexture = null;
            layer.maskMapTexture = null;
            layer.normalScale = 0;
            layer.metallic = 0;
            layer.smoothness = 0;
            layer.diffuseRemapMin = Vector4.zero;
            layer.diffuseRemapMax = new Vector4(1, 1, 1, 0);
            layer.tileSize = new Vector2(22, 22);
            EditorUtility.SetDirty(layer);
        }

        var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/BeachCartoonSand.mat");
        if (material == null)
        {
            material = new Material(Shader.Find("Beach/Cartoon Sand"));
            AssetDatabase.CreateAsset(material, "Assets/Materials/BeachCartoonSand.mat");
        }

        material.shader = Shader.Find("Beach/Cartoon Sand");
        material.enableInstancing = true;
        EditorUtility.SetDirty(material);
        var scene = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        foreach (var terrain in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Terrain>(true)))
        {
            terrain.materialTemplate = material;
            terrain.basemapDistance = 1000;
            terrain.Flush();
            EditorUtility.SetDirty(terrain);
        }
    }

    public static void StyleHud(BeachRunUI view)
    {
        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BeachGameSetup.FontPath);
        var hud = view.transform.Find("SafeArea/GameplayHUD");
        foreach (var name in new[] { "HealthPanel", "CombatHUD", "AdventureHUD/ProgressPanel", "WaveBackdrop" })
        {
            Skin(hud.Find(name), "OceanFrame");
        }

        foreach (string name in new[] { "Wave", "Encounter" })
        {
            var t = hud.Find(name).GetComponent<TextMeshProUGUI>();
            Type(t, name == "Wave" ? 28 : 30);
            t.alignment = TextAlignmentOptions.Left;
            t.color = Cream;
        }

        var health = hud.Find("HealthPanel");
        Region(health.Find("HealthIcon"), 0.07f, 0.60f, 0.21f, 0.89f);
        Region(health.Find("HealthTitle"), 0.25f, 0.58f, 0.91f, 0.9f);
        Type(health.Find("HealthTitle").GetComponent<TextMeshProUGUI>(), 23);
        Region(health.Find("HealthTMP"), 0.06f, 0.27f, 0.94f, 0.59f);
        var value = health.Find("HealthTMP").GetComponent<TextMeshProUGUI>();
        Type(value, 30);
        value.alignment = TextAlignmentOptions.Center;
        foreach (string name in new[] { "HealthTrack", "HealthTrail", "HealthFill" })
        {
            Region(health.Find(name), 0.07f, 0.12f, 0.93f, 0.24f);
        }

        Region(health.Find("RecoveryStatus"), 0.04f, 0.9f, 0.96f, 1.18f);
        Type(health.Find("RecoveryStatus").GetComponent<TextMeshProUGUI>(), 18);
        var weapon = hud.Find("CombatHUD");
        Region(weapon.Find("WeaponSpinner"), 0.05f, 0.36f, 0.24f, 0.86f);
        Region(weapon.Find("ReloadRadial"), 0.035f, 0.34f, 0.255f, 0.88f);
        Region(weapon.Find("WeaponTitle"), 0.28f, 0.69f, 0.95f, 0.96f);
        Type(weapon.Find("WeaponTitle").GetComponent<TextMeshProUGUI>(), 22);
        Region(weapon.Find("AmmoValue"), 0.27f, 0.32f, 0.95f, 0.70f);
        Type(weapon.Find("AmmoValue").GetComponent<TextMeshProUGUI>(), 34);
        Region(weapon.Find("ReserveValue"), 0.08f, 0.06f, 0.95f, 0.30f);
        Type(weapon.Find("ReserveValue").GetComponent<TextMeshProUGUI>(), 21);
        weapon.Find("FireMode").gameObject.SetActive(false);
        foreach (var text in health.GetComponentsInChildren<TextMeshProUGUI>(true).Concat(weapon.GetComponentsInChildren<TextMeshProUGUI>(true)))
        {
            text.color = Cream;
        }

        Region(health.Find("RecoveryStatus"), 0.27f, 0.62f, 0.95f, 0.90f);
        health.Find("HealthTitle").gameObject.SetActive(false);
        Type(hud.Find("AdventureHUD/ProgressPanel/Progression").GetComponent<TextMeshProUGUI>(), 21);
        foreach (string name in new[] { "Dash", "Nova", "Pause" })
        {
            var image = hud.Find(name).GetComponent<UnityEngine.UI.Image>();
            image.sprite = Sprite("SkillShell");
            image.type = UnityEngine.UI.Image.Type.Simple;
            image.color = Color.white;
        }

        var stick = hud.Find("MoveArea/JoystickBase").GetComponent<UnityEngine.UI.Image>();
        stick.sprite = Sprite("SkillShell");
        stick.color = new Color(1, 1, 1, 0.58f);
        stick.type = UnityEngine.UI.Image.Type.Simple;
        var knob = stick.transform.Find("JoystickKnob") as RectTransform;
        knob.sizeDelta = new Vector2(110, 110);
        foreach (var control in hud.GetComponentsInChildren<BeachTouchControl>(true))
        {
            if (control.Action == BeachTouchAction.Move || control.Action == BeachTouchAction.Look || control.Action == BeachTouchAction.Run)
            {
                continue;
            }

            var root = control.transform;
            var image = root.GetComponent<UnityEngine.UI.Image>();
            var face = Child(root, "PressFace");
            Region(face, 0, 0, 1, 1);
            var faceImage = face.GetComponent<UnityEngine.UI.Image>() ?? face.gameObject.AddComponent<UnityEngine.UI.Image>();
            faceImage.sprite = image.sprite;
            faceImage.color = Color.white;
            faceImage.raycastTarget = false;
            faceImage.type = UnityEngine.UI.Image.Type.Simple;
            foreach (Transform child in root.Cast<Transform>().ToArray())
            {
                if (child != face && child.name != "PressedHalo")
                {
                    child.SetParent(face, false);
                }
            }

            var halo = Child(root, "PressedHalo");
            Region(halo, -0.045f, -0.045f, 1.045f, 1.045f);
            var glow = halo.GetComponent<UnityEngine.UI.Image>() ?? halo.gameObject.AddComponent<UnityEngine.UI.Image>();
            glow.sprite = Sprite("CooldownRing");
            glow.color = new Color(1, 0.75f, 0.25f, 0.85f);
            glow.raycastTarget = false;
            halo.SetAsFirstSibling();
            halo.gameObject.SetActive(false);
            Wire(control, "pressFace", face);
            Wire(control, "pressedHalo", halo.gameObject);
            image.color = Color.clear;
            image.raycastTarget = true;
            var motion = root.GetComponent<BeachButtonMotion>();
            if (motion != null)
            {
                UnityEngine.Object.DestroyImmediate(motion);
            }

            foreach (var label in face.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                Type(label, control.Action == BeachTouchAction.Fire ? 32 : 27);
                Region(label.transform, 0.06f, 0.11f, 0.94f, 0.36f);
            }

            var icon = face.Find("Icon");
            if (icon != null)
            {
                Region(icon, 0.25f, 0.38f, 0.75f, 0.88f);
            }
        }

        var h = view.GetComponent<BeachHUDLayout>();
        h.enabled = false;
        h.enabled = true;
        typeof(BeachHUDLayout).GetMethod("LateUpdate", Private).Invoke(h, null);
    }

    private static void Settings(BeachLayoutEditor editor, BeachControlDefaults defaults)
    {
        var panel = editor.transform;
        var toolbar = panel.Find("Toolbar");
        Skin(toolbar, "OceanFrame");
        Region(toolbar.Find("Selected"), 0.04f, 0.73f, 0.96f, 0.98f);
        Type(toolbar.Find("Selected").GetComponent<TextMeshProUGUI>(), 27);
        toolbar.Find("Selected").GetComponent<TextMeshProUGUI>().color = Cream;
        Region(toolbar.Find("Size"), 0.47f, 0.45f, 0.95f, 0.68f);
        var visible = toolbar.Find("VisibleControl");
        if (visible == null)
        {
            visible = UnityEngine.Object.Instantiate(panel.Find("Sensitivity/InvertY").gameObject, toolbar).transform;
            visible.name = "VisibleControl";
        }

        Region(visible, 0.02f, 0.43f, 0.43f, 0.7f);
        visible.GetComponent<UnityEngine.UI.Toggle>().onValueChanged = new UnityEngine.UI.Toggle.ToggleEvent();
        visible.GetComponentInChildren<TextMeshProUGUI>().text = "显示按键";
        Type(visible.GetComponentInChildren<TextMeshProUGUI>(), 26);
        visible.GetComponentInChildren<TextMeshProUGUI>().color = Cream;
        Wire(editor, "visibleToggle", visible.GetComponent<UnityEngine.UI.Toggle>());
        Region(toolbar.Find("Status"), 0.04f, -0.27f, 0.82f, -0.035f);
        Type(toolbar.Find("Status").GetComponent<TextMeshProUGUI>(), 24, true);
        var area = panel.Find("PreviewArea") as RectTransform;
        for (int i = 0; i < defaults.poses.Length; i++)
        {
            var item = area.Find(defaults.poses[i].id) as RectTransform;
            if (item == null) continue;
            if (item.GetComponent<CanvasGroup>() == null)
            {
                item.gameObject.AddComponent<CanvasGroup>();
            }

            BeachControlGeometry.Apply(item, area, BeachControlGeometry.DefaultPose(defaults.poses[i], area), defaults.sizes[i]);
            if (item.name == "Run")
            {
                item.gameObject.SetActive(false);
            }
        }

        Box(panel.Find("LayoutTab"), new Vector2(0.5f, 1), new Vector2(-170, -42), new Vector2(310, 72));
        Box(panel.Find("PreferencesTab"), new Vector2(0.5f, 1), new Vector2(170, -42), new Vector2(310, 72));
        Box(panel.Find("CloseSettings"), Vector2.one, new Vector2(-65, -65), new Vector2(100, 100));
        var prefs = panel.Find("Sensitivity");
        Region(prefs, 0.18f, 0.23f, 0.82f, 0.87f);
        Skin(prefs, "OceanFrame");
        Region(prefs.Find("Summary"), 0.04f, 0.89f, 0.96f, 0.99f);
        string[] settingsFields = { "mouseSlider", "touchSlider", "aimSlider", "musicSlider", "effectsSlider" };
        for (int i = 0; i < settingsFields.Length; i++)
        {
            float y = 0.755f - i * 0.14f;
            Region(prefs.Find(settingsFields[i] + "Title"), 0.04f, y, 0.30f, y + 0.12f);
            Region(prefs.Find(settingsFields[i]), 0.35f, y, 0.94f, y + 0.12f);
        }

        Region(prefs.Find("InvertY"), 0.035f, 0.025f, 0.485f, 0.165f);
        Region(prefs.Find("DualFire"), 0.515f, 0.025f, 0.965f, 0.165f);
        foreach (var slider in editor.GetComponentsInChildren<UnityEngine.UI.Slider>(true))
        {
            var background = slider.transform.Find("Track") ?? slider.transform.Find("Background");
            if (background != null)
            {
                Skin(background, "OceanFrame");
                Region(background, 0, 0.37f, 1, 0.63f);
            }

            if (slider.fillRect != null)
            {
                Skin(slider.fillRect, "GoldButton");
            }

            if (slider.handleRect != null)
            {
                var handle = slider.handleRect;
                handle.anchorMin = new Vector2(handle.anchorMin.x, 0.5f);
                handle.anchorMax = new Vector2(handle.anchorMax.x, 0.5f);
                handle.sizeDelta = new Vector2(80, 80);
                var image = handle.GetComponent<UnityEngine.UI.Image>();
                image.enabled = true;
                image.sprite = Sprite("SkillShell");
                image.type = UnityEngine.UI.Image.Type.Simple;
                image.color = new Color(1, 0.80f, 0.42f);
                image.preserveAspect = true;
                slider.targetGraphic = image;
                var oldVisual = handle.Find("KnobVisual");
                if (oldVisual != null)
                {
                    oldVisual.gameObject.SetActive(false);
                }
            }
        }

        foreach (var toggle in editor.GetComponentsInChildren<UnityEngine.UI.Toggle>(true))
        {
            var mark = toggle.graphic as UnityEngine.UI.Image;
            if (mark == null || mark.transform == toggle.transform) continue;
            var checkbox = Child(toggle.transform, "CheckBox");
            Box(checkbox, new Vector2(0, 0.5f), new Vector2(36, 0), new Vector2(50, 50));
            var boxImage = checkbox.GetComponent<UnityEngine.UI.Image>() ?? checkbox.gameObject.AddComponent<UnityEngine.UI.Image>();
            boxImage.raycastTarget = false;
            Skin(checkbox, "OceanFrame");
            mark.transform.SetParent(checkbox, false);
            Region(mark.transform, 0.15f, 0.15f, 0.85f, 0.85f);
            mark.sprite = AssetDatabase.GetBuiltinExtraResource<UnityEngine.Sprite>("UI/Skin/Checkmark.psd");
            mark.color = Cream;
            mark.preserveAspect = true;
            mark.raycastTarget = false;
            Region(toggle.GetComponentInChildren<TextMeshProUGUI>().transform, 0.22f, 0.08f, 0.96f, 0.92f);
        }

        typeof(BeachLayoutEditor).GetMethod("ShowPreferences").Invoke(editor, new object[] { false });
        var modal = panel.GetComponent<BeachFullScreenModal>();
        var so = new SerializedObject(modal);
        so.FindProperty("safeRegions").arraySize = 0;
        so.ApplyModifiedPropertiesWithoutUndo();
        modal.Configure((RectTransform)panel.parent, null, false);
    }

    private static void Popup(Transform panel)
    {
        var card = panel.Find("Card") ?? panel.Find("Body");
        if (card == null) return;
        var art = card.Find("IllustratedFrame");
        if (art != null)
        {
            art.gameObject.SetActive(false);
        }

        var sun = card.Find("Sun");
        if (sun != null)
        {
            sun.gameObject.SetActive(false);
        }

        var header = Child(card, "MobileHeader");
        Region(header, 0.025f, 0.81f, 0.975f, 0.975f);
        var headerImage = header.GetComponent<UnityEngine.UI.Image>() ?? header.gameObject.AddComponent<UnityEngine.UI.Image>();
        headerImage.raycastTarget = false;
        Skin(header, "OceanFrame");
        header.SetAsFirstSibling();
        foreach (string name in new[] { "Title", "Heading" })
        {
            Region(card.Find(name), 0.06f, 0.83f, 0.94f, 0.96f);
            if (card.Find(name) != null)
            {
                Type(card.Find(name).GetComponent<TextMeshProUGUI>(), 44);
                card.Find(name).GetComponent<TextMeshProUGUI>().color = Cream;
            }
        }

        if (panel.name == "ResultPanel")
        {
            card.Find("Subtitle").gameObject.SetActive(false);
            Region(card.Find("ResultDetail"), 0.09f, 0.43f, 0.91f, 0.78f);
            Type(card.Find("ResultDetail").GetComponent<TextMeshProUGUI>(), 32, true);
            Region(card.Find("Restart"), 0.25f, 0.225f, 0.75f, 0.415f);
            Region(card.Find("Menu"), 0.10f, 0.065f, 0.46f, 0.195f);
            Region(card.Find("WeaponUpgrade"), 0.50f, 0.065f, 0.90f, 0.195f);
        }

        if (panel.name == "PausePanel")
        {
            Region(card.Find("Subtitle"), 0.08f, 0.70f, 0.92f, 0.80f);
            Type(card.Find("Subtitle").GetComponent<TextMeshProUGUI>(), 28, true);
            Region(card.Find("Resume"), 0.20f, 0.51f, 0.80f, 0.67f);
            Region(card.Find("Controls"), 0.14f, 0.33f, 0.86f, 0.49f);
            Region(card.Find("Restart"), 0.08f, 0.13f, 0.48f, 0.29f);
            Region(card.Find("Menu"), 0.52f, 0.13f, 0.92f, 0.29f);
        }

        if (panel.name == "UpgradePanel" || panel.name == "SupplyPanel")
        {
            Region(card.Find("Subtitle"), 0.07f, 0.67f, 0.93f, 0.80f);
            Type(card.Find("Subtitle").GetComponent<TextMeshProUGUI>(), 28, true);
            for (int i = 0; i < 3; i++)
            {
                var item = card.Find(panel.name == "UpgradePanel" ? "Choice" + (i + 1) : "Supply" + i);
                Region(item, 0.055f + i * 0.30f, 0.24f, 0.335f + i * 0.30f, 0.63f);
            }

            Region(card.Find("Skip"), 0.30f, 0.055f, 0.70f, 0.19f);
        }

        if (panel.name == "RevivePanel")
        {
            Region(card.Find("Countdown"), 0.08f, 0.60f, 0.92f, 0.80f);
            Type(card.Find("Countdown").GetComponent<TextMeshProUGUI>(), 64);
            Region(card.Find("Subtitle"), 0.08f, 0.33f, 0.92f, 0.58f);
            Type(card.Find("Subtitle").GetComponent<TextMeshProUGUI>(), 30, true);
            Region(card.Find("Resume"), 0.07f, 0.08f, 0.64f, 0.26f);
            Region(card.Find("Restart"), 0.68f, 0.08f, 0.93f, 0.26f);
        }

        if (panel.name == "StartPanel")
        {
            Region(card.Find("Subtitle"), 0.08f, 0.68f, 0.92f, 0.81f);
            Region(card.Find("Detail"), 0.08f, 0.40f, 0.92f, 0.66f);
            Region(card.Find("StartGame"), 0.10f, 0.23f, 0.90f, 0.38f);
            Region(card.Find("WeaponUpgrade"), 0.10f, 0.055f, 0.90f, 0.19f);
        }

        if (panel.name == "AdPlaceholderPanel")
        {
            Region(card.Find("Detail"), 0.08f, 0.48f, 0.92f, 0.79f);
            Region(card.Find("Subtitle"), 0.08f, 0.48f, 0.92f, 0.79f);
            Region(card.Find("AdMark"), 0.4f, 0.34f, 0.6f, 0.46f);
            Region(card.Find("Close"), 0.25f, 0.15f, 0.75f, 0.29f);
            Region(card.Find("Skip"), 0.25f, 0.15f, 0.75f, 0.29f);
            Region(card.Find("SimulateCompleted"), 0.18f, 0.30f, 0.82f, 0.44f);
            Region(card.Find("GamePrivacy"), 0.05f, 0.03f, 0.48f, 0.13f);
            Region(card.Find("AdPrivacy"), 0.52f, 0.03f, 0.95f, 0.13f);
        }

        if (panel.name == "ExitPanel")
        {
            Region(card.Find("Detail"), 0.08f, 0.39f, 0.92f, 0.78f);
            Region(card.Find("Confirm"), 0.08f, 0.11f, 0.48f, 0.31f);
            Region(card.Find("Cancel"), 0.52f, 0.11f, 0.92f, 0.31f);
        }

        if (panel.name == "ResumePanel")
        {
            Region(card.Find("Detail"), 0.08f, 0.52f, 0.92f, 0.79f);
            Region(card.Find("Continue"), 0.08f, 0.31f, 0.92f, 0.47f);
            Region(card.Find("Restart"), 0.08f, 0.10f, 0.48f, 0.26f);
            Region(card.Find("Cancel"), 0.52f, 0.10f, 0.92f, 0.26f);
        }

        if (panel.name == "CharacterPanel")
        {
            Region(card.Find("Unlock"), 0.06f, 0.04f, 0.49f, 0.19f);
            Region(card.Find("Close"), 0.53f, 0.04f, 0.94f, 0.19f);
            Region(card.Find("Detail"), 0.08f, 0.21f, 0.92f, 0.33f);
            Region(card.Find("Roster"), 0.04f, 0.355f, 0.96f, 0.72f);
            Region(card.Find("ModelCredits"), 0.06f, 0.725f, 0.94f, 0.805f);
            var credits = card.Find("ModelCredits");
            if (credits != null)
            {
                Type(credits.GetComponent<TextMeshProUGUI>(), 15, true);
                credits.GetComponent<TextMeshProUGUI>().color = Ink;
            }
        }

        if (panel.name == "ChapterPanel")
        {
            Region(card.Find("Confirm"), 0.34f, 0.065f, 0.66f, 0.20f);
            Region(card.Find("Previous"), 0.05f, 0.065f, 0.28f, 0.20f);
            Region(card.Find("Next"), 0.72f, 0.065f, 0.95f, 0.20f);
            Region(card.Find("Note"), 0.06f, 0.012f, 0.94f, 0.055f);
            Region(card.Find("Close"), 0.79f, 0.825f, 0.945f, 0.965f);
        }
    }
}
