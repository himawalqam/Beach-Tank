// MCP execute_code method body. Uses real mission objects in temporary scenes; never enters Play Mode.
if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
{
    throw new System.InvalidOperationException("Edit Mode required");
}

var hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var current = typeof(BeachChapterMission).GetField("current", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
var previousCurrent = current.GetValue(null);
var previous = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var random = UnityEngine.Random.state;
var log = new System.Collections.Generic.List<string>();
int passed = 0;
int failed = 0;
System.Action<bool, string> check = (ok, label) =>
{
    log.Add((ok ? "PASS " : "FAIL ") + label);
    if (ok)
    {
        passed++;
    }
    else
    {
        failed++;
    }
};
BeachChapterMission mission = null;
UnityEngine.SceneManagement.Scene battle = default(UnityEngine.SceneManagement.Scene);
UnityEngine.SceneManagement.Scene fixture = default(UnityEngine.SceneManagement.Scene);
bool opened = false;
bool previousRefresh = BeachTouchHitArea.SuspendEditorRefresh;
try
{
    BeachTouchHitArea.SuspendEditorRefresh = true;
    check(BeachStageCatalog.Get(7, 3).Seconds == 40f, "C7/3 configured duration is 40 seconds");
    foreach (int chapter in new[] { 2, 7, 9, 17 })
    {
        int wave = chapter == 2 || chapter == 17 ? 2 : 3;
        string path = chapter <= 12 ? "Assets/Scenes/SampleScene.unity" : "Assets/Scenes/KingdomBattle.unity";
        battle = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
        opened = !battle.isLoaded;
        if (opened)
        {
            battle = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive);
        }

        BeachRunController source = null;
        foreach (var root in battle.GetRootGameObjects())
        {
            source = root.GetComponentInChildren<BeachRunController>(true);
            if (source != null) break;
        }

        if (source == null) throw new System.InvalidOperationException("Run controller missing in " + path);
        var sourceMission = source.GetComponent<BeachChapterMission>();
        var layout = (BeachTownLayout)typeof(BeachChapterMission).GetField("townLayout", hidden).GetValue(sourceMission);
        fixture = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
            UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
            UnityEditor.SceneManagement.NewSceneMode.Additive
        );
        UnityEngine.SceneManagement.SceneManager.SetActiveScene(fixture);
        var avatar = new GameObject("Defense validation avatar");
        avatar.transform.position = layout.Route(chapter, wave).center;
        var playerHealth = avatar.AddComponent<Health>();
        playerHealth.SetEncounterMaxHealth(1000f);
        var host = new GameObject("Defense validation mission");
        mission = host.AddComponent<BeachChapterMission>();
        typeof(BeachChapterMission).GetField("townLayout", hidden).SetValue(mission, layout);
        var refuge = (PlayerWaterRefuge)typeof(BeachRunController).GetField("waterRefuge", hidden).GetValue(source);
        mission.Configure(null, avatar.transform, playerHealth, refuge);
        mission.Begin(chapter, wave);
        var relay = mission.ProtectedFacility;
        float expectedHealth = chapter == 7 ? 350f : 240f + chapter * 5f;
        check(
            string.IsNullOrEmpty(mission.FailureReason) && relay != null,
            chapter + "/" + wave + " creates actual relay without resource failure"
        );
        check(
            relay != null && relay.MaxHealth == expectedHealth && relay.CurrentHealth == expectedHealth,
            chapter + "/" + wave + " actual relay max/current HP = " + expectedHealth
        );
        check(
            relay != null && relay.GetComponent<BoxCollider>() != null,
            chapter + "/" + wave + " actual relay has damage collider"
        );
        check(
            layout.Reached(mission.ObjectivePosition, layout.RegionFor(chapter, wave)),
            chapter + "/" + wave + " relay is inside countdown region"
        );
        if (chapter == 17 && relay != null)
        {
            var region = layout.Stage(layout.RegionFor(chapter, wave));
            avatar.transform.position = mission.ObjectivePosition;
            mission.Tick(1f);
            float atRelay = (float)typeof(BeachChapterMission).GetField("objectiveClock", hidden).GetValue(mission);
            avatar.transform.position = region.center;
            mission.Tick(1f);
            float atCenter = (float)typeof(BeachChapterMission).GetField("objectiveClock", hidden).GetValue(mission);
            log.Add("DETAIL C17/2 relay=" + relay.transform.position.ToString("F2") + " regionCenter=" + region.center.ToString("F2") + " arrivalRadius=" + region.arrivalRadius + " clockAfter1sAtRelay=" + atRelay + " clockAfter1sAtCenter=" + atCenter);
        }

        if (chapter == 7 && relay != null)
        {
            relay.TakeDamage(12f);
            check(Mathf.Approximately(relay.CurrentHealth, expectedHealth - 12f), "Actual Health takes unreduced damage");
            relay.Heal(expectedHealth);
            avatar.transform.position = layout.Stage(layout.RegionFor(chapter, wave)).center + Vector3.right * 1000f;
            mission.Tick(1f);
            check(
                (float)typeof(BeachChapterMission).GetField("objectiveClock", hidden).GetValue(mission) == 0f,
                "Existing outside-region timer pause is preserved"
            );
            avatar.transform.position = mission.ObjectivePosition;
            foreach (int fps in new[] { 30, 60 })
            {
                mission.Begin(chapter, wave);
                relay = mission.ProtectedFacility;
                relay.TakeDamage(relay.MaxHealth - 1f);
                check(relay.CurrentHealth == 1f && !relay.IsDead, "One HP remains eligible for defense at " + fps + " FPS steps");
                for (int frame = 0; frame < fps * 40 - 1; frame++)
                {
                    mission.Tick(1f / fps);
                }

                check(
                    !mission.ObjectiveComplete && string.IsNullOrEmpty(mission.FailureReason),
                    "Does not finish early at " + fps + " FPS steps"
                );
                mission.Tick(0.1f);
                check(
                    mission.ObjectiveComplete && string.IsNullOrEmpty(mission.FailureReason),
                    "Finishes after 40 seconds at " + fps + " FPS steps"
                );
                float before = playerHealth.CurrentHealth;
                playerHealth.TakeDamage(1f);
                check(playerHealth.CurrentHealth == before, "Completion applies existing stage safety at " + fps + " FPS steps");
                playerHealth.ResetHealth();
            }

            mission.Begin(chapter, wave);
            relay = mission.ProtectedFacility;
            relay.TakeDamage(relay.MaxHealth);
            mission.Tick(41f);
            check(
                relay.IsDead && !mission.ObjectiveComplete && !string.IsNullOrEmpty(mission.FailureReason),
                "Destroyed relay fails and cannot win by waiting"
            );
            mission.Begin(chapter, wave);
            check(
                mission.ProtectedFacility.CurrentHealth == 350f && string.IsNullOrEmpty(mission.FailureReason),
                "Restart creates full 350 HP relay and clears previous failure"
            );
            check(
                mission.ObjectiveStatus.Contains("40") && mission.ObjectiveStatus.Contains("350"),
                "HUD status uses real duration and relay HP"
            );
        }

        mission.End();
        mission = null;
        UnityEngine.SceneManagement.SceneManager.SetActiveScene(previous);
        UnityEditor.SceneManagement.EditorSceneManager.CloseScene(fixture, true);
        fixture = default(UnityEngine.SceneManagement.Scene);
        if (opened)
        {
            UnityEditor.SceneManagement.EditorSceneManager.CloseScene(battle, true);
        }

        opened = false;
    }

    check(!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode, "Stayed in Edit Mode");
    return "passed=" + passed + " failed=" + failed + "\n" + string.Join("\n", log.ToArray());
}
finally
{
    if (mission != null)
    {
        mission.End();
    }

    current.SetValue(null, previousCurrent);
    UnityEngine.Random.state = random;
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(previous);
    if (fixture.IsValid() && fixture.isLoaded)
    {
        UnityEditor.SceneManagement.EditorSceneManager.CloseScene(fixture, true);
    }

    if (opened && battle.IsValid() && battle.isLoaded)
    {
        UnityEditor.SceneManagement.EditorSceneManager.CloseScene(battle, true);
    }

    BeachTouchHitArea.SuspendEditorRefresh = previousRefresh;
}
