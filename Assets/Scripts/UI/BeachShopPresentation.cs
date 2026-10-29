using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Coastal shop artwork and selection styling; purchasing stays in BeachShopUI.
/// </summary>
public sealed class BeachShopPresentation : MonoBehaviour
{
    [SerializeField]
    private Texture2D[] weaponPictures;
    [SerializeField]
    private Texture2D equipmentAtlas;
    [SerializeField]
    private RawImage[] entryArt;
    [SerializeField]
    private RawImage detailArt;
    [SerializeField]
    private Image[] entryBackgrounds;
    [SerializeField]
    private Image[] tabBackgrounds;
    [SerializeField]
    private Sprite paperButton;
    [SerializeField]
    private Sprite tealButton;
    [SerializeField]
    private TextMeshProUGUI coinAmount;
    [SerializeField]
    private TextMeshProUGUI crystalAmount;
    [SerializeField]
    private TextMeshProUGUI version;
    private static readonly Color Ink = new Color32(41, 62, 72, 255);
    private static readonly Color Gold = new Color32(214, 181, 124, 255);
    private static readonly Color Mist = new Color32(223, 229, 217, 255);
    private Transform surface;
    private Sprite flatSurface;
    private Sprite flatOutline;
    public static readonly Color Paper = new Color32(242, 236, 220, 255);
    public static readonly Color Sea = new Color32(52, 88, 82, 255);
    public static readonly Color Stock = new Color32(234, 229, 213, 255);

    public Sprite PaperButton => paperButton;

    public Texture2D WeaponPicture(int index) => weaponPictures != null && index >= 0 && index < weaponPictures.Length ? weaponPictures[index] : null;

    public void Render(BeachProgress wallet, IList<int> keys, int selected, int tab)
    {
        coinAmount.text = "金币 " + wallet.Coins;
        crystalAmount.text = "海晶 " + wallet.Crystals;
        version.text = "";
        for (int i = 0; i < entryArt.Length && i < keys.Count; i++)
        {
            ShowArt(entryArt[i], keys[i]);
            var image = entryBackgrounds[i];
            image.sprite = i == selected ? flatSurface : flatOutline;
            image.type = Image.Type.Sliced;
            image.color = i == selected ? Sea : Paper;
            image.GetComponentInChildren<TextMeshProUGUI>().color = i == selected ? Paper : Ink;
            var artWell = image.transform.Find("ArtWell");
            if (artWell != null)
            {
                artWell.GetComponent<Image>().color = i == selected ? Paper : Mist;
            }
            var outline = image.GetComponent<Outline>() ?? image.gameObject.AddComponent<Outline>();
            outline.effectColor = Gold;
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            outline.useGraphicAlpha = false;
            outline.enabled = i == selected;
        }

        ShowArt(detailArt, keys[selected]);
        for (int i = 0; i < tabBackgrounds.Length; i++)
        {
            var image = tabBackgrounds[i];
            image.sprite = flatSurface;
            image.type = Image.Type.Sliced;
            image.color = i == tab ? Ink : Stock;
            image.GetComponentInChildren<TextMeshProUGUI>().color = i == tab ? Paper : Ink;
            var outline = image.GetComponent<Outline>();
            if (outline != null)
            {
                outline.enabled = false;
            }
        }
    }

    public void Layout(Transform card, bool compact = false)
    {
        if (surface != card)
        {
            BuildSurface(card);
            surface = card;
        }

        Region(card.Find("DetailArtSlot"), 0.645f, 0.515f, 0.968f, 0.765f);
        Region(card.Find("Showcase"), 0.635f, 0.5f, 0.977f, 0.775f);
        Region(card.Find("HeaderCoinIcon"), 0.397f, 0.901f, 0.423f, 0.955f);
        Region(card.Find("HeaderCrystalIcon"), 0.587f, 0.901f, 0.613f, 0.955f);
        for (int i = 0; i < entryArt.Length; i++)
        {
            if (entryArt[i] == null) continue;
            Region(entryArt[i].transform.parent, 0.045f, 0.34f, 0.955f, 0.945f);
            Region(entryBackgrounds[i].transform.Find("ArtWell"), 0.035f, 0.32f, 0.965f, 0.965f);
            var title = entryBackgrounds[i].GetComponentInChildren<TextMeshProUGUI>(true);
            Region(title.transform, 0.055f, 0.025f, 0.945f, 0.3f);
            title.fontSizeMax = 28;
            title.fontSizeMin = 21;
            title.fontSize = title.fontSizeMax;
            title.enableAutoSizing = true;
            title.enableWordWrapping = false;
            title.alignment = TextAlignmentOptions.MidlineLeft;
            title.lineSpacing = 0;
        }

        for (int i = 0; i < tabBackgrounds.Length; i++)
        {
            var title = tabBackgrounds[i].GetComponentInChildren<TextMeshProUGUI>(true);
            Region(title.transform, 0.04f, 0.1f, 0.96f, 0.9f);
            title.fontSizeMax = 28;
            title.fontSizeMin = 21;
            title.fontStyle = FontStyles.Bold;
        }

        Region(crystalAmount.transform, 0.623f, 0.895f, 0.775f, 0.96f);
        Region(version.transform, 0.285f, 0.897f, 0.388f, 0.95f);
    }

    private void BuildSurface(Transform card)
    {
        flatSurface = Resources.Load<Sprite>("BeachCoastalKit/Surface");
        flatOutline = Resources.Load<Sprite>("BeachCoastalKit/Outline");
        var root = card.GetComponent<Image>();
        root.sprite = flatSurface;
        root.type = Image.Type.Sliced;
        root.color = Paper;
        foreach (var shadow in card.GetComponentsInChildren<Shadow>(true))
        {
            shadow.enabled = false;
        }

        foreach (var depth in card.GetComponentsInChildren<BeachPanelDepth>(true))
        {
            depth.enabled = false;
        }

        var regular = Resources.Load<TMP_FontAsset>("BeachDossier/NotoSansSC-Regular SDF");
        foreach (var text in card.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            text.font = regular;
        }
        foreach (string name in new[] { "LedgerTopRule", "LedgerDivider", "LedgerKit", "LedgerArtRule", "DetailMark", "LoadoutPaper" })
        {
            var old = card.Find(name);
            if (old != null) old.gameObject.SetActive(false);
        }

        Plate(card, "SupplyHeader", Ink, 0.012f, 0.873f, 0.988f, 0.988f);
        Plate(card, "SupplyDisplay", Stock, 0.617f, 0.021f, 0.988f, 0.865f);
        Plate(card, "Showcase", Mist, 0.635f, 0.507f, 0.977f, 0.766f);
        Plate(card, "SupplyKit", Mist, 0.022f, 0.025f, 0.6f, 0.192f);
        card.Find("SupplyDisplay").SetAsFirstSibling();
        foreach (var image in entryBackgrounds)
        {
            Plate(image.transform, "ArtWell", Mist, 0.018f, 0.10f, 0.345f, 0.90f);
        }

        var title = card.Find("Title").GetComponent<TextMeshProUGUI>();
        title.color = Paper;
        title.fontSize = title.fontSizeMax = 43;
        title.fontSizeMin = 32;
        title.fontStyle = FontStyles.Bold;
        coinAmount.color = Gold;
        crystalAmount.color = new Color32(172, 232, 227, 255);
        version.color = Mist;
        foreach (string name in new[] { "HeaderCoinIcon", "HeaderCrystalIcon" })
        {
            var icon = card.Find(name);
            if (icon != null)
            {
                icon.gameObject.SetActive(true);
                var art = icon.GetComponentInChildren<RawImage>(true) ?? icon.gameObject.AddComponent<RawImage>();
                art.texture = equipmentAtlas;
                art.uvRect = Cell(name == "HeaderCoinIcon" ? 13 : 14);
                art.color = Color.white;
                art.raycastTarget = false;
            }
        }
    }

    private void Plate(Transform parent, string name, Color color, float x, float y, float x1, float y1)
    {
        var found = parent.Find(name);
        var image = found != null ? found.GetComponent<Image>() : new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.sprite = flatSurface;
        image.type = Image.Type.Sliced;
        image.color = color;
        image.raycastTarget = false;
        image.transform.SetAsFirstSibling();
        Region(image.transform, x, y, x1, y1);
    }

    public void StyleActions(Button close, Button upgrade, Button purchase, Button crystals, Button equip, Button trial,
        TextMeshProUGUI title, TextMeshProUGUI description, TextMeshProUGUI kit, TextMeshProUGUI message)
    {
        ActionStyle(close, flatSurface, Sea, Paper);
        ActionStyle(upgrade, flatSurface, Gold, Ink);
        ActionStyle(purchase, flatSurface, Sea, Paper);
        ActionStyle(crystals, flatOutline, Paper, Ink);
        ActionStyle(equip, flatSurface, Sea, Paper);
        ActionStyle(trial, flatOutline, Paper, Ink);
        title.color = description.color = Ink;
        title.fontSize = title.fontSizeMax = 34;
        title.fontSizeMin = 27;
        title.fontStyle = FontStyles.Bold;
        description.fontSize = description.fontSizeMax = 25;
        description.fontSizeMin = 20;
        description.lineSpacing = 7;
        description.alignment = TextAlignmentOptions.TopLeft;
        kit.color = Ink;
        kit.fontSize = kit.fontSizeMax = 24;
        kit.fontSizeMin = 19;
        kit.lineSpacing = 0;
        kit.margin = Vector4.zero;
        kit.alignment = TextAlignmentOptions.MidlineLeft;
        message.color = Ink;
        var arrow = close.transform.Find("BackArrow");
        if (arrow != null) arrow.GetComponent<Graphic>().color = Paper;
    }

    private static void ActionStyle(Button button, Sprite sprite, Color background, Color foreground)
    {
        var image = button.GetComponent<Image>();
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.color = background;
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color32(232, 238, 227, 255);
        colors.pressedColor = new Color32(199, 215, 203, 255);
        colors.disabledColor = new Color32(174, 181, 168, 170);
        button.colors = colors;
        var title = button.GetComponentInChildren<TextMeshProUGUI>(true);
        title.color = foreground;
        title.fontStyle = FontStyles.Bold;
        title.fontSize = title.fontSizeMax = 25;
        title.fontSizeMin = 18;
    }

    private static void Region(Transform target, float x, float y, float x1, float y1)
    {
        if (target != null)
        {
            BeachUILayout.Region((RectTransform)target, new Vector2(x, y), new Vector2(x1, y1));
        }
    }

    private void ShowArt(RawImage image, int key)
    {
        if (key < 100 && weaponPictures != null && key < weaponPictures.Length)
        {
            image.texture = weaponPictures[key];
            image.uvRect = new Rect(0, 0, 1, 1);
        }
        else
        {
            int id = key >= 200 ? BeachLoadoutCatalog.ContractItem(key - 200) : key - 100;
            image.texture = equipmentAtlas;
            image.uvRect = Cell(id);
        }

        var fit = image.GetComponent<AspectRatioFitter>();
        if (fit != null)
        {
            fit.aspectRatio = key < 100 ? 2f : image.uvRect.width / image.uvRect.height;
        }

        image.color = Color.white;
    }

    public static Rect Cell(int index)
    {
        return new Rect(index % 4 * 0.25f, (3 - index / 4) * 0.25f, 0.25f, 0.25f);
    }
}
