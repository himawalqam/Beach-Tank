if (EditorApplication.isPlaying) throw new Exception("EditMode only");
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var failures = new System.Collections.Generic.List<string>();
var samples = new System.Collections.Generic.List<object>();
int checks = 0;
foreach (string scenePath in new[] { BeachEditorAssets.BattleScene, BeachEditorAssets.KingdomScene })
{
    var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(scenePath);
    bool opened = !scene.isLoaded;
    if (opened) scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scenePath, UnityEditor.SceneManagement.OpenSceneMode.Additive);
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
    var roots = scene.GetRootGameObjects();
    var source = roots.SelectMany(r => r.GetComponentsInChildren<BeachChapterMission>(true)).Single();
    var origin = roots.SelectMany(r => r.GetComponentsInChildren<PlayerController>(true)).Single();
    var layout = roots.SelectMany(r => r.GetComponentsInChildren<BeachTownLayout>(true)).FirstOrDefault();
    var host = new GameObject("Isolated facility clearance check");
    try
    {
        var avatar = new GameObject("Fixture player");
        avatar.transform.SetParent(host.transform, false);
        var refuge = avatar.AddComponent<PlayerWaterRefuge>();
        var hp = avatar.GetComponent<Health>();
        hp.SetEncounterMaxHealth(100f);
        refuge.BindEnvironment(roots.SelectMany(r => r.GetComponentsInChildren<WaterRefugeZone>(true)).FirstOrDefault(),
            roots.SelectMany(r => r.GetComponentsInChildren<ArenaBoundary>(true)).FirstOrDefault());
        var mission = host.AddComponent<BeachChapterMission>();
        EditorUtility.CopySerialized(source, mission);
        mission.Configure(null, avatar.transform, hp, refuge);
        int first = scenePath == BeachEditorAssets.BattleScene ? 1 : 13;
        int last = scenePath == BeachEditorAssets.BattleScene ? 12 : 25;
        for (int chapter = first; chapter <= last; chapter++)
        {
            for (int wave = 1; wave <= 3; wave++)
            {
                var stage = BeachStageCatalog.Get(chapter, wave);
                if (stage.Mission != BeachMissionType.Defend && stage.CombatObjective != BeachCombatObjectiveKind.DualRelayDefense
                    && stage.CombatObjective != BeachCombatObjectiveKind.BatterySiege && stage.Task != BeachTaskKind.Evacuation) continue;
                avatar.transform.position = layout != null && layout.TryGetChapterEntry(chapter, out Vector3 entry) ? entry : origin.transform.position;
                hp.ResetHealth();
                try
                {
                    mission.Begin(chapter, wave);
                    Physics.SyncTransforms();
                    var targets = new System.Collections.Generic.List<Health>();
                    if (mission.CombatScenario != null)
                    {
                        targets.AddRange(mission.CombatScenario.Targets.Where(h => h != null && h.GetComponent<BeachCombatTarget>() != null && h.GetComponent<BeachCombatTarget>().Friendly));
                    }
                    else if (mission.ProtectedFacility != null) targets.Add(mission.ProtectedFacility);
                    if (!string.IsNullOrEmpty(mission.FailureReason)) failures.Add(scene.name + " " + chapter + "/" + wave + ": " + mission.FailureReason);
                    foreach (var target in targets)
                    {
                        checks++;
                        Vector3 position = target.transform.position;
                        var blocked = Physics.OverlapBox(position + Vector3.up * 1.65f, new Vector3(3.2f, 1.35f, 3.2f), Quaternion.identity,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                            .Where(c => c.gameObject.scene == scene && !c.transform.IsChildOf(host.transform)
                                && !c.transform.IsChildOf(target.transform) && c.GetComponentInParent<Health>() == null
                                && !(c is TerrainCollider) && c.bounds.max.y > position.y + 0.35f).Select(c => c.name).Distinct().ToArray();
                        if (blocked.Length > 0) failures.Add(scene.name + " " + chapter + "/" + wave + " " + target.name + " too close to " + string.Join(",", blocked));
                        foreach (var other in targets)
                        {
                            if (other == target) continue;
                            if (Vector3.Distance(position, other.transform.position) < 7f) failures.Add(scene.name + " " + chapter + "/" + wave + " protected targets overlap or leave no approach lane");
                        }
                        samples.Add(new { scene = scene.name, chapter, wave, target = target.name, position = position.ToString("F2"), blockers = blocked });
                    }
                }
                catch (Exception error)
                {
                    failures.Add(scene.name + " " + chapter + "/" + wave + " " + error.GetBaseException());
                }
                finally
                {
                    mission.End();
                }
            }
        }
        avatar.transform.position = new Vector3(100000f, 100000f, 100000f);
        mission.Begin(first == 1 ? 7 : 14, first == 1 ? 1 : 3);
        mission.Tick(1f);
        checks++;
        if (string.IsNullOrEmpty(mission.FailureReason) || mission.EnemySpawningAllowed)
            failures.Add(scene.name + " unavailable deployment must stop safely with a clear reason");
        mission.End();
    }
    finally
    {
        UnityEngine.Object.DestroyImmediate(host);
        if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
        UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
    }
}
System.IO.File.WriteAllText("Docs/Testing/KingdomExpansion-20261102/facility-placement-results.json", Newtonsoft.Json.JsonConvert.SerializeObject(new { checks, failures, samples }, Newtonsoft.Json.Formatting.Indented));
return new { checks, failures };
