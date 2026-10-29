if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Edit Mode only.");
var report = new System.Collections.Generic.List<string>();
int failures = 0;
System.Action<bool, string> check = (ok, message) =>
{
    report.Add((ok ? "PASS " : "FAIL ") + message);
    if (!ok) failures++;
};
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
var fixtureType = typeof(BeachValidationUI).GetNestedType("Fixture", System.Reflection.BindingFlags.NonPublic);
var scope = new BeachValidationStorageScope();
object fixture = null;
try
{
    fixture = System.Activator.CreateInstance(fixtureType, new object[] { true });
    var root = (GameObject)fixtureType.GetField("Root").GetValue(fixture);
    var camera = (Camera)fixtureType.GetField("Camera").GetValue(fixture);
    var canvas = (Canvas)fixtureType.GetField("Canvas").GetValue(fixture);
    var menu = root.GetComponent<BeachMainMenu>();
    var shop = root.GetComponent<BeachShopUI>();
    typeof(BeachMainMenu).GetMethod("Start", flags).Invoke(menu, null);
    typeof(BeachShopUI).GetMethod("Start", flags).Invoke(shop, null);
    typeof(BeachMainMenu).GetField("progress", flags).SetValue(menu, new BeachProgress(coins: 5000, crystals: 20));
    var entries = (UnityEngine.UI.Button[])typeof(BeachShopUI).GetField("entries", flags).GetValue(shop);
    var presentation = root.GetComponent<BeachShopPresentation>();
    var art = (UnityEngine.UI.RawImage[])typeof(BeachShopPresentation).GetField("entryArt", flags).GetValue(presentation);
    var panel = (GameObject)typeof(BeachShopUI).GetField("panel", flags).GetValue(shop);
    System.Action<string> capture = name =>
    {
        var target = (RenderTexture)fixtureType.GetProperty("Texture").GetValue(fixture, null);
        var active = RenderTexture.active;
        var bitmap = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        try
        {
            camera.Render();
            RenderTexture.active = target;
            bitmap.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            bitmap.Apply();
            System.IO.File.WriteAllBytes("Docs/Testing/ShopChapterPause-20261029/" + name + ".png", bitmap.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = active;
            UnityEngine.Object.DestroyImmediate(bitmap);
        }
    };
    System.Func<RectTransform, Rect> pixels = rect => (Rect)fixtureType.GetMethod("Pixels").Invoke(fixture, new object[] { rect });
    System.Action refresh = () =>
    {
        fixtureType.GetMethod("Layout").Invoke(fixture, null);
        Canvas.ForceUpdateCanvases();
    };
    foreach (var size in new[] { new Vector2Int(1600, 900), new Vector2Int(960, 540), new Vector2Int(2400, 1080), new Vector2Int(1440, 1080) })
    {
        fixtureType.GetMethod("Resize").Invoke(fixture, new object[] { size.x, size.y, new Rect(24, 12, size.x - 48, size.y - 24) });
        shop.Open();
        refresh();
        Vector2 artWellSize = Vector2.zero;
        for (int tab = 0; tab < 3; tab++)
        {
            shop.SelectTab(tab);
            shop.Layout();
            refresh();
            string tag = size + " tab=" + tab;
            int count = tab == 0 ? BeachWeaponCatalog.Count + 4 : tab == 1 ? BeachLoadoutCatalog.Count - 4 : 5;
            var scroll = entries[0].GetComponentInParent<UnityEngine.UI.ScrollRect>();
            check(scroll != null && scroll.vertical && !scroll.horizontal && scroll.content != null && scroll.viewport != null,
                tag + " existing item buttons are inside a bound vertical ScrollRect");
            var well = entries[0].transform.Find("ArtWell") as RectTransform;
            if ((size.x == 1600) || (size.x == 1440 && tab == 1) || (size.x == 2400 && tab == 0))
                capture("Shop-" + size.x + "x" + size.y + "-Tab" + tab);
            check(well != null && well.rect.height >= 125f && well.rect.width >= ((RectTransform)entries[0].transform).rect.width * 0.85f,
                tag + " artwork has a substantially larger shared display area");
            if (tab == 0 && well != null) artWellSize = well.rect.size;
            if (tab > 0 && well != null) check(Vector2.Distance(well.rect.size, artWellSize) < 1f, tag + " equipment and contract art use the same size as weapons");
            check(entries[0].GetComponent<RectTransform>().rect.height >= 200f, tag + " item rows retain readable image height instead of shrinking to fit");
            if (scroll == null) continue;
            check(scroll.content.rect.height > scroll.viewport.rect.height, tag + " overflow creates actual scrollable content");
            check(Mathf.Abs(scroll.verticalNormalizedPosition - 1f) < 0.01f, tag + " changing tabs starts at the top");
            var beforeWallet = BeachSaveRepository.Encode(menu.Progress);
            scroll.verticalNormalizedPosition = 0f;
            scroll.StopMovement();
            refresh();
            if (size.x == 960 && tab == 0) capture("Shop-960x540-Bottom");
            Rect viewport = pixels(scroll.viewport);
            Rect last = pixels((RectTransform)entries[count - 1].transform);
            check(last.yMin >= viewport.yMin - 1f && last.yMax <= viewport.yMax + 1f, tag + " final row is fully reachable at the bottom");
            camera.Render();
            var hit = (GameObject)fixtureType.GetMethod("Raycast").Invoke(fixture, new object[] { last.center });
            check(hit != null && hit.GetComponentInParent<UnityEngine.UI.Button>() == entries[count - 1], tag + " final-row button receives the actual raycast");
            float position = scroll.verticalNormalizedPosition;
            entries[count - 1].onClick.Invoke();
            refresh();
            check(Mathf.Abs(scroll.verticalNormalizedPosition - position) < 0.01f, tag + " selection refresh preserves scroll position");
            check((int)typeof(BeachShopUI).GetField("selected", flags).GetValue(shop) == count - 1, tag + " final-row selection updates the original shop selection");
            check(beforeWallet == BeachSaveRepository.Encode(menu.Progress), tag + " scrolling and selection do not alter the wallet");
            foreach (string field in new[] { "equippedLabel", "upgrade" })
            {
                var value = typeof(BeachShopUI).GetField(field, flags).GetValue(shop) as Component;
                check(value != null && !viewport.Overlaps(pixels((RectTransform)value.transform)), tag + " viewport stays clear of fixed footer " + field);
            }
            foreach (var label in panel.GetComponentsInChildren<TMPro.TextMeshProUGUI>(false))
            {
                label.ForceMeshUpdate();
                check(!label.isTextOverflowing, tag + " label fits " + label.transform.parent.name + "/" + label.name);
            }
            scroll.verticalNormalizedPosition = 1f;
            refresh();
            var pointer = (UnityEngine.EventSystems.PointerEventData)fixtureType.GetMethod("Pointer").Invoke(fixture, new object[] { 88, viewport.center });
            scroll.OnInitializePotentialDrag(pointer);
            scroll.OnBeginDrag(pointer);
            pointer.position += new Vector2(0f, Mathf.Min(160f, viewport.height * 0.5f));
            pointer.delta = new Vector2(0f, 160f);
            scroll.OnDrag(pointer);
            scroll.OnEndDrag(pointer);
            scroll.StopMovement();
            check(scroll.content.anchoredPosition.y > 20f, tag + " native pointer drag scrolls the list");
        }
        shop.Close();
        shop.Open();
        refresh();
        check(panel.GetComponentsInChildren<UnityEngine.UI.ScrollRect>(true).Length == 1, size + " repeated open reuses a single shop scroll view");
    }
    shop.SelectTab(0);
    var itemScroll = entries[0].GetComponentInParent<UnityEngine.UI.ScrollRect>();
    itemScroll.verticalNormalizedPosition = 0.37f;
    itemScroll.StopMovement();
    refresh();
    float beforeResize = itemScroll.verticalNormalizedPosition;
    fixtureType.GetMethod("Resize").Invoke(fixture, new object[] { 1920, 1080, new Rect(32, 20, 1856, 1040) });
    shop.Layout();
    refresh();
    check(Mathf.Abs(itemScroll.verticalNormalizedPosition - beforeResize) < 0.015f, "resizing preserves the relative item scroll position");
    entries[1].onClick.Invoke();
    int coins = menu.Progress.Coins;
    float beforeBuy = itemScroll.verticalNormalizedPosition;
    var purchase = (UnityEngine.UI.Button)typeof(BeachShopUI).GetField("coinPurchase", flags).GetValue(shop);
    purchase.onClick.Invoke();
    refresh();
    check(menu.Progress.OwnsWeapon(1) && menu.Progress.Coins == coins - BeachWeaponCatalog.CoinCost(1), "actual shop purchase retains canonical price and wallet debit");
    check(Mathf.Abs(itemScroll.verticalNormalizedPosition - beforeBuy) < 0.01f, "purchase refresh preserves the current scroll position");
    coins = menu.Progress.Coins;
    var equip = (UnityEngine.UI.Button)typeof(BeachShopUI).GetField("equip", flags).GetValue(shop);
    equip.onClick.Invoke();
    refresh();
    check(BeachEconomy.SelectedWeapon(menu.Progress, menu.CharacterId) == 1 && menu.Progress.Coins == coins,
        "actual equip callback changes weapon without charging twice");
}
finally
{
    if (fixture != null) ((System.IDisposable)fixture).Dispose();
    scope.Dispose();
}
System.IO.File.WriteAllLines("Docs/Testing/ShopChapterPause-20261029/shop-latest.txt", report.ToArray());
return new { checks = report.Count, failures = failures };
