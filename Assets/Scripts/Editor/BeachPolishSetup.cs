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
/// Targeted follow-up authoring, never runs the game.
/// </summary>
public static class BeachPolishSetup
{
    private static TMP_FontAsset font;
    private static readonly Color Cream = new Color32(255, 247, 221, 255);
    private static readonly Color Ink = new Color32(25, 55, 69, 255);

    private static T One<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).Single();

    private static Sprite Art(string name) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Beach/Mobile/" + name + ".png");

    private static void Wire(UnityEngine.Object owner, string field, UnityEngine.Object value)
    {
        var so = new SerializedObject(owner);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void WireArray(UnityEngine.Object owner, string field, UnityEngine.Object[] values)
    {
        var so = new SerializedObject(owner);
        var a = so.FindProperty(field);
        a.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            a.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static RectTransform Rect(string name, Transform parent)
    {
        var t = parent.Find(name) as RectTransform;
        if (t != null) return t;
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static void Region(Transform t, float x0, float y0, float x1, float y1) => BeachUILayout.Region((RectTransform)t, new Vector2(x0, y0), new Vector2(x1, y1));

    private static Image Image(string name, Transform parent, string sprite, Color tint, bool raycast = false)
    {
        var r = Rect(name, parent);
        var image = r.GetComponent<Image>() ?? r.gameObject.AddComponent<Image>();
        image.sprite = Art(sprite);
        image.color = tint;
        image.raycastTarget = raycast;
        if (sprite.EndsWith("Frame") || sprite.EndsWith("Button"))
        {
            image.type = UnityEngine.UI.Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 2;
        }

        return image;
    }

    private static TextMeshProUGUI Label(string name, Transform parent, string text, Color tint, float max = 26)
    {
        var r = Rect(name, parent);
        var l = r.GetComponent<TextMeshProUGUI>() ?? r.gameObject.AddComponent<TextMeshProUGUI>();
        l.font = font;
        l.text = text;
        l.color = tint;
        l.alignment = TextAlignmentOptions.Center;
        l.enableAutoSizing = true;
        l.fontSizeMin = 12;
        l.fontSizeMax = max;
        l.raycastTarget = false;
        return l;
    }

    private static Button Button(string name, Transform parent, string text, bool gold = false)
    {
        var image = Image(name, parent, gold ? "GoldButton" : "TealButton", Color.white, true);
        var b = image.GetComponent<Button>() ?? image.gameObject.AddComponent<Button>();
        b.targetGraphic = image;
        b.onClick = new Button.ButtonClickedEvent();
        if (b.GetComponent<BeachButtonMotion>() == null)
        {
            b.gameObject.AddComponent<BeachButtonMotion>();
        }

        var l = Label("Label", b.transform, text, gold ? Ink : Cream);
        Region(l.transform, 0.05f, 0.05f, 0.95f, 0.95f);
        return b;
    }

    [MenuItem("Tools/Beach Game/Install Character and Settings Polish")]
    public static void Menu() => Debug.Log(Install());

    public static string Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only.");
        var hub = SceneManager.GetSceneByPath(BeachHubSetup.HubPath);
        var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        if (!hub.isLoaded || !battle.isLoaded) throw new InvalidOperationException("Load both scenes first.");
        System.IO.Directory.CreateDirectory(".utmp/polish/backups");
        foreach (var scene in new[] { hub, battle })
        {
            string path = ".utmp/polish/backups/" + scene.name + ".unity";
            if (!System.IO.File.Exists(path))
            {
                EditorSceneManager.SaveScene(scene, path, true);
            }
        }

        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BeachGameSetup.FontPath);
        InstallCharacters(battle);
        InstallSettings(One<BeachMainMenu>(hub));
        InstallLobby(One<BeachMainMenu>(hub));
        InstallRosters(One<BeachMainMenu>(hub));
        int fixedEnemies = FixEnemies();
        foreach (var combat in battle.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlayerCombat>(true)))
        {
            TuneWeapon(combat);
        }

        foreach (var scene in new[] { hub, battle })
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        AssetDatabase.SaveAssets();
        return "Six characters, sensitivity/exit/support UI, damage tuning, " + fixedEnemies + " animated collision fits installed. No Play Mode.";
    }

    private static void TuneWeapon(PlayerCombat combat)
    {
        var so = new SerializedObject(combat);
        so.FindProperty("shotDamage").floatValue = 10;
        so.FindProperty("aimDamageBonus").floatValue = 1f;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void InstallCharacters(Scene battle)
    {
        var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachHubSetup.CharactersPath);
        var entries = new List<BeachCharacterCatalog.Entry>(catalog.characters);
        string path = "Assets/Gameplay/Adventure/Polyart_Player.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
        {
            var original = One<PlayerController>(battle).gameObject;
            var clone = UnityEngine.Object.Instantiate(original);
            clone.name = "Polyart_Player";
            try
            {
                clone.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                if (PrefabUtility.IsPartOfPrefabInstance(clone))
                {
                    PrefabUtility.UnpackPrefabInstance(clone, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                }

                clone.GetComponent<PlayerCombat>().BindCrosshair(null);
                clone.GetComponent<PlayerWaterRefuge>().BindEnvironment(null, null);
                PrefabUtility.SaveAsPrefabAsset(clone, path);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(clone);
            }
        }

        foreach (var pair in new[] {
            new[] { "polyart", "铁卫 · Polyart", path },
            new[] {
                "casual",
                "晴空 · 夏日便装",
                BeachCharacterRevisionSetup.Output + "Coast_casual_Player.prefab"
            }
        })
        {
            var entry = entries.Find(e => e.id == pair[0]);
            if (entry == null)
            {
                entry = new BeachCharacterCatalog.Entry {
                    id = pair[0]
                };
                entries.Add(entry);
            }

            entry.title = pair[1];
            entry.playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(pair[2]);
            entry.isDefault = false;
            string portrait = pair[0] == "polyart" ? "Assets/Gameplay/Adventure/polyart_Portrait.png" : BeachCharacterRevisionSetup.Output + "Coast_" + pair[0] + "_Portrait.png";
            if (AssetDatabase.LoadAssetAtPath<Sprite>(portrait) == null)
            {
                BeachFreeAssetsSetup.CaptureActor(entry.playerPrefab, portrait, 512, 640, true);
                AssetDatabase.ImportAsset(portrait);
                var importer = (TextureImporter)AssetImporter.GetAtPath(portrait);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }

            entry.portrait = AssetDatabase.LoadAssetAtPath<Sprite>(portrait);
        }

        catalog.characters = entries.ToArray();
        foreach (var entry in entries)
        {
            entry.healthMultiplier = entry.movementMultiplier = entry.reloadMultiplier = entry.recoilMultiplier = 1;
            entry.dashCooldown = 3.5f;
            entry.novaCooldown = 10;
            entry.bonusCoins = 0;
            switch (entry.id)
            {
                case "default":
                    entry.specialty = "轻盈 · 冲刺冷却 -20%";
                    entry.dashCooldown = 2.8f;
                    break;
                case "summer":
                    entry.specialty = "潮汐 · 爆发冷却 -20%";
                    entry.novaCooldown = 8;
                    break;
                case "tide":
                    entry.specialty = "熟练 · 换弹时间 -20%";
                    entry.reloadMultiplier = 0.8f;
                    break;
                case "pirate":
                    entry.specialty = "寻宝 · 击杀金币 +20%";
                    entry.bonusCoins = 1;
                    break;
                case "polyart":
                    entry.specialty = "铁甲 · 生命 +30% · 移速 -8%";
                    entry.healthMultiplier = 1.3f;
                    entry.movementMultiplier = 0.92f;
                    break;
                case "casual":
                    entry.specialty = "灵动 · 移速 +12% · 生命 -5%";
                    entry.movementMultiplier = 1.12f;
                    entry.healthMultiplier = 0.95f;
                    break;
            }

            var root = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(entry.playerPrefab));
            try
            {
                TuneWeapon(root.GetComponent<PlayerCombat>());
                root.GetComponent<Animator>().cullingMode = AnimatorCullingMode.AlwaysAnimate;
                PrefabUtility.SaveAsPrefabAsset(root, AssetDatabase.GetAssetPath(entry.playerPrefab));
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
        // Boss bonus is seven coins: the same 20% as a normal kill.
        EditorUtility.SetDirty(catalog);
    }

    private static void InstallLobby(BeachMainMenu menu)
    {
        var safe = menu.transform.Find("SafeArea");
        var home = safe.Find("Home");
        var support = Button("SupportAuthor", home, "支持作者\n<size=80%>自愿观看广告</size>");
        Region(support.transform, 0.035f, 0.11f, 0.155f, 0.195f);
        var exit = Button("ExitGame", home, "退出游戏");
        Region(exit.transform, 0.035f, 0.01f, 0.155f, 0.095f);
        var shade = Image("ExitPanel", safe, "OceanFrame", new Color(0.02f, 0.08f, 0.12f, 0.85f), true);
        Region(shade.transform, 0, 0, 1, 1);
        var card = Image("Card", shade.transform, "PaperFrame", Color.white, true);
        Region(card.transform, 0.25f, 0.26f, 0.75f, 0.74f);
        var heading = Label("Title", card.transform, "准备离开？", Ink, 36);
        Region(heading.transform, 0.08f, 0.72f, 0.92f, 0.92f);
        var detail = Label("Detail", card.transform, "已保存的进度会保留", Ink);
        Region(detail.transform, 0.09f, 0.34f, 0.91f, 0.69f);
        var quit = Button("Confirm", card.transform, "退出游戏", true);
        Region(quit.transform, 0.08f, 0.1f, 0.47f, 0.27f);
        var cancel = Button("Cancel", card.transform, "继续游玩");
        Region(cancel.transform, 0.53f, 0.1f, 0.92f, 0.27f);
        if (shade.GetComponent<BeachUITransition>() == null)
        {
            shade.gameObject.AddComponent<BeachUITransition>();
        }

        Wire(menu, "supportButton", support);
        Wire(menu, "exitButton", exit);
        Wire(menu, "exitPanel", shade.gameObject);
        Wire(menu, "exitDetail", detail);
        Wire(menu, "confirmExit", quit);
        Wire(menu, "cancelExit", cancel);
        BeachUITransition.Set(shade.gameObject, false, true);
        // Keep loading overlays above the new confirmation screen.
        var arrival = menu.transform.Find("ArrivalShade");
        var loading = menu.transform.Find("LoadingPanel");
        if (arrival != null)
        {
            arrival.SetAsLastSibling();
        }

        if (loading != null)
        {
            loading.SetAsLastSibling();
        }
    }

    private static void InstallSettings(BeachMainMenu menu)
    {
        var editor = menu.GetComponentInChildren<BeachLayoutEditor>(true);
        var so = new SerializedObject(editor);
        var template = (Slider)so.FindProperty("sizeSlider").objectReferenceValue;
        var panel = Image("Sensitivity", editor.transform, "OceanFrame", Color.white, true);
        Region(panel.transform, 0.24f, 0.38f, 0.70f, 0.715f);
        var summary = Label("Summary", panel.transform, "视角灵敏度", Cream, 21);
        Region(summary.transform, 0.04f, 0.78f, 0.96f, 0.97f);
        string[] fields = { "mouseSlider", "touchSlider", "aimSlider" };
        string[] titles = { "鼠标转向", "屏幕滑动", "瞄准倍率" };
        for (int i = 0; i < fields.Length; i++)
        {
            float x = 0.04f + i * 0.32f;
            var label = Label(fields[i] + "Title", panel.transform, titles[i], Cream, 20);
            Region(label.transform, x, 0.60f, x + 0.28f, 0.77f);
            var slider = panel.transform.Find(fields[i])?.GetComponent<Slider>();
            if (slider == null)
            {
                slider = UnityEngine.Object.Instantiate(template, panel.transform);
                slider.name = fields[i];
            }

            slider.onValueChanged = new Slider.SliderEvent();
            slider.minValue = 0.25f;
            slider.maxValue = i == 2 ? 1.5f : 3f;
            slider.value = i == 2 ? 0.75f : 1f;
            Region(slider.transform, x, 0.31f, x + 0.28f, 0.58f);
            var touchArea = slider.GetComponent<Image>() ?? slider.gameObject.AddComponent<Image>();
            touchArea.color = Color.clear;
            touchArea.raycastTarget = true;
            StyleSlider(slider);
            Wire(editor, fields[i], slider);
        }

        var invertImage = Image("InvertY", panel.transform, "TealButton", Color.white, true);
        Region(invertImage.transform, 0.04f, 0.03f, 0.48f, 0.28f);
        var toggle = invertImage.GetComponent<Toggle>() ?? invertImage.gameObject.AddComponent<Toggle>();
        toggle.targetGraphic = invertImage;
        var check = Image("Check", invertImage.transform, "Heart", Cream);
        Region(check.transform, 0.03f, 0.08f, 0.17f, 0.92f);
        toggle.graphic = check;
        var toggleLabel = Label("Label", invertImage.transform, "反转上下视角", Cream, 18);
        Region(toggleLabel.transform, 0.2f, 0, 0.98f, 1);
        var close = Button("CloseSettings", editor.transform, "×");
        Region(close.transform, 0.93f, 0.89f, 0.985f, 0.975f);
        Wire(editor, "invertToggle", toggle);
        Wire(editor, "sensitivityLabel", summary);
        Wire(editor, "closeButton", close);
        so = new SerializedObject(editor);
        var hint = (TextMeshProUGUI)so.FindProperty("statusLabel").objectReferenceValue;
        hint.text = "拖动按钮调整布局 · 灵敏度与布局一起保存 · × 关闭不保存";
        panel.transform.SetAsLastSibling();
        close.transform.SetAsLastSibling();
    }

    public static void StyleSlider(Slider slider)
    {
        var track = slider.transform.Find("Track");
        if (track != null)
        {
            Region(track, 0, 0.45f, 1, 0.55f);
        }

        var old = slider.handleRect.GetComponent<Image>();
        var visual = Rect("KnobVisual", slider.handleRect);
        visual.anchorMin = visual.anchorMax = new Vector2(0.5f, 0.5f);
        visual.pivot = new Vector2(0.5f, 0.5f);
        visual.anchoredPosition = Vector2.zero;
        visual.sizeDelta = new Vector2(32, 32);
        var image = visual.GetComponent<Image>() ?? visual.gameObject.AddComponent<Image>();
        image.sprite = old.sprite;
        image.color = new Color32(243, 139, 118, 255);
        image.raycastTarget = false;
        old.enabled = false;
        slider.targetGraphic = image;
    }

    private static BeachRosterStrip Strip(Transform card, string name, float y0, float y1)
    {
        var rect = Rect(name, card);
        Region(rect, 0.04f, y0, 0.96f, y1);
        var view = Image("Viewport", rect, "PaperFrame", new Color(1, 1, 1, 0.01f), true);
        Region(view.transform, 0, 0, 1, 1);
        if (view.GetComponent<RectMask2D>() == null)
        {
            view.gameObject.AddComponent<RectMask2D>();
        }

        var content = Rect("Content", view.transform);
        content.anchorMin = content.anchorMax = new Vector2(0, 0.5f);
        content.pivot = new Vector2(0, 0.5f);
        content.anchoredPosition = Vector2.zero;
        var scroll = rect.GetComponent<BeachRosterStrip>() ?? rect.gameObject.AddComponent<BeachRosterStrip>();
        scroll.viewport = view.rectTransform;
        scroll.content = content;
        scroll.horizontal = true;
        scroll.vertical = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30;
        return scroll;
    }

    private static Button[] Roster(Transform card, BeachRosterStrip strip, BeachCharacterCatalog catalog)
    {
        var prototype = card.GetComponentsInChildren<Button>(true).First(b => b.name == "Character0");
        var buttons = new Button[catalog.characters.Length];
        for (int i = 0; i < buttons.Length; i++)
        {
            var button = card.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "Character" + i);
            if (button == null)
            {
                button = UnityEngine.Object.Instantiate(prototype, strip.content);
                button.name = "Character" + i;
            }

            button.transform.SetParent(strip.content, false);
            button.onClick = new Button.ButtonClickedEvent();
            buttons[i] = button;
            if (button.GetComponent<BeachButtonMotion>() == null)
            {
                button.gameObject.AddComponent<BeachButtonMotion>();
            }

            button.image.sprite = Art("PaperFrame");
            button.image.color = Color.white;
            button.image.type = UnityEngine.UI.Image.Type.Sliced;
            button.image.pixelsPerUnitMultiplier = 2f;
            var entry = catalog.characters[i];
            var label = button.GetComponentInChildren<TextMeshProUGUI>();
            label.text = entry.title + "\n<size=80%>" + entry.specialty + "</size>";
            label.color = Ink;
            label.enableAutoSizing = true;
            label.fontSizeMin = 11;
            label.fontSizeMax = 23;
            Region(label.transform, 0.04f, 0.68f, 0.96f, 0.98f);
            var portrait = button.transform.Find("Portrait").GetComponent<Image>();
            portrait.sprite = entry.portrait;
            portrait.preserveAspect = true;
            Region(portrait.transform, 0.08f, 0.02f, 0.92f, 0.66f);
        }

        Canvas.ForceUpdateCanvases();
        strip.Layout();
        return buttons;
    }

    private static void InstallRosters(BeachMainMenu menu)
    {
        var safe = menu.transform.Find("SafeArea");
        var collection = safe.Find("CharacterPanel/Card");
        Region(collection, 0.06f, 0.07f, 0.94f, 0.93f);
        var strip = Strip(collection, "Roster", 0.34f, 0.82f);
        WireArray(menu, "characterButtons", Roster(collection, strip, menu.Characters));
        Wire(menu, "characterScroll", strip);
        var so = new SerializedObject(menu);
        Region(((TextMeshProUGUI)so.FindProperty("characterDetail").objectReferenceValue).transform, 0.08f, 0.16f, 0.92f, 0.29f);
        Region(((Button)so.FindProperty("unlockCharacter").objectReferenceValue).transform, 0.06f, 0.03f, 0.49f, 0.13f);
        Region(((Button)so.FindProperty("closeCharacters").objectReferenceValue).transform, 0.53f, 0.03f, 0.94f, 0.13f);
        collection.Find("Title").GetComponent<TextMeshProUGUI>().text = "角色收藏 / 6   <size=50%>左右滑动 · 各有专长</size>";
        var shop = menu.GetComponent<BeachShopUI>();
        var shopCard = safe.Find("ShopPanel/Card");
        var shopStrip = Strip(shopCard, "Roster", 0.225f, 0.56f);
        WireArray(shop, "characters", Roster(shopCard, shopStrip, menu.Characters));
        Wire(shop, "characterScroll", shopStrip);
    }

    public static int FixEnemies()
    {
        int count = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Gameplay/FreeArt", "Assets/Prefabs/Enemy" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab.GetComponent<EnemyAI>() == null) continue;
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var animator = root.GetComponent<Animator>();
                Bounds total = default;
                bool initialized = false;
                var local = new Dictionary<SkinnedMeshRenderer, Bounds>();
                if (animator != null)
                {
                    animator.Rebind();
                }

                foreach (float time in new[] { 0f, 0.33f, 0.66f })
                {
                    if (animator != null)
                    {
                        animator.Play("Idle", 0, time);
                        animator.Update(0f);
                    }

                    foreach (var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>())
                    {
                        var mesh = new Mesh();
                        renderer.BakeMesh(mesh, true);
                        Bounds bound = mesh.bounds;
                        if (local.ContainsKey(renderer))
                        {
                            var combined = local[renderer];
                            combined.Encapsulate(bound);
                            local[renderer] = combined;
                        }
                        else
                        {
                            local.Add(renderer, bound);
                        }

                        for (int i = 0; i < 8; i++)
                        {
                            Vector3 corner = bound.center + Vector3.Scale(
                                bound.extents,
                                new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)
                            );
                            Vector3 point = root.transform.InverseTransformPoint(renderer.transform.TransformPoint(corner));
                            if (!initialized)
                            {
                                total = new Bounds(point, Vector3.zero);
                                initialized = true;
                            }
                            else
                            {
                                total.Encapsulate(point);
                            }
                        }

                        UnityEngine.Object.DestroyImmediate(mesh);
                    }
                }

                if (!initialized) continue;
                foreach (var pair in local)
                {
                    pair.Key.localBounds = pair.Value;
                }

                var capsule = root.GetComponent<CapsuleCollider>();
                capsule.direction = 1;
                capsule.center = total.center;
                capsule.radius = Mathf.Max(0.12f, Mathf.Max(total.extents.x, total.extents.z) * 0.80f);
                capsule.height = Mathf.Max(capsule.radius * 2, total.size.y * 0.97f);
                capsule.enabled = true;
                capsule.isTrigger = false;
                var agent = root.GetComponent<UnityEngine.AI.NavMeshAgent>();
                if (agent != null && path.Contains("Mushroom"))
                {
                    agent.height = Mathf.Max(0.5f, total.size.y);
                    agent.radius = Mathf.Min(0.65f, capsule.radius);
                    agent.baseOffset = 0;
                }

                PrefabUtility.SaveAsPrefabAsset(root, path);
                count++;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        return count;
    }
}
