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
    public static readonly Color Paper = new Color32(244, 240, 225, 255);
    public static readonly Color Sea = new Color32(33, 87, 87, 255);
    public static readonly Color Stock = new Color32(232, 228, 210, 255);

    public void Render(BeachProgress wallet, IList<int> keys, int selected, int tab)
    {
        coinAmount.text = "金币 " + wallet.Coins;
        crystalAmount.text = "海晶 " + wallet.Crystals;
        version.text = BeachRuntimeCapabilities.DeveloperVersion ? "开发测试配装" : "";
        for (int i = 0; i < entryArt.Length && i < keys.Count; i++)
        {
            ShowArt(entryArt[i], keys[i]);
            var image = entryBackgrounds[i];
            image.sprite = null;
            image.color = i == selected ? Sea : Stock;
            image.GetComponentInChildren<TextMeshProUGUI>().color = i == selected ? Paper : Ink;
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
            image.sprite = null;
            image.color = i == tab ? Sea : Color.clear;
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
        Region(card.Find("DetailArtSlot"), 0.642f, 0.553f, 0.972f, 0.775f);
        Region(card.Find("DetailMark"), 0.642f, 0.54f, 0.972f, 0.542f);
        for (int i = 0; i < entryArt.Length; i++)
        {
            if (entryArt[i] == null) continue;
            Region(entryArt[i].transform.parent, 0.025f, 0.13f, 0.34f, 0.87f);
            var title = entryBackgrounds[i].GetComponentInChildren<TextMeshProUGUI>(true);
            Region(title.transform, 0.365f, 0.09f, 0.985f, 0.91f);
            title.fontSizeMax = compact ? 25 : 27;
            title.fontSizeMin = 19;
            title.fontSize = title.fontSizeMax;
            title.alignment = TextAlignmentOptions.MidlineLeft;
        }

        for (int i = 0; i < tabBackgrounds.Length; i++)
        {
            var title = tabBackgrounds[i].GetComponentInChildren<TextMeshProUGUI>(true);
            Region(title.transform, 0.04f, 0.1f, 0.96f, 0.9f);
            title.fontSizeMax = 27;
            title.fontSizeMin = 21;
        }

        Region(crystalAmount.transform, 0.61f, 0.895f, 0.765f, 0.957f);
        Region(version.transform, 0.30f, 0.9f, 0.39f, 0.95f);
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
