using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class LobbyLoadoutValidation
{
    private const BindingFlags Fields = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private const string Folder = "Docs/Testing/LobbyLoadout-20261025";
    private static readonly Vector2Int[] Sizes = { new Vector2Int(1600, 900), new Vector2Int(960, 540), new Vector2Int(2400, 1080), new Vector2Int(1440, 1080) };
    private static T Get<T>(object owner, string name) => (T)owner.GetType().GetField(name, Fields).GetValue(owner);
    private static void Set(object owner, string name, object value) => owner.GetType().GetField(name, Fields).SetValue(owner, value);
    private static void Call(object owner, string name) => owner.GetType().GetMethod(name, Fields).Invoke(owner, null);

    public static string Run()
    {
        Directory.CreateDirectory(Folder);
        var report = new List<string>();
        int failures = 0;
        Action<bool, string> check = (ok, text) => { report.Add((ok ? "PASS " : "FAIL ") + text); if (!ok) failures++; };
        var keys = new[] { BeachSaveRepository.Key, BeachSaveRepository.BackupKey, BeachProfileRepository.Key, BeachProfileRepository.BackupKey };
        var before = keys.Select(k => PlayerPrefs.HasKey(k) + ":" + PlayerPrefs.GetString(k, "")).ToArray();
        bool developer = EditorUserBuildSettings.development;
        var fixtureType = typeof(BeachPhoneUIValidation).GetNestedType("Fixture", BindingFlags.NonPublic);
        try
        {
            using (new BeachValidationStorageScope())
            {
                EditorUserBuildSettings.development = false;
                var fixture = Activator.CreateInstance(fixtureType, new object[] { true });
                try
                {
                    var root = (GameObject)fixtureType.GetField("Root").GetValue(fixture);
                    var menu = root.GetComponent<BeachMainMenu>();
                    Call(menu, "Start");
                    var shop = root.GetComponent<BeachShopUI>();
                    Call(shop, "Start");
                    Set(menu, "progress", new BeachProgress(coins: 5000, weapons: 63, characters: 4095, crystals: 20));
                    menu.Profile.selectedCharacter = BeachCharacterCatalog.DefaultId;
                    var home = Get<GameObject>(menu, "home");
                    var presentation = root.GetComponent<BeachShopPresentation>();
                    var pictures = Get<Texture2D[]>(presentation, "weaponPictures");
                    foreach (var size in Sizes)
                    {
                        string tag = size.ToString();
                        fixtureType.GetMethod("Resize").Invoke(fixture, new object[] { size.x, size.y, new Rect(24, 12, size.x - 48, size.y - 24) });
                        for (int weapon = 0; weapon < BeachWeaponCatalog.Count; weapon++)
                        {
                            menu.Profile.selectedCharacter = weapon == BeachWeaponCatalog.IronGuard ? menu.Characters.characters[4].id : BeachCharacterCatalog.DefaultId;
                            check(menu.PurchaseWeapon(weapon), tag + " normal owned weapon selection " + weapon);
                            menu.RefreshMenu();
                            fixtureType.GetMethod("Layout").Invoke(fixture, null);
                            var art = home.transform.Find("HeroPlate/WeaponArtSlot/WeaponArtwork")?.GetComponent<RawImage>();
                            var title = home.transform.Find("HeroPlate/WeaponTitle")?.GetComponent<TextMeshProUGUI>();
                            check(art != null && art.enabled && art.texture == pictures[weapon], tag + " authoritative weapon artwork " + weapon);
                            check(title != null && title.text.Contains(BeachWeaponCatalog.Title(weapon)), tag + " authoritative weapon title " + weapon);
                            check(menu.Progress.Coins == 5000 && menu.Progress.Crystals == 20, tag + " equip never spends currency " + weapon);
                            Typography(home.transform, check, tag + " lobby weapon " + weapon);
                            if (art != null) Capture(fixtureType, fixture, "Lobby-" + size.x + "x" + size.y + "-Weapon" + weapon + ".png");
                        }
                        Get<Button>(menu, "charactersButton").onClick.Invoke();
                        fixtureType.GetMethod("Layout").Invoke(fixture, null);
                        ((Camera)fixtureType.GetField("Camera").GetValue(fixture)).Render();
                        var panel = Get<GameObject>(menu, "characterPanel");
                        var dossier = Get<Button>(menu, "characterInfo");
                        var close = Get<Button>(menu, "closeCharacters");
                        var unlock = Get<Button>(menu, "unlockCharacter");
                        var viewport = panel.GetComponentInChildren<BeachRosterStrip>().viewport;
                        var infoRect = Pixels(fixtureType, fixture, (RectTransform)dossier.transform);
                        var closeRect = Pixels(fixtureType, fixture, (RectTransform)close.transform);
                        var unlockRect = Pixels(fixtureType, fixture, (RectTransform)unlock.transform);
                        check(infoRect.yMax < Pixels(fixtureType, fixture, viewport).yMin, tag + " dossier is below character cards");
                        check(!infoRect.Overlaps(unlockRect) && infoRect.height >= 36, tag + " dossier has separate reachable lower action");
                        check(close.image.sprite != dossier.image.sprite && close.image.color != dossier.image.color, tag + " return has distinct sprite and palette");
                        check(closeRect.yMin > size.y * 0.8f, tag + " return retains top position");
                        foreach (var button in new[] { dossier, close })
                        {
                            var hit = (GameObject)fixtureType.GetMethod("Raycast").Invoke(fixture, new object[] { Pixels(fixtureType, fixture, (RectTransform)button.transform).center });
                            check(hit != null && hit.GetComponentInParent<Button>() == button, tag + " button receives raycast " + button.name + " hit=" + (hit == null ? "none" : hit.name));
                        }
                        Typography(panel.transform, check, tag + " collection");
                        Capture(fixtureType, fixture, "Collection-" + size.x + "x" + size.y + ".png");
                        close.onClick.Invoke();
                        check(!panel.activeSelf, tag + " return closes collection");
                    }
                    menu.Profile.selectedCharacter = BeachCharacterCatalog.DefaultId;
                    menu.PurchaseWeapon(4);
                    var expected = pictures[4];
                    try
                    {
                        pictures[4] = null;
                        menu.RefreshMenu();
                        var art = home.transform.Find("HeroPlate/WeaponArtSlot/WeaponArtwork")?.GetComponent<RawImage>();
                        var title = home.transform.Find("HeroPlate/WeaponTitle")?.GetComponent<TextMeshProUGUI>();
                        check(art != null && !art.enabled && art.texture == null, "Missing picture clears old weapon art");
                        check(title != null && title.text.Contains(BeachWeaponCatalog.Title(4)), "Missing picture retains exact equipped name");
                    }
                    finally { pictures[4] = expected; }
                    menu.RefreshMenu();
                    shop.Open();
                    Get<Button[]>(shop, "entries")[1].onClick.Invoke();
                    Get<Button>(shop, "equip").onClick.Invoke();
                    shop.Close();
                    check(home.transform.Find("HeroPlate/WeaponTitle")?.GetComponent<TextMeshProUGUI>().text.Contains(BeachWeaponCatalog.Title(1)) == true, "Actual shop equip and return immediately updates lobby");
                }
                finally { ((IDisposable)fixture).Dispose(); }
            }
        }
        catch (Exception e) { failures++; report.Add("EXCEPTION " + e); }
        finally
        {
            EditorUserBuildSettings.development = developer;
            check(before.SequenceEqual(keys.Select(k => PlayerPrefs.HasKey(k) + ":" + PlayerPrefs.GetString(k, ""))), "All four real save values and key presence unchanged");
            report.Add("SUMMARY checks=" + report.Count + " failures=" + failures);
            File.WriteAllLines(Folder + "/validation.txt", report);
        }
        if (failures != 0) throw new InvalidOperationException(report.Last());
        return report.Last();
    }

    private static Rect Pixels(Type type, object fixture, RectTransform item) => (Rect)type.GetMethod("Pixels").Invoke(fixture, new object[] { item });

    private static void Typography(Transform root, Action<bool, string> check, string tag)
    {
        foreach (var label in root.GetComponentsInChildren<TextMeshProUGUI>(false))
        {
            label.ForceMeshUpdate();
            var rect = label.rectTransform.rect;
            bool outside = label.textInfo.characterInfo.Take(label.textInfo.characterCount).Any(c => c.isVisible && (c.bottomLeft.x < rect.xMin - 1 || c.topRight.x > rect.xMax + 1 || c.bottomLeft.y < rect.yMin - 1 || c.topRight.y > rect.yMax + 1));
            check(!outside && !label.isTextOverflowing, tag + " text fits " + label.name);
        }
    }

    private static void Capture(Type type, object fixture, string name)
    {
        var camera = (Camera)type.GetField("Camera").GetValue(fixture);
        var texture = (RenderTexture)type.GetProperty("Texture").GetValue(fixture);
        camera.Render();
        var previous = RenderTexture.active;
        var bitmap = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
        try { RenderTexture.active = texture; bitmap.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0); bitmap.Apply(); File.WriteAllBytes(Folder + "/" + name, bitmap.EncodeToPNG()); }
        finally { RenderTexture.active = previous; UnityEngine.Object.DestroyImmediate(bitmap); }
    }
}
