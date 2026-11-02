if (EditorApplication.isPlaying) throw new Exception("EditMode only");
var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(BeachEditorAssets.KingdomScene);
var roots = scene.GetRootGameObjects();
var layout = roots.SelectMany(r => r.GetComponentsInChildren<BeachTownLayout>(true)).Single();
var failures = new System.Collections.Generic.List<string>();
var rows = new System.Collections.Generic.List<object>();
int checks = 0;
foreach (var region in layout.Regions)
{
    checks++;
    if (!region.hasPlayerEntry || !BeachMissionPlacement.IsClear(region.playerEntry, scene, 1.5f)) failures.Add(region.title + " blocked/missing player entry");
    checks++;
    if (region.facilityPoints == null || region.facilityPoints.Length != 3) failures.Add(region.title + " missing device clearings");
    foreach (var point in region.facilityPoints)
    {
        checks++;
        if (!BeachMissionPlacement.IsClear(point, scene)) failures.Add(region.title + " blocked device " + point);
    }
    foreach (var gate in region.gates)
    {
        checks++;
        if (gate == null || !BeachMissionPlacement.IsClear(gate.transform.position, scene, 2f)) failures.Add(region.title + " blocked enemy entry");
    }
    rows.Add(new { region.title, entry = region.playerEntry.ToString("F2"), devices = region.facilityPoints.Select(p => p.ToString("F2")).ToArray(), gates = region.gates.Select(g => g.transform.position.ToString("F2")).ToArray() });
}
for (int chapter = 13; chapter <= 25; chapter++)
{
    checks++;
    if (!layout.TryGetChapterEntry(chapter, out Vector3 entry) || Vector3.Distance(entry, layout.Route(chapter, 1).playerEntry) > 0.01f)
        failures.Add("Chapter " + chapter + " is not using its region entry");
}
var result = new { checks, failures, regions = rows };
System.IO.File.WriteAllText("Docs/Testing/KingdomExpansion-20261102/region-entry-results.json", Newtonsoft.Json.JsonConvert.SerializeObject(result, Newtonsoft.Json.Formatting.Indented));
return new { checks, failures, regions = rows };
