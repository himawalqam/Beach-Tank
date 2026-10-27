if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Edit Mode only");
var folder = "Docs/Testing/CoastalUI-20261027/";
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
var type = typeof(BeachValidationUI).GetNestedType("Fixture", System.Reflection.BindingFlags.NonPublic);
Func<object, string, object> field = (owner, name) => owner.GetType().GetField(name, flags).GetValue(owner);
Action<object, string, object> set = (owner, name, value) => owner.GetType().GetField(name, flags).SetValue(owner, value);
Action<object, string> invoke = (owner, name) => owner.GetType().GetMethod(name, flags).Invoke(owner, null);
var report = new List<string>();
int failures = 0;
Action<bool, string> check = (ok, label) =>
{
    report.Add((ok ? "PASS " : "FAIL ") + label);
    if (!ok) failures++;
};
Func<Rect, Rect, bool> contains = (outer, inner) => inner.xMin >= outer.xMin - 1 && inner.xMax <= outer.xMax + 1
    && inner.yMin >= outer.yMin - 1 && inner.yMax <= outer.yMax + 1;
Action<TextMeshProUGUI, string> fits = (text, label) =>
{
    text.ForceMeshUpdate();
    var rect = text.rectTransform.rect;
    bool outside = text.textInfo.characterInfo.Take(text.textInfo.characterCount).Any(c => c.isVisible
        && (c.bottomLeft.x < rect.xMin - 1 || c.topRight.x > rect.xMax + 1 || c.bottomLeft.y < rect.yMin - 1 || c.topRight.y > rect.yMax + 1));
    check(!text.isTextOverflowing && !outside, label + " glyph bounds " + text.text.Replace("\n", " | "));
};
Action<object, string> capture = (fixture, name) =>
{
    invoke(fixture, "Layout");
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

var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var battle = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(BeachEditorAssets.BattleScene);
bool opened = !battle.isLoaded;
if (opened) battle = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(BeachEditorAssets.BattleScene, UnityEditor.SceneManagement.OpenSceneMode.Additive);
try
{
    using (var storage = new BeachValidationStorageScope())
    using (var fixture = (IDisposable)Activator.CreateInstance(type, new object[] { false }))
    {
        var root = (GameObject)field(fixture, "Root");
        var view = root.GetComponent<BeachRunUI>();
        var layout = root.GetComponent<BeachHUDLayout>();
        var campaign = root.GetComponent<BeachCampaignPresentation>();
        var guide = (BeachObjectiveGuide)field(view, "objectiveGuide");
        set(guide, "view", field(fixture, "Camera"));
        var hud = root.transform.Find("SafeArea/GameplayHUD");
        var actors = new GameObject("Isolated mission presentation");
        var mission = actors.AddComponent<BeachChapterMission>();
        var controller = actors.AddComponent<BeachRunController>();
        controller.enabled = false;
        set(controller, "chapterMission", mission);
        set(view, "controller", controller);
        invoke(view, "ConfigureMissionText");
        invoke(layout, "OnEnable");
        var bank = new BeachProgress(109, crystals: 1);
        set(controller, "progress", bank);
        set(controller, "profile", new BeachProfile { selectedCharacter = BeachCharacterCatalog.DefaultId });
        var run = new BeachRunModel();
        var sizes = new[] { new Vector2Int(1600, 900), new Vector2Int(960, 540), new Vector2Int(2400, 1080), new Vector2Int(1440, 1080) };
        try
        {
            foreach (var size in sizes)
            {
                type.GetMethod("Resize").Invoke(fixture, new object[] { size.x, size.y, new Rect(24, 12, size.x - 48, size.y - 24) });
                for (int chapter = 1; chapter <= 25; chapter++)
                {
                    run.Begin(chapter);
                    for (int wave = 1; wave <= 3; wave++)
                    {
                        var definition = BeachStageCatalog.Get(chapter, wave);
                        set(mission, "stage", definition);
                        set(mission, "chapter", BeachChapterCatalog.Get(chapter));
                        set(mission, "missionType", definition.Mission);
                        set(mission, "stageWave", wave);
                        set(mission, "objectiveGoal", Math.Max(1, definition.Count));
                        view.Show(run, bank, new BeachBuild[3]);
                        view.UpdateEncounter(run, "目标进度", Vector3.forward * 53f, true, 3, 0, false, null, actors.transform, Quaternion.identity);
                        view.UpdateGuidance(null, "留意周围敌人，利用掩体接近目标");
                        layout.Refresh();
                        invoke(fixture, "Layout");
                        invoke(guide, "LateUpdate");
                        string tag = size + " chapter=" + chapter + "/" + wave;
                        fits((TextMeshProUGUI)field(view, "waveLabel"), tag + " heading");
                        fits((TextMeshProUGUI)field(view, "encounterLabel"), tag + " action/progress");
                        fits((TextMeshProUGUI)field(view, "guidanceLabel"), tag + " guidance");
                        var backdrop = (RectTransform)hud.Find("WaveBackdrop");
                        var backdropPixels = (Rect)type.GetMethod("Pixels").Invoke(fixture, new object[] { backdrop });
                        var safePixels = (Rect)type.GetMethod("Pixels").Invoke(fixture, new object[] { field(fixture, "Safe") });
                        check(contains(safePixels, backdropPixels), tag + " task strip in safe area");
                        check(hud.Find("CampaignMemoryBanner").GetComponent<CanvasGroup>().alpha == 0f, tag + " memory yields to guidance");
                        if (chapter == 1 && wave == 1) capture(fixture, "HUD-Expanded-" + size.x + "x" + size.y);
                        if (wave < 3)
                        {
                            run.ClearWave();
                            run.SkipUpgrade();
                        }
                    }
                }

                set(mission, "stage", new BeachStageDefinition(BeachMissionType.Eliminate, "清理尾敌"));
                set(mission, "missionType", BeachMissionType.Eliminate);
                actors.transform.position = Vector3.zero;
                var enemy = new GameObject("Nearest enemy fixture");
                try
                {
                    enemy.transform.position = new Vector3(10, 0, 10);
                    view.UpdateEncounter(run, "清除本阶段全部敌人", Vector3.zero, false, 2, 0, false, enemy.transform, actors.transform, Quaternion.identity);
                    check(((TextMeshProUGUI)field(view, "encounterLabel")).text.Contains("15m"), size + " nearest enemy bearing remains without objective marker");
                    view.UpdateEncounter(run, "任务目标", Vector3.forward * 53f, true, 2, 0, false, enemy.transform, actors.transform, Quaternion.identity);
                    check(!((TextMeshProUGUI)field(view, "encounterLabel")).text.Contains("15m"), size + " marked objective keeps direction on pointer only");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(enemy);
                }

                view.UpdateGuidance(null, "");
                hud.Find("CampaignMemoryBanner").gameObject.SetActive(true);
                layout.Refresh();
                check(hud.Find("CampaignMemoryBanner").GetComponent<CanvasGroup>().alpha == 1f, size + " memory shows when guidance is absent");
                fits(hud.Find("CampaignMemoryBanner").GetComponentInChildren<TextMeshProUGUI>(true), size + " chapter memory");
                hud.Find("CampaignMemoryBanner").gameObject.SetActive(false);
                campaign.GetType().GetField("memoryUntil", flags).SetValue(campaign, Time.unscaledTime - 1f);
                campaign.GetType().GetField("toastUntil", flags).SetValue(campaign, Time.unscaledTime - 1f);
                invoke(campaign, "Update");
                hud.Find("BossHUD").gameObject.SetActive(true);
                hud.Find("EscortHUD").gameObject.SetActive(true);
                layout.Refresh();
                invoke(fixture, "Layout");
                invoke(guide, "LateUpdate");
                var taskPixels = (Rect)type.GetMethod("Pixels").Invoke(fixture, new object[] { hud.Find("WaveBackdrop") });
                var bossPixels = (Rect)type.GetMethod("Pixels").Invoke(fixture, new object[] { hud.Find("BossHUD") });
                var escortPixels = (Rect)type.GetMethod("Pixels").Invoke(fixture, new object[] { hud.Find("EscortHUD") });
                check(!taskPixels.Overlaps(bossPixels) && !bossPixels.Overlaps(escortPixels), size + " boss / escort / mission do not overlap");
                var pointerPixels = (Rect)type.GetMethod("Pixels").Invoke(fixture, new object[] { field(guide, "pointer") });
                check(!pointerPixels.Overlaps(taskPixels) && !pointerPixels.Overlaps(bossPixels) && !pointerPixels.Overlaps(escortPixels), size + " target pointer avoids upper panels");
                check(((RectTransform)hud.Find("WaveBackdrop")).rect.height == 134f, size + " guidance folds to compact strip");
                capture(fixture, "HUD-Compact-" + size.x + "x" + size.y);
                hud.Find("BossHUD").gameObject.SetActive(false);
                hud.Find("EscortHUD").gameObject.SetActive(false);
            }
        }
        finally
        {
            set(controller, "chapterMission", null);
            set(view, "controller", null);
            UnityEngine.Object.DestroyImmediate(actors);
        }
    }
}
finally
{
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
    if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(battle, true);
    report.Add("SUMMARY checks=" + report.Count + " failures=" + failures + "; Edit Mode isolated mission view and 8 captures; no scene save");
    System.IO.File.WriteAllLines(folder + "hud-validation.txt", report);
}

return report.Last();
