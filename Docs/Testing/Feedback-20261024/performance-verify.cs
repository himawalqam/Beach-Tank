// C# method body for Unity MCP execute_code / Unity CLI eval. No real scene activation or saving.
if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Idle Edit Mode required.");
var setup = System.Type.GetType("BeachKingdomBatchingSetup, Assembly-CSharp-Editor");
if (setup == null) throw new InvalidOperationException("Import and compile BeachKingdomBatchingSetup first.");
string savedRule = (string)setup.GetMethod("Validate").Invoke(null, null);
var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
bool dirty = active.isDirty;
bool suspended = BeachTouchHitArea.SuspendEditorRefresh;
var open = typeof(UnityEditor.SceneManagement.EditorSceneManager).GetMethods(BindingFlags.Static | BindingFlags.NonPublic).Single(method => method.Name == "OpenPreviewScene" && method.GetParameters().Length == 1);
var scene = default(UnityEngine.SceneManagement.Scene);
var generatedMeshes = new HashSet<Mesh>();
string report;
try
{
    BeachTouchHitArea.SuspendEditorRefresh = true;
    scene = (UnityEngine.SceneManagement.Scene)open.Invoke(null, new object[] { System.IO.Path.GetFullPath("Assets/Scenes/KingdomBattle.unity") });
    var roots = scene.GetRootGameObjects();
    var candidates = (MeshRenderer[])setup.GetMethod("Candidates").Invoke(null, new object[] { scene });
    var filters = roots.SelectMany(root => root.GetComponentsInChildren<MeshFilter>(true)).Where(filter => filter.sharedMesh != null).ToArray();
    var colliders = roots.SelectMany(root => root.GetComponentsInChildren<MeshCollider>(true)).ToArray();
    var skins = roots.SelectMany(root => root.GetComponentsInChildren<SkinnedMeshRenderer>(true)).Where(skin => skin.sharedMesh != null).ToArray();
    var sources = new HashSet<Mesh>(filters.Select(filter => filter.sharedMesh).Concat(colliders.Select(collider => collider.sharedMesh)).Concat(skins.Select(skin => skin.sharedMesh)).Where(mesh => mesh != null));
    var sourceFilters = filters.Select(filter => filter.sharedMesh).Distinct().ToArray();
    var colliderState = colliders.ToDictionary(collider => collider, collider => EditorJsonUtility.ToJson(collider));
    var transforms = roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToDictionary(item => item, item => EditorJsonUtility.ToJson(item));
    var scripts = roots.SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true)).Where(script => script != null).ToDictionary(script => script, script => EditorJsonUtility.ToJson(script));
    var materials = candidates.ToDictionary(renderer => renderer, renderer => renderer.sharedMaterials);
    long beforeFilterBytes = sourceFilters.Sum(mesh => UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(mesh));
    long sourceUnionBytes = sources.Sum(mesh => UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(mesh));
    int sourceVertexCopies = candidates.Sum(renderer => renderer.GetComponent<MeshFilter>().sharedMesh.vertexCount);
    int sourceMaterialSlots = candidates.Sum(renderer => renderer.sharedMaterials.Length);

    StaticBatchingUtility.Combine(candidates.Select(renderer => renderer.gameObject).ToArray(), null);

    var afterFilters = filters.Select(filter => filter.sharedMesh).Distinct().ToArray();
    generatedMeshes.UnionWith(afterFilters.Where(mesh => !sources.Contains(mesh)));
    long generatedBytes = generatedMeshes.Sum(mesh => UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(mesh));
    long afterFilterBytes = afterFilters.Sum(mesh => UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(mesh));
    var retained = new HashSet<Mesh>(sources);
    retained.UnionWith(afterFilters);
    long retainedBytes = retained.Sum(mesh => UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(mesh));
    int combined = candidates.Count(renderer => renderer.isPartOfStaticBatch);
    if (combined != candidates.Length || generatedMeshes.Count == 0) throw new InvalidOperationException("Some selected static renderers did not combine.");
    if (generatedBytes > 12L * 1024 * 1024) throw new InvalidOperationException("Small-prop combined mesh budget exceeded 12 MiB; inspect before extending the rule.");
    if (colliderState.Any(pair => EditorJsonUtility.ToJson(pair.Key) != pair.Value) || transforms.Any(pair => EditorJsonUtility.ToJson(pair.Key) != pair.Value) || scripts.Any(pair => EditorJsonUtility.ToJson(pair.Key) != pair.Value) || materials.Any(pair => !pair.Value.SequenceEqual(pair.Key.sharedMaterials)))
        throw new InvalidOperationException("Combining changed collision, transforms, navigation/gameplay scripts or material assignments.");

    var batchingArgs = new object[] { BuildTarget.Android, 0, 0 };
    typeof(PlayerSettings).GetMethod("GetBatchingForPlatform", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Invoke(null, batchingArgs);
    report = Newtonsoft.Json.JsonConvert.SerializeObject(new
    {
        savedRule = savedRule,
        candidates = candidates.Length,
        combinedRenderers = combined,
        generatedCombinedMeshes = generatedMeshes.Count,
        generatedCombinedMeshBytes = generatedBytes,
        sourceMeshFilterDistinctBytes = beforeFilterBytes,
        afterMeshFilterDistinctBytes = afterFilterBytes,
        meshFilterReferenceDifferenceBytes = afterFilterBytes - beforeFilterBytes,
        retainedSourceMeshUnionCount = sources.Count,
        retainedSourceMeshUnionBytes = sourceUnionBytes,
        retainedSourcePlusCombinedMeshUnionBytes = retainedBytes,
        conservativeExtraRetainedMeshBytes = retainedBytes - sourceUnionBytes,
        meshColliderCount = colliders.Length,
        skinnedMeshCount = skins.Length,
        selectedSourceVertexCopies = sourceVertexCopies,
        selectedMaterialSlots = sourceMaterialSlots,
        generatedBuffers = generatedMeshes.Select(mesh => new { name = mesh.name, vertices = mesh.vertexCount, subMeshes = mesh.subMeshCount, bytes = UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(mesh) }).ToArray(),
        androidStaticBatching = (int)batchingArgs[1],
        androidDynamicBatching = (int)batchingArgs[2],
        unchangedTransforms = transforms.Count,
        unchangedColliders = colliderState.Count,
        unchangedScriptSerializations = scripts.Count,
        unchangedMaterialAssignments = materials.Count,
        memoryScope = "Profiler.GetRuntimeMemorySizeLong per distinct Mesh object in this Editor PreviewScene. Source union includes every MeshFilter, MeshCollider and SkinnedMeshRenderer source before combining, retained conservatively alongside all newly generated Mesh objects. This is neither process peak memory, mobile memory nor an APK size measurement; buffers/build stripping/driver copies differ. MeshFilter after-minus-before alone understates retained originals and is not the total increase.",
        batchScope = "Renderer.isPartOfStaticBatch plus distinct generated combined Mesh objects; the source renderer count and per-object culling stay intact. Neither number is a draw-call count or phone FPS result."
    }, Newtonsoft.Json.Formatting.Indented);
    System.IO.File.WriteAllText("Docs/Testing/Feedback-20261024/performance-verification.json", report);
}
finally
{
    if (scene.IsValid()) UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
    foreach (var mesh in generatedMeshes) if (mesh != null) UnityEngine.Object.DestroyImmediate(mesh);
    BeachTouchHitArea.SuspendEditorRefresh = suspended;
}
if (UnityEngine.SceneManagement.SceneManager.GetActiveScene() != active || active.isDirty != dirty) throw new InvalidOperationException("Active scene or dirty state changed.");
return report;
