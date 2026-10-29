if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Edit Mode only.");
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
Camera camera = null;
foreach (var root in scene.GetRootGameObjects())
{
    foreach (var candidate in root.GetComponentsInChildren<Camera>())
    {
        if (candidate.GetComponent<CameraFollow>() != null) camera = candidate;
    }
}
if (camera == null) throw new System.InvalidOperationException("Gameplay camera is missing.");
var position = camera.transform.position;
var rotation = camera.transform.rotation;
var target = camera.targetTexture;
var active = RenderTexture.active;
var texture = RenderTexture.GetTemporary(1280, 720, 24);
var bitmap = new Texture2D(1280, 720, TextureFormat.RGB24, false);
var report = new System.Collections.Generic.List<string>();
try
{
    camera.targetTexture = texture;
    foreach (string view in new[] { "Above", "Underwater-Up", "Underwater-Level", "Underwater-Near" })
    {
        camera.transform.position = new Vector3(100f, view == "Above" ? -10f : view == "Underwater-Near" ? -13.06f : -14f, -60f);
        camera.transform.rotation = Quaternion.Euler(view == "Above" ? 8f : view == "Underwater-Level" ? 0f : -65f, -70f, 0f);
        camera.Render();
        RenderTexture.active = texture;
        bitmap.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        bitmap.Apply();
        System.IO.File.WriteAllBytes("Docs/Testing/WaterCountdownBossB-20261029/World-" + view + ".png", bitmap.EncodeToPNG());
        report.Add(view + " underwater=" + camera.GetComponent<BeachUnderwaterView>().IsUnderwater);
    }
}
finally
{
    camera.transform.SetPositionAndRotation(position, rotation);
    camera.targetTexture = target;
    RenderTexture.active = active;
    RenderTexture.ReleaseTemporary(texture);
    UnityEngine.Object.DestroyImmediate(bitmap);
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
}
System.IO.File.WriteAllLines("Docs/Testing/WaterCountdownBossB-20261029/world-captures.txt", report.ToArray());
return report;
