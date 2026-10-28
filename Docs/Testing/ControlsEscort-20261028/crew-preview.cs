if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Edit Mode only");
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Additive);
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var report = new List<string>();
try
{
    var camera = new GameObject("Crew preview camera").AddComponent<Camera>();
    camera.clearFlags = CameraClearFlags.SolidColor;
    camera.backgroundColor = new Color32(66, 89, 103, 255);
    camera.transform.position = new Vector3(5f, 4f, 7f);
    camera.transform.LookAt(new Vector3(0f, 0.9f, 0f));
    camera.orthographic = true;
    camera.orthographicSize = 3.8f;
    var light = new GameObject("Preview sun").AddComponent<Light>();
    light.type = LightType.Directional;
    light.intensity = 1.3f;
    light.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
    var ship = new GameObject("Vessel pivot");
    var deck = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("BeachCampaign/Models/ship-pirate-medium"), ship.transform);
    var renderers = deck.GetComponentsInChildren<MeshRenderer>();
    Bounds bounds = renderers[0].bounds;
    foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
    deck.transform.localScale *= 5f / Mathf.Max(bounds.size.x, bounds.size.z);
    if (bounds.size.x > bounds.size.z) deck.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
    bounds = renderers[0].bounds;
    foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
    deck.transform.position += Vector3.up * (-bounds.min.y - 0.25f);
    var crew = ship.AddComponent<BeachEscortCrew>();
    crew.Initialize(deck.transform, 9);
    crew.BeginDock(new Vector3(5f, 0f, 0f));
    crew.ShowProgress(0.55f, 0.55f);
    var texture = new RenderTexture(1200, 800, 24);
    camera.targetTexture = texture;
    var previous = RenderTexture.active;
    var bitmap = new Texture2D(1200, 800, TextureFormat.RGB24, false);
    try
    {
        camera.Render();
        RenderTexture.active = texture;
        bitmap.ReadPixels(new Rect(0, 0, 1200, 800), 0, 0);
        bitmap.Apply();
        System.IO.File.WriteAllBytes("Docs/Testing/ControlsEscort-20261028/Crew-Carrying.png", bitmap.EncodeToPNG());
        var bones = crew.GetComponentsInChildren<Transform>();
        foreach (var actor in bones.Where(t => t.name.StartsWith("港口搬运工")))
        {
            var renderer = actor.GetComponentInChildren<SkinnedMeshRenderer>();
            report.Add(actor.name + " bounds=" + renderer.bounds.size + " position=" + actor.position);
        }
    }
    finally
    {
        camera.targetTexture = null;
        RenderTexture.active = previous;
        texture.Release();
        UnityEngine.Object.DestroyImmediate(texture);
        UnityEngine.Object.DestroyImmediate(bitmap);
    }
}
finally
{
    UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
}
System.IO.File.WriteAllLines("Docs/Testing/ControlsEscort-20261028/crew.txt", report);
return report;
