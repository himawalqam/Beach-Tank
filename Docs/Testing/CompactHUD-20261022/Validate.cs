if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Edit Mode only");
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
var fixtureType = typeof(BeachPhoneUIValidation).GetNestedType("Fixture", System.Reflection.BindingFlags.NonPublic);
Func<object, string, object> field = (owner, name) => owner.GetType().GetField(name, flags).GetValue(owner);
Action<object, string> invoke = (owner, name) => owner.GetType().GetMethod(name, flags).Invoke(owner, null);
Action<object, string, object> set = (owner, name, value) => owner.GetType().GetField(name, flags).SetValue(owner, value);
var report = new List<string>();
Action<bool, string> check = (valid, name) =>
{
    if (!valid) throw new Exception(name);
    report.Add("PASS " + name);
};
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
bool opened = !scene.isLoaded;
if (opened) scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", UnityEditor.SceneManagement.OpenSceneMode.Additive);
try
{
    return BeachValidationStorageScope.Run(() =>
    {
        using (var fixture = (IDisposable)Activator.CreateInstance(fixtureType, new object[] { false }))
        {
            var root = (GameObject)field(fixture, "Root");
            var view = root.GetComponent<BeachRunUI>();
            var campaign = root.GetComponent<BeachCampaignPresentation>();
            var layout = root.GetComponent<BeachHUDLayout>();
            var run = new BeachRunModel();
            var board = root.transform.Find("SafeArea/GameplayHUD/WaveBackdrop") as RectTransform;
            var guidance = (TMPro.TextMeshProUGUI)field(view, "guidanceLabel");
            var heading = (TMPro.TextMeshProUGUI)field(view, "waveLabel");
            var objective = (TMPro.TextMeshProUGUI)field(view, "encounterLabel");
            foreach (var size in new[] { new Vector2Int(1920, 1080), new Vector2Int(2400, 1080), new Vector2Int(1440, 1080), new Vector2Int(960, 540) })
            {
                run.Begin(8);
                view.Show(run, new BeachProgress(), new BeachBuild[3]);
                fixtureType.GetMethod("Resize").Invoke(fixture, new object[] { size.x, size.y, new Rect(24, 12, size.x - 48, size.y - 24) });
                view.UpdateEncounter(run, "一份充能 · 靠近炮击或增援接口互动 · 射毁本地设备只停本区", Vector3.zero, false, 3, 0, false);
                view.UpdateGuidance(null, "射毁本地设备只解除本区威胁 · 主网需使用唯一充能");
                invoke(fixture, "Layout");
                check(board.rect.height <= 152.1f, "Expanded header is smaller than the former 190-unit card " + size);
                check(Mathf.Abs((float)field(view, "guidanceUntil") - Time.unscaledTime - 6f) < 0.1f,
                    "Ordinary guidance gets a six-second reading window " + size);
                float expanded = board.rect.height;
                set(campaign, "memoryUntil", Time.unscaledTime - 1f);
                set(campaign, "toastUntil", Time.unscaledTime - 1f);
                invoke(campaign, "Update");
                set(view, "guidanceUntil", Time.unscaledTime - 1f);
                invoke(view, "Update");
                invoke(fixture, "Layout");
                check(board.rect.height <= 112f && board.rect.height <= expanded * 0.65f,
                    "Expired hints release at least a third of the expanded area " + size);
                check(!string.IsNullOrEmpty(heading.text) && !string.IsNullOrEmpty(objective.text) && guidance.text == "",
                    "Folding keeps the stage and current objective visible " + size);
                foreach (var text in new[] { heading, objective })
                {
                    text.ForceMeshUpdate();
                    check(!text.isTextOverflowing && text.textInfo.characterInfo.Any(character => character.isVisible),
                        "Steady mission text remains readable " + text.name + " " + size);
                }
                view.UpdateGuidance(null, "射毁本地设备只解除本区威胁 · 主网需使用唯一充能");
                check(guidance.text == "", "Repeated unchanged guidance does not reopen the card " + size);
                view.UpdateGuidance(null, "炮击主网已关闭 · 普通守军与精英仍会补充");
                invoke(fixture, "Layout");
                check(guidance.text.Contains("炮击已停止") && board.rect.height > 112f,
                    "Changed operation state reopens the guidance row " + size);
                view.UpdateGuidance("左下摇杆移动 · 向前走3米", null);
                invoke(view, "Update");
                check(float.IsPositiveInfinity((float)field(view, "guidanceUntil")) && guidance.text.Contains("移动摇杆"),
                    "Unfinished onboarding guidance stays visible " + size);
                view.UpdateGuidance(null, null);
                invoke(fixture, "Layout");
                check(guidance.text == "" && board.rect.height <= 112f, "Finishing onboarding returns the compact card " + size);
                run.ClearWave();
                run.SkipUpgrade();
                view.UpdateEncounter(run, "新阶段目标", Vector3.zero, false, 3, 0, false);
                view.UpdateGuidance(null, "炮击主网已关闭 · 普通守军与精英仍会补充");
                check(!string.IsNullOrEmpty(guidance.text), "A new stage can explain the same mechanic again " + size);
                set(campaign, "memoryUntil", Time.unscaledTime - 1f);
                set(campaign, "toastUntil", Time.unscaledTime - 1f);
                invoke(campaign, "Update");
                view.UpdateGuidance(null, null);
                var boss = (GameObject)field(view, "bossHud");
                var escort = (GameObject)field(view, "escortHud");
                boss.SetActive(true);
                escort.SetActive(true);
                layout.Refresh();
                var boardPixels = (Rect)fixtureType.GetMethod("Pixels").Invoke(fixture, new object[] { board });
                var bossPixels = (Rect)fixtureType.GetMethod("Pixels").Invoke(fixture, new object[] { boss.transform });
                var escortPixels = (Rect)fixtureType.GetMethod("Pixels").Invoke(fixture, new object[] { escort.transform });
                check(!boardPixels.Overlaps(bossPixels) && !boardPixels.Overlaps(escortPixels) && !bossPixels.Overlaps(escortPixels),
                    "Stacked context bars follow the compact card without overlaps " + size);
                boss.SetActive(false);
                escort.SetActive(false);
            }

            run.Begin(6);
            view.Show(run, new BeachProgress(), new BeachBuild[3]);
            view.UpdateEncounter(run, "清除本区威胁", Vector3.zero, false, 3, 0, false);
            view.UpdateGuidance(null, "炮击主网已关闭 · 普通守军与精英仍会补充");
            set(view, "guidanceUntil", Time.unscaledTime - 1f);
            invoke(view, "Update");
            run.Pause();
            view.Show(run, new BeachProgress(), new BeachBuild[3]);
            run.Begin(6);
            view.ResetStageGuidance();
            view.Show(run, new BeachProgress(), new BeachBuild[3]);
            view.UpdateEncounter(run, "清除本区威胁", Vector3.zero, false, 3, 0, false);
            view.UpdateGuidance(null, "炮击主网已关闭 · 普通守军与精英仍会补充");
            check(!string.IsNullOrEmpty(guidance.text), "Restarting the same chapter and wave restores its opening guidance");

            var step = typeof(BeachHUDLayout).GetMethod("StepMissionHeight", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            foreach (int fps in new[] { 30, 60, 120 })
            {
                float height = 152f;
                bool monotonic = true;
                for (int frame = 0; frame < fps; frame++)
                {
                    float next = (float)step.Invoke(null, new object[] { height, 92f, 1f / fps });
                    monotonic &= next <= height && next >= 92f;
                    height = next;
                }
                check(monotonic && Mathf.Abs(height - 92f) < 0.1f, "Height animation converges without overshoot at " + fps + " FPS");
            }
            check((float)step.Invoke(null, new object[] { 92f, 152f, 1f / 60f }) == 152f,
                "New guidance gets immediate room so expanding text is never clipped");
            check((float)step.Invoke(null, new object[] { 152f, 92f, 0f }) == 152f,
                "Zero elapsed animation time preserves current height");
        }
        using (var fixture = (IDisposable)Activator.CreateInstance(fixtureType, new object[] { true }))
        {
            var root = (GameObject)field(fixture, "Root");
            var menu = root.GetComponent<BeachMainMenu>();
            invoke(menu, "Start");
            var campaign = root.GetComponent<BeachCampaignPresentation>();
            var title = (TMPro.TextMeshProUGUI)field(campaign, "goalTitle");
            check(title.transform.parent.GetComponent<UnityEngine.UI.Image>().sprite.name == "TealButton",
                "Hub campaign surface uses the existing teal material");
            var chips = (TMPro.TextMeshProUGUI[])field(campaign, "hubChips");
            foreach (int cleared in new[] { 0, 5, 18, 25 })
            {
                var profile = new BeachProfile();
                profile.unlockedChapter = Mathf.Min(25, cleared + 1);
                var bank = new BeachProgress();
                for (int chapter = 1; chapter <= cleared; chapter++) bank.Loadout.RecordVictory(chapter, 0);
                campaign.RefreshHub(profile, bank);
                bool consistent = true;
                for (int i = 0; i < chips.Length; i++)
                {
                    int state = BeachCampaignCatalog.ChipState(i, cleared);
                    var image = chips[i].transform.parent.GetComponent<UnityEngine.UI.Image>();
                    consistent &= image.sprite.name == (state == 0 ? "OceanFrame" : state == 1 ? "GoldButton" : "TealButton");
                    consistent &= chips[i].color == (state == 1 ? BeachBreezeSkin.Ink : BeachBreezeSkin.Text);
                }
                check(consistent, "Hub progress states retain contrasting labels on the cool palette at cleared=" + cleared);
            }
        }
        System.IO.File.WriteAllLines("Docs/Testing/CompactHUD-20261022/Behavior.txt", report);
        return report.Count + " compact HUD behavior, timing, motion and palette checks passed; isolated storage";
    });
}
finally
{
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
    if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
}
