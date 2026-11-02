if (EditorApplication.isPlaying) throw new Exception("EditMode required");
var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var layout = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachTownLayout>(true)).Single();
var failures = new System.Collections.Generic.List<string>();
var report = new System.Collections.Generic.List<object>();
foreach (var key in new[] { new[] { 13, 2 }, new[] { 16, 3 }, new[] { 19, 2 }, new[] { 21, 1 } })
{
    var route = new System.Collections.Generic.List<Vector3>();
    var region = layout.Route(key[0], key[1]);
    bool found = BeachCombatScenario.TryBuildConvoyRoute(region.convoyPoints ?? region.objectivePoints, route, out float distance);
    if (!found) failures.Add(key[0] + " no convoy route");
    string blocked = "";
    for (int i = 1; i < route.Count && blocked.Length == 0; i++)
    {
        float length = Vector3.Distance(route[i - 1], route[i]);
        int steps = Mathf.CeilToInt(length);
        Quaternion rotation = Quaternion.LookRotation(route[i] - route[i - 1]);
        for (int step = 0; step <= steps; step++)
        {
            Vector3 position = Vector3.Lerp(route[i - 1], route[i], step / (float)steps);
            var hit = Physics.OverlapBox(position + Vector3.up, new Vector3(2.1f, 0.75f, 1.9f), rotation,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).FirstOrDefault(c => c.gameObject.activeInHierarchy);
            if (hit == null) continue;
            blocked = hit.name + " at " + position;
            failures.Add(key[0] + " convoy body overlaps " + blocked);
            break;
        }
    }
    report.Add(new { chapter = key[0], wave = key[1], found, distance, blocked });
}
var result = new { failures, routes = report };
System.IO.File.WriteAllText("Docs/Testing/KingdomExpansion-20261102/convoy-clearance-results.json", Newtonsoft.Json.JsonConvert.SerializeObject(result, Newtonsoft.Json.Formatting.Indented));
return result;
