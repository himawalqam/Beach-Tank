if (EditorApplication.isPlaying) throw new Exception("EditMode required");
var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var roots = scene.GetRootGameObjects();
var mission = roots.SelectMany(r => r.GetComponentsInChildren<BeachChapterMission>(true)).Single();
var water = roots.SelectMany(r => r.GetComponentsInChildren<WaterRefugeZone>(true)).Single();
var routes = (new SerializedObject(mission).FindProperty("escortRoutes").objectReferenceValue as BeachEscortRoutes).Entries;
var failures = new System.Collections.Generic.List<string>();
var report = new System.Collections.Generic.List<object>();
int checks = 0;
Action<bool, string> check = (ok, message) => { checks++; if (!ok) failures.Add(message); };
foreach (var key in new[] { new[] { 19, 1 }, new[] { 21, 3 }, new[] { 22, 2 } })
{
    var route = routes.Single(r => r.chapter == key[0] && r.wave == key[1]);
    check(route.waterPoints.Length == route.shorePoints.Length, key[0] + " matching water/shore waypoints");
    check(route.checkpointIndices.Length == 3 && route.checkpointIndices.Distinct().Count() == 3, key[0] + " three distinct crew stops");
    var path = new UnityEngine.AI.NavMeshPath();
    for (int i = 0; i < route.waterPoints.Length; i++)
    {
        check(Vector3.Distance(route.waterPoints[i], route.shorePoints[i]) <= 18f, key[0] + " reachable following distance at " + i);
        check(water.IsDryGround(route.shorePoints[i], 1f), key[0] + " dry landing " + i);
        if (i == 0) continue;
        check(UnityEngine.AI.NavMesh.CalculatePath(route.shorePoints[i - 1], route.shorePoints[i], UnityEngine.AI.NavMesh.AllAreas, path)
            && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete, key[0] + " connected shore path " + i);
    }
    report.Add(new { chapter = key[0], wave = key[1], route.length, points = route.waterPoints.Length });
}
var result = new { checks, failures, routes = report };
System.IO.File.WriteAllText("Docs/Testing/KingdomExpansion-20261102/escort-results.json", Newtonsoft.Json.JsonConvert.SerializeObject(result, Newtonsoft.Json.Formatting.Indented));
return result;
