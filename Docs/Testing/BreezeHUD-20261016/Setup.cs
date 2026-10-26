using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class BreezeSetup
{
    private static readonly Color Cream = new Color32(248, 244, 231, 255);
    private static readonly Color Mint = new Color32(128, 217, 223, 255);
    private static readonly Color Gold = new Color32(255, 206, 118, 255);
    private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        foreach (var kind in new[] { "Panel", "Option", "Primary", "Circle", "Fire", "Joystick", "Knob", "Track" })
        {
            Sprites[kind] = MakeSprite(kind);
        }

        var scene = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        if (!scene.isLoaded)
        {
            scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
        }

        var ui = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachRunUI>(true)).Single();
        var fields = new SerializedObject(ui);
        var hud = ((GameObject)fields.FindProperty("gameplayHud").objectReferenceValue).transform;
        var skin = ui.GetComponent<BeachBreezeSkin>();
        if (skin == null)
        {
            skin = ui.gameObject.AddComponent<BeachBreezeSkin>();
        }

        var style = new SerializedObject(skin);
        foreach (string name in new[] { "panel", "primary", "option", "circle" })
        {
            style.FindProperty(name).objectReferenceValue = Sprites[char.ToUpperInvariant(name[0]) + name.Substring(1)];
        }

        style.ApplyModifiedPropertiesWithoutUndo();
        foreach (var label in ui.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            label.color = Cream;
            label.enableAutoSizing = true;
            label.fontSizeMin = 18;
            label.fontSizeMax = Mathf.Min(34, Mathf.Max(22, label.fontSize));
            label.margin = new Vector4(6, 0, 6, 0);
        }

        foreach (var depth in ui.GetComponentsInChildren<BeachPanelDepth>(true))
        {
            depth.enabled = false;
        }

        foreach (var shadow in ui.GetComponentsInChildren<Shadow>(true))
        {
            shadow.enabled = false;
        }

        foreach (var node in ui.GetComponentsInChildren<Transform>(true))
        {
            if (node.name == "MobileHeader" || node.name == "IllustratedFrame" || node.name == "Sun" || node.name == "LowerRim" || node.name == "RaisedRim" || node.name == "IdentityAccent")
            {
                node.gameObject.SetActive(false);
            }
        }

        skin.ApplyRuntimeButtons();
        foreach (Transform panel in ui.transform.Find("SafeArea"))
        {
            if (!panel.name.EndsWith("Panel")) continue;
            var shade = panel.GetComponent<Image>();
            if (shade != null)
            {
                shade.sprite = null;
                shade.color = new Color(0.02f, 0.08f, 0.12f, 0.70f);
            }

            var card = panel.Find("Card");
            if (card != null)
            {
                Paint(card, "Panel");
                var title = card.Find("Title");
                if (title != null)
                {
                    Region(title, 0.07f, 0.82f, 0.93f, 0.96f);
                    Text(title, 34, 24, TextAlignmentOptions.Left);
                }
            }
        }

        foreach (string name in new[] { "WaveBackdrop", "HealthPanel", "CombatHUD", "InteractionBackdrop", "BossHUD", "EscortHUD" })
        {
            Paint(hud.Find(name), "Panel");
        }

        Paint(ui.transform.Find("SafeArea/WalletBackdrop"), "Panel");
        Text(ui.transform.Find("SafeArea/Wallet"), 22, 16, TextAlignmentOptions.Center);
        Text(hud.Find("Wave"), 28, 16, TextAlignmentOptions.Left);
        Text(hud.Find("Encounter"), 24, 18, TextAlignmentOptions.Left);
        Paint(hud.Find("ObjectiveGuide/Pointer"), "Panel");
        Text(hud.Find("SupplyHint"), 22, 18, TextAlignmentOptions.Center);
        Text(hud.Find("AdventureHUD/Feedback"), 24, 18, TextAlignmentOptions.Center);
        var layout = ui.GetComponent<BeachHUDLayout>();
        var layoutFields = new SerializedObject(layout);
        layoutFields.FindProperty("pausePosition").vector2Value = new Vector2(-55, -55);
        layoutFields.ApplyModifiedPropertiesWithoutUndo();
        var pause = hud.Find("Pause");
        Paint(pause, "Circle");
        var pauseLabel = pause.Find("Label");
        if (pauseLabel != null)
        {
            pauseLabel.gameObject.SetActive(false);
        }

        Region(pause.Find("ActionIcon"), 0.29f, 0.25f, 0.71f, 0.75f);
        var health = hud.Find("HealthPanel");
        Region(health.Find("HealthTMP"), 0.18f, 0.33f, 0.74f, 0.91f);
        Text(health.Find("HealthTMP"), 30, 20, TextAlignmentOptions.Left);
        health.Find("HealthTMP").GetComponent<TextMeshProUGUI>().enableWordWrapping = false;
        Region(health.Find("HealthIcon"), 0.06f, 0.52f, 0.15f, 0.83f);
        var medical = health.Find("HealthIcon/MedicalMark");
        if (medical != null)
        {
            medical.gameObject.SetActive(false);
        }

        foreach (string bar in new[] { "HealthTrack", "HealthTrail", "HealthFill" })
        {
            Region(health.Find(bar), 0.07f, 0.16f, 0.93f, 0.25f);
        }

        var recovery = health.Find("RecoveryStatus");
        if (recovery != null)
        {
            Region(recovery, 0, 1.03f, 1.4f, 1.32f);
            Text(recovery, 16, 14, TextAlignmentOptions.Left);
            recovery.gameObject.SetActive(true);
        }

        var combat = hud.Find("CombatHUD");
        var weaponIcon = combat.Find("WeaponSpinner");
        if (weaponIcon != null)
        {
            weaponIcon.gameObject.SetActive(false);
        }

        Region(combat.Find("WeaponTitle"), 0.06f, 0.65f, 0.65f, 0.94f);
        Text(combat.Find("WeaponTitle"), 18, 16, TextAlignmentOptions.Left);
        var mode = combat.Find("FireMode");
        mode.gameObject.SetActive(true);
        Region(mode, 0.66f, 0.65f, 0.95f, 0.94f);
        Text(mode, 16, 14, TextAlignmentOptions.Right);
        Region(combat.Find("AmmoValue"), 0.06f, 0.08f, 0.57f, 0.67f);
        Text(combat.Find("AmmoValue"), 32, 24, TextAlignmentOptions.Left);
        Region(combat.Find("ReserveValue"), 0.57f, 0.14f, 0.95f, 0.53f);
        Text(combat.Find("ReserveValue"), 18, 15, TextAlignmentOptions.Right);
        var progress = hud.Find("AdventureHUD/ProgressPanel");
        var progressImage = progress.GetComponent<Image>();
        if (progressImage != null)
        {
            progressImage.color = Color.clear;
        }

        var xp = hud.Find("AdventureHUD/XPTrack");
        Paint(xp, "Track");
        if (xp.Find("Fill") != null)
        {
            xp.Find("Fill").GetComponent<Image>().color = Mint;
        }

        foreach (var label in progress.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            label.fontSize = 20;
            label.fontSizeMax = 20;
            label.fontSizeMin = 18;
            label.color = Cream;
        }

        foreach (string bar in new[] { "BossHUD", "EscortHUD" })
        {
            var node = hud.Find(bar);
            var title = node.Find("Title");
            title.gameObject.SetActive(true);
            Region(title, 0.04f, 0.49f, 0.96f, 0.94f);
            Text(title, 23, 18, TextAlignmentOptions.Center);
            Region(node.Find("Track"), 0.04f, 0.16f, 0.96f, 0.29f);
        }

        var defaults = AssetDatabase.LoadAssetAtPath<BeachControlDefaults>(BeachEditorAssets.DefaultsPath);
        var positions = new Dictionary<string, Vector2> {
            {
                "JoystickBase",
                new Vector2(160, 240)
            },
            {
                "Fire",
                new Vector2(1420, 174)
            },
            {
                "Aim",
                new Vector2(1497, 410)
            },
            {
                "Jump",
                new Vector2(1335, 322)
            },
            {
                "Reload",
                new Vector2(1235, 86)
            },
            {
                "Dash",
                new Vector2(1193, 220)
            },
            {
                "Nova",
                new Vector2(1339, 478)
            },
            {
                "FireLeft",
                new Vector2(334, 396)
            }
        };
        for (int i = 0; i < defaults.poses.Length; i++)
        {
            string id = defaults.poses[i].id;
            if (!positions.ContainsKey(id)) continue;
            var p = positions[id];
            defaults.poses[i].x = p.x / 1600;
            defaults.poses[i].y = p.y / 900;
            defaults.poses[i].scale = 1;
            float size = id == "JoystickBase" ? 225 : id == "Fire" ? 185 : id == "Reload" ? 95 : id == "FireLeft" ? 86 : 108;
            defaults.sizes[i] = size;
            defaults.dimensions[i] = Vector2.one * size;
            defaults.scales[i] = Vector3.one;
        }

        EditorUtility.SetDirty(defaults);
        AssetDatabase.SaveAssetIfDirty(defaults);
        var controls = hud.GetComponent<BeachControlLayout>();
        controls.ApplyProfile(new BeachProfile());
        foreach (string id in positions.Keys)
        {
            Transform node = hud.Find(id);
            if (id == "JoystickBase")
            {
                node = hud.Find("MoveArea/JoystickBase");
            }

            StyleAction(node, id);
        }

        var reload = combat.Find("ReloadRadial");
        if (reload != null)
        {
            reload.SetParent(hud.Find("Reload/PressFace") ?? hud.Find("Reload"), false);
            Region(reload, 0.02f, 0.02f, 0.98f, 0.98f);
            reload.GetComponent<Image>().raycastTarget = false;
        }

        foreach (var image in hud.Find("AbilityEnergy").GetComponentsInChildren<Image>(true))
        {
            if (image.name == "DashEnergy" || image.name == "SkillEnergy")
            {
                Paint(image.transform, "Panel");
            }
        }

        hud.Find("AbilityEnergy").GetComponent<BeachAbilityHUD>().Layout();
        var collect = hud.Find("CollectSupply");
        Text(collect.Find("Label"), 28, 22, TextAlignmentOptions.Center);
        var install = hud.Find("InstallationProgress");
        var percent = (RectTransform)install.Find("Percent");
        percent.anchoredPosition = new Vector2(0, 26);
        percent.sizeDelta = new Vector2(90, 30);
        Text(percent, 26, 22, TextAlignmentOptions.Center);
        var caption = (RectTransform)install.Find("Caption");
        caption.anchoredPosition = new Vector2(0, -8);
        caption.sizeDelta = new Vector2(120, 24);
        Text(caption, 18, 16, TextAlignmentOptions.Center);
        var pauseCard = ui.transform.Find("SafeArea/PausePanel/Card");
        Region(pauseCard.Find("Resume"), 0.08f, 0.39f, 0.48f, 0.57f);
        Region(pauseCard.Find("Controls"), 0.52f, 0.39f, 0.92f, 0.57f);
        Region(pauseCard.Find("Restart"), 0.08f, 0.13f, 0.48f, 0.31f);
        Region(pauseCard.Find("Menu"), 0.52f, 0.13f, 0.92f, 0.31f);
        Region(pauseCard.Find("Subtitle"), 0.08f, 0.63f, 0.92f, 0.76f);
        Region(ui.transform.Find("SafeArea/UpgradePanel/Card/Skip"), 0.14f, 0.055f, 0.86f, 0.19f);
        foreach (var settings in ui.GetComponentsInChildren<BeachLayoutEditor>(true))
        {
            StylePreviews(settings, defaults);
        }

        layout.Refresh();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Battle save failed");
        var main = SceneManager.GetSceneByPath("Assets/Scenes/BeachMainMenu.unity");
        if (main.isLoaded)
        {
            foreach (var settings in main.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachLayoutEditor>(true)))
            {
                StylePreviews(settings, defaults);
            }

            EditorSceneManager.MarkSceneDirty(main);
            if (!EditorSceneManager.SaveScene(main)) throw new InvalidOperationException("Preview save failed");
        }

        return "Breeze HUD, centered thin mission banner, all battle modals and both control previews saved; 8 action poses updated; profile has no custom overrides.";
    }

    private static void StylePreviews(BeachLayoutEditor editor, BeachControlDefaults defaults)
    {
        var so = new SerializedObject(editor);
        var area = (RectTransform)so.FindProperty("previewArea").objectReferenceValue;
        var array = so.FindProperty("previews");
        for (int i = 0; i < array.arraySize; i++)
        {
            var rect = (RectTransform)array.GetArrayElementAtIndex(i).objectReferenceValue;
            if (rect == null) continue;
            StyleAction(rect, defaults.poses[i].id);
            BeachControlGeometry.Apply(
                rect,
                area,
                BeachControlGeometry.DefaultPose(defaults.poses[i], area),
                defaults.SizeAt(i),
                defaults.ScaleAt(i)
            );
        }
    }

    private static void StyleAction(Transform node, string id)
    {
        if (node == null) return;
        node.localScale = Vector3.one;
        var motion = node.GetComponent<BeachButtonMotion>();
        if (motion != null)
        {
            motion.SetBaseScale(Vector3.one);
        }

        if (id == "JoystickBase")
        {
            Paint(node, "Joystick");
            var knob = node.Find("JoystickKnob");
            Paint(knob, "Knob");
            if (knob != null)
            {
                var r = (RectTransform)knob;
                r.sizeDelta = Vector2.one * 95;
            }

            return;
        }

        var face = node.Find("PressFace");
        Paint(face != null ? face : node, id == "Fire" ? "Fire" : "Circle");
        if (face != null)
        {
            var root = node.GetComponent<Image>();
            if (root != null)
            {
                root.color = new Color(1, 1, 1, 0.001f);
            }

            var selectable = node.GetComponent<Selectable>();
            if (selectable != null)
            {
                selectable.targetGraphic = face.GetComponent<Image>();
            }
        }

        foreach (var icon in node.GetComponentsInChildren<Image>(true))
        {
            if (icon.name == "ActionIcon")
            {
                icon.color = Cream;
                icon.preserveAspect = true;
                Region(icon.transform, 0.30f, 0.40f, 0.70f, 0.79f);
            }
        }

        foreach (var label in node.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (label.name == "Label")
            {
                Region(label.transform, 0.07f, 0.12f, 0.93f, 0.38f);
                label.color = Cream;
                label.fontSize = id == "Fire" ? 28 : 22;
                label.enableAutoSizing = true;
                label.fontSizeMin = 16;
                label.fontSizeMax = label.fontSize;
                label.enableWordWrapping = false;
                label.alignment = TextAlignmentOptions.Center;
                label.margin = Vector4.zero;
            }
        }
    }

    private static void Paint(Transform node, string sprite)
    {
        if (node == null) return;
        var image = node.GetComponent<Image>();
        if (image == null) return;
        image.sprite = Sprites[sprite];
        image.color = Color.white;
        image.type = sprite == "Panel" || sprite == "Option" || sprite == "Primary" ? Image.Type.Sliced : Image.Type.Simple;
        image.pixelsPerUnitMultiplier = 1f;
    }

    private static void Text(Transform node, float maximum, float minimum, TextAlignmentOptions alignment)
    {
        if (node == null) return;
        var label = node.GetComponent<TextMeshProUGUI>();
        if (label == null) return;
        label.color = Cream;
        label.fontSize = maximum;
        label.enableAutoSizing = true;
        label.fontSizeMax = maximum;
        label.fontSizeMin = minimum;
        label.alignment = alignment;
        label.margin = new Vector4(3, 0, 3, 0);
        label.enableWordWrapping = true;
    }

    private static void Region(Transform node, float x0, float y0, float x1, float y1)
    {
        if (node == null) return;
        BeachUILayout.Region((RectTransform)node, new Vector2(x0, y0), new Vector2(x1, y1));
    }

    private static Sprite MakeSprite(string kind)
    {
        const string folder = "Assets/UI/Beach/Breeze";
        if (!AssetDatabase.IsValidFolder(folder))
        {
            AssetDatabase.CreateFolder("Assets/UI/Beach", "Breeze");
        }

        int size = kind == "Circle" || kind == "Fire" || kind == "Joystick" || kind == "Knob" ? 128 : 64;
        float radius = size == 128 ? 63 : 12;
        Color fill = new Color32(16, 47, 58, 237);
        Color border = new Color32(128, 217, 223, 112);
        if (kind == "Option")
        {
            fill = new Color32(29, 65, 76, 255);
        }

        if (kind == "Primary")
        {
            fill = Mint;
            border = Mint;
        }

        if (kind == "Fire")
        {
            border = Gold;
        }

        if (kind == "Joystick")
        {
            fill = new Color32(22, 53, 62, 76);
            border = new Color32(197, 226, 218, 160);
        }

        if (kind == "Knob")
        {
            fill = new Color32(184, 211, 209, 160);
            border = new Color32(224, 240, 233, 210);
        }

        if (kind == "Track")
        {
            fill = new Color32(88, 118, 129, 120);
            border = fill;
        }

        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var colors = new Color[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 q = new Vector2(Mathf.Abs(x + 0.5f - half), Mathf.Abs(y + 0.5f - half)) - Vector2.one * (half - radius);
                float d = new Vector2(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0) - radius;
                Color c = d > -1.7f ? border : fill;
                c.a *= Mathf.Clamp01(0.5f - d);
                colors[y * size + x] = c;
            }
        }

        texture.SetPixels(colors);
        texture.Apply();
        string path = folder + "/" + kind + ".png";
        File.WriteAllBytes(path, texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 100;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.spriteBorder = size == 64 ? Vector4.one * 16 : Vector4.zero;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
