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
            if (path.Contains("BeachMainMenu"))
            {
                var background = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                    .Single(image => image.name == "BeachBackground");
                string selected = "Assets/UI/Beach/BeachLobbyCoastalTown.png";
                if (AssetDatabase.GetAssetPath(background.sprite) != selected) throw new Exception("Selected background is not bound");
                var importer = AssetImporter.GetAtPath(selected) as TextureImporter;
                if (importer == null || importer.mipmapEnabled || importer.isReadable || importer.textureType != TextureImporterType.Sprite)
                {
                    throw new Exception("Unexpected background import settings");
                }
                if (AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Beach/BeachLobbyBackground.png") == null)
                {
                    throw new Exception("Original background was not preserved");
                }
                report.Add("PASS selected background 1 is bound; single Sprite, mipmaps/readability disabled; original asset preserved");
            }
            string[] required = path.Contains("BeachMainMenu")
                ? new[] { "goalTitle", "actHint", "dialog", "dialogTitle", "dialogDetail", "acceptButton", "backButton" }
                : new[] { "memoryLabel", "stageToast", "memoryBackdrop", "stageBackdrop", "pauseDetail", "upgradeMemory", "resultSummary", "finale" };
            foreach (string name in required)
            {
                if (serialized.FindProperty(name).objectReferenceValue == null) throw new Exception("Missing campaign binding " + path + " / " + name);
            }
            string[] arrays = path.Contains("BeachMainMenu") ? new[] { "hubChips", "progressFrames" } : new[] { "pauseChips", "finaleChips", "progressFrames" };
            foreach (string name in arrays)
            {
                var array = serialized.FindProperty(name);
                if (array.arraySize != 3) throw new Exception("Wrong progress chip count");
                for (int i = 0; i < 3; i++)
                {
                    if (array.GetArrayElementAtIndex(i).objectReferenceValue == null) throw new Exception("Unbound progress chip");
                }
            }
            if (!path.Contains("BeachMainMenu"))
            {
                var roots = scene.GetRootGameObjects();
                var runView = roots.SelectMany(root => root.GetComponentsInChildren<BeachRunUI>(true)).Single();
                if (new SerializedObject(runView).FindProperty("guidanceLabel").objectReferenceValue == null)
                {
                    throw new Exception("Missing guidance label binding");
                }
                var guide = roots.SelectMany(root => root.GetComponentsInChildren<BeachObjectiveGuide>(true)).Single();
                var panels = new SerializedObject(guide).FindProperty("upperPanels");
                var names = new[] { "WaveBackdrop", "BossHUD", "EscortHUD" };
                if (panels.arraySize != names.Length) throw new Exception("Wrong objective pointer avoidance panel count");
                for (int i = 0; i < names.Length; i++)
                {
                    var panel = panels.GetArrayElementAtIndex(i).objectReferenceValue;
                    if (panel == null || panel.name != names[i]) throw new Exception("Missing objective pointer panel binding");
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
    var expected = System.IO.File.ReadAllLines("Docs/Testing/CompactHUD-20261022/StageBaseline.txt");
    var chapterSeven = expected[20].Split('|');
    if (chapterSeven[0] != "7" || chapterSeven[1] != "3" || chapterSeven[4] != "33" || chapterSeven[8] != "350")
    {
        throw new Exception("Unexpected starting stage baseline");
    }
    chapterSeven[4] = "38";
    chapterSeven[8] = "300";
    expected[20] = string.Join("|", chapterSeven);
    if (!lines.SequenceEqual(expected))
    {
        throw new Exception("Stage combat configuration changed");
    }
    report.Add("PASS 75 stage configurations; only 7/3 Seconds=38 and DefenseHealth=300 differ from baseline");
    if (EditorUtility.scriptCompilationFailed || EditorApplication.isCompiling) throw new Exception("Unity compilation failed or is pending");
    report.Add("PASS Unity compilation complete; scriptCompilationFailed=false; PlayMode=false");
    System.IO.File.WriteAllLines("Docs/Testing/CompactHUD-20261022/References.txt", report);
    return string.Join("\n", report);
}
finally
{
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
}
