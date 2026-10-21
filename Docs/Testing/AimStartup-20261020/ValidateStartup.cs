// Run through Unity CLI eval_file; evaluate real scene initialization without Play Mode.
if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Edit Mode only");
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var random = UnityEngine.Random.state;
float scale = UnityEngine.Time.timeScale;
var cursor = UnityEngine.Cursor.lockState;
bool visible = UnityEngine.Cursor.visible;
bool mouse = UnityEngine.Input.simulateMouseWithTouches;
bool refresh = BeachTouchHitArea.SuspendEditorRefresh;
bool development = UnityEditor.EditorUserBuildSettings.development;
var hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var statics = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
var poolField = typeof(ObjectPoolManager).GetField("<Instance>k__BackingField", statics);
var missionField = typeof(BeachChapterMission).GetField("current", statics);
object oldPool = poolField.GetValue(null);
object oldMission = missionField.GetValue(null);
var flowFields = typeof(BeachSceneFlow).GetFields(statics);
var flowValues = flowFields.Select(f => f.GetValue(null)).ToArray();
var saveKeys = new[] {
    BeachSaveRepository.Key,
    BeachSaveRepository.BackupKey,
    BeachProfileRepository.Key,
    BeachProfileRepository.BackupKey
};
var saves = saveKeys.Select(k => UnityEngine.PlayerPrefs.HasKey(k) ? UnityEngine.PlayerPrefs.GetString(k) : null).ToArray();
var log = new System.Collections.Generic.List<string>();
System.Action<bool, string> check = (ok, label) =>
{
    if (!ok) throw new System.InvalidOperationException(label);
    log.Add("PASS " + label);
};
System.Action<object, string> call = (owner, method) => owner.GetType().GetMethod(method, hidden).Invoke(owner, null);
try
{
    BeachTouchHitArea.SuspendEditorRefresh = true;
    UnityEditor.EditorUserBuildSettings.development = false;
    check(UnityEditor.SceneManagement.EditorSceneManager.playModeStartScene == null, "No forced start scene after compilation");
    using (new BeachValidationStorageScope())
    {
        var memory = new BeachEconomyValidation.Memory();
        memory.Data[BeachProfileRepository.Key] = BeachProfileRepository.Encode(new BeachProfile { tutorialCompleted = true, unlockedChapter = 25 });
        memory.Data[BeachSaveRepository.Key] = BeachSaveRepository.Encode(new BeachProgress(coins: 317, crystals: 20, weapons: 15, characters: 4095));
        BeachPlatformStorage.EditorValidationStorage = memory;
        foreach (string sceneName in new[] { BeachSceneFlow.BattleScene, BeachSceneFlow.KingdomScene })
        {
            foreach (bool requested in new[] { false, true })
            {
                string path = "Assets/Scenes/" + sceneName + ".unity";
                if (UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path).isLoaded)
                {
                    throw new System.InvalidOperationException("Preserve already open scene: " + path);
                }

                typeof(BeachSceneFlow).GetMethod("Reset", statics).Invoke(null, null);
                int expected = sceneName == BeachSceneFlow.KingdomScene ? 13 : 1;
                if (requested)
                {
                    expected++;
                    typeof(BeachSceneFlow).GetField("pendingChapter", statics).SetValue(null, expected);
                }

                var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive);
                BeachRunController run = null;
                try
                {
                    UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
                    foreach (var root in scene.GetRootGameObjects())
                    {
                        var candidate = root.GetComponentInChildren<BeachRunController>(true);
                        if (candidate != null)
                        {
                            run = candidate;
                        }

                        var pool = root.GetComponentInChildren<ObjectPoolManager>(true);
                        if (pool != null)
                        {
                            poolField.SetValue(null, pool);
                        }
                    }

                    check(run != null, "Scene contains its run controller: " + sceneName);
                    check(
                        (bool)typeof(BeachRunController).GetField("useStandaloneHub", hidden).GetValue(run),
                        "Actual standalone scene configuration: " + sceneName
                    );
                    call(run, "Awake");
                    var player = (PlayerController)typeof(BeachRunController).GetField("player", hidden).GetValue(run);
                    var combat = player.GetComponent<PlayerCombat>();
                    var hp = player.GetComponent<Health>();
                    player.GetComponent<UnityEngine.Animator>().Rebind();
                    player.GetComponent<UnityEngine.Animator>().Update(0f);
                    call(hp, "Awake");
                    call(player.GetComponent<PlayerAnimation>(), "Awake");
                    call(player, "Awake");
                    call(combat, "Awake");
                    call(player, "Start");
                    call(run, "OnEnable");
                    call(run, "Start");
                    string label = sceneName + (requested ? " explicit chapter " : " direct editor start ") + expected;
                    check(
                        run.Run.Chapter == expected && run.Run.Phase == BeachRunPhase.Combat,
                        "Actual Start enters the expected chapter: " + label
                    );
                    var input = (PlayerInputRouter)typeof(BeachRunController).GetField("input", hidden).GetValue(run);
                    var view = (BeachRunUI)typeof(BeachRunController).GetField("view", hidden).GetValue(run);
                    check(input.GameplayEnabled && view.gameObject.activeSelf, "Gameplay and UI enabled: " + label);
                    check(
                        typeof(BeachSceneFlow).GetField("sceneTransition", statics).GetValue(null) == null,
                        "No menu or other scene transition queued: " + label
                    );
                    check(
                        UnityEngine.SceneManagement.SceneManager.GetActiveScene().path == path,
                        "Active scene retained: " + label
                    );
                    BeachEditorStartup.Configure();
                    check(
                        UnityEditor.SceneManagement.EditorSceneManager.playModeStartScene == null,
                        "Editor configuration retains current-scene startup: " + label
                    );
                    check(
                        player.GetComponentsInChildren<UnityEngine.Transform>(true).All(t => UnityEditor.GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) == 0),
                        "Selected player has no missing scripts: " + label
                    );
                    check(
                        combat.HasEquippedWeapon && combat.Crosshair != null,
                        "Selected player has weapon and crosshair references: " + label
                    );
                }
                finally
                {
                    try
                    {
                        if (run != null)
                        {
                            call(run, "OnDisable");
                        }
                    }
                    finally
                    {
                        UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
                        UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
                    }
                }
            }
        }
    }

    check(
        saves.SequenceEqual(saveKeys.Select(k => UnityEngine.PlayerPrefs.HasKey(k) ? UnityEngine.PlayerPrefs.GetString(k) : null)),
        "Real user saves preserved"
    );
    check(UnityEngine.SceneManagement.SceneManager.GetActiveScene() == original, "Original active scene restored");
    check(!UnityEditor.EditorApplication.isPlaying, "Never entered Play Mode");
}
finally
{
    poolField.SetValue(null, oldPool);
    missionField.SetValue(null, oldMission);
    for (int i = 0; i < flowFields.Length; i++)
    {
        flowFields[i].SetValue(null, flowValues[i]);
    }

    BeachTouchHitArea.SuspendEditorRefresh = refresh;
    UnityEditor.EditorUserBuildSettings.development = development;
    UnityEngine.Time.timeScale = scale;
    UnityEngine.Random.state = random;
    UnityEngine.Cursor.lockState = cursor;
    UnityEngine.Cursor.visible = visible;
    UnityEngine.Input.simulateMouseWithTouches = mouse;
}

System.IO.File.WriteAllLines("Docs/Testing/AimStartup-20261020/Startup.txt", log);
return log.Count + " real-scene startup, explicit chapter request, reference and save-protection checks; Edit Mode only.";
