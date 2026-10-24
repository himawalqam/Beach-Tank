using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class BeachShopLedgerValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private const string Folder = "Docs/Testing/Feedback-20261024";
    private static T Get<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);
    private static void Call(object owner, string name) => owner.GetType().GetMethod(name, Hidden).Invoke(owner, null);

    public static string Run()
    {
        Directory.CreateDirectory(Folder);
        string[] saveKeys = { BeachSaveRepository.Key, BeachSaveRepository.BackupKey, BeachProfileRepository.Key, BeachProfileRepository.BackupKey };
        var before = saveKeys.Select(k => PlayerPrefs.GetString(k, "<missing>")).ToArray();
        bool developer = EditorUserBuildSettings.development;
        var report = new List<string>();
        Action<bool, string> check = (ok, label) =>
        {
            if (!ok) throw new InvalidOperationException("Shop ledger: " + label);
            report.Add("PASS " + label);
        };
        try
        {
            using (new BeachValidationStorageScope())
            {
                EditorUserBuildSettings.development = false;
                using (var fixture = new BeachPhoneUIValidation.Fixture(true))
                {
                    var memory = new BeachEconomyValidation.Memory();
                    memory.Data[BeachSaveRepository.Key] = BeachSaveRepository.Encode(new BeachProgress(coins: 5000, crystals: 20));
                    memory.Data[BeachProfileRepository.Key] = BeachProfileRepository.Encode(new BeachProfile { selectedCharacter = BeachCharacterCatalog.DefaultId, tutorialCompleted = true });
                    BeachPlatformStorage.EditorValidationStorage = memory;
                    var menu = fixture.Root.GetComponent<BeachMainMenu>();
                    Call(menu, "Start");
                    var shop = fixture.Root.GetComponent<BeachShopUI>();
                    Call(shop, "Start");
                    shop.Open();
                    var panel = Get<GameObject>(shop, "panel");
                    var entries = Get<Button[]>(shop, "entries");
                    check(!panel.transform.Find("Card/CoastalFrame").gameObject.activeSelf, "Decorative frame replaced by real Canvas layout");
                    check(!panel.transform.Find("Backdrop").gameObject.activeSelf, "No decorative backdrop blur");
                    check(!panel.transform.Find("Card/LoadoutPaper").gameObject.activeSelf, "Legacy paper cannot obscure high-contrast equipped footer");
                    int balance = menu.Progress.Coins;
                    entries[4].onClick.Invoke();
                    Get<Button>(shop, "coinPurchase").onClick.Invoke();
                    check(menu.Progress.OwnsWeapon(4) && menu.Progress.Coins == balance - BeachWeaponCatalog.CoinCost(4), "Coin purchase preserves catalog price and ownership");
                    entries[2].onClick.Invoke();
                    Get<Button>(shop, "crystalPurchase").onClick.Invoke();
                    check(menu.CrystalConfirmationOpen && !menu.Progress.OwnsWeapon(2), "Crystal action requires existing confirmation");
                    var confirmation = Get<BeachCrystalConfirmation>(menu, "crystalConfirmation");
                    Get<Button>(confirmation, "cancel").onClick.Invoke();
                    check(!menu.CrystalConfirmationOpen && menu.Progress.Crystals == 20, "Cancelling crystal confirmation preserves wallet");

                    foreach (var size in new[] { new Vector2Int(960, 540), new Vector2Int(1600, 900), new Vector2Int(2400, 1080), new Vector2Int(1440, 1080) })
                    {
                        fixture.Resize(size.x, size.y, new Rect(24, 12, size.x - 48, size.y - 24));
                        for (int tab = 0; tab < 3; tab++)
                        {
                            shop.SelectTab(tab);
                            fixture.Layout();
                            shop.Layout();
                            Canvas.ForceUpdateCanvases();
                            fixture.Camera.Render();
                            var active = entries.Where(e => e.gameObject.activeSelf).ToArray();
                            check(active.Length == (tab == 0 ? BeachWeaponCatalog.Count + 4 : tab == 1 ? BeachLoadoutCatalog.Count - 4 : 5), size + " tab " + tab + " contains every item");
                            foreach (var entry in active)
                            {
                                entry.onClick.Invoke();
                                Canvas.ForceUpdateCanvases();
                                var art = (RectTransform)entry.transform.Find("ArtSlot");
                                var caption = entry.GetComponentInChildren<TextMeshProUGUI>();
                                caption.ForceMeshUpdate();
                                check(!fixture.Pixels(art).Overlaps(fixture.Pixels(caption.rectTransform)), size + " artwork separate from caption " + entry.name);
                                var point = fixture.Pixels((RectTransform)entry.transform).center;
                                var hit = fixture.Raycast(point);
                                check(hit != null && hit.GetComponentInParent<Button>() == entry, size + " product touch reaches " + entry.name + " (hit " + (hit == null ? "none" : hit.name) + ")");
                                foreach (var text in panel.GetComponentsInChildren<TextMeshProUGUI>(false))
                                {
                                    text.ForceMeshUpdate();
                                    check(!text.isTextOverflowing, size + " tab " + tab + " text fits: " + text.name + " / " + text.text.Replace("\n", " | "));
                                }
                            }
                            foreach (var button in panel.GetComponentsInChildren<Button>(false))
                            {
                                Rect bounds = fixture.Pixels((RectTransform)button.transform);
                                Rect safe = fixture.Pixels(fixture.Safe);
                                check(bounds.xMin >= safe.xMin - 1 && bounds.xMax <= safe.xMax + 1 && bounds.yMin >= safe.yMin - 1 && bounds.yMax <= safe.yMax + 1, size + " safe area " + button.name);
                                check(bounds.height >= 36, size + " touch height >=36px at smallest capture " + button.name);
                            }
                            var detail = Get<TextMeshProUGUI>(shop, "itemDetail").rectTransform;
                            foreach (string field in new[] { "coinPurchase", "crystalPurchase", "equip", "trial" })
                            {
                                var button = Get<Button>(shop, field);
                                check(!fixture.Pixels(detail).Overlaps(fixture.Pixels((RectTransform)button.transform)), size + " description avoids " + field);
                            }
                            active[tab == 0 ? 4 : 0].onClick.Invoke();
                            Capture(fixture, "Shop-" + size.x + "x" + size.y + "-" + tab + ".png");
                        }
                    }
                    shop.Close();
                    check(!shop.IsOpen, "Existing return button closes the shop");
                    shop.Open();
                    check(shop.IsOpen, "Repeated opening restores working selection");
                }
            }
            check(before.SequenceEqual(saveKeys.Select(k => PlayerPrefs.GetString(k, "<missing>"))), "Four real save values unchanged");
            File.WriteAllLines(Folder + "/shop-validation.txt", report);
            return report.Count + " shop checks passed; 12 captures; real saves unchanged";
        }
        finally
        {
            EditorUserBuildSettings.development = developer;
        }
    }

    private static void Capture(BeachPhoneUIValidation.Fixture fixture, string name)
    {
        fixture.Layout();
        Canvas.ForceUpdateCanvases();
        fixture.Camera.Render();
        var previous = RenderTexture.active;
        var image = new Texture2D(fixture.Texture.width, fixture.Texture.height, TextureFormat.RGB24, false);
        try
        {
            RenderTexture.active = fixture.Texture;
            image.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(Folder + "/" + name, image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(image);
        }
    }
}
