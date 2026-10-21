using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class BeachShopSceneValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static T Get<T>(object o, string field) => (T)o.GetType().GetField(field, Hidden).GetValue(o);

    private static void Set(object o, string field, object value) => o.GetType().GetField(field, Hidden).SetValue(o, value);

    private static void Call(object o, string method, params object[] args) => o.GetType().GetMethod(method, Hidden).Invoke(o, args);

    private static T[] All<T>(Scene s) where T : Component => s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();

    public static string Run(bool includeCampaignRegression = true)
    {
        const string folder = "Docs/Testing/BossShop-20261017";
        Directory.CreateDirectory(folder);
        var report = new List<string>();
        Action<bool, string> check = (ok, text) =>
        {
            if (!ok) throw new InvalidOperationException(text);
            report.Add("PASS " + text);
        };
        var original = SceneManager.GetActiveScene();
        bool developer = EditorUserBuildSettings.development;
        bool refresh = BeachTouchHitArea.SuspendEditorRefresh;
        BeachTouchHitArea.SuspendEditorRefresh = true;
        using (new BeachValidationStorageScope())
        {
            try
            {
                EditorUserBuildSettings.development = false;
                using (var f = new BeachPhoneUIValidation.Fixture(true))
                {
                    var memory = new BeachEconomyValidation.Memory();
                    memory.Data[BeachSaveRepository.Key] = BeachSaveRepository.Encode(new BeachProgress(coins: 5000, crystals: 20));
                    memory.Data[BeachProfileRepository.Key] = BeachProfileRepository.Encode(new BeachProfile { selectedCharacter = BeachCharacterCatalog.DefaultId, tutorialCompleted = true });
                    BeachPlatformStorage.EditorValidationStorage = memory;
                    var menu = f.Root.GetComponent<BeachMainMenu>();
                    Call(menu, "Start");
                    var shop = f.Root.GetComponent<BeachShopUI>();
                    Call(shop, "Start");
                    shop.Open();
                    var cards = Get<Button[]>(shop, "entries");
                    check(
                        cards.Length == 10 && cards.Count(b => b.gameObject.activeSelf) == 9,
                        "Nine weapon and module entries, no character sale cards"
                    );
                    var chars = Get<Button[]>(menu, "characterButtons");
                    check(
                        chars[BeachCharacterCatalog.DefaultIndex].transform.GetSiblingIndex() == 0 && BeachEconomy.OwnsCharacter(menu.Progress, BeachCharacterCatalog.DefaultIndex),
                        "Free default character is first without renumbering ownership"
                    );
                    cards[4].onClick.Invoke();
                    Get<Button>(shop, "coinPurchase").onClick.Invoke();
                    check(
                        menu.Progress.OwnsWeapon(4) && menu.Progress.Coins == 3800 && menu.Progress.Crystals == 20,
                        "Authored electric-gun button debits exactly 1200 coins"
                    );
                    cards[2].onClick.Invoke();
                    Get<Button>(shop, "crystalPurchase").onClick.Invoke();
                    check(menu.CrystalConfirmationOpen && !menu.Progress.OwnsWeapon(2), "Crystal purchase waits for explicit confirmation");
                    var confirmation = Get<BeachCrystalConfirmation>(menu, "crystalConfirmation");
                    Get<Button>(confirmation, "confirm").onClick.Invoke();
                    check(
                        menu.Progress.OwnsWeapon(2) && menu.Progress.Crystals == 16 && menu.Progress.Coins == 3800,
                        "Confirmed crystal purchase leaves coins intact"
                    );
                    shop.SelectTab(1);
                    cards[0].onClick.Invoke();
                    Get<Button>(shop, "coinPurchase").onClick.Invoke();
                    Get<Button>(shop, "equip").onClick.Invoke();
                    check(
                        menu.Progress.Loadout.Shoe == 4 && menu.Progress.Coins == 3640,
                        "Authored shoe purchase and equip use real loadout slot"
                    );
                    var spec = shop.BuildTrial();
                    spec.Loadout.Equip(4);
                    check(menu.Progress.Loadout.Shoe == 4 && spec.Loadout.Shoe == -1, "Free trial cannot overwrite permanent equipment");
                    memory.FailWrite = true;
                    cards[1].onClick.Invoke();
                    Get<Button>(shop, "coinPurchase").onClick.Invoke();
                    check(
                        !menu.Progress.Loadout.Owns(5) && menu.Progress.Coins == 3640 && menu.Progress.Loadout.Shoe == 4,
                        "UI save failure rolls back both currency and ownership"
                    );
                    memory.FailWrite = false;
                    foreach (var size in new[] {
                        new Vector2Int(960, 540),
                        new Vector2Int(1600, 900),
                        new Vector2Int(2400, 1080),
                        new Vector2Int(1440, 1080)
                    })
                    {
                        f.Resize(size.x, size.y, new Rect(0, 0, size.x, size.y));
                        shop.Layout();
                        for (int tab = 0; tab < 3; tab++)
                        {
                            shop.SelectTab(tab);
                            int expected = tab == 0 ? 9 : tab == 1 ? 6 : 5;
                            check(cards.Count(b => b.gameObject.activeSelf) == expected, size + " tab " + tab + " entry count");
                            Canvas.ForceUpdateCanvases();
                            f.Layout();
                            f.Camera.Render();
                            foreach (var card in cards.Where(b => b.gameObject.activeSelf))
                            {
                                var artwork = card.transform.Find("ArtSlot");
                                var caption = card.GetComponentInChildren<TextMeshProUGUI>();
                                check(
                                    !f.Pixels((RectTransform)artwork).Overlaps(f.Pixels(caption.rectTransform)),
                                    "Product artwork and caption have separate regions: " + size + " / " + card.name
                                );
                                var hit = f.Raycast(f.Pixels((RectTransform)card.transform).center);
                                check(
                                    hit != null && hit.GetComponentInParent<Button>() == card,
                                    "Product remains clickable through the artwork: " + size + " / " + card.name
                                );
                            }

                            var detail = Get<GameObject>(shop, "panel").transform.Find("Card/DetailArtSlot");
                            foreach (string field in new[] { "coinPurchase", "crystalPurchase", "equip", "trial" })
                            {
                                var button = Get<Button>(shop, field);
                                check(
                                    !f.Pixels((RectTransform)detail).Overlaps(f.Pixels((RectTransform)button.transform)),
                                    "Action stays outside the featured image: " + size + " / " + field
                                );
                            }

                            for (int i = 0; i < expected; i++)
                            {
                                cards[i].onClick.Invoke();
                                Canvas.ForceUpdateCanvases();
                                var errors = new List<string>();
                                int labels = 0;
                                BeachPhoneUIValidation.InspectTypography(
                                    Get<GameObject>(shop, "panel").transform,
                                    size + " tab " + tab + " item " + i,
                                    ref labels,
                                    errors
                                );
                                check(
                                    errors.Count == 0,
                                    "Shop typography " + size + " / " + tab + " / " + i + ": " + string.Join(";", errors)
                                );
                            }

                            if (tab == 0)
                            {
                                cards[4].onClick.Invoke();
                            }
                            else if (tab == 1)
                            {
                                cards[0].onClick.Invoke();
                            }

                            Capture(f, folder + "/Shop-" + size.x + "x" + size.y + "-" + tab + ".png");
                        }
                    }

                    check(
                        f.Root.GetComponentsInChildren<BeachLayoutEditor>(true).All(e => Get<RectTransform[]>(e, "previews").Length == 9 && !e.GetComponentsInChildren<Transform>(true).Any(t => t.name.Contains("Crouch"))),
                        "Menu layout preview physically has nine controls without crouch"
                    );
                    var huge = new BeachProgress(coins: int.MaxValue, crystals: int.MaxValue);
                    Set(menu, "progress", huge);
                    shop.SelectTab(0);
                    f.Resize(1440, 1080, new Rect(40, 20, 1360, 1060));
                    shop.Layout();
                    var overflow = new List<string>();
                    int count = 0;
                    BeachPhoneUIValidation.InspectTypography(Get<GameObject>(shop, "panel").transform, "large wallet + safe area", ref count, overflow);
                    check(overflow.Count == 0, "Large wallet and inset safe area fit: " + string.Join(";", overflow));
                    shop.Close();
                    f.Resize(1600, 900, new Rect(0, 0, 1600, 900));
                    var dossier = Get<BeachCharacterProfileUI>(menu, "characterProfile");
                    Call(dossier, "Start");
                    dossier.Open(menu.Characters.Find("ryan"));
                    f.Layout();
                    check(
                        Get<Button>(dossier, "close").GetComponentInChildren<BeachBackArrowGraphic>() != null,
                        "Character dossier uses the matching paper back button and curved arrow"
                    );
                    Capture(f, folder + "/CharacterProfile-1600x900.png");
                    Get<Button>(dossier, "close").onClick.Invoke();
                    check(!dossier.IsOpen, "Restyled dossier back button closes the actual dossier");
                }

                if (!includeCampaignRegression)
                {
                    string focused = report.Count + " shop checks passed; four resolutions, all products, purchase/save rollback and typography; Edit Mode; 12 screenshots.\n" + string.Join("\n", report);
                    File.WriteAllText(folder + "/Authored.txt", focused);
                    return focused;
                }

                var battle = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
                try
                {
                    check(
                        !All<Transform>(battle).Any(t => t.name.Contains("Crouch")),
                        "Crouch GameObjects removed from entire battle scene, including settings"
                    );
                    var layout = All<BeachControlLayout>(battle).Single();
                    var defaults = Get<BeachControlDefaults>(layout, "defaults");
                    var targets = Get<RectTransform[]>(layout, "targets");
                    var safe = Get<RectTransform>(layout, "safeArea");
                    check(
                        targets.Length == 9 && defaults.poses.Length == 9 && defaults.titles.Length == 9 && defaults.sizes.Length == 9 && defaults.dimensions.Length == 9 && defaults.scales.Length == 9,
                        "All nine control arrays remain aligned"
                    );
                    var baseline = Newtonsoft.Json.Linq.JArray.Parse(File.ReadAllText("Docs/Testing/CoastShop-20261016/AuthoredControls-20261015.json"));
                    for (int i = 0; i < targets.Length; i++)
                    {
                        var t = targets[i];
                        var row = baseline.Single(r => (string)r["name"] == t.name);
                        Vector3 p = safe.InverseTransformPoint(t.TransformPoint(t.rect.center));
                        check(
                            Mathf.Abs((p.x - safe.rect.xMin) / safe.rect.width - (float)row["cx"]) < 0.00001f && Mathf.Abs((p.y - safe.rect.yMin) / safe.rect.height - (float)row["cy"]) < 0.00001f && t.sizeDelta.x == (float)row["w"] && t.localScale.x == (float)row["sx"],
                            "Authored position/size/scale preserved: " + t.name
                        );
                        check(
                            defaults.poses[i].id == t.name && Mathf.Abs(defaults.poses[i].x - (float)row["cx"]) < 0.00001f && Mathf.Abs(defaults.poses[i].y - (float)row["cy"]) < 0.00001f,
                            "Promoted current layout default: " + t.name
                        );
                    }

                    check(All<BeachReflectiveSurface>(battle).Length >= 1, "Campaign includes explicit stone/metal ricochet surfaces");
                    check(
                        All<Transform>(battle).Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)) == 0,
                        "No missing battle scripts"
                    );
                    using (var f = new BeachPhoneUIValidation.Fixture(false))
                    {
                        f.Resize(1600, 900, new Rect(0, 0, 1600, 900));
                        var local = f.Root.GetComponentInChildren<BeachControlLayout>(true);
                        local.ApplyProfile(new BeachProfile());
                        var localDefaults = Get<BeachControlDefaults>(local, "defaults");
                        var localTargets = Get<RectTransform[]>(local, "targets");
                        for (int i = 0; i < localTargets.Length; i++)
                        {
                            if (localTargets[i].name == "Run" || localTargets[i].name == "FireLeft") continue;
                            var r = f.Pixels(localTargets[i]);
                            check(
                                Vector2.Distance(r.center, new Vector2(localDefaults.poses[i].x * 1600, localDefaults.poses[i].y * 900)) < 1,
                                "Runtime default matches authored location: " + localTargets[i].name
                            );
                        }
                    }
                }
                finally
                {
                    EditorSceneManager.CloseScene(battle, true);
                    SceneManager.SetActiveScene(original);
                }

                var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachHubSetup.CharactersPath);
                foreach (var entry in catalog.characters.Where(e => e.Available))
                {
                    if (entry.id == "polyart")
                    {
                        check(
                            entry.playerPrefab.GetComponent<PlayerAnimation>().UsesNativeWeaponAnimations && entry.playerPrefab.GetComponent<BeachWeaponVisuals>() == null,
                            "Iron Guard retains native animation and exclusive skin"
                        );
                        continue;
                    }

                    var models = new SerializedObject(entry.playerPrefab.GetComponent<BeachWeaponVisuals>()).FindProperty("models");
                    check(
                        models.arraySize == BeachWeaponCatalog.IronGuard && models.GetArrayElementAtIndex(4).objectReferenceValue != null,
                        "Shared guns bound without Iron Guard weapon on " + entry.id
                    );
                }

                string result = report.Count + " authored shop/UI/layout checks passed; Edit Mode; in-memory wallets; 12 screenshots.\n" + string.Join("\n", report);
                File.WriteAllText(folder + "/Authored.txt", result);
                return result;
            }
            finally
            {
                EditorUserBuildSettings.development = developer;
                BeachTouchHitArea.SuspendEditorRefresh = refresh;
            }
        }
    }

    private static void Capture(BeachPhoneUIValidation.Fixture f, string file)
    {
        f.Camera.Render();
        var previous = RenderTexture.active;
        RenderTexture.active = f.Texture;
        var image = new Texture2D(f.Texture.width, f.Texture.height, TextureFormat.RGB24, false);
        try
        {
            image.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(file, image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(image);
        }
    }
}
