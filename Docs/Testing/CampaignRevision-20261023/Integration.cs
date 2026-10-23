if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("EditMode only");
var failures = new List<string>();
int checks = 0;
Action<bool, string> check = (valid, message) =>
{
    checks++;
    if (!valid) failures.Add(message);
};
var profile = new BeachProfile { unlockedChapter = 8, selectedCharacter = BeachCharacterCatalog.DefaultId, mouseSensitivity = 1.3f };
profile.PutCheckpoint(new BeachChapterCheckpoint { chapter = 4, wave = 3 });
string raw = BeachProfileRepository.Encode(profile);
BeachProfile loaded;
bool future;
check(BeachProfileRepository.Decode(raw, out loaded, out future), "Permanent profile roundtrip");
check(loaded.unlockedChapter == 8 && loaded.selectedCharacter == profile.selectedCharacter && loaded.mouseSensitivity == 1.3f, "Unlocks, character and settings retained");
check(loaded.checkpoints.Count == 0 && !raw.Contains("checkpoints"), "Live chapter checkpoint is never persisted");
check(new BeachRunModel().Phase == BeachRunPhase.Menu, "New session starts at menu");
var flowFields = typeof(BeachSceneFlow).GetFields(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
var flowValues = flowFields.Select(field => field.GetValue(null)).ToArray();
try
{
    typeof(BeachSceneFlow).GetField("pendingChapter", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).SetValue(null, 8);
    typeof(BeachSceneFlow).GetField("pendingResume", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).SetValue(null, true);
    typeof(BeachSceneFlow).GetMethod("Reset", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).Invoke(null, null);
    int chapter;
    bool resume;
    check(!BeachSceneFlow.Consume(out chapter, out resume) && chapter == 0 && !resume, "Process initialization discards previous launch/resume request");
    check(BeachSceneFlow.Chapter == 1 && BeachSceneFlow.Practice == null && !BeachSceneFlow.TacticalPrototype, "Process initialization clears transient mode");
}
finally
{
    for (int i = 0; i < flowFields.Length; i++) flowFields[i].SetValue(null, flowValues[i]);
}
var buildScenes = UnityEditor.EditorBuildSettings.scenes.Where(value => value.enabled).ToArray();
check(buildScenes.Length > 0 && buildScenes[0].path == "Assets/Scenes/BeachMainMenu.unity", "Player cold-start entry is main menu");
var manifest = new System.Xml.XmlDocument();
manifest.Load("Assets/Plugins/Android/AndroidManifest.xml");
var namespaces = new System.Xml.XmlNamespaceManager(manifest.NameTable);
namespaces.AddNamespace("android", "http://schemas.android.com/apk/res/android");
var activity = (System.Xml.XmlElement)manifest.SelectSingleNode("/manifest/application/activity[@android:name='com.unity3d.player.UnityPlayerActivity']", namespaces);
check(activity != null && activity.GetAttribute("stateNotNeeded", "http://schemas.android.com/apk/res/android") == "true", "Android can recreate without retained activity state");
check(activity.GetAttribute("alwaysRetainTaskState", "http://schemas.android.com/apk/res/android") == "false", "Android task retention not requested");
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
foreach (var scenePath in new[] { "Assets/Scenes/SampleScene.unity", "Assets/Scenes/KingdomBattle.unity" })
{
    var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(scenePath);
    bool opened = !scene.isLoaded;
    if (opened) scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scenePath, UnityEditor.SceneManagement.OpenSceneMode.Additive);
    try
    {
        var directors = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<EnemyDirector>(true)).ToArray();
        check(directors.Length == 1, "One director in " + scenePath);
        foreach (var director in directors)
        {
            var serialized = new UnityEditor.SerializedObject(director);
            var tactical = serialized.FindProperty("tacticalEnemyPrefabs");
            check(tactical.arraySize >= 3, "Tactical slots exist in " + scenePath);
            foreach (var kind in new[] { BeachEnemyKind.Shooter, BeachEnemyKind.Charge, BeachEnemyKind.Healer })
            {
                var prefab = tactical.GetArrayElementAtIndex((int)kind).objectReferenceValue as GameObject;
                check(prefab != null && prefab.GetComponent<BeachEnemyArchetype>().Kind == kind && prefab.GetComponent<Health>() != null, "Bound support prefab " + scenePath + " " + kind);
            }
            check(serialized.FindProperty("maxEnemiesAlive").intValue >= 4, "Boss plus three support slots fit " + scenePath);
            foreach (var field in new[] { "playerTransform", "townLayout" })
            {
                check(serialized.FindProperty(field).objectReferenceValue != null, "Director reference " + scenePath + " " + field);
            }
        }
    }
    finally
    {
        if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
        UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
    }
}
return new { checks, passed = checks - failures.Count, failures };
