// Method body for Unity MCP execute_code. Desktop A/B of build-equivalent static batching, Android 60-FPS pipeline clone.
if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Idle Edit Mode required.");
string folder = "Docs/Testing/Feedback-20261024/";
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
bool dirty = original.isDirty;
var oldPipeline = QualitySettings.renderPipeline;
var oldTarget = RenderTexture.active;
bool oldSuspend = BeachTouchHitArea.SuspendEditorRefresh;
var open = typeof(UnityEditor.SceneManagement.EditorSceneManager).GetMethods(BindingFlags.Static | BindingFlags.NonPublic).Single(method => method.Name == "OpenPreviewScene" && method.GetParameters().Length == 1);
var scene = (UnityEngine.SceneManagement.Scene)open.Invoke(null, new object[] { System.IO.Path.GetFullPath("Assets/Scenes/KingdomBattle.unity") });
var mobileSource = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset>("Assets/Settings/URP-Balanced.asset");
var mobile = UnityEngine.Object.Instantiate(mobileSource);
mobile.name = "Temporary Android 60-FPS measurement";
mobile.hideFlags = HideFlags.HideAndDontSave;
BeachPerformance.ConfigureMobilePipeline(mobile, mobileSource, 60);
RenderTexture target = null;
Texture2D bitmap = null;
var samples = new List<object>();
var snapshots = new List<Color32[]>();
int candidatesCount = 0;
int readableCandidates = 0;
int combined = 0;
long meshBytesBefore = 0;
long meshBytesAfter = 0;
var statsProbe = new List<object>();
var diagnosticMaterials = new Dictionary<Material, Material>();
try
{
    BeachTouchHitArea.SuspendEditorRefresh = true;
    QualitySettings.renderPipeline = mobile;
    typeof(UnityEditor.Unsupported).GetMethod("SetOverrideLightingSettings", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Invoke(null, new object[] { scene });
    var roots = scene.GetRootGameObjects();
    foreach (var canvas in roots.SelectMany(root => root.GetComponentsInChildren<Canvas>(true))) canvas.enabled = false;
    foreach (var item in roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true))) item.gameObject.layer = 30;
    var source = roots.SelectMany(root => root.GetComponentsInChildren<Camera>(true)).First(candidate => candidate.CompareTag("MainCamera"));
    source.enabled = false;
    var cameraObject = new GameObject("Temporary batching measurement camera", typeof(Camera));
    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraObject, scene);
    var camera = cameraObject.GetComponent<Camera>();
    camera.CopyFrom(source);
    camera.enabled = false;
    camera.scene = scene;
    camera.cullingMask = 1 << 30;
    camera.aspect = 16f / 9f;
    var data = cameraObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
    EditorUtility.CopySerialized(source.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(), data);
    data.cameraStack.Clear();
    data.volumeLayerMask = 1 << 30;
    target = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32);
    target.antiAliasing = 1;
    camera.targetTexture = target;
    bitmap = new Texture2D(960, 540, TextureFormat.RGB24, false);
    Action readback = () =>
    {
        RenderTexture.active = target;
        bitmap.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
        bitmap.Apply(false, false);
    };
    Func<object> stats = () => new { draws = UnityStats.drawCalls, batches = UnityStats.batches, setPass = UnityStats.setPassCalls, triangles = UnityStats.triangles, staticBatches = UnityStats.staticBatches, staticBatchedDraws = UnityStats.staticBatchedDrawCalls };
    var environment = roots.Where(root => root.GetComponentInChildren<PlayerController>(true) == null).ToArray();
    var renderers = environment.SelectMany(root => root.GetComponentsInChildren<MeshRenderer>(true)).Where(renderer => renderer.enabled && renderer.gameObject.activeInHierarchy).ToArray();
    var candidates = renderers.Where(renderer =>
    {
        var mesh = renderer.GetComponent<MeshFilter>();
        return mesh != null && mesh.sharedMesh != null && mesh.sharedMesh.vertexCount <= 256 && renderer.GetComponentsInParent<Animator>(true).Length == 0 && renderer.GetComponentsInParent<Animation>(true).Length == 0 && renderer.GetComponentsInParent<Rigidbody>(true).Length == 0 && !renderer.GetComponentsInParent<MonoBehaviour>(true).Any(behaviour => behaviour != null && behaviour.GetType().Name == "Rotator") && renderer.sharedMaterials.All(material => material != null && material.shader.name == "Universal Render Pipeline/Lit" && material.renderQueue < 3000);
    }).ToArray();
    candidatesCount = candidates.Length;
    readableCandidates = candidates.Count(renderer => renderer.GetComponent<MeshFilter>().sharedMesh.isReadable);
    meshBytesBefore = renderers.Select(renderer => renderer.GetComponent<MeshFilter>()).Where(filter => filter != null && filter.sharedMesh != null).Select(filter => filter.sharedMesh).Distinct().Sum(mesh => UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(mesh));
    var positions = new[] { new Vector3(0.7f, 16f, 40f), new Vector3(-2f, 15f, 5f), new Vector3(24f, 16.2f, -66f) };
    var aims = new[] { new Vector3(0.7f, 15f, -8f), new Vector3(-4f, 15f, -45f), new Vector3(24f, 15f, -100f) };
    for (int phase = 0; phase < 2; phase++)
    {
        if (phase == 1)
        {
            foreach (var renderer in candidates) GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, GameObjectUtility.GetStaticEditorFlags(renderer.gameObject) | StaticEditorFlags.BatchingStatic);
            StaticBatchingUtility.Combine(candidates.Select(renderer => renderer.gameObject).ToArray(), null);
            combined = candidates.Count(renderer => renderer.isPartOfStaticBatch);
            meshBytesAfter = renderers.Select(renderer => renderer.GetComponent<MeshFilter>()).Where(filter => filter != null && filter.sharedMesh != null).Select(filter => filter.sharedMesh).Distinct().Sum(mesh => UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(mesh));
        }

        for (int view = 0; view < positions.Length; view++)
        {
            camera.transform.position = positions[view];
            camera.transform.LookAt(aims[view]);
            for (int warm = 0; warm < 4; warm++)
            {
                camera.Render();
                readback();
            }

            var renderTimes = new List<double>();
            var readbackTimes = new List<double>();
            for (int sample = 0; sample < 7; sample++)
            {
                var timer = System.Diagnostics.Stopwatch.StartNew();
                camera.Render();
                timer.Stop();
                renderTimes.Add(timer.Elapsed.TotalMilliseconds);
                timer.Restart();
                readback();
                timer.Stop();
                readbackTimes.Add(timer.Elapsed.TotalMilliseconds);
            }

            renderTimes.Sort();
            readbackTimes.Sort();
            System.IO.File.WriteAllBytes(folder + "performance-" + (phase == 0 ? "before" : "after") + "-view" + view + ".png", bitmap.EncodeToPNG());
            // The URP Editor clock advances water/grass shaders between renders. Hide only those
            // unchanged renderers for the independent, deterministic static-surface pixel check.
            var animatedMaterials = roots.SelectMany(root => root.GetComponentsInChildren<Renderer>(true)).Where(renderer => renderer.enabled && renderer.sharedMaterials.Any(material => material != null && material.shader.name.StartsWith("Shader Graphs/"))).ToArray();
            var movingFoliage = roots.SelectMany(root => root.GetComponentsInChildren<Terrain>(true)).Where(terrain => terrain.drawTreesAndFoliage).ToArray();
            var materialAssignments = roots.SelectMany(root => root.GetComponentsInChildren<Renderer>(true)).Where(renderer => renderer.enabled).ToDictionary(renderer => renderer, renderer => renderer.sharedMaterials);
            foreach (var material in materialAssignments.Values.SelectMany(assignments => assignments).Where(material => material != null).Distinct())
            {
                if (diagnosticMaterials.ContainsKey(material)) continue;
                var flat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                flat.hideFlags = HideFlags.HideAndDontSave;
                if (material.HasProperty("_BaseColor")) flat.SetColor("_BaseColor", material.GetColor("_BaseColor"));
                if (material.HasProperty("_BaseMap"))
                {
                    flat.SetTexture("_BaseMap", material.GetTexture("_BaseMap"));
                    flat.SetTextureScale("_BaseMap", material.GetTextureScale("_BaseMap"));
                    flat.SetTextureOffset("_BaseMap", material.GetTextureOffset("_BaseMap"));
                }
                if (material.HasProperty("_Cull")) flat.SetFloat("_Cull", material.GetFloat("_Cull"));
                if (material.IsKeywordEnabled("_ALPHATEST_ON"))
                {
                    flat.EnableKeyword("_ALPHATEST_ON");
                    flat.SetFloat("_AlphaClip", 1f);
                    if (material.HasProperty("_Cutoff")) flat.SetFloat("_Cutoff", material.GetFloat("_Cutoff"));
                }
                diagnosticMaterials.Add(material, flat);
            }
            foreach (var pair in materialAssignments) pair.Key.sharedMaterials = pair.Value.Select(material => material != null ? diagnosticMaterials[material] : null).ToArray();
            foreach (var renderer in animatedMaterials) renderer.enabled = false;
            foreach (var terrain in movingFoliage) terrain.drawTreesAndFoliage = false;
            bool dithering = data.dithering;
            bool post = data.renderPostProcessing;
            var antialiasing = data.antialiasing;
            var clearFlags = camera.clearFlags;
            data.dithering = false;
            data.renderPostProcessing = false;
            data.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.None;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.Render();
            readback();
            var pixels = bitmap.GetPixels32();
            camera.Render();
            readback();
            var controlPixels = bitmap.GetPixels32();
            int controlChangedPixels = pixels.Where((pixel, index) => pixel.r != controlPixels[index].r || pixel.g != controlPixels[index].g || pixel.b != controlPixels[index].b).Count();
            if (phase == 0) snapshots.Add(pixels);
            long absoluteDifference = phase == 0 ? 0 : pixels.Select((pixel, index) => (long)Math.Abs(pixel.r - snapshots[view][index].r) + Math.Abs(pixel.g - snapshots[view][index].g) + Math.Abs(pixel.b - snapshots[view][index].b)).Sum();
            int differentPixels = phase == 0 ? 0 : pixels.Where((pixel, index) => pixel.r != snapshots[view][index].r || pixel.g != snapshots[view][index].g || pixel.b != snapshots[view][index].b).Count();
            samples.Add(new { phase = phase == 0 ? "before" : "after-static-batching", view = view, renderSubmissionMedianMs = renderTimes[3], readbackMedianMs = readbackTimes[3], statsAfterRender = stats(), changedStaticPixels = differentPixels, staticControlChangedPixels = controlChangedPixels, meanAbsoluteDifferencePerChannel = (double)absoluteDifference / (pixels.Length * 3) });
            System.IO.File.WriteAllBytes(folder + "performance-static-" + (phase == 0 ? "before" : "after") + "-view" + view + ".png", bitmap.EncodeToPNG());
            foreach (var renderer in animatedMaterials) renderer.enabled = true;
            foreach (var terrain in movingFoliage) terrain.drawTreesAndFoliage = true;
            foreach (var pair in materialAssignments) pair.Key.sharedMaterials = pair.Value;
            data.dithering = dithering;
            data.renderPostProcessing = post;
            data.antialiasing = antialiasing;
            camera.clearFlags = clearFlags;
        }
    }

    statsProbe.Add(new { phase = "populated", stats = stats() });
    camera.cullingMask = 0;
    camera.Render();
    readback();
    statsProbe.Add(new { phase = "empty-camera", stats = stats() });
}
finally
{
    RenderTexture.active = oldTarget;
    QualitySettings.renderPipeline = oldPipeline;
    typeof(UnityEditor.Unsupported).GetMethod("RestoreOverrideLightingSettings", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Invoke(null, null);
    UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
    if (target != null)
    {
        target.Release();
        UnityEngine.Object.DestroyImmediate(target);
    }
    if (bitmap != null) UnityEngine.Object.DestroyImmediate(bitmap);
    foreach (var material in diagnosticMaterials.Values) UnityEngine.Object.DestroyImmediate(material);
    UnityEngine.Object.DestroyImmediate(mobile);
    BeachTouchHitArea.SuspendEditorRefresh = oldSuspend;
}

if (UnityEngine.SceneManagement.SceneManager.GetActiveScene() != original || original.isDirty != dirty) throw new InvalidOperationException("Active scene or dirty state changed.");
var report = Newtonsoft.Json.JsonConvert.SerializeObject(new { note = "Desktop Intel Iris Xe / D3D11 synchronous Camera.Render plus separately timed GPU readback. Android Balanced pipeline cloned with BeachPerformance 60-FPS settings; these are not phone frame times. UnityStats empty-camera probe checks whether counters are synchronous or stale/cumulative.", candidates = candidatesCount, readableCandidates = readableCandidates, combinedRenderers = combined, uniqueReferencedMeshBytesBefore = meshBytesBefore, uniqueReferencedMeshBytesAfter = meshBytesAfter, samples = samples, statsProbe = statsProbe }, Newtonsoft.Json.Formatting.Indented);
System.IO.File.WriteAllText(folder + "performance-batching-ab.json", report);
return report;
