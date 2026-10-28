if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Edit Mode only");
var folder = "Docs/Testing/ControlsEscort-20261028/";
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
var type = typeof(BeachValidationUI).GetNestedType("Fixture", System.Reflection.BindingFlags.NonPublic);
Func<object, string, object> field = (owner, name) => owner.GetType().GetField(name, flags).GetValue(owner);
Action<object, string, object> set = (owner, name, value) => owner.GetType().GetField(name, flags).SetValue(owner, value);
var report = new List<string>();
int failed = 0;
Action<bool, string> check = (ok, message) =>
{
    report.Add((ok ? "PASS " : "FAIL ") + message);
    if (!ok) failed++;
};
Action<object, string> capture = (fixture, name) =>
{
    type.GetMethod("Layout").Invoke(fixture, null);
    var camera = (Camera)field(fixture, "Camera");
    var texture = (RenderTexture)type.GetProperty("Texture").GetValue(fixture);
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
using (var fixture = (IDisposable)Activator.CreateInstance(type, new object[] { true }))
{
    var root = (GameObject)field(fixture, "Root");
    var editor = root.GetComponentInChildren<BeachLayoutEditor>(true);
    var profile = new BeachProfile { invertLookY = true };
    editor.Open(profile);
    editor.ShowPreferences(true);
    var style = editor.GetComponent<BeachSettingsPresentation>();
    var pane = editor.transform.Find("Sensitivity");
    foreach (var size in new[] { new Vector2Int(1600, 900), new Vector2Int(960, 540), new Vector2Int(2400, 1080), new Vector2Int(1440, 1080) })
    {
        type.GetMethod("Resize").Invoke(fixture, new object[] { size.x, size.y, new Rect(24, 12, size.x - 48, size.y - 24) });
        foreach (bool android in new[] { true, false })
        {
            style.Apply(android);
            typeof(BeachLayoutEditor).GetMethod("RenderSensitivity", flags).Invoke(editor, null);
            check(pane.Find("mouseSlider").gameObject.activeSelf != android, size + " platform mouse visibility");
            check(pane.Find("InvertY") == null, size + " inversion removed");
            check(pane.Find("Summary").GetComponent<TMPro.TextMeshProUGUI>().text.Contains("鼠标") != android, size + " platform summary");
            foreach (var slider in pane.GetComponentsInChildren<UnityEngine.UI.Slider>())
            {
                check(slider.fillRect != null && slider.handleRect != null, size + " usable filled slider " + slider.name);
                float old = slider.value;
                var pixels = (Rect)type.GetMethod("Pixels").Invoke(fixture, new object[] { (RectTransform)slider.transform });
                var pointer = (UnityEngine.EventSystems.PointerEventData)type.GetMethod("Pointer").Invoke(fixture,
                    new object[] { 90, new Vector2(pixels.xMax + 5f, pixels.center.y) });
                slider.OnPointerDown(pointer);
                slider.OnDrag(pointer);
                slider.OnPointerUp(pointer);
                check(Mathf.Approximately(slider.value, slider.maxValue), slider.name + " changes to maximum");
                slider.value = old;
            }
            capture(fixture, "Settings-" + (android ? "Android-" : "Desktop-") + size.x + "x" + size.y);
            foreach (var text in pane.GetComponentsInChildren<TMPro.TextMeshProUGUI>())
            {
                text.ForceMeshUpdate();
                check(!text.isTextOverflowing, size + " fits " + text.name);
            }
        }
    }
    editor.Close();
    check(profile.invertLookY, "cancel does not mutate saved draft");
}
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var battle = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(BeachEditorAssets.BattleScene);
bool opened = !battle.isLoaded;
if (opened) battle = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(BeachEditorAssets.BattleScene, UnityEditor.SceneManagement.OpenSceneMode.Additive);
try
{
    using (var fixture = (IDisposable)Activator.CreateInstance(type, new object[] { false }))
    {
        var root = (GameObject)field(fixture, "Root");
        var hud = root.transform.Find("SafeArea/GameplayHUD");
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "PausePanel" || t.name == "MenuPanel" || t.name == "ControlLayoutPanel") t.gameObject.SetActive(false);
        }
        hud.gameObject.SetActive(true);
        var item = new GameObject("Wait visual validation", typeof(RectTransform), typeof(BeachWaitCountdown));
        item.transform.SetParent(hud, false);
        var countdown = item.GetComponent<BeachWaitCountdown>();
        countdown.Initialize(Resources.Load<TMPro.TMP_FontAsset>("BeachDossier/NotoSansSC-Regular SDF"));
        foreach (var size in new[] { new Vector2Int(1600, 900), new Vector2Int(960, 540), new Vector2Int(2400, 1080), new Vector2Int(1440, 1080) })
        {
            type.GetMethod("Resize").Invoke(fixture, new object[] { size.x, size.y, new Rect(24, 12, size.x - 48, size.y - 24) });
            countdown.Show(new BeachMissionWait("海员登船", 6f, 4f), true);
            capture(fixture, "Countdown-" + size.x + "x" + size.y);
            countdown.Show(new BeachMissionWait("搬运物资", 4f, 3f, "作业暂停 · 清除船边拦截者"), true);
            capture(fixture, "Countdown-Paused-" + size.x + "x" + size.y);
            foreach (var text in item.GetComponentsInChildren<TMPro.TextMeshProUGUI>())
            {
                text.ForceMeshUpdate();
                check(!text.isTextOverflowing, size + " countdown fits " + text.name);
            }
        }
        countdown.gameObject.SetActive(false);
        type.GetMethod("Resize").Invoke(fixture, new object[] { 1600, 900, new Rect(24, 12, 1552, 876) });
        var combat = root.AddComponent<PlayerCombat>();
        combat.enabled = false;
        var weaponHud = root.GetComponentInChildren<CombatHUD>(true);
        weaponHud.BindPlayer(combat);
        typeof(CombatHUD).GetMethod("CacheReferences", flags).Invoke(weaponHud, null);
        var ring = (UnityEngine.UI.Image)field(weaponHud, "reloadFill");
        typeof(PlayerCombat).GetProperty("IsReloading").SetValue(combat, true);
        set(combat, "reloadStartedAt", Time.time - combat.ReloadDuration * 0.5f);
        typeof(CombatHUD).GetMethod("UpdateReloadVisuals", flags).Invoke(weaponHud, null);
        check(ring.enabled && Mathf.Abs(ring.fillAmount - 0.5f) < 0.01f, "reload half ring follows actual combat clock");
        capture(fixture, "Reload-Half-1600x900");
        report.Add("INFO ring active=" + ring.gameObject.activeInHierarchy + " enabled=" + ring.enabled + " rect=" + ring.rectTransform.rect
            + " alpha=" + ring.color.a + " rendererAlpha=" + ring.canvasRenderer.GetAlpha() + " cull=" + ring.canvasRenderer.cull
            + " pixels=" + type.GetMethod("Pixels").Invoke(fixture, new object[] { ring.rectTransform }));
        typeof(PlayerCombat).GetProperty("IsReloading").SetValue(combat, false);
        typeof(CombatHUD).GetMethod("UpdateReloadVisuals", flags).Invoke(weaponHud, null);
        check(!ring.enabled, "cancelled reload immediately hides ring");
    }
}
finally
{
    if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(battle, true);
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
}
System.IO.File.WriteAllLines(folder + "ui.txt", report);
return "Checks=" + report.Count + " failures=" + failed;
