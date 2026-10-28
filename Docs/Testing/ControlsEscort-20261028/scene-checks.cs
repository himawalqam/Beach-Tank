if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Edit Mode only");
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var report = new List<string>();
int failed = 0;
Action<bool, string> check = (ok, message) =>
{
    report.Add((ok ? "PASS " : "FAIL ") + message);
    if (!ok) failed++;
};
foreach (var path in new[] { BeachEditorAssets.HubScene, BeachEditorAssets.BattleScene, BeachEditorAssets.KingdomScene })
{
    var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
    bool opened = !scene.isLoaded;
    if (opened) scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive);
    try
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var transform in root.GetComponentsInChildren<Transform>(true))
            {
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject) != 0)
                {
                    check(false, path + " missing script " + transform.name);
                }
            }
            foreach (var component in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (component == null) continue;
                var properties = new SerializedObject(component).GetIterator();
                while (properties.NextVisible(true))
                {
                    if (properties.propertyType == SerializedPropertyType.ObjectReference && properties.objectReferenceValue == null
                        && properties.objectReferenceInstanceIDValue != 0)
                    {
                        check(false, path + " broken reference " + component.name + "/" + properties.propertyPath);
                    }
                }
            }
            foreach (var editor in root.GetComponentsInChildren<BeachLayoutEditor>(true))
            {
                check(editor.transform.Find("Sensitivity/InvertY") == null, path + " inversion object deleted");
            }
            foreach (var hud in root.GetComponentsInChildren<CombatHUD>(true))
            {
                var properties = new SerializedObject(hud);
                var image = properties.FindProperty("reloadFill").objectReferenceValue as UnityEngine.UI.Image;
                check(image != null && image.sprite.name == "CooldownRing", path + " real ring sprite bound");
                check(image.type == UnityEngine.UI.Image.Type.Filled && image.fillMethod == UnityEngine.UI.Image.FillMethod.Radial360
                    && image.preserveAspect && !image.raycastTarget, path + " circular progress configuration");
                var pixels = new Texture2D(2, 2);
                pixels.LoadImage(System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(image.sprite)));
                check(pixels.GetPixel(pixels.width / 2, pixels.height / 2).a == 0f, path + " transparent ring center");
                UnityEngine.Object.DestroyImmediate(pixels);
            }
        }
        check(true, path + " references inspected");
    }
    finally
    {
        if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
    }
}
UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
System.IO.File.WriteAllLines("Docs/Testing/ControlsEscort-20261028/scene-checks.txt", report);
return "Checks=" + report.Count + " failures=" + failed;
