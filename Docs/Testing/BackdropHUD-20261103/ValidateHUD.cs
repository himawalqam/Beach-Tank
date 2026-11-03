if (EditorApplication.isPlaying) throw new Exception("Edit Mode required");
var source = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(BeachEditorAssets.BattleScene);
if (!source.IsValid() || !source.isLoaded)
{
    source = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(BeachEditorAssets.BattleScene, UnityEditor.SceneManagement.OpenSceneMode.Additive);
}
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var fixtureType = typeof(BeachValidationUI).GetNestedType("Fixture", System.Reflection.BindingFlags.NonPublic);
var report = new System.Text.StringBuilder();
int checks = 0;
Action<bool, string> check = (value, label) =>
{
    if (!value) throw new Exception(label);
    checks++;
};
using (new BeachValidationStorageScope())
{
    foreach (var size in new[] { new Vector2Int(960, 540), new Vector2Int(1600, 900), new Vector2Int(1440, 1080) })
    {
        var fixture = Activator.CreateInstance(fixtureType, new object[] { false });
        try
        {
            var root = (GameObject)fixtureType.GetField("Root").GetValue(fixture);
            var view = root.GetComponent<BeachRunUI>();
            typeof(BeachRunUI).GetField("controller", flags).SetValue(view, null);
            var presentation = root.GetComponent<BeachCampaignPresentation>();
            var hud = root.transform.Find("SafeArea/GameplayHUD");
            var layout = root.GetComponent<BeachHUDLayout>();
            fixtureType.GetMethod("Resize").Invoke(fixture, new object[] { size.x, size.y, new Rect(24, 12, size.x - 48, size.y - 24) });
            foreach (bool tutorial in new[] { false, true })
            {
                foreach (bool stacked in new[] { false, true })
                {
                    for (int chapter = 1; chapter <= 25; chapter++)
                    {
                        for (int wave = 1; wave <= 3; wave++)
                        {
                            var run = new BeachRunModel();
                            run.Begin(chapter);
                            for (int step = 1; step < wave; step++)
                            {
                                run.ClearWave();
                                run.CompleteBuild();
                            }
                            view.Show(run, new BeachProgress(), new BeachBuild[3]);
                            presentation.BeginStage(run);
                            typeof(BeachRunUI).GetField("tutorialSource", flags).SetValue(view, tutorial ? "沿岸跟船" : null);
                            var guidance = hud.Find("Guidance").GetComponent<TMPro.TextMeshProUGUI>();
                            guidance.gameObject.SetActive(tutorial);
                            guidance.text = tutorial ? "沿蓝色岸线跟随船只" : "";
                            hud.Find("BossHUD").gameObject.SetActive(stacked);
                            hud.Find("EscortHUD").gameObject.SetActive(true);
                            hud.Find("Encounter").GetComponent<TMPro.TextMeshProUGUI>().text = "沿蓝色岸线跟随船只\n护航 0/3 · 前往码头接船";
                            layout.Refresh();
                            fixtureType.GetMethod("Layout").Invoke(fixture, null);
                            var banner = (RectTransform)hud.Find("CampaignMemoryBanner");
                            var text = banner.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
                            text.ForceMeshUpdate();
                            string tag = size + " chapter=" + chapter + "/" + wave + " tutorial=" + tutorial + " stacked=" + stacked;
                            check(!text.isTextOverflowing, "Communication overflow " + tag + " " + text.text);
                            var bannerPixels = (Rect)fixtureType.GetMethod("Pixels").Invoke(fixture, new object[] { banner });
                            var taskPixels = (Rect)fixtureType.GetMethod("Pixels").Invoke(fixture, new object[] { (RectTransform)hud.Find("WaveBackdrop") });
                            check(taskPixels.Contains(bannerPixels.min) && taskPixels.Contains(bannerPixels.max), "Communication outside task card " + tag);
                            foreach (var name in new[] { "Encounter", "Wave", "BossHUD", "EscortHUD", "AdventureHUD/Feedback" })
                            {
                                var other = hud.Find(name);
                                if (!other.gameObject.activeInHierarchy) continue;
                                var otherPixels = (Rect)fixtureType.GetMethod("Pixels").Invoke(fixture, new object[] { (RectTransform)other });
                                check(!bannerPixels.Overlaps(otherPixels), "Communication overlap " + name + " " + tag);
                            }
                            if (chapter == 13 && wave == 1 && !tutorial && !stacked)
                            {
                                var camera = (Camera)fixtureType.GetField("Camera").GetValue(fixture);
                                var target = (RenderTexture)fixtureType.GetProperty("Texture").GetValue(fixture, null);
                                camera.cullingMask = -1;
                                camera.clearFlags = CameraClearFlags.SolidColor;
                                camera.backgroundColor = new Color32(38, 56, 64, 255);
                                camera.Render();
                                var previous = RenderTexture.active;
                                var pixels = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
                                try
                                {
                                    RenderTexture.active = target;
                                    pixels.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
                                    pixels.Apply();
                                    System.IO.File.WriteAllBytes("Docs/Testing/BackdropHUD-20261103/HUD-" + size.x + "x" + size.y + ".png", pixels.EncodeToPNG());
                                }
                                finally
                                {
                                    RenderTexture.active = previous;
                                    UnityEngine.Object.DestroyImmediate(pixels);
                                }
                            }
                        }
                    }
                    typeof(BeachCampaignPresentation).GetMethod("HideStageHints", flags).Invoke(presentation, null);
                    layout.Refresh();
                    check(((RectTransform)hud.Find("WaveBackdrop")).rect.height == (tutorial ? 146f : 112f), "Task card folds after tip");
                }
            }
            report.AppendLine(size + ": all 75 communications, tutorial on/off, boss+escort stacking checked");
        }
        finally
        {
            ((IDisposable)fixture).Dispose();
        }
    }
}
report.AppendLine(checks + " checks passed; Edit Mode only");
System.IO.File.WriteAllText("Docs/Testing/BackdropHUD-20261103/HUD-Validation.txt", report.ToString());
return report.ToString();
