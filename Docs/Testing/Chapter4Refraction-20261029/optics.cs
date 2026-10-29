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
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var begin = typeof(BeachUnderwaterView).GetMethod("BeginCameraRendering", flags);
var end = typeof(BeachUnderwaterView).GetMethod("EndCameraRendering", flags);
try
{
    var water = new GameObject("Probe", typeof(MeshCollider));
    water.GetComponent<MeshCollider>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Gameplay/AsianCoast/SeaPlane.asset");
    var bounds = water.AddComponent<BoxCollider>();
    bounds.isTrigger = true;
    bounds.center = Vector3.down * 5f;
    bounds.size = new Vector3(100f, 10f, 100f);
    var zone = water.AddComponent<WaterRefugeZone>();
    var zoneData = new SerializedObject(zone);
    zoneData.FindProperty("surfaceProbe").objectReferenceValue = water.GetComponent<MeshCollider>();
    zoneData.FindProperty("refugeVolume").objectReferenceValue = bounds;
    zoneData.ApplyModifiedPropertiesWithoutUndo();
    var view = new GameObject("Main water camera", typeof(Camera)).GetComponent<Camera>();
    view.transform.position = Vector3.down;
    view.clearFlags = CameraClearFlags.Skybox;
    view.backgroundColor = Color.magenta;
    var data = view.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
    var effect = view.gameObject.AddComponent<BeachUnderwaterView>();
    var optics = new GameObject("Local grade", typeof(UnityEngine.Rendering.Volume)).GetComponent<UnityEngine.Rendering.Volume>();
    optics.gameObject.layer = 30;
    optics.enabled = false;
    var effectData = new SerializedObject(effect);
    effectData.FindProperty("waterZone").objectReferenceValue = zone;
    effectData.FindProperty("optics").objectReferenceValue = optics;
    effectData.ApplyModifiedPropertiesWithoutUndo();
    var other = new GameObject("Other camera", typeof(Camera)).GetComponent<Camera>();
    Physics.SyncTransforms();
    var context = default(UnityEngine.Rendering.ScriptableRenderContext);
    foreach (UnityEngine.Rendering.Universal.CameraOverrideOption option in System.Enum.GetValues(typeof(UnityEngine.Rendering.Universal.CameraOverrideOption)))
    {
        data.requiresColorOption = option;
        data.renderPostProcessing = false;
        data.volumeLayerMask = 1;
        begin.Invoke(effect, new object[] { context, other });
        check(data.requiresColorOption == option && !optics.enabled, option + " other camera cannot activate the effect");
        begin.Invoke(effect, new object[] { context, view });
        check(data.requiresColorOption == UnityEngine.Rendering.Universal.CameraOverrideOption.On && optics.enabled
            && data.renderPostProcessing && (data.volumeLayerMask & 1 << 30) != 0, option + " water render captures color and includes only its grade mask");
        check(view.clearFlags == CameraClearFlags.Skybox && view.backgroundColor == Color.magenta, option + " does not replace the exterior sky");
        end.Invoke(effect, new object[] { context, view });
        check(data.requiresColorOption == option && !optics.enabled && !data.renderPostProcessing && data.volumeLayerMask == 1,
            option + " restores exact color option, post-processing, volume and mask");
    }
    data.requiresColorOption = UnityEngine.Rendering.Universal.CameraOverrideOption.UsePipelineSettings;
    begin.Invoke(effect, new object[] { context, view });
    effect.enabled = false;
    check(data.requiresColorOption == UnityEngine.Rendering.Universal.CameraOverrideOption.UsePipelineSettings
        && !optics.enabled && !data.renderPostProcessing && data.volumeLayerMask == 1 && !effect.IsUnderwater,
        "disable mid-render restores all camera and volume state");
    effect.enabled = true;
    begin.Invoke(effect, new object[] { context, view });
    UnityEngine.Object.DestroyImmediate(optics.gameObject);
    end.Invoke(effect, new object[] { context, view });
    check(data.requiresColorOption == UnityEngine.Rendering.Universal.CameraOverrideOption.UsePipelineSettings
        && !data.renderPostProcessing && data.volumeLayerMask == 1, "destroyed grade during render cannot leak camera options");
}
finally
{
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
    UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
}
report.Add("Failed=" + failed);
System.IO.File.WriteAllLines("Docs/Testing/Chapter4Refraction-20261029/optics-latest.txt", report.ToArray());
return report;
