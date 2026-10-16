using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Coastal shop artwork and selection styling; purchasing stays in BeachShopUI.</summary>
public sealed class BeachShopPresentation : MonoBehaviour
{
    [SerializeField] private Texture2D[] weaponPictures;
    [SerializeField] private Texture2D equipmentAtlas;
    [SerializeField] private RawImage[] entryArt;
    [SerializeField] private RawImage detailArt;
    [SerializeField] private Image[] entryBackgrounds, tabBackgrounds;
    [SerializeField] private Sprite paperButton, tealButton;
    [SerializeField] private TextMeshProUGUI coinAmount, crystalAmount, version;
    private static readonly Color Ink = new Color32(15, 49, 68, 255);
    public void Render(BeachProgress wallet, IList<int> keys, int selected, int tab)
    {
        coinAmount.text = "金币 " + wallet.Coins; crystalAmount.text = "海晶 " + wallet.Crystals;
        version.text = BeachRuntimeCapabilities.DeveloperVersion ? "开发测试配装" : "";
        for (int i = 0; i < entryArt.Length && i < keys.Count; i++)
        {
            ShowArt(entryArt[i], keys[i]);
            var image = entryBackgrounds[i]; image.sprite = paperButton; image.color = i == selected ? new Color(.74f,.94f,1f) : Color.white;
            var outline = image.GetComponent<Outline>(); if (outline != null) outline.enabled = i == selected;
        }
        ShowArt(detailArt, keys[selected]);
        for (int i = 0; i < tabBackgrounds.Length; i++)
        {
            var image = tabBackgrounds[i]; image.sprite = i == tab ? tealButton : paperButton;
            image.GetComponentInChildren<TextMeshProUGUI>().color = i == tab ? Color.white : Ink;
            var outline = image.GetComponent<Outline>(); if (outline != null) outline.enabled = i == tab;
        }
    }
    private void ShowArt(RawImage image, int key)
    {
        if (key < 100 && weaponPictures != null && key < weaponPictures.Length)
        { image.texture = weaponPictures[key]; image.uvRect = new Rect(0,0,1,1); }
        else
        {
            int id = key >= 200 ? BeachLoadoutCatalog.ContractItem(key - 200) : key - 100;
            image.texture = equipmentAtlas; image.uvRect = Cell(id);
        }
        var fit = image.GetComponent<AspectRatioFitter>();
        if (fit != null) fit.aspectRatio = key < 100 ? 2f : 1f;
        image.color = Color.white;
    }
    public static Rect Cell(int index) => new Rect(index % 4 * .25f + .0125f, (3 - index / 4) * .25f + .0125f, .225f, .225f);
}
