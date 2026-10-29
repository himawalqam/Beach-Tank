if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Edit Mode only.");
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
var fixtureType = typeof(BeachValidationUI).GetNestedType("Fixture", System.Reflection.BindingFlags.NonPublic);
System.Func<object, string, object> field = (owner, name) => owner.GetType().GetField(name, flags).GetValue(owner);
System.Action<object, string> call = (owner, name) => owner.GetType().GetMethod(name, flags).Invoke(owner, null);
var report = new System.Collections.Generic.List<string>();
System.Action<bool, string> check = (ok, name) => report.Add((ok ? "PASS " : "FAIL ") + name);
System.Action<object, string> capture = (fixture, name) =>
{
    var camera = (Camera)field(fixture, "Camera");
    var texture = (RenderTexture)fixtureType.GetProperty("Texture").GetValue(fixture, null);
    var active = RenderTexture.active;
    var bitmap = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
    try
    {
        camera.Render();
        RenderTexture.active = texture;
        bitmap.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
        bitmap.Apply();
        System.IO.File.WriteAllBytes("Docs/Testing/ShopChapterPause-20261029/Before-" + name + ".png", bitmap.EncodeToPNG());
    }
    finally
    {
        RenderTexture.active = active;
        UnityEngine.Object.DestroyImmediate(bitmap);
    }
};
using (new BeachValidationStorageScope())
{
    using (var fixture = (System.IDisposable)System.Activator.CreateInstance(fixtureType, new object[] { true }))
    {
        var root = (GameObject)field(fixture, "Root");
        var menu = root.GetComponent<BeachMainMenu>();
        call(menu, "Start");
        var shop = root.GetComponent<BeachShopUI>();
        call(shop, "Start");
        fixtureType.GetMethod("Resize").Invoke(fixture, new object[] { 1600, 900, new Rect(24, 12, 1552, 876) });
        shop.Open();
        call(fixture, "Layout");
        var entries = (UnityEngine.UI.Button[])field(shop, "entries");
        var art = (UnityEngine.UI.RawImage[])field(root.GetComponent<BeachShopPresentation>(), "entryArt");
        var row = (RectTransform)entries[0].transform;
        var slot = (RectTransform)art[0].transform.parent;
        check(row.rect.height >= 210f, "shop keeps generous row height instead of squeezing every item onscreen");
        check(slot.rect.width >= row.rect.width * 0.85f && slot.rect.height >= 110f, "shop artwork gets a large shared image well");
        var scroller = entries[0].GetComponentInParent<UnityEngine.UI.ScrollRect>();
        check(scroller != null && scroller.vertical && scroller.content.rect.height > scroller.viewport.rect.height,
            "shop excess items have a real vertical scroll viewport");
        capture(fixture, "Shop");
        shop.Close();
        var chapter = root.GetComponentInChildren<BeachChapterMenu>(true);
        chapter.Open(25, 4, id => { });
        call(fixture, "Layout");
        chapter.Layout();
        Canvas.ForceUpdateCanvases();
        var strip = (BeachChapterScroll)field(chapter, "scroll");
        var cards = (UnityEngine.UI.Button[])field(chapter, "cards");
        var viewport = (Rect)fixtureType.GetMethod("Pixels").Invoke(fixture, new object[] { strip.viewport });
        int complete = 0;
        foreach (var card in cards)
        {
            var rect = (Rect)fixtureType.GetMethod("Pixels").Invoke(fixture, new object[] { (RectTransform)card.transform });
            if (rect.xMin >= viewport.xMin - 1f && rect.xMax <= viewport.xMax + 1f) complete++;
        }
        check(complete == 5, "chapter page contains exactly five complete cards, actual " + complete);
        check(((TMPro.TextMeshProUGUI)field(chapter, "pageLabel")).text.Contains("/ 05"), "25 chapters use five pages");
        chapter.Next();
        var body = strip.transform.parent;
        var act = body.Find("CampaignAct1").GetComponent<UnityEngine.UI.Image>();
        check(act.color.r < 0.2f && act.color.b > 0.3f, "browsing the next page updates act highlighting");
        capture(fixture, "Chapters");
    }
}
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var battle = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(BeachEditorAssets.BattleScene);
bool opened = !battle.isLoaded;
if (opened) battle = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(BeachEditorAssets.BattleScene, UnityEditor.SceneManagement.OpenSceneMode.Additive);
try
{
    using (var fixture = (System.IDisposable)System.Activator.CreateInstance(fixtureType, new object[] { false }))
    {
        var root = (GameObject)field(fixture, "Root");
        fixtureType.GetMethod("Resize").Invoke(fixture, new object[] { 1600, 900, new Rect(24, 12, 1552, 876) });
        var pause = (RectTransform)root.transform.Find("SafeArea/GameplayHUD/Pause");
        check(pause.rect.width >= 112f && pause.rect.height >= 112f, "pause button artwork is enlarged to112 reference units");
    }
}
finally
{
    if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(battle, true);
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
}
System.IO.File.WriteAllLines("Docs/Testing/ShopChapterPause-20261029/baseline.txt", report.ToArray());
return report;
