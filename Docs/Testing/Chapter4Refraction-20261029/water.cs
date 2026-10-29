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
var temporary = new System.Collections.Generic.List<UnityEngine.Object>();
try
{
    RenderSettings.fog = false;
    var water = new GameObject("Real water mesh", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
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
    var source = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/BeachWaterUnderside.mat");
    var material = new Material(source);
    temporary.Add(material);
    underside.GetComponent<MeshRenderer>().sharedMaterial = material;
    for (int i = 0; i < 9; i++)
    {
        var stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
        stripe.name = "Exterior facade stripe " + i;
        stripe.layer = 31;
        stripe.transform.position = new Vector3((i - 4) * 1.1f, 4f, 4f);
        stripe.transform.localScale = new Vector3(1.1f, 6f, 0.2f);
        var paint = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        paint.SetColor("_BaseColor", i % 2 == 0 ? Color.white : new Color(0.025f, 0.025f, 0.025f));
        temporary.Add(paint);
        stripe.GetComponent<MeshRenderer>().sharedMaterial = paint;
    }
    var camera = new GameObject("Refraction camera", typeof(Camera)).GetComponent<Camera>();
    camera.cullingMask = 1 << 31;
    camera.clearFlags = CameraClearFlags.SolidColor;
    camera.backgroundColor = new Color(0.32f, 0.52f, 0.82f);
    camera.nearClipPlane = 0.3f;
    camera.transform.position = new Vector3(0f, -2f, -6f);
    camera.transform.LookAt(new Vector3(0f, 4f, 4f));
    var data = camera.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
    data.requiresColorOption = UnityEngine.Rendering.Universal.CameraOverrideOption.Off;
    data.renderPostProcessing = false;
    var effect = camera.gameObject.AddComponent<BeachUnderwaterView>();
    var effectData = new SerializedObject(effect);
    effectData.FindProperty("waterZone").objectReferenceValue = zone;
    effectData.ApplyModifiedPropertiesWithoutUndo();
    Physics.SyncTransforms();
    System.Func<string, Color[]> capture = name =>
    {
        var active = RenderTexture.active;
        var texture = RenderTexture.GetTemporary(384, 384, 24);
        var bitmap = new Texture2D(384, 384, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = texture;
            camera.Render();
            RenderTexture.active = texture;
            bitmap.ReadPixels(new Rect(0, 0, 384, 384), 0, 0);
            bitmap.Apply();
            System.IO.File.WriteAllBytes("Docs/Testing/Chapter4Refraction-20261029/" + name + ".png", bitmap.EncodeToPNG());
            return bitmap.GetPixels();
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(texture);
            UnityEngine.Object.DestroyImmediate(bitmap);
        }
    };
    var beforeClear = camera.clearFlags;
    var beforeBackground = camera.backgroundColor;
    underside.SetActive(false);
    var reference = capture("Exterior-reference");
    underside.SetActive(true);
    var refracted = capture("Exterior-underwater");
    float low = 1f;
    float high = 0f;
    for (int x = 60; x < 324; x++)
    {
        float value = refracted[192 * 384 + x].grayscale;
        low = Mathf.Min(low, value);
        high = Mathf.Max(high, value);
    }
    check(high - low > 0.45f, "above-water facade stays visibly readable through the underside");
    check(effect.IsUnderwater, "diagnostic camera is inside the actual water zone");
    check(camera.clearFlags == beforeClear && camera.backgroundColor == beforeBackground, "render preserves caller sky and clear settings");
    check(data.requiresColorOption == UnityEngine.Rendering.Universal.CameraOverrideOption.Off, "render restores exact opaque-texture override");
    bool control = material.HasProperty("_RefractionStrength");
    check(control, "water supports refraction strength control");
    if (control)
    {
        material.SetFloat("_RefractionStrength", 0f);
        var undistorted = capture("Exterior-zero-refraction");
        material.SetFloat("_RefractionStrength", 0.025f);
        var distorted = capture("Exterior-strong-refraction");
        int changed = 0;
        for (int y = 100; y < 280; y++)
        {
            for (int x = 60; x < 324; x++)
            {
                if (Mathf.Abs(distorted[y * 384 + x].grayscale - undistorted[y * 384 + x].grayscale) > 0.15f) changed++;
            }
        }
        check(changed > 500, "GPU refraction displaces exterior edges instead of only tinting a sheet: " + changed);
    }
    camera.transform.position = new Vector3(0f, -0.01f, -6f);
    camera.transform.LookAt(new Vector3(0f, 4f, 4f));
    var near = capture("Exterior-near-surface");
    check(effect.IsUnderwater && near[192 * 384 + 192].grayscale > 0.3f, "near clipping preserves exterior visibility just below the surface");
    camera.transform.position = new Vector3(0f, 2f, -6f);
    capture("Exterior-exit");
    check(!effect.IsUnderwater && data.requiresColorOption == UnityEngine.Rendering.Universal.CameraOverrideOption.Off, "exit clears underwater state without retaining opaque capture");
    report.Add("Range=" + (high - low));
}
finally
{
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
    UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
    foreach (var item in temporary)
    {
        if (item != null) UnityEngine.Object.DestroyImmediate(item);
    }
}
report.Add("Failed=" + failed);
System.IO.File.WriteAllLines("Docs/Testing/Chapter4Refraction-20261029/water-latest.txt", report.ToArray());
return report;
