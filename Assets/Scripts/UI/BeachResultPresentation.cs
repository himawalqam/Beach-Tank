using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Result cards share the coastal shop's paper, ink and sea-green actions.</summary>
public static class BeachResultPresentation
{
    private static readonly Color Ink = new Color32(41, 62, 72, 255);
    private static readonly Color Gold = new Color32(214, 181, 124, 255);

    public static void Apply(TextMeshProUGUI title, TextMeshProUGUI detail, Button next, Button video, Button home, Button upgrade, bool showRating = true)
    {
        var card = title.transform.parent;
        var surface = Resources.Load<Sprite>("BeachCoastalKit/Surface");
        var image = card.GetComponent<Image>();
        if (image != null)
        {
            image.sprite = surface;
            image.type = Image.Type.Sliced;
            image.color = BeachShopPresentation.Paper;
        }

        foreach (var shadow in card.GetComponentsInChildren<Shadow>(true)) shadow.enabled = false;
        foreach (var depth in card.GetComponentsInChildren<BeachPanelDepth>(true)) depth.enabled = false;
        Plate(card, "ResultHeader", surface, Ink, new Vector2(0.012f, 0.855f), new Vector2(0.988f, 0.988f));
        Plate(card, "ResultFooter", surface, BeachShopPresentation.Stock, new Vector2(0.012f, 0.012f), new Vector2(0.988f, 0.295f));
        var font = Resources.Load<TMP_FontAsset>("BeachDossier/NotoSansSC-Regular SDF");
        title.font = detail.font = font != null ? font : detail.font;
        title.color = BeachShopPresentation.Paper;
        title.fontSize = title.fontSizeMax = 40f;
        title.fontSizeMin = 30f;
        title.enableAutoSizing = true;
        title.fontStyle = FontStyles.Bold;
        title.alignment = TextAlignmentOptions.Center;
        title.margin = Vector4.zero;
        BeachUILayout.Region(title.rectTransform, new Vector2(0.06f, 0.865f), new Vector2(0.94f, 0.98f));
        detail.color = Ink;
        detail.fontSize = detail.fontSizeMax = 32f;
        detail.fontSizeMin = 25f;
        detail.enableAutoSizing = true;
        detail.lineSpacing = 12f;
        detail.alignment = TextAlignmentOptions.Center;
        detail.enableWordWrapping = true;
        detail.overflowMode = TextOverflowModes.Ellipsis;
        detail.margin = Vector4.zero;
        Vector2 detailMin = new Vector2(0.07f, showRating ? 0.31f : 0.35f);
        Vector2 detailMax = new Vector2(0.93f, showRating ? 0.49f : 0.81f);
        BeachUILayout.Region(detail.rectTransform, detailMin, detailMax);
        Style(next, surface, Gold, Ink, font);
        Style(video, surface, BeachShopPresentation.Sea, BeachShopPresentation.Paper, font);
        Style(home, surface, BeachShopPresentation.Sea, BeachShopPresentation.Paper, font);
        Style(upgrade, surface, BeachShopPresentation.Paper, Ink, font);
        foreach (string name in new[] { "CampaignResult", "CampaignFinale" })
        {
            var old = card.Find(name);
            if (old != null) old.gameObject.SetActive(false);
        }
    }

    private static void Style(Button button, Sprite surface, Color background, Color foreground, TMP_FontAsset font)
    {
        if (button == null) return;
        var image = button.GetComponent<Image>();
        image.sprite = surface;
        image.type = Image.Type.Sliced;
        image.color = background;
        var colors = button.colors;
        colors.normalColor = colors.selectedColor = Color.white;
        colors.highlightedColor = new Color32(232, 238, 227, 255);
        colors.pressedColor = new Color32(199, 215, 203, 255);
        colors.disabledColor = new Color32(174, 181, 168, 170);
        button.colors = colors;
        foreach (var label in button.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (font != null) label.font = font;
            label.color = foreground;
            label.fontStyle = FontStyles.Bold;
            label.fontSize = label.fontSizeMax = 27f;
            label.fontSizeMin = 21f;
            label.enableAutoSizing = true;
        }

        foreach (var graphic in button.GetComponentsInChildren<Graphic>(true))
        {
            if (graphic is BeachBackArrowGraphic || graphic is BeachVideoIcon) graphic.color = foreground;
        }
    }

    private static void Plate(Transform parent, string name, Sprite surface, Color color, Vector2 min, Vector2 max)
    {
        var image = parent.Find(name)?.GetComponent<Image>();
        if (image == null)
        {
            image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.raycastTarget = false;
        }

        image.sprite = surface;
        image.type = Image.Type.Sliced;
        image.color = color;
        image.transform.SetAsFirstSibling();
        BeachUILayout.Region(image.rectTransform, min, max);
    }
}
