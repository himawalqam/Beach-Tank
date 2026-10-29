if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Edit Mode only.");
var report = new System.Collections.Generic.List<string>();
int failed = 0;
System.Action<bool, string> check = (ok, name) =>
{
    report.Add((ok ? "PASS " : "FAIL ") + name);
    if (!ok) failed++;
};
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Additive);
UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
bool originalFog = RenderSettings.fog;
RenderSettings.fog = false;
var waterType = typeof(CameraFollow).Assembly.GetType("BeachUnderwaterView");
try
{
    var water = new GameObject("Actual water mesh", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
    water.layer = 31;
    var mesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Gameplay/AsianCoast/SeaPlane.asset");
    water.GetComponent<MeshFilter>().sharedMesh = mesh;
    water.GetComponent<MeshCollider>().sharedMesh = mesh;
    water.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Gameplay/AsianCoast/SummerWater.mat");
    var volume = water.AddComponent<BoxCollider>();
    volume.isTrigger = true;
    volume.center = Vector3.down * 5f;
    volume.size = new Vector3(100f, 10f, 100f);
    var zone = water.AddComponent<WaterRefugeZone>();
    var zoneData = new SerializedObject(zone);
    zoneData.FindProperty("surfaceProbe").objectReferenceValue = water.GetComponent<MeshCollider>();
    zoneData.FindProperty("refugeVolume").objectReferenceValue = volume;
    zoneData.ApplyModifiedPropertiesWithoutUndo();
    var underside = new GameObject("Underside", typeof(MeshFilter), typeof(MeshRenderer));
    underside.layer = 31;
    underside.transform.SetParent(water.transform, false);
    underside.GetComponent<MeshFilter>().sharedMesh = mesh;
    var undersideMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/BeachWaterUnderside.mat");
    underside.GetComponent<MeshRenderer>().sharedMaterial = undersideMaterial;
    underside.SetActive(undersideMaterial != null);
    var camera = new GameObject("Water rendering test camera", typeof(Camera)).GetComponent<Camera>();
    camera.cullingMask = 1 << 31;
    camera.clearFlags = CameraClearFlags.SolidColor;
    camera.backgroundColor = Color.magenta;
    camera.nearClipPlane = 0.3f;
    var data = camera.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
    data.requiresDepthTexture = true;
    data.renderPostProcessing = false;
    Behaviour effect = null;
    if (waterType != null)
    {
        effect = (Behaviour)camera.gameObject.AddComponent(waterType);
        var effectData = new SerializedObject(effect);
        effectData.FindProperty("waterZone").objectReferenceValue = zone;
        var optics = new GameObject("Camera-scoped water grade", typeof(UnityEngine.Rendering.Volume)).GetComponent<UnityEngine.Rendering.Volume>();
        optics.transform.SetParent(camera.transform, false);
        optics.gameObject.layer = 30;
        optics.isGlobal = true;
        optics.priority = 10000f;
        optics.sharedProfile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>("Assets/Settings/BeachUnderwaterVolume.asset");
        optics.enabled = false;
        effectData.FindProperty("optics").objectReferenceValue = optics;
        effectData.ApplyModifiedPropertiesWithoutUndo();
        effect.enabled = false;
    }
    Physics.SyncTransforms();
    System.Func<string, Color> capture = name =>
    {
        var previous = RenderTexture.active;
        var texture = RenderTexture.GetTemporary(256, 256, 24);
        var bitmap = new Texture2D(256, 256, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = texture;
            camera.Render();
            RenderTexture.active = texture;
            bitmap.ReadPixels(new Rect(0, 0, 256, 256), 0, 0);
            bitmap.Apply();
            System.IO.File.WriteAllBytes("Docs/Testing/WaterCountdownBossB-20261029/" + name + ".png", bitmap.EncodeToPNG());
            return bitmap.GetPixel(128, 128);
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(texture);
            UnityEngine.Object.DestroyImmediate(bitmap);
        }
    };
    camera.transform.position = Vector3.down;
    camera.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
    Color below = capture("Water-Backface");
    check(below.g > below.r + 0.1f, "water underside renders from below instead of exposing the diagnostic sky");
    camera.transform.position = Vector3.up;
    camera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
    underside.SetActive(false);
    Color aboveBefore = capture("Water-Above-Reference");
    underside.SetActive(undersideMaterial != null);
    Color aboveAfter = capture("Water-Above");
    check(Vector3.Distance(new Vector3(aboveBefore.r, aboveBefore.g, aboveBefore.b), new Vector3(aboveAfter.r, aboveAfter.g, aboveAfter.b)) < 0.06f,
        "underside leaves the original above-water appearance intact");
    check(effect != null, "camera has an underwater view component");
    if (effect != null)
    {
        effect.enabled = true;
        camera.transform.position = Vector3.down * 0.01f;
        camera.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
        Color near = capture("Water-Near-Surface");
        check(near.g > near.r + 0.08f, "near clipping cannot expose the sky just below the water line");
        check(camera.clearFlags == CameraClearFlags.SolidColor && camera.backgroundColor == Color.magenta && !RenderSettings.fog,
            "render callback restores the original camera and fog state");
        check(!data.renderPostProcessing && data.volumeLayerMask.value == 1 && !camera.GetComponentInChildren<UnityEngine.Rendering.Volume>(true).enabled,
            "render callback restores post-processing and volume activation");
        check((bool)waterType.GetProperty("IsUnderwater").GetValue(effect), "camera position controls underwater state");
        camera.transform.position = Vector3.down;
        camera.transform.rotation = Quaternion.identity;
        var referenceObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        referenceObject.layer = 31;
        referenceObject.transform.position = new Vector3(0f, -1f, 3f);
        var white = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        white.SetColor("_BaseColor", Color.white);
        referenceObject.GetComponent<Renderer>().sharedMaterial = white;
        Color tinted = capture("Water-Submerged-Object");
        check(tinted.g > tinted.r * 1.5f && tinted.b > tinted.r * 1.5f, "underwater grading tints visible geometry, not only the sky");
        camera.transform.position = Vector3.up;
        referenceObject.transform.position = new Vector3(0f, 1f, 3f);
        data.renderPostProcessing = true;
        Color exited = capture("Water-Exited-Object");
        check(exited.r >= exited.g * 0.85f && exited.r >= exited.b * 0.85f, "above-water post-processing does not retain the underwater grade");
        UnityEngine.Object.DestroyImmediate(referenceObject);
        UnityEngine.Object.DestroyImmediate(white);
        camera.transform.position = Vector3.up;
        capture("Water-Exit");
        check(!(bool)waterType.GetProperty("IsUnderwater").GetValue(effect), "leaving the water clears underwater state");
        camera.transform.position = Vector3.down;
        waterType.GetMethod("BeginCameraRendering", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(effect, new object[] { default(UnityEngine.Rendering.ScriptableRenderContext), camera });
        effect.enabled = false;
        check(!RenderSettings.fog && camera.backgroundColor == Color.magenta && data.renderPostProcessing
            && data.volumeLayerMask.value == 1 && !camera.GetComponentInChildren<UnityEngine.Rendering.Volume>(true).enabled,
            "disabling during a render restores the camera, volume and mask state");
    }
}
finally
{
    RenderSettings.fog = originalFog;
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
    UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
}
System.IO.File.WriteAllLines("Docs/Testing/WaterCountdownBossB-20261029/water-latest.txt", report.ToArray());
return new { checks = report.Count, failed, failures = report.FindAll(line => line.StartsWith("FAIL ", System.StringComparison.Ordinal)) };
