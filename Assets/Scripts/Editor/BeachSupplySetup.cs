using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Incremental upgrade of the existing loop and Canvas. Never rebuilds the environment.
/// </summary>
public static class BeachSupplySetup
{
    private static readonly Color Ink = new Color32(34, 76, 96, 255);
    private static readonly Color Sand = new Color32(255, 247, 223, 255);
    private static readonly Color Sea = new Color32(42, 145, 180, 255);
    private static readonly Color Coral = new Color32(242, 129, 116, 255);
    private static TMP_FontAsset font;

    [MenuItem("Tools/Beach Game/Upgrade Supply and Illustrated UI (No Play Mode)")]
    private static void Menu() => Debug.Log(Install());

    public static string Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required.");
        var owner = UnityEngine.Object.FindObjectOfType<BeachRunController>();
        var player = UnityEngine.Object.FindObjectOfType<PlayerController>();
        var root = GameObject.Find("BeachGameUI");
        if (owner == null || player == null || root == null)
        {
            throw new InvalidOperationException("Install the existing beach loop first.");
        }

        Undo.IncrementCurrentGroup();
        int undo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Upgrade Beach Supplies and UI");
        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BeachGameSetup.FontPath);
        var texture = (TextureImporter)AssetImporter.GetAtPath("Assets/UI/Beach/BeachPanelIllustrated.png");
        texture.textureType = TextureImporterType.Sprite;
        texture.spriteImportMode = SpriteImportMode.Single;
        texture.alphaIsTransparency = true;
        texture.mipmapEnabled = false;
        texture.isReadable = false;
        texture.maxTextureSize = 1024;
        texture.textureCompression = TextureImporterCompression.Compressed;
        texture.SaveAndReimport();
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(texture.assetPath);
        var safe = root.transform.Find("SafeArea");
        var hud = safe.Find("GameplayHUD");
        var view = root.GetComponent<BeachRunUI>();
        var supplyPanel = safe.Find("SupplyPanel");
        if (supplyPanel == null)
        {
            var shade = Image("SupplyPanel", safe, new Color(0.14f, 0.44f, 0.58f, 0.68f), true);
            Stretch(shade.rectTransform);
            supplyPanel = shade.transform;
            var card = Image("Card", supplyPanel, Sand, true);
            Place(card.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(840, 490));
            var title = Label("Title", card.transform, "海风奇遇", 42, Ink);
            Place(title.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -66), new Vector2(710, 64));
            var detail = Label("Subtitle", card.transform, "免费补给或本局广告能力 · 选一项继续战斗", 22, Sea);
            Place(detail.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -120), new Vector2(730, 60));
            var buttons = new Button[3];
            var labels = new TextMeshProUGUI[3];
            for (int i = 0; i < 3; i++)
            {
                buttons[i] = Button(
                    "Supply" + i,
                    card.transform,
                    i == 2 ? Coral : Sea,
                    new Vector2((i - 1) * 248, -36),
                    new Vector2(230, 224)
                );
                labels[i] = buttons[i].GetComponentInChildren<TextMeshProUGUI>();
                labels[i].fontSize = 30;
            }

            labels[0].text = "弹药补给\n<size=80%>备弹 +" + BeachEconomy.AmmoRefillAmount + "\n" + BeachEconomy.AmmoCost + " 金币</size>";
            labels[1].text = "清凉急救\n<size=80%>生命 +30\n免费领取</size>";
            labels[2].text = "海水疗愈\n<size=80%>水中慢速回血\n观看广告 · 仅本局</size>";
            SetArray(view, "supplyButtons", buttons);
            SetArray(view, "supplyLabels", labels);
            Set(view, "supplyDetail", detail);
        }

        Set(view, "supplyPanel", supplyPanel.gameObject);
        var supplyCard = supplyPanel.Find("Card");
        var skip = supplyCard.Find("Skip");
        if (skip == null)
        {
            skip = Button("Skip", supplyCard, Sea, new Vector2(0, -184), new Vector2(280, 42)).transform;
        }

        skip.GetComponentInChildren<TextMeshProUGUI>().text = "暂不领取";
        skip.GetComponentInChildren<TextMeshProUGUI>().fontSize = 22;
        Set(view, "skipSupplyButton", skip.GetComponent<Button>());
        var hint = hud.Find("SupplyHint");
        if (hint == null)
        {
            var label = Label("SupplyHint", hud, "水下回血未解锁 · 寻找光束补给", 19, Ink);
            hint = label.transform;
            Place(label.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 200), new Vector2(560, 62));
        }

        Set(view, "supplyHint", hint.GetComponent<TextMeshProUGUI>());
        hint.GetComponent<TextMeshProUGUI>().color = Sand;
        var hintShadow = hint.GetComponent<Shadow>();
        if (hintShadow == null)
        {
            hintShadow = Undo.AddComponent<Shadow>(hint.gameObject);
        }

        hintShadow.effectColor = new Color(0.05f, 0.2f, 0.3f, 0.9f);
        hintShadow.effectDistance = new Vector2(1, -1);
        var status = safe.Find("SaveStatus");
        if (status == null)
        {
            var label = Label("SaveStatus", safe, "", 19, Sand);
            status = label.transform;
            Place(label.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 56), new Vector2(1100, 42));
        }

        Set(view, "saveStatus", status.GetComponent<TextMeshProUGUI>());
        var adCard = safe.Find("AdPlaceholderPanel/Card");
        var simulate = adCard.Find("SimulateCompleted");
        if (simulate == null)
        {
            simulate = Button("SimulateCompleted", adCard, Sea, new Vector2(0, -70), new Vector2(350, 60)).transform;
        }

        simulate.GetComponentInChildren<TextMeshProUGUI>().text = "Editor：模拟完整观看";
        Set(view, "simulateAdButton", simulate.GetComponent<Button>());
        simulate.gameObject.SetActive(false);
        var adDetail = adCard.Find("Subtitle").GetComponent<TextMeshProUGUI>();
        Set(view, "adDetail", adDetail);
        adDetail.rectTransform.sizeDelta = new Vector2(730, 70);
        Place(adCard.Find("AdMark").GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0, 35), new Vector2(220, 75));
        adCard.Find("AdMark").GetComponent<TextMeshProUGUI>().fontSize = 60;
        foreach (string name in new[] { "StartPanel", "UpgradePanel", "PausePanel", "ResultPanel", "AdPlaceholderPanel", "SupplyPanel" })
        {
            var card = safe.Find(name + "/Card");
            Undo.RecordObject(card.GetComponent<Image>(), "Apply illustrated panel");
            card.GetComponent<Image>().color = Color.clear;
            var shadow = card.GetComponent<Shadow>();
            if (shadow != null)
            {
                Undo.RecordObject(shadow, "Disable old shadow");
                shadow.enabled = false;
            }

            var sun = card.Find("Sun");
            if (sun != null)
            {
                Undo.RecordObject(sun.gameObject, "Use illustrated sun");
                sun.gameObject.SetActive(false);
            }

            var art = card.Find("IllustratedFrame");
            if (art == null)
            {
                art = Image("IllustratedFrame", card, Color.white, false).transform;
            }

            var image = art.GetComponent<Image>();
            Undo.RecordObject(image, "Set beach panel sprite");
            image.sprite = sprite;
            image.type = UnityEngine.UI.Image.Type.Simple;
            Place(image.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(1000, 620));
            art.SetAsFirstSibling();
        }

        safe.Find("UpgradePanel/Card/Subtitle").GetComponent<TextMeshProUGUI>().text = "免费选一项 · 强化持续本局 · 弹药不会自动补满";
        var combat = player.GetComponent<PlayerCombat>();
        var health = player.GetComponent<Health>();
        var refuge = player.GetComponent<PlayerWaterRefuge>();
        Number(health, "maxHealth", 100);
        Number(combat, "maxAmmo", 30);
        Number(combat, "initialReserveAmmo", 150);
        hud.Find("HealthPanel/HealthTMP").GetComponent<TextMeshProUGUI>().text = "100 <size=55%>/ 100</size>";
        hud.Find("CombatHUD/AmmoValue").GetComponent<TextMeshProUGUI>().text = "30<size=60%> / 30 · 备弹 150</size>";
        // Match the combat label's readable beach palette, including runtime refresh.
        var ammoLabel = hud.Find("CombatHUD/AmmoValue").GetComponent<TextMeshProUGUI>();
        ammoLabel.color = Sand;
        var supplies = owner.GetComponent<BeachSupplyDirector>();
        if (supplies == null)
        {
            supplies = Undo.AddComponent<BeachSupplyDirector>(owner.gameObject);
        }

        var ads = owner.GetComponent<BeachRewardedAds>();
        if (ads == null)
        {
            ads = Undo.AddComponent<BeachRewardedAds>(owner.gameObject);
        }

        Set(owner, "supplies", supplies);
        Set(owner, "ads", ads);
        Set(supplies, "owner", owner);
        Set(supplies, "player", player);
        Set(supplies, "combat", combat);
        Set(supplies, "waterZone", refuge.WaterZone);
        Set(supplies, "arena", refuge.Arena);
        Set(supplies, "beamMaterial", AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/HitscanFeedback.mat"));
        supplyPanel.gameObject.SetActive(false);
        status.SetAsLastSibling();
        safe.Find("AdPlaceholderPanel").SetAsLastSibling();
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Undo.CollapseUndoOperations(undo);
        return "Incremental supply UI installed; HP100 / magazine30 / reserve150. Terrain and navigation untouched.";
    }

    private static Image Image(string name, Transform parent, Color tint, bool raycast)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Undo.RegisterCreatedObjectUndo(go, "Add Beach UI");
        var image = go.GetComponent<Image>();
        image.color = tint;
        image.raycastTarget = raycast;
        return image;
    }

    private static TextMeshProUGUI Label(string name, Transform parent, string text, float size, Color tint)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        Undo.RegisterCreatedObjectUndo(go, "Add Beach text");
        var label = go.GetComponent<TextMeshProUGUI>();
        label.font = font;
        label.text = text;
        label.fontSize = size;
        label.color = tint;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        label.enableAutoSizing = false;
        return label;
    }

    private static Button Button(string name, Transform parent, Color tint, Vector2 position, Vector2 size)
    {
        var image = Image(name, parent, tint, true);
        image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        image.type = UnityEngine.UI.Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 0.2f;
        Place(image.rectTransform, new Vector2(0.5f, 0.5f), position, size);
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var shadow = image.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0.08f, 0.26f, 0.34f, 0.24f);
        shadow.effectDistance = new Vector2(0, -4);
        var label = Label("Label", image.transform, "补给", 26, Sand);
        Stretch(label.rectTransform);
        label.rectTransform.offsetMin = new Vector2(10, 10);
        label.rectTransform.offsetMax = new Vector2(-10, -10);
        return button;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        Undo.RecordObject(rect, "Place Beach UI");
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void Set(UnityEngine.Object target, string property, UnityEngine.Object value)
    {
        Undo.RecordObject(target, "Wire supplies");
        var so = new SerializedObject(target);
        so.FindProperty(property).objectReferenceValue = value;
        so.ApplyModifiedProperties();
    }

    private static void Number(UnityEngine.Object target, string property, int value)
    {
        Undo.RecordObject(target, "Tune finite supplies");
        var so = new SerializedObject(target);
        var p = so.FindProperty(property);
        if (p.propertyType == SerializedPropertyType.Integer)
        {
            p.intValue = value;
        }
        else
        {
            p.floatValue = value;
        }

        so.ApplyModifiedProperties();
    }

    private static void SetArray(UnityEngine.Object target, string property, UnityEngine.Object[] values)
    {
        Undo.RecordObject(target, "Wire supply choices");
        var so = new SerializedObject(target);
        var p = so.FindProperty(property);
        p.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        so.ApplyModifiedProperties();
    }
}
