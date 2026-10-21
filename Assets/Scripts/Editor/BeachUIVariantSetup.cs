using System;
using System.Linq;
using System.IO;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Targeted decoration only: existing layout, fonts and gameplay hit areas are preserved.
/// </summary>
public static class BeachUIVariantSetup
{
    private static readonly Color Ink = new Color32(34, 76, 96, 255);
    private static readonly Color Sea = new Color32(42, 145, 180, 255);
    private static readonly Color Gold = new Color32(207, 156, 55, 255);

    public static string Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        var original = SceneManager.GetActiveScene();
        int decorated = 0;
        foreach (string path in new[] { "Assets/Scenes/BeachMainMenu.unity", "Assets/Scenes/SampleScene.unity" })
        {
            string authored = File.ReadAllText(path);
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened)
            {
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            }

            try
            {
                var roots = scene.GetRootGameObjects();
                var menu = roots.SelectMany(r => r.GetComponentsInChildren<BeachMainMenu>(true)).FirstOrDefault();
                if (menu != null)
                {
                    Decorate(Button(menu, "supportButton"), BeachUIVariant.Kind.Reward);
                    decorated++;
                    foreach (var button in Buttons(menu, "characterButtons"))
                    {
                        Decorate(button, BeachUIVariant.Kind.Character);
                        decorated++;
                    }

                    var shop = menu.GetComponent<BeachShopUI>();
                    foreach (var button in Buttons(shop, "weapons"))
                    {
                        Decorate(button, BeachUIVariant.Kind.Weapon);
                        decorated++;
                    }

                    foreach (var button in Buttons(shop, "characters"))
                    {
                        Decorate(button, BeachUIVariant.Kind.Character);
                        decorated++;
                    }
                }

                var run = roots.SelectMany(r => r.GetComponentsInChildren<BeachRunUI>(true)).FirstOrDefault();
                if (run != null)
                {
                    foreach (var button in Buttons(run, "upgradeButtons"))
                    {
                        Decorate(button, BeachUIVariant.Kind.Build);
                        decorated++;
                    }

                    Decorate(Button(run, "resultAdButton"), BeachUIVariant.Kind.Reward);
                    decorated++;
                    // Runtime clones inherit the same decoration, then receive their actual role in Bind.
                    Decorate(Button(run, "skipUpgradeButton"), BeachUIVariant.Kind.Secondary);
                    decorated++;
                    Decorate(Button(run, "reviveButton"), BeachUIVariant.Kind.Secondary);
                    decorated++;
                    Decorate(Button(run, "declineReviveButton"), BeachUIVariant.Kind.Danger);
                    decorated++;
                    var panel = (GameObject)new SerializedObject(run).FindProperty("upgradePanel").objectReferenceValue;
                    var title = panel.transform.Find("Card/Title");
                    if (title != null)
                    {
                        title.GetComponent<TextMeshProUGUI>().text = "本局构筑";
                    }

                    var sub = panel.transform.Find("Card/Subtitle");
                    if (sub != null)
                    {
                        sub.GetComponent<TextMeshProUGUI>().text = "三选一 · 改变射击、Dash 或潮汐 · 章节结束后清空";
                    }
                }

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                RestoreGeometry(path, authored);
            }
            finally
            {
                if (opened)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        SceneManager.SetActiveScene(original);
        return decorated + " authored button variants installed; no gameplay control geometry changed.";
    }

    private static void RestoreGeometry(string path, string authored)
    {
        var sections = new Regex(@"--- !u!224 &(\d+)\r?\nRectTransform:\r?\n[\s\S]*?(?=--- !u!|\z)");
        var original = sections.Matches(authored).Cast<Match>().ToDictionary(m => m.Groups[1].Value, m => m.Value);
        var fields = new Regex(
            @"^  (m_LocalRotation|m_LocalPosition|m_LocalScale|m_AnchorMin|m_AnchorMax|m_AnchoredPosition|m_SizeDelta|m_Pivot|m_LocalEulerAnglesHint):[^\r\n]*",
            RegexOptions.Multiline
        );
        string restored = sections.Replace(File.ReadAllText(path), m =>
        {
            string block;
            if (!original.TryGetValue(m.Groups[1].Value, out block)) return m.Value;
            var values = fields.Matches(block).Cast<Match>().ToDictionary(f => f.Groups[1].Value, f => f.Value);
            return fields.Replace(m.Value, f => values.ContainsKey(f.Groups[1].Value) ? values[f.Groups[1].Value] : f.Value);
        });
        File.WriteAllText(path, restored, new System.Text.UTF8Encoding(false));
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
    }

    private static Button Button(UnityEngine.Object owner, string field) => (Button)new SerializedObject(owner).FindProperty(field).objectReferenceValue;

    private static Button[] Buttons(UnityEngine.Object owner, string field)
    {
        var array = new SerializedObject(owner).FindProperty(field);
        return Enumerable.Range(0, array.arraySize).Select(i => (Button)array.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
    }

    private static Sprite Sprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Beach/Mobile/" + name + ".png");

    private static void Decorate(Button button, BeachUIVariant.Kind kind)
    {
        if (button == null) return;
        var variant = button.GetComponent<BeachUIVariant>();
        if (variant == null)
        {
            variant = button.gameObject.AddComponent<BeachUIVariant>();
        }

        var background = button.GetComponent<Image>();
        bool paper = kind == BeachUIVariant.Kind.Build || kind == BeachUIVariant.Kind.Character || kind == BeachUIVariant.Kind.Weapon || kind == BeachUIVariant.Kind.Danger;
        if (background != null)
        {
            background.sprite = Sprite(paper ? "PaperFrame" : kind == BeachUIVariant.Kind.Reward ? "GoldButton" : "TealButton");
            background.type = Image.Type.Sliced;
            background.color = Color.white;
        }

        var label = button.GetComponentInChildren<TextMeshProUGUI>();
        if (label != null)
        {
            label.color = paper || kind == BeachUIVariant.Kind.Reward ? Ink : new Color32(255, 247, 223, 255);
        }

        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(0.85f, 0.9f, 0.92f);
        colors.disabledColor = new Color(0.72f, 0.75f, 0.77f);
        button.colors = colors;
        var accent = Graphic<Image>(button, "IdentityAccent");
        accent.color = kind == BeachUIVariant.Kind.Reward ? Gold : kind == BeachUIVariant.Kind.Danger ? new Color(0.8f, 0.4f, 0.3f) : Sea;
        var ar = (RectTransform)accent.transform;
        ar.anchorMin = new Vector2(0.025f, 0.12f);
        ar.anchorMax = new Vector2(0.025f, 0.88f);
        ar.pivot = new Vector2(0, 0.5f);
        ar.sizeDelta = new Vector2(kind == BeachUIVariant.Kind.Build ? 5f : 3f, 0);
        ar.anchoredPosition = Vector2.zero;
        var icon = Graphic<Image>(button, "IdentityIcon");
        icon.sprite = Sprite(kind == BeachUIVariant.Kind.Character ? "Heart" : "Fire");
        icon.preserveAspect = true;
        icon.color = Ink;
        Place(
            (RectTransform)icon.transform,
            kind == BeachUIVariant.Kind.Character ? new Vector2(0.92f, 0.06f) : new Vector2(0.92f, 0.86f),
            kind == BeachUIVariant.Kind.Build ? 28f : 22f
        );
        icon.gameObject.SetActive(kind != BeachUIVariant.Kind.Secondary && kind != BeachUIVariant.Kind.Reward && kind != BeachUIVariant.Kind.Danger);
        var so = new SerializedObject(variant);
        so.FindProperty("kind").enumValueIndex = (int)kind;
        so.FindProperty("accent").objectReferenceValue = accent;
        so.FindProperty("icon").objectReferenceValue = icon;
        foreach (var pair in new[] {
            new[] { "waterIcon", "Nova" },
            new[] { "powderIcon", "Fire" },
            new[] { "reloadIcon", "Reload" },
            new[] { "fireIcon", "Aim" }
        })
        {
            so.FindProperty(pair[0]).objectReferenceValue = Sprite(pair[1]);
        }

        so.FindProperty("rewardBackground").objectReferenceValue = Sprite("GoldButton");
        so.ApplyModifiedPropertiesWithoutUndo();
        if (kind == BeachUIVariant.Kind.Reward)
        {
            BeachUIRewardDecoration.Apply(button);
        }
    }

    private static T Graphic<T>(Button button, string name) where T : Graphic
    {
        var child = button.transform.Find(name);
        if (child != null) return child.GetComponent<T>();
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(T));
        go.transform.SetParent(button.transform, false);
        var graphic = go.GetComponent<T>();
        graphic.raycastTarget = false;
        return graphic;
    }

    private static void Place(RectTransform rect, Vector2 anchor, float size)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = Vector2.one * size;
        rect.anchoredPosition = Vector2.zero;
    }
}
