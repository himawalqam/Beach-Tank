if (EditorApplication.isPlaying) throw new Exception("EditMode required");
var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var roots = scene.GetRootGameObjects();
var layout = roots.SelectMany(r => r.GetComponentsInChildren<BeachTownLayout>(true)).Single();
var arena = roots.SelectMany(r => r.GetComponentsInChildren<ArenaBoundary>(true)).Single();
var water = roots.SelectMany(r => r.GetComponentsInChildren<WaterRefugeZone>(true)).Single();
var failures = new System.Collections.Generic.List<string>();
int checks = 0;
Action<bool, string> check = (ok, message) => { checks++; if (!ok) failures.Add(message); };
var path = new UnityEngine.AI.NavMeshPath();
var regionReport = new System.Collections.Generic.List<object>();
for (int chapter = 13; chapter <= 25; chapter++)
{
    check(layout.TryGetChapterEntry(chapter, out Vector3 entry), chapter + " has a fresh-run entry");
    for (int wave = 1; wave <= 3; wave++)
    {
        var region = layout.Route(chapter, wave);
        check(arena.Contains(region.center, 3f), chapter + "/" + wave + " center within boundary");
        check(UnityEngine.AI.NavMesh.CalculatePath(entry, region.center, UnityEngine.AI.NavMesh.AllAreas, path)
            && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete, chapter + "/" + wave + " entry-to-center complete path");
        foreach (var point in region.objectivePoints)
        {
            check(water.IsDryGround(point, 1f), chapter + "/" + wave + " dry task point " + point);
            check(UnityEngine.AI.NavMesh.CalculatePath(region.center, point, UnityEngine.AI.NavMesh.AllAreas, path)
                && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete, chapter + "/" + wave + " connected task point " + point);
        }
    }
}
foreach (var region in layout.Regions)
{
    regionReport.Add(new { title = region.title, center = new[] { region.center.x, region.center.y, region.center.z }, points = region.objectivePoints.Length });
}
var report = new { checks, failures, regions = regionReport, navVertices = UnityEngine.AI.NavMesh.CalculateTriangulation().vertices.Length };
System.IO.File.WriteAllText("Docs/Testing/KingdomExpansion-20261102/navigation-results.json", Newtonsoft.Json.JsonConvert.SerializeObject(report, Newtonsoft.Json.Formatting.Indented));
return report;
