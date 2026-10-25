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
    private static readonly Color Ink = new Color32(15, 49, 68, 255);
    private static readonly Color Gold = new Color32(238, 195, 112, 255);
    private static readonly Color Mist = new Color32(216, 231, 225, 255);
    private Transform surface;
    public static readonly Color Paper = new Color32(244, 240, 225, 255);
    public static readonly Color Sea = new Color32(33, 87, 87, 255);
    public static readonly Color Stock = new Color32(232, 228, 210, 255);

    public Sprite PaperButton => paperButton;

    public Texture2D WeaponPicture(int index) => weaponPictures != null && index >= 0 && index < weaponPictures.Length ? weaponPictures[index] : null;

    public void Render(BeachProgress wallet, IList<int> keys, int selected, int tab)
    {
        coinAmount.text = "金币 " + wallet.Coins;
        crystalAmount.text = "海晶 " + wallet.Crystals;
        version.text = BeachRuntimeCapabilities.DeveloperVersion ? "开发测试配装" : "";
        for (int i = 0; i < entryArt.Length && i < keys.Count; i++)
        {
            ShowArt(entryArt[i], keys[i]);
            var image = entryBackgrounds[i];
            image.sprite = paperButton;
            image.type = Image.Type.Sliced;
            image.color = i == selected ? Sea : Color.white;
            image.GetComponentInChildren<TextMeshProUGUI>().color = i == selected ? Paper : Ink;
            var artWell = image.transform.Find("ArtWell");
            if (artWell != null)
            {
                artWell.GetComponent<Image>().color = i == selected ? new Color32(244, 225, 183, 255) : Mist;
            }
            var outline = image.GetComponent<Outline>();
            if (outline != null)
            {
                outline.enabled = false;
            }
        }

        ShowArt(detailArt, keys[selected]);
        for (int i = 0; i < tabBackgrounds.Length; i++)
        {
            var image = tabBackgrounds[i];
            image.sprite = paperButton;
            image.type = Image.Type.Sliced;
            image.color = i == tab ? Gold : new Color32(224, 231, 220, 255);
            image.GetComponentInChildren<TextMeshProUGUI>().color = Ink;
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

        Region(card.Find("DetailArtSlot"), 0.655f, 0.52f, 0.955f, 0.754f);
        Region(card.Find("Showcase"), 0.635f, 0.507f, 0.977f, 0.766f);
        Region(card.Find("HeaderCoinIcon"), 0.397f, 0.901f, 0.423f, 0.955f);
        Region(card.Find("HeaderCrystalIcon"), 0.587f, 0.901f, 0.613f, 0.955f);
        for (int i = 0; i < entryArt.Length; i++)
        {
            if (entryArt[i] == null) continue;
            Region(entryArt[i].transform.parent, 0.025f, 0.14f, 0.338f, 0.86f);
            Region(entryBackgrounds[i].transform.Find("ArtWell"), 0.018f, 0.10f, 0.345f, 0.90f);
            var title = entryBackgrounds[i].GetComponentInChildren<TextMeshProUGUI>(true);
            Region(title.transform, 0.373f, 0.08f, 0.974f, 0.92f);
            title.fontSizeMax = compact ? 25 : 28;
            title.fontSizeMin = 19;
            title.fontSize = title.fontSizeMax;
            title.alignment = TextAlignmentOptions.MidlineLeft;
            title.lineSpacing = 4;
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
        var root = card.GetComponent<Image>();
        root.sprite = paperButton;
        root.type = Image.Type.Sliced;
        root.color = Color.white;
        foreach (string name in new[] { "LedgerTopRule", "LedgerDivider", "LedgerKit", "LedgerArtRule", "DetailMark", "LoadoutPaper" })
        {
            var old = card.Find(name);
            if (old != null) old.gameObject.SetActive(false);
        }

        Plate(card, "SupplyHeader", Ink, 0.012f, 0.873f, 0.988f, 0.988f);
        Plate(card, "SupplyDisplay", Sea, 0.617f, 0.021f, 0.988f, 0.865f);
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
                var art = icon.GetComponent<RawImage>() ?? icon.gameObject.AddComponent<RawImage>();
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
        image.sprite = paperButton;
        image.type = Image.Type.Sliced;
        image.color = color;
        image.raycastTarget = false;
        image.transform.SetAsFirstSibling();
        Region(image.transform, x, y, x1, y1);
    }

    public void StyleActions(Button close, Button upgrade, Button purchase, Button crystals, Button equip, Button trial,
        TextMeshProUGUI title, TextMeshProUGUI description, TextMeshProUGUI kit, TextMeshProUGUI message)
    {
        ActionStyle(close, tealButton, Sea, Paper);
        ActionStyle(upgrade, paperButton, Gold, Ink);
        ActionStyle(purchase, paperButton, Gold, Ink);
        ActionStyle(crystals, paperButton, Mist, Ink);
        ActionStyle(equip, paperButton, Gold, Ink);
        ActionStyle(trial, paperButton, Mist, Ink);
        title.color = description.color = Paper;
        title.fontSize = title.fontSizeMax = 37;
        title.fontSizeMin = 27;
        title.fontStyle = FontStyles.Bold;
        description.fontSize = description.fontSizeMax = 25;
        description.fontSizeMin = 20;
        description.lineSpacing = 5;
        description.alignment = TextAlignmentOptions.TopLeft;
        kit.color = Ink;
        kit.fontSize = kit.fontSizeMax = 24;
        kit.fontSizeMin = 19;
        message.color = Paper;
        var arrow = close.transform.Find("BackArrow");
        if (arrow != null) arrow.GetComponent<Graphic>().color = Paper;
    }

    private static void ActionStyle(Button button, Sprite sprite, Color background, Color foreground)
    {
        var image = button.GetComponent<Image>();
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.color = background;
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
        // The source artwork crosses the nominal grid at the tool bag / lantern boundary.
        // Use the actual illustration bounds so the featured lantern never includes its neighbour.
        if (index == 8) return new Rect(29f / 1254f, 322f / 1254f, 326f / 1254f, 283f / 1254f);
        if (index == 9) return new Rect(390f / 1254f, 315f / 1254f, 197f / 1254f, 312f / 1254f);
        return new Rect(index % 4 * 0.25f + 0.0125f, (3 - index / 4) * 0.25f + 0.0125f, 0.225f, 0.225f);
    }
}
