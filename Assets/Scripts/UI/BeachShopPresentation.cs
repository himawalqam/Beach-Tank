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
            image.color = i == selected ? new Color(0.84f, 0.95f, 0.93f) : Color.white;
            var outline = image.GetComponent<Outline>();
            if (outline != null)
            {
                outline.enabled = i == selected;
            }
        }

        ShowArt(detailArt, keys[selected]);
        for (int i = 0; i < tabBackgrounds.Length; i++)
        {
            var image = tabBackgrounds[i];
            image.sprite = i == tab ? tealButton : paperButton;
            image.GetComponentInChildren<TextMeshProUGUI>().color = i == tab ? Color.white : Ink;
            var outline = image.GetComponent<Outline>();
            if (outline != null)
            {
                outline.enabled = false;
            }
        }
    }

    public void Layout(Transform card, bool compact = false)
    {
        Region(card.Find("DetailArtSlot"), 0.705f, 0.545f, 0.949f, 0.762f);
        Region(card.Find("DetailMark"), 0.681f, 0.793f, 0.698f, 0.824f);
        for (int i = 0; i < entryArt.Length; i++)
        {
            if (entryArt[i] == null) continue;
            Region(entryArt[i].transform.parent, 0.07f, compact ? 0.53f : 0.41f, 0.93f, 0.95f);
            var title = entryBackgrounds[i].GetComponentInChildren<TextMeshProUGUI>(true);
            Region(title.transform, 0.055f, compact ? 0.08f : 0.075f, 0.945f, compact ? 0.49f : 0.37f);
            title.fontSizeMax = compact ? 21 : 23;
            title.fontSizeMin = compact ? 15 : 17;
            title.fontSize = title.fontSizeMax;
            title.alignment = TextAlignmentOptions.Center;
        }

        for (int i = 0; i < tabBackgrounds.Length; i++)
        {
            var title = tabBackgrounds[i].GetComponentInChildren<TextMeshProUGUI>(true);
            Region(title.transform, 0.24f, 0.1f, 0.96f, 0.9f);
            title.fontSizeMax = 25;
            title.fontSizeMin = 18;
            Region(tabBackgrounds[i].transform.Find("CategoryIcon"), 0.06f, 0.2f, 0.2f, 0.8f);
        }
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
