using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// External run_script probe. Never install this in Assets or save a scene.
public static class PresentationValidation20261025
{
    private const string Folder = "Docs/Testing/Presentation-20261025";
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly Vector2Int[] Sizes = { new Vector2Int(1600, 900), new Vector2Int(960, 540), new Vector2Int(2400, 1080), new Vector2Int(1440, 1080) };
    private static readonly string[] SaveKeys = { BeachSaveRepository.Key, BeachSaveRepository.BackupKey, BeachProfileRepository.Key, BeachProfileRepository.BackupKey };
    private static List<string> report;
    private static int failures;
    private static int captures;

    private sealed class Memory : IBeachStorage
    {
        public readonly Dictionary<string, string> Data = new Dictionary<string, string>();
        public bool TryRead(string key, out string value) { Data.TryGetValue(key, out value); return true; }
        public bool TryWrite(string key, string value) { Data[key] = value; return true; }
    }

    private sealed class Fixture : IDisposable
    {
        private readonly object value;
        private readonly Type type;
        public Fixture()
        {
            type = typeof(BeachPhoneUIValidation).GetNestedType("Fixture", BindingFlags.NonPublic);
            value = Activator.CreateInstance(type, new object[] { true });
        }
        private object Member(string name) { var f = type.GetField(name, Fields); return f != null ? f.GetValue(value) : type.GetProperty(name, Fields).GetValue(value); }
        public GameObject Root { get { return (GameObject)Member("Root"); } }
        public Camera Camera { get { return (Camera)Member("Camera"); } }
        public RectTransform Safe { get { return (RectTransform)Member("Safe"); } }
        public Canvas Canvas { get { return (Canvas)Member("Canvas"); } }
        public RenderTexture Texture { get { return (RenderTexture)Member("Texture"); } }
        public void Resize(Vector2Int size) { type.GetMethod("Resize").Invoke(value, new object[] { size.x, size.y, new Rect(24, 12, size.x - 48, size.y - 24) }); }
        public void Layout()
        {
            type.GetMethod("Layout").Invoke(value, null);
            foreach (var strip in Root.GetComponentsInChildren<BeachRosterStrip>(true)) strip.Layout();
            foreach (var menu in Root.GetComponentsInChildren<BeachChapterMenu>(true)) menu.Layout();
            Canvas.ForceUpdateCanvases();
        }
        public Rect Pixels(RectTransform rect) { return (Rect)type.GetMethod("Pixels").Invoke(value, new object[] { rect }); }
        public GameObject Raycast(Vector2 point) { return (GameObject)type.GetMethod("Raycast").Invoke(value, new object[] { point }); }
        public PointerEventData Pointer(Vector2 point) { return (PointerEventData)type.GetMethod("Pointer").Invoke(value, new object[] { 90, point }); }
        public void Dispose() { ((IDisposable)value).Dispose(); }
    }

    private static T Get<T>(object owner, string name) { return (T)owner.GetType().GetField(name, Fields).GetValue(owner); }
    private static void Call(object owner, string name) { owner.GetType().GetMethod(name, Fields).Invoke(owner, null); }
    private static void Check(bool ok, string message) { report.Add((ok ? "PASS " : "FAIL ") + message); if (!ok) failures++; }
    private static string[] SaveSnapshot() { return SaveKeys.Select(k => (PlayerPrefs.HasKey(k) ? "PRESENT:" : "ABSENT:") + PlayerPrefs.GetString(k, "")).ToArray(); }

    public static string Run() { return Execute("all", true, true, true); }
    public static string Shop() { return Execute("shop", true, false, false); }
    public static string Collection() { return Execute("collection", false, true, false); }
    public static string Chapters() { return Execute("chapters", false, false, true); }

    private static string Execute(string name, bool shop, bool collection, bool chapters)
    {
        Directory.CreateDirectory(Folder);
        report = new List<string>(); failures = 0; captures = 0;
        var before = SaveSnapshot();
        bool developer = EditorUserBuildSettings.development;
        bool refresh = BeachTouchHitArea.SuspendEditorRefresh;
        string resultPath = Folder + "/" + name + "-validation.txt";
        try
        {
            using (new BeachValidationStorageScope())
            {
                EditorUserBuildSettings.development = false;
                BeachTouchHitArea.SuspendEditorRefresh = true;
                var memory = new Memory();
                memory.Data[BeachSaveRepository.Key] = BeachSaveRepository.Encode(new BeachProgress(coins: 5000, crystals: 20, characters: 7 | (1 << BeachCharacterCatalog.DefaultIndex)));
                memory.Data[BeachProfileRepository.Key] = BeachProfileRepository.Encode(new BeachProfile { unlockedChapter = 3, selectedCharacter = BeachCharacterCatalog.DefaultId, tutorialCompleted = true, campaignIntroSeen = true });
                BeachPlatformStorage.EditorValidationStorage = memory;
                using (var f = new Fixture())
                {
                    var menu = f.Root.GetComponent<BeachMainMenu>();
                    var store = f.Root.GetComponent<BeachShopUI>();
                    Call(menu, "Start"); Call(store, "Start");
                    if (shop) CheckShop(f, menu, store);
                    if (collection) CheckCollection(f, menu);
                    if (chapters) CheckChapters(f, menu);
                }
            }
        }
        catch (Exception e)
        {
            failures++;
            report.Add("EXCEPTION " + e);
        }
        finally
        {
            EditorUserBuildSettings.development = developer;
            BeachTouchHitArea.SuspendEditorRefresh = refresh;
            Check(before.SequenceEqual(SaveSnapshot()), "All four real PlayerPrefs values and key-presence unchanged");
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Validation remained in Edit Mode");
            report.Add("SUMMARY checks=" + report.Count + " failures=" + failures + " captures=" + captures + "; isolated seeded wallet; no scene or asset save");
            File.WriteAllLines(resultPath, report);
        }
        if (failures != 0) throw new InvalidOperationException(failures + " presentation checks failed; inspect " + resultPath);
        return report.Last() + "; " + resultPath;
    }

    private static void CheckShop(Fixture f, BeachMainMenu menu, BeachShopUI shop)
    {
        shop.Open();
        var panel = Get<GameObject>(shop, "panel");
        var entries = Get<Button[]>(shop, "entries");
        foreach (var size in Sizes)
        {
            f.Resize(size);
            for (int tab = 0; tab < 3; tab++)
            {
                shop.SelectTab(tab); shop.Layout(); f.Layout();
                string tag = "Shop " + size + " tab=" + tab;
                var active = entries.Where(e => e.gameObject.activeSelf).ToArray();
                int expected = tab == 0 ? BeachWeaponCatalog.Count + 4 : tab == 1 ? BeachLoadoutCatalog.Count - 4 : 5;
                Check(active.Length == expected, tag + " all catalog products reachable");
                for (int i = 0; i < active.Length; i++)
                {
                    Reveal(f, active[i]);
                    Click(f, active[i], tag + " entry=" + i);
                    Check(Get<int>(shop, "selected") == i, tag + " actual pointer event selects entry=" + i);
                    f.Layout();
                    Typography(panel.transform, tag + " entry=" + i);
                }
                foreach (var button in panel.GetComponentsInChildren<Button>(false))
                {
                    if (button.GetComponentInParent<ScrollRect>() != null) continue;
                    ButtonBounds(f, button, tag);
                    if (button.interactable) Hit(f, button, tag + " action=" + button.name);
                }
                foreach (string field in new[] { "coinPurchase", "crystalPurchase", "equip", "trial" })
                {
                    var action = Get<Button>(shop, field);
                    if (action.gameObject.activeInHierarchy)
                        Check(!f.Pixels(Get<TextMeshProUGUI>(shop, "itemDetail").rectTransform).Overlaps(f.Pixels((RectTransform)action.transform)), tag + " description clear of " + field);
                }
                if (active.Length > 0) { Reveal(f, active[tab == 0 ? 4 : 0]); active[tab == 0 ? 4 : 0].onClick.Invoke(); }
                Capture(f, "After-Shop-" + size.x + "x" + size.y + "-" + tab + ".png");
            }
        }
        // Exercise catalog payments after screenshots so the same seed underlies every capture.
        shop.SelectTab(0); f.Layout();
        int coins = menu.Progress.Coins;
        entries[4].onClick.Invoke(); Get<Button>(shop, "coinPurchase").onClick.Invoke();
        Check(menu.Progress.OwnsWeapon(4) && menu.Progress.Coins == coins - BeachWeaponCatalog.CoinCost(4), "Shop coin purchase matches catalog cost and ownership");
        entries[2].onClick.Invoke(); Get<Button>(shop, "crystalPurchase").onClick.Invoke();
        Check(menu.CrystalConfirmationOpen && !menu.Progress.OwnsWeapon(2), "Shop crystal purchase opens confirmation before payment");
        var confirmation = Get<BeachCrystalConfirmation>(menu, "crystalConfirmation");
        Get<Button>(confirmation, "cancel").onClick.Invoke();
        Check(!menu.CrystalConfirmationOpen && menu.Progress.Crystals == 20, "Shop cancel preserves crystals and ownership");
        Get<Button>(shop, "close").onClick.Invoke();
        Check(!shop.IsOpen, "Shop existing return action closes");
        shop.Open(); Check(shop.IsOpen, "Shop repeated open works"); shop.Close();
    }

    private static void CheckCollection(Fixture f, BeachMainMenu menu)
    {
        var open = Get<Button>(menu, "charactersButton");
        var close = Get<Button>(menu, "closeCharacters");
        var panel = Get<GameObject>(menu, "characterPanel");
        var cards = Get<Button[]>(menu, "characterButtons");
        string wallet = BeachSaveRepository.Encode(menu.Progress);
        foreach (var size in Sizes)
        {
            f.Resize(size); open.onClick.Invoke(); f.Layout();
            string tag = "Collection " + size;
            Check(cards.Length == menu.Characters.characters.Length && cards.Select((b, i) => b.gameObject.activeSelf == !menu.Characters.characters[i].Retired).All(active => active), tag + " full active roster exists and retired entries stay hidden");
            for (int i = 0; i < cards.Length; i++)
            {
                if (menu.Characters.characters[i].Retired) continue;
                string selected = menu.Profile.selectedCharacter;
                Reveal(f, cards[i]); Click(f, cards[i], tag + " card=" + i); f.Layout();
                var entry = menu.Characters.characters[i];
                if (menu.OwnsCharacter(i))
                    Check(menu.Profile.selectedCharacter == entry.id && BeachProfileStore.Load().selectedCharacter == entry.id, tag + " owned selection persisted=" + i);
                else
                    Check(menu.Profile.selectedCharacter == selected, tag + " locked preview preserves selected avatar=" + i);
                Check(BeachSaveRepository.Encode(menu.Progress) == wallet, tag + " preview/selection preserves wallet=" + i);
                var portrait = cards[i].transform.Find("Portrait");
                if (portrait != null) Check(portrait.GetComponent<Image>().sprite == entry.portrait, tag + " catalog portrait=" + i);
                Typography(panel.transform, tag + " card=" + i);
            }
            foreach (var button in panel.GetComponentsInChildren<Button>(false))
                if (button.GetComponentInParent<ScrollRect>() == null) { ButtonBounds(f, button, tag); if (button.interactable) Hit(f, button, tag + " action=" + button.name); }
            Reveal(f, cards[BeachCharacterCatalog.DefaultIndex]); cards[BeachCharacterCatalog.DefaultIndex].onClick.Invoke(); f.Layout();
            Capture(f, "After-Collection-" + size.x + "x" + size.y + ".png");
            close.onClick.Invoke(); Check(!panel.activeSelf, tag + " return closes collection");
        }
    }

    private static void CheckChapters(Fixture f, BeachMainMenu menu)
    {
        var chapter = Get<BeachChapterMenu>(menu, "chapterMenu");
        var cards = Get<Button[]>(chapter, "cards");
        var previous = Get<Button>(chapter, "previousButton");
        var next = Get<Button>(chapter, "nextButton");
        var close = Get<Button>(chapter, "closeButton");
        string wallet = BeachSaveRepository.Encode(menu.Progress);
        foreach (var size in Sizes)
        {
            f.Resize(size);
            int selected = -1;
            chapter.Open(BeachChapterCatalog.ChapterCount, 1, id => selected = id); f.Layout();
            string tag = "Chapters " + size;
            Check(chapter.ChapterCount == BeachChapterCatalog.ChapterCount && cards.Length == chapter.ChapterCount, tag + " full chapter catalog");
            Check(!previous.interactable && next.interactable, tag + " initial navigation endpoints");
            Capture(f, "After-Chapters-" + size.x + "x" + size.y + "-First.png");
            int guard = 0;
            do
            {
                f.Layout(); Typography(chapter.transform, tag + " page=" + chapter.Page);
                foreach (var button in chapter.GetComponentsInChildren<Button>(false))
                {
                    if (button.GetComponentInParent<ScrollRect>() != null) { if (VisibleCenter(f, button)) Hit(f, button, tag + " visible=" + button.name); }
                    else { ButtonBounds(f, button, tag); if (button.interactable) Hit(f, button, tag + " nav=" + button.name); }
                }
                if (!next.interactable) break;
                int page = chapter.Page; Click(f, next, tag + " next"); Check(chapter.Page == page + 1, tag + " page advances once");
            } while (++guard < chapter.ChapterCount);
            Check(!next.interactable && previous.interactable, tag + " final navigation endpoints");
            Check(Get<TextMeshProUGUI>(chapter, "pageLabel").text.Contains("09 / 09 页"), tag + " final page label reports the actual ninth page");
            Capture(f, "After-Chapters-" + size.x + "x" + size.y + "-Last.png");
            close.onClick.Invoke(); Check(!chapter.IsOpen && selected == -1, tag + " return cancels selection");
            chapter.Open(3, 1, id => selected = id); chapter.Next(); f.Layout();
            Reveal(f, cards[3]); Click(f, cards[3], tag + " locked chapter=4");
            Check(chapter.IsOpen && selected == -1 && chapter.SelectedId == 1, tag + " locked chapter refuses selection");
            chapter.Close(); chapter.Open(3, 1, id => selected = id); f.Layout();
            Reveal(f, cards[0]); Click(f, cards[0], tag + " unlocked chapter=1");
            Check(!chapter.IsOpen && selected == 1, tag + " unlocked chapter callback and close");
            Check(BeachSaveRepository.Encode(menu.Progress) == wallet, tag + " navigation preserves wallet");
        }
    }

    private static bool Inside(Rect outer, Rect inner) { return inner.xMin >= outer.xMin - 1 && inner.xMax <= outer.xMax + 1 && inner.yMin >= outer.yMin - 1 && inner.yMax <= outer.yMax + 1; }
    private static bool VisibleCenter(Fixture f, Button button)
    {
        Vector2 center = f.Pixels((RectTransform)button.transform).center;
        if (!f.Pixels(f.Safe).Contains(center)) return false;
        for (Transform t = button.transform.parent; t != null; t = t.parent)
            if (t.GetComponent<RectMask2D>() != null && !f.Pixels((RectTransform)t).Contains(center)) return false;
        return true;
    }
    private static void Reveal(Fixture f, Button button)
    {
        var scroll = button.GetComponentInParent<ScrollRect>();
        if (scroll == null || scroll.viewport == null || scroll.content == null) return;
        scroll.StopMovement(); f.Layout();
        Rect viewport = f.Pixels(scroll.viewport), card = f.Pixels((RectTransform)button.transform);
        Vector2 delta = (viewport.center - card.center) / Mathf.Max(0.001f, f.Canvas.scaleFactor);
        Vector2 position = scroll.content.anchoredPosition;
        if (scroll.horizontal) position.x += delta.x;
        if (scroll.vertical) position.y += delta.y;
        scroll.content.anchoredPosition = position;
        Canvas.ForceUpdateCanvases();
    }
    private static void ButtonBounds(Fixture f, Button button, string tag)
    {
        Rect bounds = f.Pixels((RectTransform)button.transform);
        Check(Inside(f.Pixels(f.Safe), bounds), tag + " button inside safe area=" + button.name);
        Check(bounds.height >= 36f, tag + " button height >=36 capture pixels=" + button.name);
    }
    private static GameObject Hit(Fixture f, Button button, string tag)
    {
        f.Camera.Render();
        var hit = f.Raycast(f.Pixels((RectTransform)button.transform).center);
        Check(hit != null && hit.GetComponentInParent<Button>() == button, tag + " real GraphicRaycaster reaches button (hit=" + (hit == null ? "none" : hit.name) + ")");
        return hit;
    }
    private static void Click(Fixture f, Button button, string tag)
    {
        var hit = Hit(f, button, tag);
        if (hit == null || hit.GetComponentInParent<Button>() != button) return;
        ExecuteEvents.ExecuteHierarchy(hit, f.Pointer(f.Pixels((RectTransform)button.transform).center), ExecuteEvents.pointerClickHandler);
    }
    private static void Typography(Transform panel, string tag)
    {
        foreach (var text in panel.GetComponentsInChildren<TextMeshProUGUI>(false))
        {
            text.ForceMeshUpdate();
            Rect rect = text.rectTransform.rect;
            bool outside = text.textInfo.characterInfo.Take(text.textInfo.characterCount).Any(c => c.isVisible && (c.bottomLeft.x < rect.xMin - 1 || c.topRight.x > rect.xMax + 1 || c.bottomLeft.y < rect.yMin - 1 || c.topRight.y > rect.yMax + 1));
            Check(!text.isTextOverflowing && !outside, tag + " glyphs fit " + text.transform.parent.name + "/" + text.name + " text=" + text.text.Replace("\n", " | "));
        }
    }
    private static void Capture(Fixture f, string name)
    {
        f.Layout(); f.Camera.Render();
        var previous = RenderTexture.active;
        var image = new Texture2D(f.Texture.width, f.Texture.height, TextureFormat.RGB24, false);
        try { RenderTexture.active = f.Texture; image.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0); image.Apply(); File.WriteAllBytes(Folder + "/" + name, image.EncodeToPNG()); captures++; }
        finally { RenderTexture.active = previous; UnityEngine.Object.DestroyImmediate(image); }
    }
}
