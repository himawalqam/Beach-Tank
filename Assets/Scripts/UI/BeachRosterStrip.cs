using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;

/// <summary>
/// Scrollable character cards share one responsive strip in the shop and collection.
/// </summary>
public sealed class BeachRosterStrip : ScrollRect
{
    private Vector2 lastSize;
    private bool collection;
    private UnityEngine.UI.Button[] collectionCards;
    private Sprite collectionPrimary;
    private Sprite collectionPaper;
    private static readonly Color Ink = new Color32(24, 65, 79, 255);
    private static readonly Color Muted = new Color32(73, 104, 111, 255);
    private static readonly Color Gold = new Color32(174, 126, 47, 255);

    protected override void OnEnable()
    {
        base.OnEnable();
        lastSize = Vector2.zero;
    }

    protected override void LateUpdate()
    {
        if (viewport != null && viewport.rect.size != lastSize)
        {
            Layout();
        }

        base.LateUpdate();
    }

    public void Layout()
    {
        if (viewport == null || content == null || viewport.rect.width <= 0) return;
        if (collection) LayoutCollection();
        lastSize = viewport.rect.size;
        float gap = collection ? 22f : 12f;
        float width = collection ? (lastSize.x - gap * 2.4f) / 3.12f : (lastSize.x - 24f) / 3.15f;
        float step = width + gap;
        int visible = 0;
        for (int i = 0; i < content.childCount; i++)
        {
            if (content.GetChild(i).gameObject.activeSelf)
            {
                visible++;
            }
        }

        content.sizeDelta = new Vector2(Mathf.Max(0, visible * step - gap), lastSize.y);
        int slot = 0;
        for (int i = 0; i < content.childCount; i++)
        {
            var rect = (RectTransform)content.GetChild(i);
            if (!rect.gameObject.activeSelf) continue;
            rect.anchorMin = rect.anchorMax = new Vector2(0, 0.5f);
            rect.pivot = new Vector2(0, 0.5f);
            rect.anchoredPosition = new Vector2(slot++ * step, 0);
            rect.sizeDelta = new Vector2(width, lastSize.y - 8);
        }

        float max = Mathf.Max(0, content.rect.width - viewport.rect.width);
        content.anchoredPosition = new Vector2(Mathf.Clamp(content.anchoredPosition.x, -max, 0), 0);
    }

    public void Show(int index)
    {
        Canvas.ForceUpdateCanvases();
        Layout();
        StopMovement();
        if (content == null || viewport == null || content.childCount == 0) return;
        float max = Mathf.Max(0, content.rect.width - viewport.rect.width);
        var card = collectionCards != null && index >= 0 && index < collectionCards.Length
            ? collectionCards[index].transform as RectTransform
            : content.GetChild(Mathf.Clamp(index, 0, content.childCount - 1)) as RectTransform;
        if (card == null || !card.gameObject.activeSelf)
        {
            content.anchoredPosition = Vector2.zero;
            return;
        }

        content.anchoredPosition = new Vector2(-Mathf.Clamp(card.anchoredPosition.x, 0, max), 0);
    }

    public void Present(BeachCharacterCatalog catalog, UnityEngine.UI.Button[] buttons, int preview, string equippedId, Func<int, bool> owns, Sprite primary = null, Sprite paper = null)
    {
        collection = true;
        collectionCards = buttons;
        collectionPrimary = primary;
        collectionPaper = paper;
        var body = transform.parent;
        var heading = body.Find("Title")?.GetComponent<TextMeshProUGUI>();
        if (heading != null)
        {
            heading.text = "角色收藏";
            Type(heading, 42, 32, TextAlignmentOptions.MidlineLeft);
            heading.color = Ink;
        }

        int total = 0;
        int unlocked = 0;
        for (int i = 0; i < buttons.Length && i < catalog.characters.Length; i++)
        {
            var entry = catalog.characters[i];
            if (entry.Retired || buttons[i] == null) continue;
            total++;
            if (owns(i)) unlocked++;
            var button = buttons[i];
            var label = button.GetComponentInChildren<TextMeshProUGUI>();
            var name = Label(button.transform, "OperatorName", label);
            name.text = entry.title;
            Type(name, 32, 25, TextAlignmentOptions.MidlineLeft);
            name.fontStyle = FontStyles.Bold;
            // The display font's T extends left of its advance box; reserve its real ink bounds.
            name.margin = new Vector4(4f, 2f, 4f, 2f);
            Region(name.transform, 0.07f, 0.83f, 0.93f, 0.96f);
            label.text = BeachCharacterAbilities.CardSummary(entry.id);
            Type(label, 22, 18, TextAlignmentOptions.MidlineLeft);
            label.color = Muted;
            Region(label.transform, 0.07f, 0.05f, 0.93f, 0.18f);
            var status = Label(button.transform, "Ownership", label);
            status.text = equippedId == entry.id ? "已选用" : owns(i) ? "已解锁" : BeachMainMenu.CharacterCost(i) + " " + BeachEconomy.CharacterCurrency(i) + "解锁";
            Type(status, 20, 18, TextAlignmentOptions.MidlineRight);
            status.color = equippedId == entry.id ? new Color32(128, 87, 25, 255) : Ink;
            Region(status.transform, 0.07f, 0.745f, 0.93f, 0.825f);
            var portrait = button.transform.Find("Portrait")?.GetComponent<UnityEngine.UI.Image>();
            if (portrait != null)
            {
                portrait.preserveAspect = true;
                portrait.raycastTarget = false;
                portrait.color = Color.white;
                Region(portrait.transform, 0.04f, 0.185f, 0.96f, 0.75f);
            }

            // The roster's former hearts and colored sidebars compete with the operator art.
            foreach (var decoration in button.GetComponentsInChildren<UnityEngine.UI.Image>(true))
            {
                if (decoration != button.image && decoration != portrait) decoration.gameObject.SetActive(false);
            }

            bool selected = i == preview;
            button.image.color = selected ? new Color32(223, 239, 231, 255) : new Color32(255, 251, 235, 255);
            var outline = button.GetComponent<UnityEngine.UI.Outline>() ?? button.gameObject.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = Gold;
            outline.effectDistance = new Vector2(2f, -2f);
            outline.enabled = selected;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color32(225, 243, 241, 255);
            colors.pressedColor = new Color32(190, 222, 218, 255);
            colors.selectedColor = Color.white;
            button.colors = colors;
        }

        var credits = body.Find("ModelCredits")?.GetComponent<TextMeshProUGUI>();
        if (credits != null)
        {
            credits.text = "已解锁 " + unlocked + " / " + total + "   ·   左右滑动查看小队";
            Type(credits, 22, 18, TextAlignmentOptions.MidlineLeft);
            credits.color = Muted;
        }

        LayoutCollection();
        Layout();
    }

    private void LayoutCollection()
    {
        var body = transform.parent;
        var header = body.Find("MobileHeader");
        if (header != null) header.gameObject.SetActive(false);
        Region(body.Find("Title"), 0.04f, 0.875f, 0.69f, 0.965f);
        Region(body.Find("ModelCredits"), 0.042f, 0.815f, 0.70f, 0.87f);
        Region(transform, 0.04f, 0.235f, 0.96f, 0.80f);
        Region(body.Find("Detail"), 0.045f, 0.145f, 0.955f, 0.215f);
        var detail = body.Find("Detail")?.GetComponent<TextMeshProUGUI>();
        if (detail != null) Type(detail, 25, 20, TextAlignmentOptions.MidlineLeft);
        Region(body.Find("Unlock"), 0.655f, 0.045f, 0.955f, 0.13f);
        Region(body.Find("Info"), 0.045f, 0.045f, 0.345f, 0.13f);
        Region(body.Find("Close"), 0.73f, 0.89f, 0.955f, 0.97f);
        // Existing scenes use both names for the dossier control.
        Region(body.Find("CharacterInfo"), 0.045f, 0.045f, 0.345f, 0.13f);
        foreach (string name in new[] { "Info", "CharacterInfo", "Close" })
        {
            var button = body.Find(name)?.GetComponent<UnityEngine.UI.Button>();
            if (button == null) continue;
            bool returning = name == "Close";
            var sprite = returning ? collectionPrimary : collectionPaper;
            if (sprite != null)
            {
                button.image.sprite = sprite;
                button.image.type = UnityEngine.UI.Image.Type.Sliced;
                button.image.color = returning ? Color.white : new Color32(248, 245, 232, 255);
            }

            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = returning ? new Color32(255, 243, 208, 255) : new Color32(225, 243, 241, 255);
            colors.pressedColor = new Color32(216, 201, 166, 255);
            colors.selectedColor = Color.white;
            button.colors = colors;
            var label = button.GetComponentInChildren<TextMeshProUGUI>();
            if (label != null)
            {
                Type(label, returning ? 27 : 25, 21, TextAlignmentOptions.Center);
                label.fontStyle = returning ? FontStyles.Bold : FontStyles.Normal;
                label.color = Ink;
            }

            var arrow = button.transform.Find("BackArrow")?.GetComponent<Graphic>();
            if (arrow != null) arrow.color = Ink;
        }
    }

    private static TextMeshProUGUI Label(Transform parent, string name, TextMeshProUGUI template)
    {
        var existing = parent.Find(name)?.GetComponent<TextMeshProUGUI>();
        if (existing != null) return existing;
        var label = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(parent, false);
        label.font = template.font;
        label.raycastTarget = false;
        return label;
    }

    private static void Type(TextMeshProUGUI label, float size, float minimum, TextAlignmentOptions alignment)
    {
        label.color = Ink;
        label.fontSize = label.fontSizeMax = size;
        label.fontSizeMin = minimum;
        label.enableAutoSizing = true;
        label.enableWordWrapping = true;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.alignment = alignment;
        label.margin = Vector4.zero;
        label.raycastTarget = false;
    }

    private static void Region(Transform target, float x, float y, float right, float top)
    {
        if (target != null) BeachUILayout.Region((RectTransform)target, new Vector2(x, y), new Vector2(right, top));
    }
}
