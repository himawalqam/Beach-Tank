using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Targeted authoring. Keeps the beach, geometry and baked navigation intact.
/// </summary>
public static class BeachAdventureSetup
{
    private const string Output = "Assets/Gameplay/Adventure";
    private static readonly Color Sea = new Color32(30, 124, 148, 255);
    private static readonly Color Ink = new Color32(25, 59, 73, 255);
    private static readonly Color Cream = new Color32(255, 249, 232, 255);
    private static TMP_FontAsset font;
    private static Sprite white;

    private static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        Folder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }

    private static void Set(UnityEngine.Object target, string field, UnityEngine.Object value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Array(UnityEngine.Object target, string field, UnityEngine.Object[] values)
    {
        var so = new SerializedObject(target);
        var list = so.FindProperty(field);
        list.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static T Persist<T>(T value, string path) where T : UnityEngine.Object
    {
        var existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(value, path);
            return value;
        }

        EditorUtility.CopySerialized(value, existing);
        UnityEngine.Object.DestroyImmediate(value);
        EditorUtility.SetDirty(existing);
        return existing;
    }

    private static Material Mat(string name, Color color)
    {
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.name = name;
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", 0.15f);
        return Persist(mat, Output + "/" + name + ".mat");
    }

    public static string Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit mode only.");
        Folder(Output);
        Folder("Assets/Resources/BeachAdventure");
        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BeachGameSetup.FontPath);
        string whitePath = Output + "/UIWhite.png";
        if (AssetDatabase.LoadAssetAtPath<Sprite>(whitePath) == null)
        {
            var pixels = new Texture2D(2, 2);
            pixels.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            pixels.Apply();
            System.IO.File.WriteAllBytes(whitePath, pixels.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(pixels);
            AssetDatabase.ImportAsset(whitePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(whitePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        white = AssetDatabase.LoadAssetAtPath<Sprite>(whitePath);
        var effect = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        effect.SetFloat("_Surface", 1f);
        effect.SetFloat("_Blend", 0f);
        effect.SetFloat("_SrcBlend", 5f);
        effect.SetFloat("_DstBlend", 10f);
        effect.SetFloat("_ZWrite", 0f);
        effect.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        effect.renderQueue = 3000;
        Persist(effect, "Assets/Resources/BeachAdventure/AbilityGlow.mat");
        BeachCharacterRevisionSetup.InstallOne("default");
        BeachCharacterRevisionSetup.InstallOne("summer");
        var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachHubSetup.CharactersPath);
        catalog.Find("tide").title = "海岸巡逻";
        catalog.Find("pirate").title = "珊瑚海盗";
        EditorUtility.SetDirty(catalog);
        InstallBattle();
        InstallHub();
        TuneEnemies();
        AssetDatabase.SaveAssets();
        return "Swimwear player prefabs, coin shop, progression, abilities, health bars, earlier enemy variety installed. Existing terrain and NavMesh untouched.";
    }

    private static T Single<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).Single();

    private static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static Image Image(string name, Transform parent, Color color)
    {
        var rect = Rect(name, parent);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = white;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static TextMeshProUGUI Label(string name, Transform parent, string text, float size, Color color)
    {
        var rect = Rect(name, parent);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.text = text;
        label.fontSize = size;
        label.color = color;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        label.enableWordWrapping = true;
        return label;
    }

    private static Button Button(string name, Transform parent, string text, Vector2 position, Vector2 size)
    {
        var image = Image(name, parent, Sea);
        image.raycastTarget = true;
        Place(image.rectTransform, new Vector2(0.5f, 0.5f), position, size);
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.disabledColor = new Color(0.5f, 0.65f, 0.7f, 0.75f);
        colors.highlightedColor = new Color(1f, 0.9f, 0.72f);
        button.colors = colors;
        var label = Label("Label", image.transform, text, 24, Cream);
        Stretch(label.rectTransform);
        label.margin = new Vector4(8, 4, 8, 4);
        return button;
    }

    private static void InstallBattle()
    {
        var scene = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        if (!scene.isLoaded) throw new InvalidOperationException("Load SampleScene additively.");
        var run = Single<BeachRunController>(scene);
        var view = Single<BeachRunUI>(scene);
        var hud = view.transform.Find("SafeArea/GameplayHUD");
        var adventure = run.GetComponent<BeachAdventure>();
        if (adventure == null)
        {
            adventure = run.gameObject.AddComponent<BeachAdventure>();
        }

        if (hud.Find("AdventureHUD") == null)
        {
            var group = Rect("AdventureHUD", hud);
            Stretch(group);
            var panel = Image("ProgressPanel", group, new Color(0.04f, 0.18f, 0.24f, 0.87f));
            Place(panel.rectTransform, new Vector2(0, 1), new Vector2(225, -121), new Vector2(410, 50));
            var progress = Label("Progression", panel.transform, "Lv.1 · 0 / 25 XP · 金币 0", 19, Cream);
            Stretch(progress.rectTransform);
            var track = Image("XPTrack", group, new Color(0.1f, 0.3f, 0.35f, 0.9f));
            Place(track.rectTransform, new Vector2(0, 1), new Vector2(225, -153), new Vector2(410, 7));
            var fill = Image("Fill", track.transform, new Color(1f, 0.77f, 0.28f));
            Stretch(fill.rectTransform);
            fill.type = UnityEngine.UI.Image.Type.Filled;
            fill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            var feedback = Label("Feedback", group, "", 23, Cream);
            Place(feedback.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -176), new Vector2(820, 44));
            var dash = Button("Dash", group, "冲刺 [Q]", Vector2.zero, new Vector2(170, 62));
            Place((RectTransform)dash.transform, new Vector2(0.5f, 0), new Vector2(-95, 149), new Vector2(170, 62));
            var nova = Button("Nova", group, "潮汐 [F]", Vector2.zero, new Vector2(170, 62));
            Place((RectTransform)nova.transform, new Vector2(0.5f, 0), new Vector2(95, 149), new Vector2(170, 62));
            Set(adventure, "progression", progress);
            Set(adventure, "experienceFill", fill);
            Set(adventure, "feedback", feedback);
            Set(adventure, "dashButton", dash);
            Set(adventure, "novaButton", nova);
            Set(adventure, "dashLabel", dash.GetComponentInChildren<TextMeshProUGUI>());
            Set(adventure, "novaLabel", nova.GetComponentInChildren<TextMeshProUGUI>());
            var barsRoot = Rect("EnemyHealthBars", group);
            Stretch(barsRoot);
            barsRoot.SetAsFirstSibling();
            var bars = barsRoot.gameObject.AddComponent<BeachEnemyBars>();
            var template = Rect("Template", barsRoot);
            template.sizeDelta = new Vector2(155, 33);
            var title = Label("Title", template, "敌人", 14, Cream);
            Place(title.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(160, 20));
            var hpTrack = Image("Track", template, new Color(0.03f, 0.1f, 0.16f, 0.9f));
            Place(hpTrack.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 5), new Vector2(130, 7));
            var hpFill = Image("Fill", hpTrack.transform, new Color(1f, 0.7f, 0.2f));
            Stretch(hpFill.rectTransform);
            hpFill.type = UnityEngine.UI.Image.Type.Filled;
            hpFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            Set(bars, "template", template);
            template.gameObject.SetActive(false);
        }

        foreach (var image in view.GetComponentsInChildren<Image>(true))
        {
            if (image.type == UnityEngine.UI.Image.Type.Filled || image.transform.IsChildOf(hud.Find("AdventureHUD")))
            {
                image.sprite = white;
                EditorUtility.SetDirty(image);
            }
        }

        var camera = Single<CameraFollow>(scene);
        var cs = new SerializedObject(camera);
        cs.FindProperty("distance").floatValue = 4.7f;
        cs.FindProperty("cameraHeight").floatValue = 0.8f;
        cs.ApplyModifiedPropertiesWithoutUndo();
        var subtitle = view.transform.Find("SafeArea/UpgradePanel/Card/Subtitle");
        if (subtitle != null)
        {
            subtitle.GetComponent<TextMeshProUGUI>().text = "阶段奖励 · 免费选择一项 · 本局有效";
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void InstallHub()
    {
        var scene = SceneManager.GetSceneByPath(BeachHubSetup.HubPath);
        if (!scene.isLoaded) throw new InvalidOperationException("Load hub.");
        var menu = Single<BeachMainMenu>(scene);
        var safe = menu.transform.Find("SafeArea");
        var shop = menu.GetComponent<BeachShopUI>();
        if (shop == null)
        {
            shop = menu.gameObject.AddComponent<BeachShopUI>();
        }

        if (safe.Find("ShopPanel") == null)
        {
            var backdrop = Image("ShopPanel", safe, new Color(0.01f, 0.06f, 0.09f, 0.85f));
            Stretch(backdrop.rectTransform);
            backdrop.raycastTarget = true;
            var card = Image("Card", backdrop.transform, Cream);
            Place(card.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1160, 770));
            var title = Label("Title", card.transform, "海岸商店", 40, Ink);
            Place(title.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -44), new Vector2(1000, 60));
            var wallet = Label("Wallet", card.transform, "金币", 24, Ink);
            Place(wallet.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -99), new Vector2(1000, 40));
            var weaponButtons = new Button[3];
            for (int i = 0; i < 3; i++)
            {
                weaponButtons[i] = Button("Weapon" + i, card.transform, "武器", new Vector2((i - 1) * 352, 163), new Vector2(332, 145));
            }

            var characterButtons = new Button[4];
            for (int i = 0; i < 4; i++)
            {
                var button = Button("Character" + i, card.transform, "角色", new Vector2((i - 1.5f) * 266, -91), new Vector2(246, 272));
                characterButtons[i] = button;
                var portrait = Image("Portrait", button.transform, Color.white);
                Place(portrait.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -101), new Vector2(220, 185));
                portrait.preserveAspect = true;
                var label = button.GetComponentInChildren<TextMeshProUGUI>();
                Place(label.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 42), new Vector2(238, 76));
                label.fontSize = 22;
            }

            var upgrade = Button("Upgrade", card.transform, "永久强化", new Vector2(-237, -279), new Vector2(526, 62));
            var close = Button("Close", card.transform, "返回大厅", new Vector2(311, -279), new Vector2(526, 62));
            var message = Label("Message", card.transform, "击杀赚金币 · 永久收藏", 19, Ink);
            Place(message.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 35), new Vector2(1070, 40));
            Set(shop, "panel", backdrop.gameObject);
            Set(shop, "wallet", wallet);
            Set(shop, "message", message);
            Set(shop, "upgrade", upgrade);
            Set(shop, "close", close);
            Array(shop, "weapons", weaponButtons);
            Array(shop, "characters", characterButtons);
            backdrop.gameObject.SetActive(false);
        }

        var ms = new SerializedObject(menu);
        var list = ms.FindProperty("characterButtons");
        var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachHubSetup.CharactersPath);
        foreach (var image in safe.Find("ShopPanel").GetComponentsInChildren<Image>(true))
        {
            if (image.name != "Portrait")
            {
                image.sprite = white;
            }
        }

        for (int i = 0; i < list.arraySize && i < catalog.characters.Length; i++)
        {
            var button = (Button)list.GetArrayElementAtIndex(i).objectReferenceValue;
            button.GetComponentInChildren<TextMeshProUGUI>().text = catalog.characters[i].title + "\n<size=80%>" + (i == 0 ? "免费角色" : BeachMainMenu.CharacterCost(i) + " 金币") + "</size>";
            var portrait = button.transform.Find("Portrait");
            if (portrait != null)
            {
                portrait.GetComponent<Image>().sprite = catalog.characters[i].portrait;
            }
        } ((Button)ms.FindProperty("weaponReward").objectReferenceValue).GetComponentInChildren<TextMeshProUGUI>().text = "海岸商店 · 武器 / 角色";
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void TuneEnemies()
    {
        string[] names = { "Mushroom", "Bee", "Cactus", "Bat", "Ghost", "Demon" };
        int[] unlocks = { 1, 1, 2, 3, 4, 6 };
        for (int i = 0; i < names.Length; i++)
        {
            string path = "Assets/Gameplay/FreeArt/" + names[i] + "_Enemy.prefab";
            var go = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var habitat = new SerializedObject(go.GetComponent<EnemyHabitat>());
                habitat.FindProperty("unlockChapter").intValue = unlocks[i];
                habitat.ApplyModifiedPropertiesWithoutUndo();
                var ai = new SerializedObject(go.GetComponent<EnemyAI>());
                ai.FindProperty("shotDamage").floatValue = i == 0 ? 6 : i == 1 ? 5 : 7 + i;
                ai.FindProperty("attackWindup").floatValue = i == 1 ? 0.75f : 0.85f;
                if (i == 1)
                {
                    ai.FindProperty("maintainDistance").floatValue = 4f;
                    ai.FindProperty("attackRange").floatValue = 7f;
                }

                if (i == 2)
                {
                    ai.FindProperty("maintainDistance").floatValue = 11f;
                    ai.FindProperty("attackRange").floatValue = 15f;
                }

                ai.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(go, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(go);
            }
        }
    }
}
