// Run with Unity MCP execute_code in Edit Mode. This is a reproducible probe, not an imported Editor assembly.
if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Edit Mode only");
var folder = "Docs/Testing/CampaignUIPolish-20261022/";
System.IO.Directory.CreateDirectory(folder);
var keys = new[] { BeachSaveRepository.Key, BeachSaveRepository.BackupKey, BeachProfileRepository.Key, BeachProfileRepository.BackupKey };
var snapshots = keys.Select(k => PlayerPrefs.HasKey(k) ? PlayerPrefs.GetString(k) : "<missing>").ToArray();
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
var fixtureType = typeof(BeachPhoneUIValidation).GetNestedType("Fixture", System.Reflection.BindingFlags.NonPublic);
var checks = new List<string>();
Action<bool, string> check = (valid, message) =>
{
    if (!valid) throw new Exception("Campaign goal: " + message);
    checks.Add("PASS " + message);
};
Func<object, string, object> field = (owner, name) => owner.GetType().GetField(name, flags).GetValue(owner);
Action<object, string> invoke = (owner, name) => owner.GetType().GetMethod(name, flags).Invoke(owner, null);
Action<object, int, int> resize = (fixture, width, height) => fixtureType.GetMethod("Resize").Invoke(fixture,
    new object[] { width, height, new Rect(32, 12, width - 64, height - 24) });
Func<object, RectTransform, Rect> pixels = (fixture, rect) => (Rect)fixtureType.GetMethod("Pixels").Invoke(fixture, new object[] { rect });
Action<object, string> capture = (fixture, name) =>
{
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
Action<Transform, string> fits = (root, context) =>
{
    foreach (var text in root.GetComponentsInChildren<TMPro.TextMeshProUGUI>(false))
    {
        text.ForceMeshUpdate();
        check(!text.isTextOverflowing, context + " text fits: " + text.name + " / " + text.text.Replace("\n", " "));
    }
};
Action<TMPro.TextMeshProUGUI, string> insideFrame = (text, context) =>
{
    text.ForceMeshUpdate();
    var frame = (RectTransform)text.transform.parent;
    var image = frame.GetComponent<UnityEngine.UI.Image>();
    var border = image.sprite.border / image.pixelsPerUnitMultiplier;
    var bounds = text.textBounds;
    var low = frame.InverseTransformPoint(text.transform.TransformPoint(bounds.min));
    var high = frame.InverseTransformPoint(text.transform.TransformPoint(bounds.max));
    check(low.x >= frame.rect.xMin + border.x - 1f && high.x <= frame.rect.xMax - border.z + 1f
        && low.y >= frame.rect.yMin + border.y - 1f && high.y <= frame.rect.yMax - border.w + 1f,
        context + " rendered glyphs stay inside the sliced frame");
};
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var battle = UnityEngine.SceneManagement.SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
bool opened = !battle.isLoaded;
if (opened) battle = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", UnityEditor.SceneManagement.OpenSceneMode.Additive);
try
{
    var result = BeachValidationStorageScope.Run(() =>
    {
        check(Enumerable.Range(1, 25).Select(c => BeachChapterCatalog.Get(c).Memory).Distinct().Count() == 25, "25 distinct memories");
        check(!BeachStageCatalog.Get(4, 2).Title.Contains("暂放"), "Deliver does not advertise an unsupported drop action");
        check(!BeachStageCatalog.Get(11, 2).Title.Contains("携开关"), "Tidal fork does not advertise an absent switch item");
        check(BeachStageCatalog.Get(13, 2).Title.Contains("启动诱敌信号"), "Fixed lure tells the player to activate its terminal");
        int[] endings = { 5, 12, 18, 22, 25 };
        for (int i = 0; i < endings.Length; i++)
        {
            var act = BeachCampaignCatalog.ActForChapter(endings[i]);
            check(act.Id == i + 1 && act.Last == endings[i], "Act boundary " + endings[i]);
            check(!string.IsNullOrEmpty(BeachCampaignCatalog.Completion(endings[i])), "Act completion " + endings[i]);
        }
        for (int c = 1; c <= 25; c++)
        {
            check(BeachChapterCatalog.Get(c).Briefing == string.Join(" → ", Enumerable.Range(1, 3).Select(w => BeachStageCatalog.Get(c, w).Title)), "Chapter chain " + c);
        }
        check(BeachStageCatalog.Get(7, 3).Seconds == 38f && BeachStageCatalog.Get(7, 3).DefenseHealth == 300f, "Chapter 7 stage 3 uses 38 seconds and 300 relay health");
        var blank = new BeachProgress(0);
        check(BeachCampaignCatalog.HighestCleared(new BeachProfile(), blank) == 0, "Fresh profile has zero clears despite developer unlocks");
        check(BeachCampaignCatalog.HighestCleared(new BeachProfile { unlockedChapter = 25 }, blank) == 24, "Unlocked finale is not completed finale");
        var complete = new BeachProgress(0);
        complete.Loadout.RecordVictory(25, 0);
        check(BeachCampaignCatalog.HighestCleared(new BeachProfile { unlockedChapter = 25 }, complete) == 25, "Finale chapter record persists completion");
        var legacy = new BeachProgress(0, milestones: 16);
        check(BeachCampaignCatalog.HighestCleared(new BeachProfile { unlockedChapter = 25 }, legacy) == 25, "Legacy finale milestone survives");
        foreach (int cleared in new[] { 0, 4, 5, 11, 12, 17, 18, 23, 24, 25 })
        {
            check(BeachCampaignCatalog.ChipState(0, cleared) == (cleared >= 12 ? 2 : cleared >= 5 ? 1 : 0), "Seaway chip " + cleared);
            check(BeachCampaignCatalog.ChipState(1, cleared) == (cleared >= 24 ? 2 : cleared >= 18 ? 1 : 0), "Residents chip " + cleared);
            check(BeachCampaignCatalog.ChipState(2, cleared) == (cleared >= 25 ? 2 : 0), "Heart chip " + cleared);
        }
        var data = JsonUtility.ToJson(new BeachProfile { unlockedChapter = 13, touchSensitivity = 1.4f }).Replace("\"campaignIntroSeen\":false,", "");
        var hash = typeof(BeachProfileRepository).GetMethod("Hash", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).Invoke(null, new object[] { data });
        string old = "{\"version\":6,\"data\":\"" + data.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\",\"checksum\":\"" + hash + "\"}";
        BeachProfile migrated;
        bool future;
        check(BeachProfileRepository.Decode(old, out migrated, out future) && !migrated.campaignIntroSeen && migrated.unlockedChapter == 13 && migrated.touchSensitivity == 1.4f, "Old profile keeps progress/settings and defaults intro flag");
        using (var fixture = (IDisposable)Activator.CreateInstance(fixtureType, new object[] { true }))
        {
            var root = (GameObject)field(fixture, "Root");
            var menu = root.GetComponent<BeachMainMenu>();
            invoke(menu, "Start");
            var ui = root.GetComponent<BeachCampaignPresentation>();
            check(!ui.IsOpen, "Edit Mode layout does not auto-open intro");
            menu.Profile.campaignIntroSeen = false;
            ui.ShowIntro();
            check(ui.IsOpen && !menu.Profile.campaignIntroSeen, "Intro opens before acknowledgment");
            ((UnityEngine.UI.Button)field(ui, "acceptButton")).onClick.Invoke();
            check(!ui.IsOpen && menu.Profile.campaignIntroSeen && BeachProfileStore.Load().campaignIntroSeen, "Intro acknowledged and saved");
            ui.InitializeHub(BeachProfileStore.Load(), true);
            check(!ui.IsOpen, "Intro does not repeat on next hub visit");
            var start = (UnityEngine.UI.Button)field(menu, "startButton");
            start.onClick.Invoke();
            check(ui.IsOpen && !(bool)field(menu, "busy"), "Real sortie button opens briefing without loading");
            ui.CloseBriefing();
            check(!ui.IsOpen && !(bool)field(menu, "busy"), "Returning from briefing leaves hub ready");
            int launched = 0;
            ui.ShowBriefing(25, () => launched++);
            ((UnityEngine.UI.Button)field(ui, "acceptButton")).onClick.Invoke();
            ((UnityEngine.UI.Button)field(ui, "acceptButton")).onClick.Invoke();
            check(launched == 1 && !ui.IsOpen, "Briefing confirms exactly once");
            var chapterMenu = (BeachChapterMenu)field(menu, "chapterMenu");
            foreach (var size in new[] { new Vector2Int(1600, 900), new Vector2Int(2400, 1080), new Vector2Int(1440, 1080), new Vector2Int(960, 540) })
            {
                resize(fixture, size.x, size.y);
                invoke(fixture, "Layout");
                fits(root.transform.Find("SafeArea/Home/VoyageCard"), "Hub " + size);
                foreach (var tile in (TMPro.TextMeshProUGUI[])field(ui, "hubChips"))
                {
                    var tileImage = tile.transform.parent.GetComponent<UnityEngine.UI.Image>();
                    var tileRect = (RectTransform)tileImage.transform;
                    float borders = (tileImage.sprite.border.y + tileImage.sprite.border.w) / tileImage.pixelsPerUnitMultiplier;
                    check(tileRect.rect.height >= borders + 40f && tile.text.Contains("\n"), "Raised hub tile has room for its border and two text lines " + size);
                    check(tileImage.GetComponent<UnityEngine.UI.Shadow>().enabled, "Hub tile retains visible depth " + size);
                    insideFrame(tile, "Hub " + size);
                }
                foreach (int cleared in new[] { 0, 5, 12, 18, 24, 25 })
                {
                    var stateProfile = new BeachProfile { unlockedChapter = Math.Min(25, cleared + 1) };
                    var stateProgress = new BeachProgress(0);
                    if (cleared == 25) stateProgress.Loadout.RecordVictory(25, 0);
                    ui.RefreshHub(stateProfile, stateProgress);
                    foreach (var tile in (TMPro.TextMeshProUGUI[])field(ui, "hubChips"))
                    {
                        insideFrame(tile, "Hub state " + cleared + " " + size);
                    }
                }
                ui.RefreshHub(menu.Profile, menu.Progress);
                for (int chapter = 1; chapter <= 25; chapter++)
                {
                    ui.ShowBriefing(chapter, () => launched++);
                    invoke(fixture, "Layout");
                    fits(((GameObject)field(ui, "dialog")).transform, "Chapter " + chapter + " briefing " + size);
                    ui.CloseBriefing();
                }
                ui.ShowBriefing(25, () => launched++);
                invoke(fixture, "Layout");
                fits(((GameObject)field(ui, "dialog")).transform, "Briefing " + size);
                if (size.x == 1600) capture(fixture, "Briefing");
                ui.CloseBriefing();
                chapterMenu.Open(1, 1, id => { });
                invoke(fixture, "Layout");
                chapterMenu.Layout();
                var labels = (TMPro.TextMeshProUGUI[])field(chapterMenu, "cardLabels");
                for (int i = 0; i < labels.Length; i++)
                {
                    check(labels[i].text.Replace("\n", "").Contains(BeachChapterCatalog.Get(i + 1).Memory), "Locked/open card memory " + (i + 1) + " " + size);
                    labels[i].ForceMeshUpdate();
                    check(!labels[i].isTextOverflowing, "Chapter card fits " + (i + 1) + " " + size);
                    var art = labels[i].transform.parent.Find("Chart") as RectTransform;
                    check(art == null || !pixels(fixture, labels[i].rectTransform).Overlaps(pixels(fixture, art)),
                        "Act tag and memory avoid card artwork " + (i + 1) + " " + size);
                }
                if (size.x == 1600) capture(fixture, "Chapters");
                chapterMenu.Close();
                if (size.x == 1600) capture(fixture, "Hub");
            }
        }
        using (var fixture = (IDisposable)Activator.CreateInstance(fixtureType, new object[] { false }))
        {
            var root = (GameObject)field(fixture, "Root");
            var view = root.GetComponent<BeachRunUI>();
            var ui = root.GetComponent<BeachCampaignPresentation>();
            var run = new BeachRunModel();
            var bank = new BeachProgress(500, crystals: 2);
            foreach (var size in new[] { new Vector2Int(1600, 900), new Vector2Int(2400, 1080), new Vector2Int(1440, 1080), new Vector2Int(960, 540) })
            {
                resize(fixture, size.x, size.y);
                run.Begin(25);
                view.Show(run, bank, new BeachBuild[3]);
                view.UpdateEncounter(run, "射供能器打开输出窗口", Vector3.zero, false, 2, 0, false);
                check(((TMPro.TextMeshProUGUI)field(view, "waveLabel")).text == "阶段1/3 · " + BeachStageCatalog.Get(25, 1).Title, "Full objective heading " + size);
                check(((TMPro.TextMeshProUGUI)field(ui, "memoryLabel")).gameObject.activeSelf, "Stage memory visible " + size);
                run.ClearWave();
                view.Show(run, bank, new[] { BeachBuild.TideRounds, BeachBuild.ElectricEel, BeachBuild.TacticalReload });
                invoke(fixture, "Layout");
                fits(((GameObject)field(view, "upgradePanel")).transform, "Upgrade " + size);
                run.SkipUpgrade();
                view.Show(run, bank, new BeachBuild[3]);
                view.UpdateEncounter(run, "躲避轰击", Vector3.zero, false, 2, 0, false);
                var toast = (TMPro.TextMeshProUGUI)field(ui, "stageToast");
                check(toast.gameObject.activeSelf && toast.text.Contains(BeachStageCatalog.Get(25, 2).Title), "Stage toast without pause " + size);
                check(run.Phase == BeachRunPhase.Combat, "Toast leaves combat running " + size);
                invoke(fixture, "Layout");
                var memory = (TMPro.TextMeshProUGUI)field(ui, "memoryLabel");
                fits(memory.transform, "HUD memory " + size);
                fits(toast.transform, "HUD toast " + size);
                fits(((TMPro.TextMeshProUGUI)field(view, "waveLabel")).transform, "HUD heading " + size);
                var bossHud = (GameObject)field(view, "bossHud");
                var escortHud = (GameObject)field(view, "escortHud");
                bossHud.SetActive(true);
                escortHud.SetActive(true);
                root.GetComponent<BeachHUDLayout>().Refresh();
                var memoryRect = pixels(fixture, (RectTransform)((GameObject)field(ui, "memoryBackdrop")).transform);
                var toastRect = pixels(fixture, (RectTransform)((GameObject)field(ui, "stageBackdrop")).transform);
                var missionRect = pixels(fixture, (RectTransform)root.transform.Find("SafeArea/GameplayHUD/WaveBackdrop"));
                var walletRect = pixels(fixture, (RectTransform)root.transform.Find("SafeArea/WalletBackdrop"));
                var pauseRect = pixels(fixture, (RectTransform)((UnityEngine.UI.Button)field(view, "pauseButton")).transform);
                check(!missionRect.Overlaps(walletRect) && !missionRect.Overlaps(pauseRect), "Roomy HUD avoids wallet and pause action " + size);
                check(missionRect.width / missionRect.height >= 2.5f && missionRect.height >= ((Canvas)field(fixture, "Canvas")).scaleFactor * 180f,
                    "New roomy HUD geometry replaces the former thin centered banner " + size);
                check(!memoryRect.Overlaps(pixels(fixture, (RectTransform)bossHud.transform)), "Memory avoids boss HUD " + size);
                check(!toastRect.Overlaps(pixels(fixture, (RectTransform)escortHud.transform)), "Stage banner avoids stacked escort HUD " + size);
                var guideController = (BeachObjectiveGuide)field(view, "objectiveGuide");
                var guideCamera = (Camera)field(fixture, "Camera");
                guideController.GetType().GetField("view", flags).SetValue(guideController, guideCamera);
                var guideAvatar = new GameObject("Objective pointer layout anchor");
                guideController.Track(true, guideCamera.ViewportToWorldPoint(new Vector3(0.5f, 1f, 20f)) - Vector3.up * 2f, guideAvatar.transform);
                invoke(guideController, "LateUpdate");
                invoke(fixture, "Layout");
                var pointer = (RectTransform)field(guideController, "pointer");
                var pointerRect = pixels(fixture, pointer);
                check(!pointerRect.Overlaps(missionRect) && !pointerRect.Overlaps(pixels(fixture, (RectTransform)bossHud.transform))
                    && !pointerRect.Overlaps(pixels(fixture, (RectTransform)escortHud.transform)),
                    "Projected objective pointer avoids mission and stacked context panels " + size);
                guideController.Track(false, Vector3.zero, guideAvatar.transform);
                bossHud.SetActive(false);
                escortHud.SetActive(false);
                root.GetComponent<BeachHUDLayout>().Refresh();
                view.UpdateGuidance(null, "射毁本地设备只解除本区威胁 · 主网需使用唯一充能");
                var heading = (TMPro.TextMeshProUGUI)field(view, "waveLabel");
                var guide = (TMPro.TextMeshProUGUI)field(view, "guidanceLabel");
                check(!heading.text.Contains("射毁") && guide.text.Contains("关闭主网"), "Guidance has its own row instead of shrinking the stage title " + size);
                fits(guide.transform, "Operation guidance " + size);
                if (size.x == 1600) capture(fixture, "HUD");
                ui.GetType().GetField("toastUntil", flags).SetValue(ui, Time.unscaledTime - 1f);
                ui.GetType().GetField("memoryUntil", flags).SetValue(ui, Time.unscaledTime + 1f);
                invoke(ui, "Update");
                check(!toast.gameObject.activeSelf && memory.gameObject.activeSelf, "Toast yields to memory after two seconds " + size);
                if (size.x == 1600) capture(fixture, "HUDMemory");
                ui.GetType().GetField("memoryUntil", flags).SetValue(ui, Time.unscaledTime - 1f);
                invoke(ui, "Update");
                check(!memory.gameObject.activeSelf && !((GameObject)field(ui, "memoryBackdrop")).activeSelf, "Memory and backdrop expire together " + size);
                run.Pause();
                view.Show(run, bank, new BeachBuild[3]);
                root.GetComponent<BeachBreezeSkin>().ApplyRuntimeButtons();
                invoke(fixture, "Layout");
                fits(((GameObject)field(view, "pausePanel")).transform, "Pause " + size);
                foreach (var tile in (TMPro.TextMeshProUGUI[])field(ui, "pauseChips"))
                {
                    insideFrame(tile, "Pause " + size);
                }
                foreach (string action in new[] { "resumeButton", "controlsButton", "pauseRestartButton", "pauseMenuButton" })
                {
                    var button = (UnityEngine.UI.Button)field(view, action);
                    check(button.image.sprite.name == (action == "resumeButton" ? "GoldButton" : "TealButton"), "Runtime skin retains raised pause button " + action + " " + size);
                    check(button.GetComponent<UnityEngine.UI.Shadow>().enabled, "Pause action keeps its depth " + action + " " + size);
                }
                check(((TMPro.TextMeshProUGUI)field(ui, "pauseDetail")).text.Contains(BeachChapterCatalog.Get(25).Memory), "Pause memory " + size);
                if (size.x == 1600) capture(fixture, "Pause");
                run.Resume();
                run.ClearWave();
                run.SkipUpgrade();
                run.ClearWave();
                view.Show(run, bank, new BeachBuild[3]);
                invoke(fixture, "Layout");
                check(((GameObject)field(ui, "finale")).activeSelf, "Finale summary shown " + size);
                check(((TMPro.TextMeshProUGUI)field(ui, "resultSummary")).text.Contains("居民已撤离 · 岛屿之心已关闭"), "Final success copy " + size);
                check(((TMPro.TextMeshProUGUI[])field(ui, "finaleChips")).All(t => t.text.Contains("已完成")), "All finale chips full " + size);
                fits(((GameObject)field(view, "resultPanel")).transform, "Finale " + size);
                if (size.x == 1600) capture(fixture, "Finale");
                run.Begin(6);
                run.Fail();
                view.Show(run, bank, new BeachBuild[3]);
                view.ShowMissionFailure("救护站被破坏");
                view.Show(run, bank, new BeachBuild[3]);
                check(((TMPro.TextMeshProUGUI)field(view, "resultDetail")).text.Contains("救护站被破坏"), "Failure reason survives redraw " + size);
                check(((TMPro.TextMeshProUGUI)field(ui, "resultSummary")).text.Contains(BeachChapterCatalog.Get(6).Memory), "Failure memory retained " + size);
                check(!((GameObject)field(ui, "finale")).activeSelf, "No finale after loss " + size);
                for (int chapter = 1; chapter <= 25; chapter++)
                {
                    run.Begin(chapter);
                    for (int wave = 1; wave <= 3; wave++)
                    {
                        view.Show(run, bank, new BeachBuild[3]);
                        view.UpdateEncounter(run, "目标进度", Vector3.zero, false, 2, 0, false);
                        invoke(fixture, "Layout");
                        fits(((TMPro.TextMeshProUGUI)field(view, "waveLabel")).transform, "Heading " + chapter + "/" + wave + " " + size);
                        if (wave < 3)
                        {
                            run.ClearWave();
                            run.SkipUpgrade();
                        }
                    }
                }
            }
            run.Begin(1);
            view.Show(run, bank, new BeachBuild[3]);
            view.UpdateEncounter(run, "目标进度", Vector3.zero, false, 2, 0, false);
            run.Pause();
            view.Show(run, bank, new BeachBuild[3]);
            run.Begin(1);
            view.Show(run, bank, new BeachBuild[3]);
            view.UpdateEncounter(run, "目标进度", Vector3.zero, false, 2, 0, false);
            check(((TMPro.TextMeshProUGUI)field(ui, "memoryLabel")).gameObject.activeSelf, "Restarting stage one after pause restores its memory hint");
            foreach (int chapter in new[] { 1, 5, 12, 18, 22, 24, 25 })
            {
                run.Begin(chapter);
                run.ClearWave();
                run.SkipUpgrade();
                run.ClearWave();
                run.SkipUpgrade();
                run.ClearWave();
                view.Show(run, bank, new BeachBuild[3]);
                string completion = BeachCampaignCatalog.Completion(chapter);
                check(((TMPro.TextMeshProUGUI)field(ui, "resultSummary")).text.Contains(completion), "Actual act/evacuation result " + chapter);
                check(((TMPro.TextMeshProUGUI)field(view, "resultTitle")).text == "行动完成", "Actual victory title " + chapter);
            }
        }
        return checks.Count + " campaign data, old-save, real UI action and typography checks passed";
    });
    check(snapshots.SequenceEqual(keys.Select(k => PlayerPrefs.HasKey(k) ? PlayerPrefs.GetString(k) : "<missing>")), "Four real save snapshots unchanged");
    System.IO.File.WriteAllLines(folder + "Checks.txt", checks);
    return result + "; real saves unchanged";
}
finally
{
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
    if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(battle, true);
}
