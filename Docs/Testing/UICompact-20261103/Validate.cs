var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var fixtureType = typeof(BeachValidationUI).GetNestedType("Fixture", System.Reflection.BindingFlags.NonPublic);
var report = new System.Text.StringBuilder();
int checks = 0;
string output = "Docs/Testing/UICompact-20261103/";
System.Action<bool, string> check = (ok, label) =>
{
    if (!ok) throw new System.Exception(label);
    checks++;
};
using (new BeachValidationStorageScope())
{
    foreach (var size in new[] { new Vector2Int(1920, 1080), new Vector2Int(960, 540), new Vector2Int(1440, 1080) })
    {
        var fixture = System.Activator.CreateInstance(fixtureType, new object[] { true });
        try
        {
            var root = (GameObject)fixtureType.GetField("Root").GetValue(fixture);
            var menu = root.GetComponent<BeachMainMenu>();
            typeof(BeachMainMenu).GetMethod("Start", flags).Invoke(menu, null);
            fixtureType.GetMethod("Resize").Invoke(fixture, new object[] { size.x, size.y, new Rect(0, 0, size.x, size.y) });
            menu.RefreshMenu();
            var home = (GameObject)typeof(BeachMainMenu).GetField("home", flags).GetValue(menu);
            var card = home.transform.Find("VoyageCard");
            check(!card.Find("CampaignGoal").gameObject.activeSelf, "Campaign summary hidden");
            check(!card.Find("CoastalChart").gameObject.activeSelf, "No duplicate chart");
            var chapterDetail = card.Find("ChapterDetail").GetComponent<TMPro.TextMeshProUGUI>();
            check(!chapterDetail.text.Contains("\n"), "Compact chapter title");
            var chapters = root.GetComponentInChildren<BeachChapterMenu>(true);
            typeof(BeachChapterMenu).GetField("chapterStars", flags).SetValue(chapters, null);
            foreach (string state in new[] { "Lobby", "Chapters-First", "Chapters-Last" })
            {
                if (state != "Lobby")
                {
                    chapters.Open(25, state == "Chapters-Last" ? 25 : 2, id => { }, new BeachProgress());
                    chapters.Layout();
                    var labels = (TMPro.TextMeshProUGUI[])typeof(BeachChapterMenu).GetField("cardLabels", flags).GetValue(chapters);
                    foreach (var label in labels)
                    {
                        check(!label.text.Contains("\n"), "No card descriptions");
                    }
                    var buttons = (UnityEngine.UI.Button[])typeof(BeachChapterMenu).GetField("cards", flags).GetValue(chapters);
                    foreach (var button in buttons)
                    {
                        check(button.transform.Find("ChapterState").GetComponent<TMPro.TextMeshProUGUI>().text == "", "No unlocked state labels");
                    }
                    check(chapters.Page == (state == "Chapters-Last" ? 4 : 0), "Chapter page position");
                }
                fixtureType.GetMethod("Layout").Invoke(fixture, null);
                var panel = state == "Lobby" ? home.transform : chapters.transform;
                foreach (var label in panel.GetComponentsInChildren<TMPro.TextMeshProUGUI>(false))
                {
                    label.ForceMeshUpdate();
                    check(!label.isTextOverflowing, "Text overflow: " + state + "/" + label.name + " " + label.text);
                }
                var camera = (Camera)fixtureType.GetField("Camera").GetValue(fixture);
                var target = (RenderTexture)fixtureType.GetProperty("Texture").GetValue(fixture, null);
                camera.Render();
                var previous = RenderTexture.active;
                Texture2D image = null;
                try
                {
                    RenderTexture.active = target;
                    image = new Texture2D(size.x, size.y, TextureFormat.RGBA32, false);
                    image.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
                    image.Apply();
                    System.IO.File.WriteAllBytes(output + state + "-" + size.x + "x" + size.y + ".png", image.EncodeToPNG());
                }
                finally
                {
                    RenderTexture.active = previous;
                    if (image != null) UnityEngine.Object.DestroyImmediate(image);
                }
                report.AppendLine(state + " " + size + " rendered without text overflow");
            }
            int selected = 0;
            chapters.Open(25, 2, id => selected = id, new BeachProgress());
            var cards = (UnityEngine.UI.Button[])typeof(BeachChapterMenu).GetField("cards", flags).GetValue(chapters);
            cards[2].onClick.Invoke();
            check(selected == 3 && !chapters.IsOpen, "Chapter selection callback");
            chapters.Open(1, 1, id => selected = id, new BeachProgress());
            // Editor developer mode unlocks all chapters; exercise the production lock guard explicitly.
            typeof(BeachChapterMenu).GetField("unlockedId", flags).SetValue(chapters, 1);
            cards[1].onClick.Invoke();
            check(chapters.SelectedId == 1 && chapters.IsOpen, "Locked chapter selection rejected");
            chapters.Close();
            check(!chapters.IsOpen, "Chapter close");
        }
        finally
        {
            ((System.IDisposable)fixture).Dispose();
        }
    }
}
var source = UnityEngine.Object.FindObjectOfType<BeachMainMenu>(true);
foreach (var transform in source.GetComponentsInChildren<Transform>(true))
{
    foreach (var component in transform.GetComponents<Component>())
    {
        check(component != null, "Missing script " + transform.name);
    }
}
check(!Application.isPlaying, "Edit Mode preserved");
report.AppendLine(checks + " checks passed; Edit Mode only; no PlayMode/build/device test.");
System.IO.File.WriteAllText(output + "Validation.txt", report.ToString());
return report.ToString();
