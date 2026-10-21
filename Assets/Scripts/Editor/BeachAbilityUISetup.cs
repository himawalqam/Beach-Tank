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

/// <summary>
/// Imports the generated sprite sheets and installs the two energy rows in the battle scene.
/// </summary>
public static class BeachAbilityUISetup
{
    private const string Folder = "Assets/UI/Beach/Abilities/";
    private static readonly string[] IconNames = { "Pulse", "Decoy", "Overclock", "Grenade", "Medic", "Mark", "Frost", "Turret", "Shield", "Dash" };

    public static string Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        Import(Folder + "AbilityIcons-v1.png", true);
        Import(Folder + "EnergyBars-v1.png", false);
        var icons = AssetDatabase.LoadAllAssetsAtPath(Folder + "AbilityIcons-v1.png").OfType<Sprite>().ToArray();
        var ordered = IconNames.Select(n => icons.Single(s => s.name == n)).ToArray();
        var bars = AssetDatabase.LoadAllAssetsAtPath(Folder + "EnergyBars-v1.png").OfType<Sprite>().ToArray();
        var original = SceneManager.GetActiveScene();
        var scene = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        bool opened = !scene.isLoaded;
        bool suspended = BeachTouchHitArea.SuspendEditorRefresh;
        if (!opened && scene.isDirty) throw new InvalidOperationException("Save battle scene edits before installing UI");
        BeachTouchHitArea.SuspendEditorRefresh = true;
        try
        {
            if (opened)
            {
                scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
            }

            var view = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachRunUI>(true)).Single();
            var adventure = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachAdventure>(true)).Single();
            var parent = view.transform.Find("SafeArea/GameplayHUD");
            var panel = Node(parent, "AbilityEnergy");
            panel.anchorMin = panel.anchorMax = Vector2.zero;
            panel.sizeDelta = new Vector2(320, 110);
            panel.anchoredPosition = new Vector2(196, 57);
            panel.SetAsLastSibling();
            var component = panel.GetComponent<BeachAbilityHUD>() ?? panel.gameObject.AddComponent<BeachAbilityHUD>();
            var so = new SerializedObject(component);
            for (int row = 0; row < 2; row++)
            {
                string key = row == 0 ? "dash" : "skill";
                var box = Node(panel, row == 0 ? "DashEnergy" : "SkillEnergy");
                Stretch(box, new Vector2(0, row == 0 ? 0.54f : 0), new Vector2(1, row == 0 ? 1 : 0.46f));
                var emblem = Picture(box, "Emblem", ordered[row == 0 ? 9 : 0]);
                emblem.preserveAspect = true;
                Stretch((RectTransform)emblem.transform, new Vector2(0, 0.13f), new Vector2(0.115f, 0.87f));
                var track = Node(box, "Track");
                Stretch(track, new Vector2(0.14f, 0.14f), new Vector2(1, 0.86f));
                var background = Picture(track, "Frame", bars.Single(s => s.name == "Track"));
                Stretch((RectTransform)background.transform, Vector2.zero, Vector2.one);
                var fill = Picture(track, "Fill", bars.Single(s => s.name == (row == 0 ? "CyanFill" : "GoldFill")));
                Stretch((RectTransform)fill.transform, Vector2.zero, Vector2.one);
                ((RectTransform)fill.transform).offsetMin = new Vector2(4, 4);
                ((RectTransform)fill.transform).offsetMax = new Vector2(-4, -4);
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillOrigin = 0;
                fill.fillAmount = 1;
                var refillImage = Picture(box, "Refill", bars.Single(s => s.name == "RefillButton"));
                refillImage.raycastTarget = true;
                Stretch((RectTransform)refillImage.transform, new Vector2(0.14f, 0), Vector2.one);
                var button = refillImage.GetComponent<Button>() ?? refillImage.gameObject.AddComponent<Button>();
                button.targetGraphic = refillImage;
                var colors = button.colors;
                colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.8f);
                button.colors = colors;
                var labelRect = Node(button.transform, "Label");
                Stretch(labelRect, new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.95f));
                var label = labelRect.GetComponent<TextMeshProUGUI>() ?? labelRect.gameObject.AddComponent<TextMeshProUGUI>();
                label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BeachChineseFontRepair.MainPath);
                label.fontSize = 24;
                label.enableAutoSizing = false;
                label.alignment = TextAlignmentOptions.Center;
                label.color = new Color(0.08f, 0.19f, 0.21f);
                label.raycastTarget = false;
                label.enableWordWrapping = false;
                label.text = "获取" + (row == 0 ? BeachAbilityHUD.DashEnergyName : BeachAbilityHUD.SkillEnergyName);
                button.gameObject.SetActive(false);
                so.FindProperty(key + "Fill").objectReferenceValue = fill;
                so.FindProperty(key + "Emblem").objectReferenceValue = emblem;
                so.FindProperty(key + "Refill").objectReferenceValue = button;
                so.FindProperty(key + "RefillLabel").objectReferenceValue = label;
            }

            var bank = so.FindProperty("icons");
            bank.arraySize = ordered.Length;
            for (int i = 0; i < ordered.Length; i++)
            {
                bank.GetArrayElementAtIndex(i).objectReferenceValue = ordered[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            var owner = new SerializedObject(adventure);
            owner.FindProperty("abilityHud").objectReferenceValue = component;
            owner.ApplyModifiedPropertiesWithoutUndo();
            foreach (string action in new[] { "Dash", "Nova" })
            {
                var button = parent.Find(action);
                var image = button.Find("ActionIcon").GetComponent<Image>();
                image.sprite = ordered[action == "Dash" ? 9 : 0];
                image.preserveAspect = true;
                Stretch((RectTransform)image.transform, new Vector2(0.08f, 0.26f), new Vector2(0.92f, 0.97f));
                var label = button.Find("Label").GetComponent<TextMeshProUGUI>();
                label.fontSize = 26;
                label.enableAutoSizing = false;
                label.enableWordWrapping = false;
                label.text = action == "Dash" ? "冲刺" : "海浪脉冲";
                Stretch((RectTransform)label.transform, new Vector2(0.04f, 0.03f), new Vector2(0.96f, 0.26f));
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return "Installed 10 distinct generated action icons and two bottom-left energy rows; battle scene only";
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            if (opened && scene.isLoaded)
            {
                EditorSceneManager.CloseScene(scene, true);
            }

            BeachTouchHitArea.SuspendEditorRefresh = suspended;
        }
    }

    private static RectTransform Node(Transform parent, string name)
    {
        var found = parent.Find(name) as RectTransform;
        if (found != null) return found;
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static Image Picture(Transform parent, string name, Sprite sprite)
    {
        var rect = Node(parent, name);
        var image = rect.GetComponent<Image>() ?? rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = Color.white;
        image.raycastTarget = false;
        return image;
    }

    private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static void Import(string path, bool icons)
    {
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            texture.LoadImage(File.ReadAllBytes(path));
            var sprites = new List<SpriteMetaData>();
            if (icons)
            {
                float w = texture.width / 5f;
                float h = texture.height / 2f;
                for (int i = 0; i < 10; i++)
                {
                    sprites.Add(Sprite(IconNames[i], new Rect(i % 5 * w, (1 - i / 5) * h, w, h)));
                }
            }
            else
            {
                var pixels = texture.GetPixels32();
                var bands = new List<Vector2Int>();
                int start = -1;
                for (int y = 0; y <= texture.height; y++)
                {
                    int count = 0;
                    if (y < texture.height)
                    {
                        for (int x = 0; x < texture.width; x++)
                        {
                            if (pixels[y * texture.width + x].a > 64)
                            {
                                count++;
                            }
                        }
                    }

                    bool solid = count > texture.width / 4;
                    if (solid && start < 0)
                    {
                        start = y;
                    }

                    if (!solid && start >= 0)
                    {
                        bands.Add(new Vector2Int(start, y));
                        start = -1;
                    }
                }

                if (bands.Count != 4) throw new InvalidOperationException("Expected four transparent energy bands; got " + bands.Count);
                string[] names = { "RefillButton", "GoldFill", "CyanFill", "Track" };
                for (int i = 0; i < 4; i++)
                {
                    int left = texture.width;
                    int right = 0;
                    var band = bands[i];
                    for (int y = band.x; y < band.y; y++)
                    {
                        for (int x = 0; x < texture.width; x++)
                        {
                            if (pixels[y * texture.width + x].a > 64)
                            {
                                left = Mathf.Min(left, x);
                                right = Mathf.Max(right, x);
                            }
                        }
                    }

                    sprites.Add(Sprite(
                        names[i],
                        new Rect(
                            Mathf.Max(0, left - 3),
                            Mathf.Max(0, band.x - 3),
                            Mathf.Min(texture.width, right + 4) - Mathf.Max(0, left - 3),
                            Mathf.Min(texture.height, band.y + 3) - Mathf.Max(0, band.x - 3)
                        )
                    ));
                }
            }

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.spritePixelsPerUnit = 100;
            // This Unity 2022 project has no 2D Sprite package; the built-in importer still supports sprite metadata.
#pragma warning disable CS0618
            importer.spritesheet = sprites.ToArray();
#pragma warning restore CS0618
            importer.SaveAndReimport();
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(texture);
        }
    }

    private static SpriteMetaData Sprite(string name, Rect rect) => new SpriteMetaData {
        name = name,
        rect = rect,
        alignment = 9,
        pivot = new Vector2(0.5f, 0.5f)
    };
}
