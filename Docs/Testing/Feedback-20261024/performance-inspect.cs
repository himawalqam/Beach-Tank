// Method body for Unity MCP execute_code. Read-only authored-scene inventory; no Play Mode.
if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Idle Edit Mode required.");
var output = "Docs/Testing/Feedback-20261024/";
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
bool originalDirty = original.isDirty;
bool suspended = BeachTouchHitArea.SuspendEditorRefresh;
var open = typeof(UnityEditor.SceneManagement.EditorSceneManager).GetMethods(BindingFlags.Static | BindingFlags.NonPublic).Single(method => method.Name == "OpenPreviewScene" && method.GetParameters().Length == 1);
Func<Renderer, Mesh> meshFor = renderer => renderer is SkinnedMeshRenderer ? ((SkinnedMeshRenderer)renderer).sharedMesh : renderer.GetComponent<MeshFilter>() != null ? renderer.GetComponent<MeshFilter>().sharedMesh : null;
Func<Mesh, long> triangles = mesh =>
{
    long count = 0;
    if (mesh != null)
    {
        for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
        {
            if (mesh.GetTopology(submesh) == MeshTopology.Triangles) count += mesh.GetIndexCount(submesh) / 3;
        }
    }
    return count;
};
Func<Transform, string> objectPath = target =>
{
    var path = target.name;
    while (target.parent != null)
    {
        target = target.parent;
        path = target.name + "/" + path;
    }
    return path;
};
var reports = new List<object>();
try
{
    BeachTouchHitArea.SuspendEditorRefresh = true;
    foreach (string path in new[] { "Assets/Scenes/SampleScene.unity", "Assets/Scenes/KingdomBattle.unity" })
    {
        var scene = (UnityEngine.SceneManagement.Scene)open.Invoke(null, new object[] { System.IO.Path.GetFullPath(path) });
        try
        {
            var roots = scene.GetRootGameObjects();
            var transforms = roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
            var all = roots.SelectMany(root => root.GetComponentsInChildren<Renderer>(true)).ToArray();
            var active = all.Where(renderer => renderer.enabled && renderer.gameObject.activeInHierarchy).ToArray();
            var materials = active.SelectMany(renderer => renderer.sharedMaterials).Where(material => material != null).Distinct().ToArray();
            var meshes = active.Select(meshFor).Where(mesh => mesh != null).Distinct().ToArray();
            var batches = active.Where(renderer => meshFor(renderer) != null).GroupBy(renderer => meshFor(renderer).GetInstanceID() + ":" + string.Join(",", renderer.sharedMaterials.Select(material => material != null ? material.GetInstanceID().ToString() : "null")) + ":" + renderer.gameObject.layer + ":" + renderer.shadowCastingMode + ":" + renderer.receiveShadows + ":" + renderer.lightmapIndex).OrderByDescending(group => group.Count()).ToArray();
            var cameras = roots.SelectMany(root => root.GetComponentsInChildren<Camera>(true)).ToArray();
            var colliders = roots.SelectMany(root => root.GetComponentsInChildren<Collider>(true)).Where(collider => collider.enabled && collider.gameObject.activeInHierarchy).ToArray();
            var behaviours = roots.SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true)).Where(behaviour => behaviour != null && behaviour.enabled && behaviour.gameObject.activeInHierarchy).ToArray();
            var views = new List<object>();
            var main = cameras.First(camera => camera.CompareTag("MainCamera"));
            var town = roots.SelectMany(root => root.GetComponentsInChildren<BeachTownLayout>(true)).FirstOrDefault();
            var positions = new List<Vector3> { main.transform.position };
            if (town != null) positions.AddRange(town.Regions.Select(region => region.center + new Vector3(0f, 2.7f, 6f)));
            for (int view = 0; view < positions.Count; view++)
            {
                var rotation = view == 0 ? main.transform.rotation : Quaternion.LookRotation(new Vector3(0f, -0.12f, -1f));
                var projection = main.projectionMatrix;
                var viewMatrix = Matrix4x4.TRS(positions[view], rotation, new Vector3(1f, 1f, -1f)).inverse;
                var planes = GeometryUtility.CalculateFrustumPlanes(projection * viewMatrix);
                var visible = active.Where(renderer => GeometryUtility.TestPlanesAABB(planes, renderer.bounds)).ToArray();
                views.Add(new { name = view == 0 ? "authored-camera" : "region-" + view, position = positions[view].ToString("F3"), renderersInFrustum = visible.Length, sourceTrianglesIncludingAllLODs = visible.Sum(renderer => triangles(meshFor(renderer))), shadowCasters = visible.Count(renderer => renderer.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off), materials = visible.SelectMany(renderer => renderer.sharedMaterials).Where(material => material != null).Distinct().Count() });
            }

            reports.Add(new
            {
                scene = path,
                totalObjects = transforms.Length,
                activeObjects = transforms.Count(item => item.gameObject.activeInHierarchy),
                allRenderers = all.Length,
                activeRenderers = active.Length,
                meshRenderers = active.Count(renderer => renderer is MeshRenderer),
                skinnedRenderers = active.Count(renderer => renderer is SkinnedMeshRenderer),
                totalSourceTrianglesIncludingAllLODs = active.Sum(renderer => triangles(meshFor(renderer))),
                uniqueMeshes = meshes.Length,
                uniqueMeshMemoryBytes = meshes.Sum(mesh => UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(mesh)),
                uniqueMaterials = materials.Length,
                materialInstancingEnabled = materials.Count(material => material.enableInstancing),
                renderersWithPropertyBlocks = active.Count(renderer => renderer.HasPropertyBlock()),
                staticBatchingFlag = active.Count(renderer => (GameObjectUtility.GetStaticEditorFlags(renderer.gameObject) & StaticEditorFlags.BatchingStatic) != 0),
                alreadyCombinedStatic = active.Count(renderer => renderer.isPartOfStaticBatch),
                staticOccluders = active.Count(renderer => (GameObjectUtility.GetStaticEditorFlags(renderer.gameObject) & StaticEditorFlags.OccluderStatic) != 0),
                staticOccludees = active.Count(renderer => (GameObjectUtility.GetStaticEditorFlags(renderer.gameObject) & StaticEditorFlags.OccludeeStatic) != 0),
                shadowCasters = active.Count(renderer => renderer.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off),
                shadowReceivers = active.Count(renderer => renderer.receiveShadows),
                lodGroups = roots.Sum(root => root.GetComponentsInChildren<LODGroup>(true).Length),
                compatibleRepeatedGroups = batches.Count(group => group.Count() > 1),
                compatibleRepeatedRenderers = batches.Where(group => group.Count() > 1).Sum(group => group.Count()),
                largestRepeatedGroups = batches.Take(15).Select(group => new { count = group.Count(), mesh = meshFor(group.First()).name, materials = group.First().sharedMaterials.Select(material => material != null ? material.name : "null").ToArray(), trianglesPerInstance = triangles(meshFor(group.First())), example = objectPath(group.First().transform) }).ToArray(),
                largestMeshes = active.OrderByDescending(renderer => triangles(meshFor(renderer))).Take(15).Select(renderer => new { path = objectPath(renderer.transform), mesh = meshFor(renderer).name, triangles = triangles(meshFor(renderer)), bounds = renderer.bounds.ToString(), shader = renderer.sharedMaterial != null ? renderer.sharedMaterial.shader.name : "null" }).ToArray(),
                shaders = materials.GroupBy(material => material.shader != null ? material.shader.name : "null").Select(group => new { shader = group.Key, materials = group.Count(), renderers = active.Count(renderer => renderer.sharedMaterials.Any(material => group.Contains(material))) }).ToArray(),
                rootRendererCounts = roots.Select(root => new { name = root.name, renderers = active.Count(renderer => renderer.transform.IsChildOf(root.transform)) }).Where(item => item.renderers > 0).ToArray(),
                lights = roots.SelectMany(root => root.GetComponentsInChildren<Light>(true)).Select(light => new { name = objectPath(light.transform), type = light.type.ToString(), enabled = light.enabled && light.gameObject.activeInHierarchy, shadows = light.shadows.ToString(), bake = light.lightmapBakeType.ToString(), range = light.range, intensity = light.intensity }).ToArray(),
                reflectionProbes = roots.SelectMany(root => root.GetComponentsInChildren<ReflectionProbe>(true)).Select(probe => new { name = objectPath(probe.transform), mode = probe.mode.ToString(), refresh = probe.refreshMode.ToString(), resolution = probe.resolution, enabled = probe.enabled }).ToArray(),
                cameras = cameras.Select(camera => new { name = objectPath(camera.transform), enabled = camera.enabled, fov = camera.fieldOfView, far = camera.farClipPlane, hdr = camera.allowHDR, occlusion = camera.useOcclusionCulling, post = camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>() != null && camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing }).ToArray(),
                volumes = roots.SelectMany(root => root.GetComponentsInChildren<UnityEngine.Rendering.Volume>(true)).Select(volume => new { name = objectPath(volume.transform), enabled = volume.enabled && volume.gameObject.activeInHierarchy, global = volume.isGlobal, weight = volume.weight, profile = volume.sharedProfile != null ? AssetDatabase.GetAssetPath(volume.sharedProfile) : "null", effects = volume.sharedProfile != null ? volume.sharedProfile.components.Where(component => component.active).Select(component => component.GetType().Name).ToArray() : new string[0] }).ToArray(),
                terrains = roots.SelectMany(root => root.GetComponentsInChildren<Terrain>(true)).Select(terrain => new { name = objectPath(terrain.transform), enabled = terrain.enabled, resolution = terrain.terrainData.heightmapResolution, size = terrain.terrainData.size.ToString(), pixelError = terrain.heightmapPixelError, drawInstanced = terrain.drawInstanced, basemapDistance = terrain.basemapDistance, treeInstances = terrain.terrainData.treeInstanceCount, detailResolution = terrain.terrainData.detailResolution, detailDistance = terrain.detailObjectDistance, detailDensity = terrain.detailObjectDensity, shadows = terrain.shadowCastingMode.ToString() }).ToArray(),
                colliders = colliders.Length,
                meshColliders = colliders.Count(collider => collider is MeshCollider),
                meshColliderSourceTriangles = colliders.OfType<MeshCollider>().Sum(collider => triangles(collider.sharedMesh)),
                rigidbodies = roots.Sum(root => root.GetComponentsInChildren<Rigidbody>(true).Length),
                enabledScripts = behaviours.GroupBy(behaviour => behaviour.GetType().FullName).OrderByDescending(group => group.Count()).Select(group => new { type = group.Key, count = group.Count() }).ToArray(),
                views = views.ToArray()
            });
        }
        finally
        {
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}
finally
{
    BeachTouchHitArea.SuspendEditorRefresh = suspended;
}

if (UnityEngine.SceneManagement.SceneManager.GetActiveScene() != original || original.isDirty != originalDirty) throw new InvalidOperationException("Active scene or dirty state changed.");
var report = Newtonsoft.Json.JsonConvert.SerializeObject(new { measuredAtUtc = DateTime.UtcNow, unity = Application.unityVersion, currentQuality = QualitySettings.names[QualitySettings.GetQualityLevel()], currentPipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null ? UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.name : "null", note = "Authored source inventory. Frustum counts include all authored LOD renderers and ignore occlusion. No mobile FPS or runtime CPU/GPU timings are claimed.", scenes = reports }, Newtonsoft.Json.Formatting.Indented);
System.IO.File.WriteAllText(output + "performance-static-before.json", report);
return report;
