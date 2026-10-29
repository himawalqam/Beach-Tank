if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Edit Mode only.");
var type = typeof(BeachValidationUI).GetNestedType("Fixture", System.Reflection.BindingFlags.NonPublic);
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var battle = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(BeachEditorAssets.BattleScene);
bool opened = !battle.isLoaded;
if (opened) battle = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(BeachEditorAssets.BattleScene, UnityEditor.SceneManagement.OpenSceneMode.Additive);
try
{
    using (var fixture = (System.IDisposable)System.Activator.CreateInstance(type, new object[] { false }))
    {
        var root = (GameObject)type.GetField("Root").GetValue(fixture);
        var camera = (Camera)type.GetField("Camera").GetValue(fixture);
        var safe = root.transform.Find("SafeArea");
        foreach (Transform child in safe)
        {
            if (child.name.EndsWith("Panel")) child.gameObject.SetActive(false);
        }
        safe.Find("GameplayHUD").gameObject.SetActive(true);
        var view = root.GetComponent<BeachRunUI>();
        ((TMPro.TextMeshProUGUI)typeof(BeachRunUI).GetField("waveLabel", flags).GetValue(view)).text = "1/3";
        ((TMPro.TextMeshProUGUI)typeof(BeachRunUI).GetField("encounterLabel", flags).GetValue(view)).text = "清除本阶段敌人\n<size=72%>消灭剩余目标</size>";
        foreach (var size in new[] { new Vector2Int(1600, 900), new Vector2Int(960, 540), new Vector2Int(2400, 1080), new Vector2Int(1440, 1080) })
        {
            type.GetMethod("Resize").Invoke(fixture, new object[] { size.x, size.y, new Rect(24, 12, size.x - 48, size.y - 24) });
            root.GetComponent<BeachHUDLayout>().Refresh();
            type.GetMethod("Layout").Invoke(fixture, null);
            var texture = (RenderTexture)type.GetProperty("Texture").GetValue(fixture, null);
            var previous = RenderTexture.active;
            var bitmap = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
            try
            {
                camera.Render();
                RenderTexture.active = texture;
                bitmap.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
                bitmap.Apply();
                System.IO.File.WriteAllBytes("Docs/Testing/ShopChapterPause-20261029/Pause-" + size.x + "x" + size.y + ".png", bitmap.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                UnityEngine.Object.DestroyImmediate(bitmap);
            }
        }
    }
}
finally
{
    if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(battle, true);
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
}
return "Captured four representative pause HUD views without Play Mode.";
