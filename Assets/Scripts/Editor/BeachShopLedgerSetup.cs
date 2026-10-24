using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Restyles the existing shop in place, preserving all serialized controls and transactions.</summary>
public static class BeachShopLedgerSetup
{
    private static readonly Color Ink = new Color32(15, 49, 68, 255);
    private static readonly Color Muted = new Color32(62, 82, 80, 255);

    public static string Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        var original = SceneManager.GetActiveScene();
        bool refresh = BeachTouchHitArea.SuspendEditorRefresh;
        BeachTouchHitArea.SuspendEditorRefresh = true;
        int count = 0;
        try
        {
            foreach (string path in new[] { BeachHubSetup.HubPath, "Assets/Scenes/SampleScene.unity" })
            {
                var scene = SceneManager.GetSceneByPath(path);
                bool opened = !scene.IsValid() || !scene.isLoaded;
                if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    var shops = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachShopUI>(true)).ToArray();
                    foreach (var shop in shops)
                    {
                        Style(shop);
                        count++;
                    }
                    if (shops.Length > 0)
                    {
                        EditorSceneManager.MarkSceneDirty(scene);
                        EditorSceneManager.SaveScene(scene);
                    }
                }
                finally
                {
                    if (opened) EditorSceneManager.CloseScene(scene, true);
                }
            }
        }
        finally
        {
            if (original.IsValid() && original.isLoaded) SceneManager.SetActiveScene(original);
            BeachTouchHitArea.SuspendEditorRefresh = refresh;
        }
        return count + " existing shops restyled; serialized purchases and inventory retained";
    }

    private static void Style(BeachShopUI shop)
    {
        var so = new SerializedObject(shop);
        var panel = ((GameObject)so.FindProperty("panel").objectReferenceValue).transform;
        var card = panel.Find("Card");
        foreach (string name in new[] { "Backdrop", "CoastalFrame", "PalmLogo", "HeaderCoinIcon", "HeaderCrystalIcon", "ShelfLine", "CurrentLine", "HeaderLine", "DetailMark", "WorkspacePaper", "DisplayWell", "LoadoutPaper", "ShopDivider" })
        {
            var item = card.Find(name) ?? panel.Find(name);
            if (item != null) item.gameObject.SetActive(false);
        }
        var detail = card.Find("DetailPanel");
        if (detail != null) detail.gameObject.SetActive(false);
        var shade = panel.GetComponent<Image>();
        if (shade != null) { shade.sprite = null; shade.color = new Color(0.025f, 0.08f, 0.10f, 0.94f); }
        var background = card.GetComponent<Image>();
        background.sprite = null;
        background.color = BeachShopPresentation.Paper;
        foreach (var effect in card.GetComponents<Shadow>()) effect.enabled = false;

        foreach (var text in panel.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            text.color = Ink;
            text.raycastTarget = false;
            text.margin = Vector4.zero;
            text.enableAutoSizing = true;
            text.overflowMode = TextOverflowModes.Overflow;
            text.fontStyle = FontStyles.Normal;
        }
        var title = card.Find("Title").GetComponent<TextMeshProUGUI>();
        Type(title, 43, 34, FontStyles.Bold);
        Type(Get<TextMeshProUGUI>(so, "wallet"), 28, 21);
        Type(Get<TextMeshProUGUI>(so, "itemTitle"), 38, 27, FontStyles.Bold);
        var description = Get<TextMeshProUGUI>(so, "itemDetail");
        Type(description, 25, 20);
        description.alignment = TextAlignmentOptions.TopLeft;
        description.lineSpacing = 5;
        var equipped = Get<TextMeshProUGUI>(so, "equippedLabel");
        Type(equipped, 24, 19);
        equipped.color = BeachShopPresentation.Paper;
        var message = Get<TextMeshProUGUI>(so, "message");
        Type(message, 22, 18);
        message.color = Muted;
        var crystal = card.Find("HeaderCrystal");
        if (crystal != null) Type(crystal.GetComponent<TextMeshProUGUI>(), 28, 21);
        var version = card.Find("HeaderVersion");
        if (version != null) Type(version.GetComponent<TextMeshProUGUI>(), 17, 14);

        foreach (var button in panel.GetComponentsInChildren<Button>(true))
        {
            var image = button.GetComponent<Image>();
            image.sprite = null;
            image.color = BeachShopPresentation.Stock;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.85f, 0.94f, 0.92f);
            colors.pressedColor = new Color(0.67f, 0.83f, 0.80f);
            colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = new Color(0.68f, 0.72f, 0.69f, 0.7f);
            button.colors = colors;
            foreach (var effect in button.GetComponents<Shadow>()) effect.enabled = false;
            Type(button.GetComponentInChildren<TextMeshProUGUI>(true), 25, 18);
            var icon = button.transform.Find("CategoryIcon");
            if (icon != null) icon.gameObject.SetActive(false);
        }
        foreach (string name in new[] { "equip", "coinPurchase" })
        {
            var button = Get<Button>(so, name);
            button.GetComponent<Image>().color = BeachShopPresentation.Sea;
            button.GetComponentInChildren<TextMeshProUGUI>(true).color = BeachShopPresentation.Paper;
        }
        var upgrade = Get<Button>(so, "upgrade");
        upgrade.GetComponent<Image>().color = new Color32(219, 198, 151, 255);
        var close = Get<Button>(so, "close");
        close.GetComponent<Image>().color = Color.clear;

        Surface(card, "LedgerTopRule", new Color32(178, 115, 59, 255), 0.03f, 0.874f, 0.972f, 0.878f, false);
        Surface(card, "LedgerDivider", new Color32(186, 191, 172, 255), 0.612f, 0.035f, 0.613f, 0.856f, true);
        Surface(card, "LedgerKit", BeachShopPresentation.Sea, 0.03f, 0.034f, 0.588f, 0.207f, true);
        Surface(card, "LedgerArtRule", new Color32(186, 191, 172, 255), 0.642f, 0.54f, 0.972f, 0.542f, true);
        shop.Layout();
        EditorUtility.SetDirty(shop);
    }

    private static T Get<T>(SerializedObject so, string field) where T : Object => (T)so.FindProperty(field).objectReferenceValue;

    private static void Type(TextMeshProUGUI text, float size, float min, FontStyles style = FontStyles.Normal)
    {
        text.fontSize = text.fontSizeMax = size;
        text.fontSizeMin = min;
        text.fontStyle = style;
    }

    private static void Surface(Transform parent, string name, Color color, float x, float y, float x1, float y1, bool behind)
    {
        var old = parent.Find(name);
        var image = old != null ? old.GetComponent<Image>() : new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.color = color;
        image.raycastTarget = false;
        BeachUILayout.Region((RectTransform)image.transform, new Vector2(x, y), new Vector2(x1, y1));
        if (behind) image.transform.SetSiblingIndex(0);
    }
}
