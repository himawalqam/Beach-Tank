if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Edit Mode only");
var folder = "Docs/Testing/UILayoutFollowup-20261028/";
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
var fixtureType = typeof(BeachValidationUI).GetNestedType("Fixture", System.Reflection.BindingFlags.NonPublic);
Func<object, string, object> field = (owner, name) => owner.GetType().GetField(name, flags).GetValue(owner);
var report = new List<string>();
int failures = 0;
Action<bool, string> check = (ok, label) =>
{
    report.Add((ok ? "PASS " : "FAIL ") + label);
    if (!ok) failures++;
};
Action<object, string> capture = (fixture, name) =>
{
    fixtureType.GetMethod("Layout").Invoke(fixture, null);
    var camera = (Camera)field(fixture, "Camera");
    var texture = (RenderTexture)fixtureType.GetProperty("Texture").GetValue(fixture);
    var previous = RenderTexture.active;
    var bitmap = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
    try
    {
        camera.Render();
        RenderTexture.active = texture;
        bitmap.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
        bitmap.Apply();
        System.IO.File.WriteAllBytes(folder + name + ".png", bitmap.EncodeToPNG());
    }
    finally
    {
        RenderTexture.active = previous;
        UnityEngine.Object.DestroyImmediate(bitmap);
    }
};
Func<object, RectTransform, Rect> pixels = (fixture, rect) => (Rect)fixtureType.GetMethod("Pixels").Invoke(fixture, new object[] { rect });
var sizes = new[] { new Vector2Int(1600, 900), new Vector2Int(960, 540), new Vector2Int(2400, 1080), new Vector2Int(1440, 1080) };
using (var fixture = (IDisposable)Activator.CreateInstance(fixtureType, new object[] { true }))
{
    var root = (GameObject)field(fixture, "Root");
    var editor = root.GetComponentInChildren<BeachLayoutEditor>(true);
    var toolbar = (RectTransform)editor.transform.Find("Toolbar");
    var campaign = root.GetComponent<BeachCampaignPresentation>();
    campaign.InitializeHub(new BeachProfile { campaignIntroSeen = true }, false);
    foreach (var size in sizes)
    {
        fixtureType.GetMethod("Resize").Invoke(fixture, new object[] { size.x, size.y, new Rect(32, 18, size.x - 64, size.y - 36) });
        editor.Open(new BeachProfile());
        editor.ShowPreferences(false);
        capture(fixture, "Toolbar-" + size.x + "x" + size.y);
        var safe = pixels(fixture, (RectTransform)field(fixture, "Safe"));
        var rect = pixels(fixture, toolbar);
        check(rect.xMin >= safe.xMin && rect.xMax <= safe.xMax && rect.yMin >= safe.yMin && rect.yMax <= safe.yMax,
            size + " toolbar remains inside safe area " + rect + " safe=" + safe);
        check(toolbar.rect.width > 1000f, size + " toolbar wider than old 937 units");
        foreach (var text in toolbar.GetComponentsInChildren<TMPro.TextMeshProUGUI>())
        {
            text.ForceMeshUpdate();
            check(!text.isTextOverflowing, size + " toolbar text fits: " + text.name);
        }
        editor.ShowPreferences(true);
        capture(fixture, "Preferences-" + size.x + "x" + size.y);
        editor.Close();
        campaign.ShowBriefing(2, () => { });
        var dialog = (GameObject)field(campaign, "dialog");
        var shade = dialog.GetComponent<UnityEngine.UI.Image>();
        dialog.GetComponent<BeachFullScreenModal>().Refresh();
        capture(fixture, "Sortie-" + size.x + "x" + size.y);
        var shadeRect = pixels(fixture, (RectTransform)dialog.transform);
        var canvasRect = pixels(fixture, (RectTransform)root.transform);
        check(Mathf.Abs(shadeRect.xMin - canvasRect.xMin) < 1f && Mathf.Abs(shadeRect.xMax - canvasRect.xMax) < 1f
            && Mathf.Abs(shadeRect.yMin - canvasRect.yMin) < 1f && Mathf.Abs(shadeRect.yMax - canvasRect.yMax) < 1f,
            size + " sortie shade covers full canvas including unsafe edges");
        check(shade.sprite == null && shade.type == UnityEngine.UI.Image.Type.Simple && shade.raycastTarget,
            size + " sortie shade rectangular and blocks background input");
        var card = dialog.transform.Find("Card");
        check(card.GetComponent<UnityEngine.UI.Image>().sprite != null, size + " content card keeps its own artwork");
        campaign.CloseBriefing();
        check(!campaign.IsOpen, size + " briefing return works");
    }
}
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var battle = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(BeachEditorAssets.BattleScene);
bool opened = !battle.isLoaded;
if (opened) battle = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(BeachEditorAssets.BattleScene, UnityEditor.SceneManagement.OpenSceneMode.Additive);
try
{
    using (var fixture = (IDisposable)Activator.CreateInstance(fixtureType, new object[] { false }))
    {
        var root = (GameObject)field(fixture, "Root");
        var hud = root.transform.Find("SafeArea/GameplayHUD");
        var layout = root.GetComponent<BeachHUDLayout>();
        foreach (var item in root.GetComponentsInChildren<Transform>(true))
        {
            if (item.name == "StartPanel" || item.name == "PausePanel" || item.name == "ControlLayoutPanel") item.gameObject.SetActive(false);
        }
        hud.gameObject.SetActive(true);
        var encounter = hud.Find("Encounter").GetComponent<TMPro.TextMeshProUGUI>();
        var wave = hud.Find("Wave").GetComponent<TMPro.TextMeshProUGUI>();
        foreach (var size in sizes)
        {
            fixtureType.GetMethod("Resize").Invoke(fixture, new object[] { size.x, size.y, new Rect(32, 18, size.x - 64, size.y - 36) });
            foreach (string stage in new[] { "1/3", "2/3", "3/3" })
            {
                wave.text = stage;
                encounter.text = "射击摧毁蓝色设施\n<size=65%>2/4</size>";
                layout.Refresh();
                Canvas.ForceUpdateCanvases();
                wave.ForceMeshUpdate();
                check(wave.fontSize >= 28f && !wave.isTextOverflowing, size + " enlarged stage " + stage + " fits");
                var stageRect = pixels(fixture, wave.rectTransform);
                var actionRect = pixels(fixture, encounter.rectTransform);
                check(stageRect.xMin > actionRect.xMax, size + " stage does not overlap action text");
            }
            wave.text = "1/3";
            capture(fixture, "HUD-" + size.x + "x" + size.y);
        }
    }
}
finally
{
    if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(battle, true);
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
}
System.IO.File.WriteAllLines(folder + "validation.txt", report);
return "Checks=" + report.Count + " failures=" + failures;
