var fixtureType = typeof(BeachValidationUI).GetNestedType("Fixture", System.Reflection.BindingFlags.NonPublic);
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
int checks = 0;
using (new BeachValidationStorageScope())
{
    foreach (var size in new[] { new Vector2Int(960, 540), new Vector2Int(1440, 1080) })
    {
        var fixture = Activator.CreateInstance(fixtureType, new object[] { true });
        try
        {
            var root = (GameObject)fixtureType.GetField("Root").GetValue(fixture);
            var menu = root.GetComponent<BeachMainMenu>();
            typeof(BeachMainMenu).GetMethod("Start", flags).Invoke(menu, null);
            menu.Profile.unlockedChapter = 25;
            var chapters = root.GetComponentInChildren<BeachChapterMenu>(true);
            typeof(BeachChapterMenu).GetField("chapterStars", flags).SetValue(chapters, null);
            var background = (UnityEngine.UI.Image)typeof(BeachMainMenu).GetField("lobbyBackground", flags).GetValue(menu);
            var courtyard = (Sprite)typeof(BeachMainMenu).GetField("courtyardBackground", flags).GetValue(menu);
            var kingdom = (Sprite)typeof(BeachMainMenu).GetField("kingdomBackground", flags).GetValue(menu);
            if (background == null || courtyard == null || kingdom == null) throw new Exception("Missing background binding");
            fixtureType.GetMethod("Resize").Invoke(fixture, new object[] { size.x, size.y, new Rect(0, 0, size.x, size.y) });
            foreach (int chapter in new[] { 1, 14, 15, 25, 14 })
            {
                typeof(BeachMainMenu).GetMethod("OpenChapters", flags).Invoke(menu, null);
                var cards = (UnityEngine.UI.Button[])typeof(BeachChapterMenu).GetField("cards", flags).GetValue(chapters);
                cards[chapter - 1].onClick.Invoke();
                if (background.sprite != (chapter <= 14 ? courtyard : kingdom)) throw new Exception("Wrong background chapter " + chapter);
                if ((int)typeof(BeachMainMenu).GetField("chapter", flags).GetValue(menu) != chapter) throw new Exception("Selection callback missing");
                if (chapters.IsOpen) throw new Exception("Selection dialog did not close");
                checks += 3;
                fixtureType.GetMethod("Layout").Invoke(fixture, null);
                if (chapter != 14 && chapter != 15) continue;
                var camera = (Camera)fixtureType.GetField("Camera").GetValue(fixture);
                var target = (RenderTexture)fixtureType.GetProperty("Texture").GetValue(fixture, null);
                var previous = RenderTexture.active;
                var pixels = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
                try
                {
                    camera.Render();
                    RenderTexture.active = target;
                    pixels.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
                    pixels.Apply();
                    System.IO.File.WriteAllBytes("Docs/Testing/BackdropHUD-20261103/Final-Chapter" + chapter + "-" + size.x + "x" + size.y + ".png", pixels.EncodeToPNG());
                }
                finally
                {
                    RenderTexture.active = previous;
                    UnityEngine.Object.DestroyImmediate(pixels);
                }
            }
        }
        finally
        {
            ((IDisposable)fixture).Dispose();
        }
    }
}
string result = checks + " checks passed: 1/14 courtyard, 15/25 kingdom, back to 14 restores courtyard; callbacks and closing verified at 960x540 and 1440x1080. Edit Mode only.";
System.IO.File.WriteAllText("Docs/Testing/BackdropHUD-20261103/BackgroundSwitch-Validation.txt", result);
return result;
