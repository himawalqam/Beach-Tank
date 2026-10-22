if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Edit Mode only");
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var report = new List<string>();
try
{
    foreach (var path in new[] { "Assets/Scenes/BeachMainMenu.unity", "Assets/Scenes/SampleScene.unity", "Assets/Scenes/KingdomBattle.unity" })
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
        bool opened = !scene.isLoaded;
        if (opened) scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive);
        try
        {
            int components = 0;
            int references = 0;
            foreach (var transform in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)))
            {
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject) != 0)
                {
                    throw new Exception(path + " missing script on " + transform.name);
                }
                foreach (var component in transform.GetComponents<Component>())
                {
                    if (component == null) throw new Exception("Missing component");
                    components++;
                    var property = new SerializedObject(component).GetIterator();
                    while (property.NextVisible(true))
                    {
                        if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                        references++;
                        if (property.objectReferenceValue == null && property.objectReferenceInstanceIDValue != 0)
                        {
                            throw new Exception(path + " broken reference " + transform.name + "/" + property.propertyPath);
                        }
                    }
                }
            }
            var campaign = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachCampaignPresentation>(true)).Single();
            var serialized = new SerializedObject(campaign);
            string[] required = path.Contains("BeachMainMenu")
                ? new[] { "goalTitle", "actHint", "dialog", "dialogTitle", "dialogDetail", "acceptButton", "backButton" }
                : new[] { "memoryLabel", "stageToast", "memoryBackdrop", "stageBackdrop", "pauseDetail", "upgradeMemory", "resultSummary", "finale" };
            foreach (string name in required)
            {
                if (serialized.FindProperty(name).objectReferenceValue == null) throw new Exception("Missing campaign binding " + path + " / " + name);
            }
            string[] arrays = path.Contains("BeachMainMenu") ? new[] { "hubChips" } : new[] { "pauseChips", "finaleChips" };
            foreach (string name in arrays)
            {
                var array = serialized.FindProperty(name);
                if (array.arraySize != 3) throw new Exception("Wrong progress chip count");
                for (int i = 0; i < 3; i++)
                {
                    if (array.GetArrayElementAtIndex(i).objectReferenceValue == null) throw new Exception("Unbound progress chip");
                }
            }
            report.Add(path + ": PASS " + components + " components, " + references + " object references; campaign bindings complete");
        }
        finally
        {
            if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
        }
    }
    var lines = new List<string>();
    for (int chapter = 1; chapter <= 25; chapter++)
    {
        for (int wave = 1; wave <= 3; wave++)
        {
            var s = BeachStageCatalog.Get(chapter, wave);
            lines.Add(chapter + "|" + wave + "|" + s.Mission + "|" + s.Count + "|" + s.Seconds + "|" + s.Deadline
                + "|" + s.Radius + "|" + s.PressureInterval + "|" + s.DefenseHealth + "|" + s.Rules + "|" + s.Operation + "|" + s.Region + "|" + s.Task);
        }
    }
    if (!lines.SequenceEqual(System.IO.File.ReadAllLines("Docs/Testing/CampaignGoal-20261022/StageBaseline.txt")))
    {
        throw new Exception("Stage combat configuration changed");
    }
    report.Add("PASS all 75 stages retain every non-title field");
    if (EditorUtility.scriptCompilationFailed || EditorApplication.isCompiling) throw new Exception("Unity compilation failed or is pending");
    report.Add("PASS Unity compilation complete; scriptCompilationFailed=false; PlayMode=false");
    System.IO.File.WriteAllLines("Docs/Testing/CampaignGoal-20261022/References.txt", report);
    return string.Join("\n", report);
}
finally
{
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
}
