if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Edit Mode only");
var folder = "Docs/Testing/CompactHUD-20261022/";
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
var type = typeof(BeachPhoneUIValidation).GetNestedType("Fixture", System.Reflection.BindingFlags.NonPublic);
Func<object, string, object> field = (owner, name) => owner.GetType().GetField(name, flags).GetValue(owner);
Action<object> layout = fixture => type.GetMethod("Layout").Invoke(fixture, null);
Action<object, string> capture = (fixture, name) =>
{
    layout(fixture);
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
var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
bool opened = !scene.isLoaded;
if (opened) scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", UnityEditor.SceneManagement.OpenSceneMode.Additive);
try
{
    return BeachValidationStorageScope.Run(() =>
    {
        using (var fixture = (IDisposable)Activator.CreateInstance(type, new object[] { true }))
        {
            var root = (GameObject)field(fixture, "Root");
            var menu = root.GetComponent<BeachMainMenu>();
            typeof(BeachMainMenu).GetMethod("Start", flags).Invoke(menu, null);
            type.GetMethod("Resize").Invoke(fixture, new object[] { 1920, 1080, new Rect(0, 0, 1920, 1080) });
            capture(fixture, "Hub-1920");
        }
        using (var fixture = (IDisposable)Activator.CreateInstance(type, new object[] { false }))
        {
            var root = (GameObject)field(fixture, "Root");
            var view = root.GetComponent<BeachRunUI>();
            var run = new BeachRunModel();
            var bank = new BeachProgress(109, crystals: 1);
            bank.Loadout.RecordVictory(7, 0);
            run.Begin(8);
            view.Show(run, bank, new BeachBuild[3]);
            var avatar = new GameObject("Chapter 8 UI preview anchor");
            view.UpdateEncounter(run, "一份充能 · 靠近炮击或增援接口互动 · 射毁本地设备只停本区",
                Vector3.forward * 93f, true, 3, 0, false, null, avatar.transform, Quaternion.identity);
            view.UpdateGuidance(null, "射毁本地设备只解除本区威胁 · 主网需使用唯一充能");
            type.GetMethod("Resize").Invoke(fixture, new object[] { 1920, 1080, new Rect(0, 0, 1920, 1080) });
            layout(fixture);
            var guide = (BeachObjectiveGuide)field(view, "objectiveGuide");
            guide.GetType().GetField("view", flags).SetValue(guide, field(fixture, "Camera"));
            guide.GetType().GetMethod("LateUpdate", flags).Invoke(guide, null);
            capture(fixture, "HUD-Chapter8-1920");
            var campaign = root.GetComponent<BeachCampaignPresentation>();
            campaign.GetType().GetField("memoryUntil", flags).SetValue(campaign, Time.unscaledTime - 1f);
            campaign.GetType().GetField("toastUntil", flags).SetValue(campaign, Time.unscaledTime - 1f);
            campaign.GetType().GetMethod("Update", flags).Invoke(campaign, null);
            view.GetType().GetField("guidanceUntil", flags).SetValue(view, Time.unscaledTime - 1f);
            view.GetType().GetMethod("Update", flags).Invoke(view, null);
            layout(fixture);
            guide.GetType().GetMethod("LateUpdate", flags).Invoke(guide, null);
            capture(fixture, "HUD-Compact-1920");
            run.Pause();
            view.Show(run, bank, new BeachBuild[3]);
            root.GetComponent<BeachBreezeSkin>().ApplyRuntimeButtons();
            capture(fixture, "Pause-Chapter8-1920");
        }
        return "Three 1920x1080 Canvas previews rendered in isolated Edit Mode fixtures";
    });
}
finally
{
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
    if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
}
