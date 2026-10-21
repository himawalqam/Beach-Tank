using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Targeted revision: preserve authored controls, world objects, audio and existing references.
/// </summary>
public static class BeachMobileReleaseSetup
{
    public static string Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        var hub = SceneManager.GetSceneByPath(BeachHubSetup.HubPath);
        if (!battle.isLoaded || !hub.isLoaded) throw new InvalidOperationException("Load both saved scenes first");
        var root = battle.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachRunUI>(true)).Single().transform;
        var hud = root.Find("SafeArea/GameplayHUD");
        hud.Find("HealthPanel/HealthTitle").gameObject.SetActive(false);
        var transition = hud.GetComponent<BeachUITransition>();
        if (transition == null)
        {
            transition = hud.gameObject.AddComponent<BeachUITransition>();
        }

        transition.ConfigureInput(true, true);
        foreach (var scene in new[] { battle, hub })
        {
            foreach (var loader in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachSceneLoader>(true)))
            {
                var shade = (GameObject)new SerializedObject(loader).FindProperty("arrivalShade").objectReferenceValue;
                if (shade == null) continue;
                var shadeTransition = shade.GetComponent<BeachUITransition>();
                if (shadeTransition == null)
                {
                    shadeTransition = shade.AddComponent<BeachUITransition>();
                }

                shadeTransition.ConfigureInput(false);
                foreach (var graphic in shade.GetComponentsInChildren<Graphic>(true))
                {
                    graphic.raycastTarget = false;
                }
            }
        }

        var magazine = hud.Find("CombatHUD");
        ((RectTransform)magazine).sizeDelta = new Vector2(440, 100);
        ((RectTransform)magazine).anchoredPosition = new Vector2(0, 70);
        Region(magazine.Find("AmmoValue"), 0.15f, 0.38f, 0.56f, 0.88f);
        Type(magazine.Find("AmmoValue"), 34, TextAlignmentOptions.MidlineLeft);
        var reserve = magazine.Find("ReserveValue");
        if (reserve == null)
        {
            reserve = UnityEngine.Object.Instantiate(magazine.Find("AmmoValue").gameObject, magazine, false).transform;
            reserve.name = "ReserveValue";
        }

        Region(reserve, 0.60f, 0.38f, 0.94f, 0.88f);
        Type(reserve, 27, TextAlignmentOptions.MidlineRight);
        reserve.GetComponent<TextMeshProUGUI>().text = "备弹 150";
        Wire(magazine.GetComponent<CombatHUD>(), "reserveLabel", reserve.GetComponent<TextMeshProUGUI>());
        Region(magazine.Find("FireMode"), 0.15f, 0.08f, 0.52f, 0.36f);
        Type(magazine.Find("FireMode"), 22, TextAlignmentOptions.MidlineLeft);
        Region(magazine.Find("ReloadLabel"), 0.55f, 0.08f, 0.94f, 0.36f);
        Type(magazine.Find("ReloadLabel"), 22, TextAlignmentOptions.MidlineRight);
        var hint = magazine.Find("Hint");
        if (hint != null)
        {
            hint.gameObject.SetActive(false);
        }

        var water = hud.Find("WaterRecoveryIcon") as RectTransform;
        if (water != null)
        {
            water.anchoredPosition = new Vector2(248, 66);
        }

        var adventure = hud.Find("AdventureHUD");
        var xp = (RectTransform)adventure.Find("ProgressPanel");
        xp.sizeDelta = new Vector2(250, 32);
        xp.anchoredPosition = new Vector2(145, -116);
        xp.GetComponent<Image>().color = new Color(0.045f, 0.12f, 0.16f, 0.65f);
        foreach (var label in xp.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            label.fontSize = 22;
            label.enableAutoSizing = false;
            label.text = "Lv.1   0 / 25 XP";
        }

        var xpTrack = (RectTransform)adventure.Find("XPTrack");
        xpTrack.sizeDelta = new Vector2(250, 5);
        xpTrack.anchoredPosition = new Vector2(145, -136);
        var feedback = adventure.Find("Feedback").GetComponent<TextMeshProUGUI>();
        feedback.fontSize = 23;
        feedback.rectTransform.anchoredPosition = new Vector2(0, -112);
        feedback.rectTransform.sizeDelta = new Vector2(720, 36);
        foreach (string panelName in new[] { "SupplyPanel", "RevivePanel", "ResultPanel", "AdPlaceholderPanel" })
        {
            var card = root.Find("SafeArea/" + panelName + "/Card");
            if (card == null) continue;
            Region(card.Find("Title"), 0.09f, 0.83f, 0.91f, 0.94f);
            Type(card.Find("Title"), 36, TextAlignmentOptions.Midline);
            foreach (var text in card.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                text.raycastTarget = false;
                text.enableAutoSizing = false;
                text.characterSpacing = 0;
                text.wordSpacing = 0;
            }
        }

        var rescue = root.Find("SafeArea/RevivePanel/Card");
        ((RectTransform)rescue).sizeDelta = new Vector2(580, 440);
        Region(rescue.Find("Countdown"), 0.05f, 0.64f, 0.95f, 0.80f);
        Region(rescue.Find("Subtitle"), 0.06f, 0.29f, 0.94f, 0.62f);
        Type(rescue.Find("Subtitle"), 25, TextAlignmentOptions.Midline);
        var skipSupply = root.Find("SafeArea/SupplyPanel/Card/Skip");
        if (skipSupply != null)
        {
            skipSupply.GetComponentInChildren<TextMeshProUGUI>().text = "暂不购买";
        }

        Catalog();
        foreach (var scene in new[] { battle, hub })
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        PlayerSettings.bundleVersion = "0.2.0";
        PlayerSettings.Android.bundleVersionCode = 3;
        AssetDatabase.SaveAssets();
        return "Responsive ammunition / compact XP / immediate HUD touch / nonblocking arrivals / six priced heroes installed";
    }

    private static void Catalog()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>("Assets/Gameplay/BeachCharacters.asset");
        var descriptions = new[] {
            "轻盈 · 冲刺冷却 2.8 秒",
            "潮涌 · 潮汐冷却 7.5 秒",
            "熟练 · 换弹时间 -22%",
            "寻宝 · 每 5 次击杀额外 1 金币",
            "重装 · 生命 +30% · 电磁范围 +25%",
            "灵巧 · 移速 +12% · 生命 -5%"
        };
        for (int i = 0; i < catalog.characters.Length; i++)
        {
            var entry = catalog.characters[i];
            entry.specialty = descriptions[i];
            entry.dashTitle = i == 4 ? "推进" : "冲刺";
            entry.novaTitle = i == 4 ? "电磁" : "潮汐";
            entry.novaRadius = i == 4 ? 10 : 8;
            entry.novaDamageMultiplier = i == 4 ? 1.25f : 1;
            entry.novaProtection = i == 4 ? 1.2f : 0.4f;
            if (i == 1)
            {
                entry.novaCooldown = 7.5f;
            }

            if (i == 2)
            {
                entry.reloadMultiplier = 0.78f;
            }

            if (i == 4)
            {
                entry.healthMultiplier = 1.3f;
                entry.movementMultiplier = 0.94f;
                entry.recoilMultiplier = 0.72f;
                entry.dashCooldown = 4;
                entry.novaCooldown = 12;
            }
        }

        EditorUtility.SetDirty(catalog);
    }

    public static string InstallAds()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        const string configPath = "Assets/Resources/BeachAds.asset";
        if (AssetDatabase.LoadAssetAtPath<BeachAdConfiguration>(configPath) == null)
        {
            var config = ScriptableObject.CreateInstance<BeachAdConfiguration>();
            AssetDatabase.CreateAsset(config, configPath);
        }

        foreach (bool isHub in new[] { true, false })
        {
            var scene = SceneManager.GetSceneByPath(isHub ? BeachHubSetup.HubPath : "Assets/Scenes/SampleScene.unity");
            var owner = isHub ? (UnityEngine.Object)scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachMainMenu>(true)).Single() : scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachRunUI>(true)).Single();
            var card = ((GameObject)new SerializedObject(owner).FindProperty("adPanel").objectReferenceValue).transform.Find("Card");
            var adMarker = card.Find("AdMark");
            if (adMarker != null)
            {
                adMarker.gameObject.SetActive(false);
            }

            Region(card.Find(isHub ? "Detail" : "Subtitle"), 0.08f, 0.44f, 0.92f, 0.79f);
            Type(card.Find(isHub ? "Detail" : "Subtitle"), 24, TextAlignmentOptions.Midline);
            Region(card.Find("SimulateCompleted"), 0.20f, 0.19f, 0.80f, 0.30f);
            Region(card.Find(isHub ? "Skip" : "Close"), 0.30f, 0.06f, 0.70f, 0.16f);
            var links = card.GetComponent<BeachAdPrivacyLinks>();
            if (links == null)
            {
                links = card.gameObject.AddComponent<BeachAdPrivacyLinks>();
            }

            links.ads = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachRewardedAds>(true)).Single();
            links.gamePrivacy = Link(card, isHub ? "Skip" : "Close", "GamePrivacy", "游戏隐私说明", 0.08f, 0.47f);
            links.adPrivacy = Link(card, isHub ? "Skip" : "Close", "AdPrivacy", "广告隐私政策", 0.53f, 0.92f);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        AssetDatabase.SaveAssets();
        return "TapADN native bridge / opt-in privacy / no extra placements; account configuration remains empty";
    }

    private static Button Link(Transform card, string template, string name, string title, float left, float right)
    {
        var button = card.Find(name);
        if (button == null)
        {
            button = UnityEngine.Object.Instantiate(card.Find(template).gameObject, card, false).transform;
            button.name = name;
        }

        Region(button, left, 0.33f, right, 0.41f);
        var label = button.GetComponentInChildren<TextMeshProUGUI>(true);
        label.text = title;
        label.fontSize = 22;
        button.gameObject.SetActive(true);
        return button.GetComponent<Button>();
    }

    private static void Wire(UnityEngine.Object owner, string field, UnityEngine.Object value)
    {
        var so = new SerializedObject(owner);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Region(Transform item, float x, float y, float maxX, float maxY)
    {
        if (item == null) return;
        var rect = (RectTransform)item;
        rect.anchorMin = new Vector2(x, y);
        rect.anchorMax = new Vector2(maxX, maxY);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static void Type(Transform item, float size, TextAlignmentOptions alignment)
    {
        if (item == null) return;
        var label = item.GetComponent<TextMeshProUGUI>();
        label.fontSize = size;
        label.enableAutoSizing = false;
        label.alignment = alignment;
        label.raycastTarget = false;
    }
}
