if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Edit Mode only.");
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
var type = typeof(BeachValidationUI).GetNestedType("Fixture", System.Reflection.BindingFlags.NonPublic);
System.Func<object, string, object> field = (owner, name) => owner.GetType().GetField(name, flags).GetValue(owner);
var report = new System.Collections.Generic.List<string>();
int failed = 0;
System.Action<bool, string> check = (ok, message) =>
{
    report.Add((ok ? "PASS " : "FAIL ") + message);
    if (!ok) failed++;
};
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var battle = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(BeachEditorAssets.BattleScene);
bool opened = !battle.isLoaded;
if (opened) battle = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(BeachEditorAssets.BattleScene, UnityEditor.SceneManagement.OpenSceneMode.Additive);
try
{
    using (var fixture = (System.IDisposable)System.Activator.CreateInstance(type, new object[] { false }))
    {
        var root = (GameObject)field(fixture, "Root");
        var hud = root.transform.Find("SafeArea/GameplayHUD");
        foreach (var panel in new[] { "PausePanel", "MenuPanel", "UpgradePanel", "ResultPanel", "ControlLayoutPanel" })
        {
            var child = root.transform.Find("SafeArea/" + panel);
            if (child != null) child.gameObject.SetActive(false);
        }
        hud.gameObject.SetActive(true);
        var view = root.GetComponent<BeachRunUI>();
        ((TMPro.TextMeshProUGUI)field(view, "waveLabel")).text = "1/3";
        ((TMPro.TextMeshProUGUI)field(view, "bossTitle")).text = "破湾梦魇龙";
        ((TMPro.TextMeshProUGUI)field(view, "escortTitle")).text = "船体 300/300";
        var font = Resources.Load<TMPro.TMP_FontAsset>("BeachDossier/NotoSansSC-Regular SDF");
        var prefab = Resources.Load<BeachWaitCountdown>("BeachCountdown/WaitCountdown");
        check(prefab != null, "the circular countdown is a reusable prefab");
        BeachWaitCountdown countdown;
        if (prefab != null)
        {
            countdown = UnityEngine.Object.Instantiate(prefab, hud, false);
        }
        else
        {
            var item = new GameObject("WaitCountdown", typeof(RectTransform), typeof(BeachWaitCountdown));
            item.transform.SetParent(hud, false);
            countdown = item.GetComponent<BeachWaitCountdown>();
        }
        countdown.Initialize(font);
        var feedback = hud.Find("AdventureHUD/Feedback");
        feedback.gameObject.SetActive(true);
        var feedbackText = feedback.GetComponent<TMPro.TextMeshProUGUI>();
        if (feedbackText != null) feedbackText.text = "抵达目标区域 · 准备迎接敌人";
        hud.Find("BossHUD").gameObject.SetActive(true);
        hud.Find("EscortHUD").gameObject.SetActive(true);
        foreach (var size in new[] { new Vector2Int(1600, 900), new Vector2Int(960, 540), new Vector2Int(2400, 1080), new Vector2Int(1440, 1080) })
        {
            var safe = new Rect(24, 12, size.x - 48, size.y - 24);
            type.GetMethod("Resize").Invoke(fixture, new object[] { size.x, size.y, safe });
            foreach (bool blocked in new[] { false, true })
            {
                var wait = blocked ? new BeachMissionWait("联动窗口 · 启动节点 B", 20f, 12f, "进度回退 · 靠近目标并按住互动")
                    : new BeachMissionWait("限时行动", 120f, 109f);
                countdown.Show(wait, true);
                ((TMPro.TextMeshProUGUI)field(view, "encounterLabel")).text = blocked
                    ? "按住互动联动 B\n<size=72%>在窗口结束前启动 B</size>"
                    : "走近蓝箱自动回收\n<size=72%>限时 · 0/2</size>";
                Canvas.ForceUpdateCanvases();
                string state = size + (blocked ? " blocked" : " active");
                var rect = (Rect)type.GetMethod("Pixels").Invoke(fixture, new object[] { (RectTransform)countdown.transform });
                check(safe.Contains(rect.min) && safe.Contains(rect.max), state + " countdown stays inside the safe area");
                var taskBounds = (Rect)type.GetMethod("Pixels").Invoke(fixture, new object[] { (RectTransform)hud.Find("WaveBackdrop") });
                check(taskBounds.Contains(rect.min) && taskBounds.Contains(rect.max), state + " compact countdown fits inside the task bar");
                foreach (var panel in new[] { hud.Find("Wave"), hud.Find("Encounter"), hud.Find("BossHUD"), hud.Find("EscortHUD"), feedback })
                {
                    var other = (Rect)type.GetMethod("Pixels").Invoke(fixture, new object[] { (RectTransform)panel });
                    check(!rect.Overlaps(other), state + " does not cover " + panel.name);
                }
                var fill = System.Array.Find(countdown.GetComponentsInChildren<UnityEngine.UI.Image>(true), image => image.name == "Fill");
                check(fill != null && fill.type == UnityEngine.UI.Image.Type.Filled && fill.fillMethod == UnityEngine.UI.Image.FillMethod.Radial360,
                    state + " uses a circular progress ring");
                check(fill != null && Mathf.Abs(fill.fillAmount - (blocked ? 0.6f : 109f / 120f)) < 0.001f,
                    state + " ring displays actual time remaining");
                var dial = countdown.transform.Find("Dial") as RectTransform;
                check(dial != null && Mathf.Abs(dial.rect.width - dial.rect.height) < 0.01f && dial.rect.width <= 72f,
                    state + " countdown dial remains circular and compact");
                foreach (var text in countdown.GetComponentsInChildren<TMPro.TextMeshProUGUI>())
                {
                    text.ForceMeshUpdate();
                    check(!text.isTextOverflowing, state + " readable text fits " + text.name);
                    check(text.name == "Seconds" || text.name == "Unit", state + " countdown has no separate action or blocked label");
                }
                foreach (var graphic in countdown.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
                {
                    check(!graphic.raycastTarget, state + " does not intercept input at " + graphic.name);
                }
                if (prefab != null)
                {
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
                        string name = "Countdown-" + size.x + "x" + size.y + (blocked ? "-Blocked" : "");
                        System.IO.File.WriteAllBytes("Docs/Testing/WaterCountdownBossB-20261029/" + name + ".png", bitmap.EncodeToPNG());
                    }
                    finally
                    {
                        RenderTexture.active = previous;
                        UnityEngine.Object.DestroyImmediate(bitmap);
                    }
                }
            }
        }
        countdown.Show(new BeachMissionWait("保护中继", 40f, 30f), false);
        check(!countdown.gameObject.activeSelf, "gameplay visibility gate hides the countdown");
        countdown.Show(new BeachMissionWait("保护中继", 40f, 0f), true);
        check(!countdown.gameObject.activeSelf, "completed timer hides the countdown");
        countdown.Show(default(BeachMissionWait), true);
        check(!countdown.gameObject.activeSelf, "missing wait state hides stale countdown content");
    }
}
finally
{
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
    if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(battle, true);
}
System.IO.File.WriteAllLines("Docs/Testing/WaterCountdownBossB-20261029/ui-latest.txt", report.ToArray());
return new { checks = report.Count, failed, failures = report.FindAll(line => line.StartsWith("FAIL ", System.StringComparison.Ordinal)) };
