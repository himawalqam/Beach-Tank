using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class BeachCoastShopPresentationSetup
{
    private static readonly Color Ink = new Color32(15, 49, 68, 255);
    private static Sprite paper;
    private static Sprite teal;
    private static Texture2D atlas;
    private static TMP_FontAsset font;

    private static void Set(Object target, string name, Object value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(name).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Array(Object target, string name, Object[] values)
    {
        var so = new SerializedObject(target);
        var p = so.FindProperty(name);
        p.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static T[] All<T>(Scene s) where T : Component => s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();

    private static void Region(Transform t, float x, float y, float x1, float y1) => BeachUILayout.Region((RectTransform)t, new Vector2(x, y), new Vector2(x1, y1));

    public static string Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        AssetDatabase.Refresh();
        foreach (string path in Directory.GetFiles("Assets/UI/Beach/Shop", "*.png"))
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
        }

        paper = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Beach/Mobile/PaperFrame.png");
        teal = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Beach/Mobile/TealButton.png");
        atlas = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/Beach/Shop/CoastalShopIcons-v1.png");
        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BeachGameSetup.FontPath);
        var original = SceneManager.GetActiveScene();
        bool refresh = BeachTouchHitArea.SuspendEditorRefresh;
        BeachTouchHitArea.SuspendEditorRefresh = true;
        int returns = 0;
        try
        {
            foreach (string path in new[] { BeachHubSetup.HubPath, "Assets/Scenes/SampleScene.unity" })
            {
                var scene = SceneManager.GetSceneByPath(path);
                bool opened = !scene.IsValid() || !scene.isLoaded;
                if (opened)
                {
                    scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                }

                try
                {
                    Directory.CreateDirectory("Temp/CoastShopBefore-20261016");
                    EditorSceneManager.SaveScene(scene, "Temp/CoastShopBefore-20261016/" + Path.GetFileName(path), true);
                    foreach (var shop in All<BeachShopUI>(scene))
                    {
                        StyleShop(shop);
                    }

                    foreach (var dossier in All<BeachCharacterProfileUI>(scene))
                    {
                        var close = (Button)new SerializedObject(dossier).FindProperty("close").objectReferenceValue;
                        StyleButton(close);
                        BackArrow(close);
                        Region(close.transform, 0.82f, 0.88f, 0.97f, 0.965f);
                        returns++;
                    }

                    foreach (var button in All<Button>(scene))
                    {
                        if (button.GetComponentInParent<BeachShopUI>() != null && button.transform.IsChildOf(All<BeachShopUI>(scene).First().transform.Find("SafeArea/ShopPanel")))
                        {
                            continue;
                        }

                        var label = button.GetComponentInChildren<TextMeshProUGUI>(true);
                        if (label == null) continue;
                        string text = label.text;
                        if (text == "返回" || text == "返回营地" || text == "返回主页" || text == "返回角色收藏" || text == "关闭档案")
                        {
                            StyleButton(button);
                            BackArrow(button);
                            returns++;
                        }
                    }

                    if (path.EndsWith("SampleScene.unity"))
                    {
                        var models = Enumerable.Range(0, 5).Select(i => AssetDatabase.LoadAssetAtPath<GameObject>(BeachStylizedGunSetup.Output + new[] { "CoastalRifle", "SurfSMG", "CoralShotgun", "CoastalPrecision", "TidalElectric" }[i] + ".prefab")).ToArray();
                        foreach (var player in All<PlayerController>(scene))
                        {
                            BeachStylizedGunSetup.Bind(player.gameObject, models);
                        }
                    }

                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
                finally
                {
                    if (opened)
                    {
                        EditorSceneManager.CloseScene(scene, true);
                    }
                }
            }
        }
        finally
        {
            if (original.IsValid() && original.isLoaded)
            {
                SceneManager.SetActiveScene(original);
            }

            BeachTouchHitArea.SuspendEditorRefresh = refresh;
        }

        return "Reference shop art and three-column layout installed; " + returns + " paper back buttons styled; gameplay controls untouched.";
    }

    private static void StyleShop(BeachShopUI shop)
    {
        var so = new SerializedObject(shop);
        var panel = (GameObject)so.FindProperty("panel").objectReferenceValue;
        var card = panel.transform.Find("Card");
        foreach (string name in new[] {
            "CoastalFrame",
            "PalmLogo",
            "HeaderCrystal",
            "HeaderVersion",
            "HeaderCoinIcon",
            "HeaderCrystalIcon",
            "HeaderLine",
            "ShelfLine",
            "CurrentLine",
            "DetailPanel",
            "DetailArtSlot",
            "DetailMark",
            "Backdrop"
        })
        {
            var old = card.Find(name) ?? panel.transform.Find(name);
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }
        }

        var backdrop = Raw(
            "Backdrop",
            panel.transform,
            AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/Beach/BeachLobbyBackground.png")
        );
        Region(backdrop.transform, 0, 0, 1, 1);
        backdrop.transform.SetAsFirstSibling();
        var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/UI/Beach/Shop/BackdropBlur.mat");
        if (mat == null)
        {
            mat = new Material(Shader.Find("Beach/Shop Backdrop Blur"));
            AssetDatabase.CreateAsset(mat, "Assets/UI/Beach/Shop/BackdropBlur.mat");
        }

        backdrop.material = mat;
        card.GetComponent<Image>().color = Color.clear;
        var frame = Raw("CoastalFrame", card, AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/Beach/Shop/CoastalShopFrame-v1.png"));
        Region(frame.transform, -0.012f, -0.02f, 1.012f, 1.05f);
        frame.transform.SetAsFirstSibling();
        var detail = Image("DetailPanel", card, paper);
        detail.color = new Color(1, 1, 1, 0.7f);
        Region(detail.transform, 0.682f, 0.025f, 0.977f, 0.837f);
        detail.transform.SetSiblingIndex(1);
        var watermark = Raw("Watermark", detail.transform, atlas);
        watermark.uvRect = BeachShopPresentation.Cell(15);
        watermark.color = new Color(0.65f, 0.8f, 0.85f, 0.08f);
        Region(watermark.transform, 0.1f, 0.22f, 0.95f, 0.93f);
        Line("HeaderLine", card, 0.027f, 0.85f, 0.973f, 0.852f);
        Line("ShelfLine", card, 0.201f, 0.135f, 0.202f, 0.837f);
        Line("CurrentLine", card, 0.03f, 0.13f, 0.67f, 0.132f);
        Icon("PalmLogo", card, 15, 0.03f, 0.867f, 0.08f, 0.95f);
        var title = card.Find("Title").GetComponent<TextMeshProUGUI>();
        Text(title, 42, 30);
        title.fontStyle = FontStyles.Bold;
        var wallet = (TextMeshProUGUI)so.FindProperty("wallet").objectReferenceValue;
        Text(wallet, 26, 20);
        Icon("HeaderCoinIcon", card, 13, 0.277f, 0.89f, 0.301f, 0.938f);
        Icon("HeaderCrystalIcon", card, 14, 0.442f, 0.89f, 0.468f, 0.938f);
        var crystal = Label("HeaderCrystal", card, "海晶 0", 26, 20);
        Region(crystal.transform, 0.47f, 0.865f, 0.59f, 0.955f);
        var version = Label("HeaderVersion", card, "", 24, 19);
        Region(version.transform, 0.625f, 0.865f, 0.815f, 0.955f);
        var entries = Values<Button>(so, "entries");
        var tabs = Values<Button>(so, "tabs");
        foreach (var button in entries.Concat(tabs).Concat(new[] { "close", "upgrade", "coinPurchase", "crystalPurchase", "equip", "trial" }.Select(n => (Button)so.FindProperty(n).objectReferenceValue)))
        {
            StyleButton(button);
        }

        var entryArt = new RawImage[entries.Length];
        for (int i = 0; i < entries.Length; i++)
        {
            var b = entries[i];
            var t = b.GetComponentInChildren<TextMeshProUGUI>();
            Text(t, 26, 17);
            t.enableWordWrapping = false;
            Region(t.transform, 0.425f, 0.1f, 0.97f, 0.91f);
            var old = b.transform.Find("ArtSlot");
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }

            var slot = new GameObject("ArtSlot", typeof(RectTransform)).transform;
            slot.SetParent(b.transform, false);
            Region(slot, 0.035f, 0.08f, 0.415f, 0.92f);
            entryArt[i] = Raw("Artwork", slot, null);
            var fit = entryArt[i].gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            var outline = b.GetComponent<Outline>() ?? b.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.25f, 0.85f, 1f, 0.95f);
            outline.effectDistance = new Vector2(2, -2);
            outline.enabled = false;
        }

        for (int i = 0; i < tabs.Length; i++)
        {
            var b = tabs[i];
            var t = b.GetComponentInChildren<TextMeshProUGUI>();
            Text(t, 29, 18);
            t.enableWordWrapping = false;
            Region(t.transform, 0.35f, 0.08f, 0.97f, 0.92f);
            var old = b.transform.Find("CategoryIcon");
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }

            Icon("CategoryIcon", b.transform, 10 + i, 0.055f, 0.15f, 0.31f, 0.85f);
            var outline = b.GetComponent<Outline>() ?? b.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.98f, 0.78f, 0.27f, 0.8f);
            outline.effectDistance = new Vector2(2, -2);
            outline.enabled = false;
        }

        var artSlot = new GameObject("DetailArtSlot", typeof(RectTransform)).transform;
        artSlot.SetParent(card, false);
        Region(artSlot, 0.702f, 0.484f, 0.961f, 0.728f);
        var art = Raw("Artwork", artSlot, null);
        var artFit = art.gameObject.AddComponent<AspectRatioFitter>();
        artFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        var mark = new GameObject("DetailMark", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        mark.transform.SetParent(card, false);
        mark.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Beach/Mobile/Aim.png");
        mark.color = new Color(0.4f, 0.48f, 0.52f, 0.7f);
        mark.raycastTarget = false;
        Region(mark.transform, 0.687f, 0.752f, 0.71f, 0.79f);
        var header = (TextMeshProUGUI)so.FindProperty("itemTitle").objectReferenceValue;
        Text(header, 36, 27);
        header.fontStyle = FontStyles.Bold;
        Text((TextMeshProUGUI)so.FindProperty("itemDetail").objectReferenceValue, 24, 17);
        Text((TextMeshProUGUI)so.FindProperty("equippedLabel").objectReferenceValue, 23, 18);
        Text((TextMeshProUGUI)so.FindProperty("message").objectReferenceValue, 17, 14);
        var close = (Button)so.FindProperty("close").objectReferenceValue;
        BackArrow(close);
        var upgrade = (Button)so.FindProperty("upgrade").objectReferenceValue;
        var upgradeOutline = upgrade.GetComponent<Outline>() ?? upgrade.gameObject.AddComponent<Outline>();
        upgradeOutline.effectColor = new Color(0.25f, 0.8f, 1f, 0.7f);
        upgradeOutline.effectDistance = new Vector2(2, -2);
        var presentation = shop.GetComponent<BeachShopPresentation>() ?? shop.gameObject.AddComponent<BeachShopPresentation>();
        Array(
            presentation,
            "weaponPictures",
            Enumerable.Range(0, BeachWeaponCatalog.Count).Select(i => (Object)AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/Beach/Shop/Weapon" + i + ".png")).ToArray()
        );
        Set(presentation, "equipmentAtlas", atlas);
        Array(presentation, "entryArt", entryArt);
        Set(presentation, "detailArt", art);
        Array(presentation, "entryBackgrounds", entries.Select(b => (Object)b.GetComponent<Image>()).ToArray());
        Array(presentation, "tabBackgrounds", tabs.Select(b => (Object)b.GetComponent<Image>()).ToArray());
        Set(presentation, "paperButton", paper);
        Set(presentation, "tealButton", teal);
        Set(presentation, "coinAmount", wallet);
        Set(presentation, "crystalAmount", crystal);
        Set(presentation, "version", version);
        shop.Layout();
    }

    private static T[] Values<T>(SerializedObject so, string name) where T : Object
    {
        var p = so.FindProperty(name);
        return Enumerable.Range(0, p.arraySize).Select(i => (T)p.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
    }

    private static void StyleButton(Button b)
    {
        var variant = b.GetComponent<BeachUIVariant>();
        if (variant != null)
        {
            Object.DestroyImmediate(variant);
        }

        foreach (var child in b.GetComponentsInChildren<Image>(true).Where(i => i.gameObject != b.gameObject).ToArray())
        {
            Object.DestroyImmediate(child.gameObject);
        }

        var image = b.GetComponent<Image>();
        image.sprite = paper;
        image.type = UnityEngine.UI.Image.Type.Sliced;
        image.color = Color.white;
        var colors = b.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.85f, 0.96f, 1f);
        colors.pressedColor = new Color(0.67f, 0.86f, 0.92f);
        colors.disabledColor = new Color(0.65f, 0.69f, 0.7f, 0.9f);
        b.colors = colors;
        var t = b.GetComponentInChildren<TextMeshProUGUI>(true);
        Text(t, 27, 17);
        t.enableWordWrapping = false;
        t.alignment = TextAlignmentOptions.Center;
        Region(t.transform, 0.055f, 0.08f, 0.945f, 0.92f);
    }

    private static void BackArrow(Button b)
    {
        var old = b.transform.Find("BackArrow");
        if (old != null)
        {
            Object.DestroyImmediate(old.gameObject);
        }

        var arrow = new GameObject("BackArrow", typeof(RectTransform), typeof(BeachBackArrowGraphic)).GetComponent<BeachBackArrowGraphic>();
        arrow.transform.SetParent(b.transform, false);
        arrow.color = new Color(0.44f, 0.49f, 0.5f);
        arrow.raycastTarget = false;
        Region(arrow.transform, 0.12f, 0.23f, 0.31f, 0.77f);
        var t = b.GetComponentInChildren<TextMeshProUGUI>(true);
        if (t.text != "返回营地" && t.text != "返回主页")
        {
            t.text = "返回";
        }

        Region(t.transform, 0.34f, 0.08f, 0.94f, 0.92f);
    }

    private static void Text(TextMeshProUGUI t, float size, float min)
    {
        t.font = font;
        t.color = Ink;
        t.enableAutoSizing = true;
        t.fontSize = size;
        t.fontSizeMin = min;
        t.fontSizeMax = size;
        t.enableWordWrapping = true;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        t.margin = Vector4.zero;
    }

    private static TextMeshProUGUI Label(string name, Transform parent, string text, float size, float min)
    {
        var t = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        t.transform.SetParent(parent, false);
        Text(t, size, min);
        t.text = text;
        t.alignment = TextAlignmentOptions.MidlineLeft;
        return t;
    }

    private static Image Image(string name, Transform parent, Sprite sprite)
    {
        var i = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        i.transform.SetParent(parent, false);
        i.sprite = sprite;
        i.type = UnityEngine.UI.Image.Type.Sliced;
        i.raycastTarget = false;
        return i;
    }

    private static RawImage Raw(string name, Transform parent, Texture texture)
    {
        var r = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        r.transform.SetParent(parent, false);
        r.texture = texture;
        r.raycastTarget = false;
        Region(r.transform, 0, 0, 1, 1);
        return r;
    }

    private static void Icon(string name, Transform parent, int index, float x, float y, float x1, float y1)
    {
        var slot = new GameObject(name, typeof(RectTransform)).transform;
        slot.SetParent(parent, false);
        Region(slot, x, y, x1, y1);
        var r = Raw("Artwork", slot, atlas);
        r.uvRect = BeachShopPresentation.Cell(index);
        var fit = r.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fit.aspectRatio = 1;
    }

    private static void Line(string name, Transform parent, float x, float y, float x1, float y1)
    {
        var i = Image(name, parent, null);
        i.color = new Color(0.52f, 0.55f, 0.53f, 0.3f);
        Region(i.transform, x, y, x1, y1);
    }
}
