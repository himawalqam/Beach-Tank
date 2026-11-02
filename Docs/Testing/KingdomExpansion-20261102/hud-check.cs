if (EditorApplication.isPlaying) throw new Exception("EditMode required");
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var kingdomScene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(BeachEditorAssets.KingdomScene);
var kingdomLayout = kingdomScene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachTownLayout>(true)).Single();
var convoyPoints = kingdomLayout.Stage(8).convoyPoints;
var fixtureType = typeof(BeachValidationUI).GetNestedType("Fixture", System.Reflection.BindingFlags.NonPublic);
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
Action<object, string, object> set = (owner, name, value) => owner.GetType().GetField(name, flags).SetValue(owner, value);
Func<object, string, object> field = (owner, name) => owner.GetType().GetField(name, flags).GetValue(owner);
var source = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(BeachEditorAssets.BattleScene);
bool opened = !source.isLoaded;
System.IO.File.WriteAllText(".utmp/kingdom-expansion-review/hud-progress.txt", "Loading source scene");
if (opened) source = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(BeachEditorAssets.BattleScene, UnityEditor.SceneManagement.OpenSceneMode.Additive);
System.IO.File.WriteAllText(".utmp/kingdom-expansion-review/hud-progress.txt", "Source loaded, creating fixture");
var failures = new System.Collections.Generic.List<string>();
var samples = new System.Collections.Generic.List<object>();
try
{
    using (var storage = new BeachValidationStorageScope())
    using (var fixture = (IDisposable)Activator.CreateInstance(fixtureType, new object[] { false }))
    {
        var root = (GameObject)field(fixture, "Root");
        System.IO.File.WriteAllText(".utmp/kingdom-expansion-review/hud-progress.txt", "Fixture created");
        var view = root.GetComponent<BeachRunUI>();
        var actors = new GameObject("Isolated new mission HUD checks");
        var mission = actors.AddComponent<BeachChapterMission>();
        var controller = actors.AddComponent<BeachRunController>();
        controller.enabled = false;
        var avatar = new GameObject("Read-only HUD player");
        avatar.transform.SetParent(actors.transform, false);
        var hp = avatar.AddComponent<Health>();
        hp.SetEncounterMaxHealth(100f);
        mission.Configure(null, avatar.transform, hp, null);
        set(controller, "chapterMission", mission);
        set(controller, "progress", new BeachProgress());
        set(controller, "profile", new BeachProfile());
        set(view, "controller", controller);
        typeof(BeachRunUI).GetMethod("ConfigureMissionText", flags).Invoke(view, null);
        var bank = new BeachProgress();
        foreach (var size in new[] { new Vector2Int(960, 540), new Vector2Int(1600, 900), new Vector2Int(1440, 1080) })
        {
            fixtureType.GetMethod("Resize").Invoke(fixture, new object[] { size.x, size.y, new Rect(24f, 12f, size.x - 48f, size.y - 24f) });
            foreach (var kind in new[] { BeachCombatObjectiveKind.DualRelayDefense, BeachCombatObjectiveKind.ConvoyIntercept, BeachCombatObjectiveKind.BatterySiege })
            {
                System.IO.File.WriteAllText(".utmp/kingdom-expansion-review/hud-progress.txt", size + " " + kind);
                int chapter = kind == BeachCombatObjectiveKind.DualRelayDefense ? 17 : kind == BeachCombatObjectiveKind.ConvoyIntercept ? 19 : 14;
                int wave = kind == BeachCombatObjectiveKind.ConvoyIntercept ? 2 : 3;
                var run = new BeachRunModel();
                run.Begin(chapter);
                for (int i = 1; i < wave; i++) { run.ClearWave(); run.SkipUpgrade(); }
                set(mission, "chapter", BeachChapterCatalog.Get(chapter));
                set(mission, "stage", BeachStageCatalog.Get(chapter, wave));
                set(mission, "missionType", BeachMissionType.Defend);
                set(mission, "stageWave", wave);
                set(mission, "combatObjectiveArmed", true);
                Func<int, Vector3> point = i => convoyPoints[i % convoyPoints.Length];
                Func<string, Vector3, Quaternion, GameObject> factory = (key, position, rotation) =>
                {
                    var prefab = Resources.Load<GameObject>("BeachOverhaul/" + key)
                        ?? Resources.Load<GameObject>("BeachCampaign/Models/" + key);
                    return prefab != null ? UnityEngine.Object.Instantiate(prefab, position, rotation) : null;
                };
                using (var scenario = new BeachCombatScenario(kind, actors.transform, hp, null, point, factory, null, null, 75f, kind == BeachCombatObjectiveKind.BatterySiege))
                {
                    set(mission, "combatScenario", scenario);
                    foreach (var renderer in actors.GetComponentsInChildren<Renderer>()) renderer.enabled = false;
                    for (int state = 0; state < 2; state++)
                    {
                        if (state > 0) scenario.Tick(8f);
                        view.Show(run, bank, new BeachBuild[3]);
                        view.UpdateEncounter(run, scenario.Prompt.Action, scenario.ObjectivePosition, true, 3, 0, false, null, avatar.transform, Quaternion.identity);
                        fixtureType.GetMethod("Layout").Invoke(fixture, null);
                        var label = (TMPro.TextMeshProUGUI)field(view, "encounterLabel");
                        label.ForceMeshUpdate();
                        var rect = label.rectTransform.rect;
                        bool outside = label.textInfo.characterInfo.Take(label.textInfo.characterCount).Any(c => c.isVisible
                            && (c.bottomLeft.x < rect.xMin - 1f || c.topRight.x > rect.xMax + 1f || c.bottomLeft.y < rect.yMin - 1f || c.topRight.y > rect.yMax + 1f));
                        if (label.isTextOverflowing || outside) failures.Add(size + " " + kind + "/" + state + " overflowing: " + label.text);
                        samples.Add(new { size = size.ToString(), kind = kind.ToString(), state, label.fontSize, overflowing = label.isTextOverflowing || outside, text = label.text });
                        if (kind == BeachCombatObjectiveKind.BatterySiege && state == 0)
                        {
                            var camera = (Camera)field(fixture, "Camera");
                            var texture = (RenderTexture)fixtureType.GetProperty("Texture").GetValue(fixture);
                            var previous = RenderTexture.active;
                            var pixels = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
                            try
                            {
                                camera.Render();
                                RenderTexture.active = texture;
                                pixels.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
                                pixels.Apply();
                                System.IO.File.WriteAllBytes("Docs/Testing/KingdomExpansion-20261102/Battery-HUD-" + size.x + "x" + size.y + ".png", pixels.EncodeToPNG());
                            }
                            finally
                            {
                                RenderTexture.active = previous;
                                UnityEngine.Object.DestroyImmediate(pixels);
                            }
                        }
                    }
                    set(mission, "combatScenario", null);
                }
            }
        }
        UnityEngine.Object.DestroyImmediate(actors);
    }
}
catch (Exception error)
{
    System.IO.File.WriteAllText(".utmp/kingdom-expansion-review/hud-exception.txt", error.ToString());
    failures.Add(error.ToString());
}
finally
{
    if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(source, true);
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
}
var result = new { checks = samples.Count, failures, samples };
System.IO.File.WriteAllText("Docs/Testing/KingdomExpansion-20261102/hud-results.json", Newtonsoft.Json.JsonConvert.SerializeObject(result, Newtonsoft.Json.Formatting.Indented));
return new { checks = samples.Count, failures };
