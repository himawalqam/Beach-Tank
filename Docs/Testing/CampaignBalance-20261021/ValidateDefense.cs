// MCP execute_code method body. Real mission/Health checks in isolated Edit Mode scenes.
if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
{
    throw new System.InvalidOperationException("Edit Mode required");
}

var hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var current = typeof(BeachChapterMission).GetField("current", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
object previousCurrent = current.GetValue(null);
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
    foreach (int chapter in new[] { 2, 7, 9, 17 })
    {
        int wave = chapter == 2 || chapter == 17 ? 2 : 3;
        float duration = chapter == 7 ? 33f : chapter == 17 ? 55f : 45f;
        float maximum = chapter == 2 ? 250f : chapter == 7 ? 350f : chapter == 9 ? 375f : 450f;
        var stage = BeachStageCatalog.Get(chapter, wave);
        check(stage.Seconds == duration, chapter + "/" + wave + " configured seconds = " + duration);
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

        var sourceMission = source.GetComponent<BeachChapterMission>();
        var layout = (BeachTownLayout)typeof(BeachChapterMission).GetField("townLayout", hidden).GetValue(sourceMission);
        fixture = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
            UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
            UnityEditor.SceneManagement.NewSceneMode.Additive
        );
        UnityEngine.SceneManagement.SceneManager.SetActiveScene(fixture);
        var avatar = new GameObject("Balance validation avatar");
        avatar.transform.position = layout.Route(chapter, wave).center;
        var hp = avatar.AddComponent<Health>();
        hp.SetEncounterMaxHealth(1000f);
        mission = new GameObject("Balance validation mission").AddComponent<BeachChapterMission>();
        typeof(BeachChapterMission).GetField("townLayout", hidden).SetValue(mission, layout);
        var refuge = (PlayerWaterRefuge)typeof(BeachRunController).GetField("waterRefuge", hidden).GetValue(source);
        mission.Configure(null, avatar.transform, hp, refuge);
        mission.Begin(chapter, wave);
        var relay = mission.ProtectedFacility;
        check(relay != null && string.IsNullOrEmpty(mission.FailureReason), chapter + "/" + wave + " real relay exists");
        check(
            relay.MaxHealth == maximum && relay.CurrentHealth == maximum,
            chapter + "/" + wave + " actual max/current HP = " + maximum
        );
        relay.TakeDamage(12f);
        check(relay.CurrentHealth == maximum - 12f, chapter + "/" + wave + " real damage remains unreduced");
        relay.Heal(maximum);
        avatar.transform.position = relay.transform.position;
        mission.Tick(1f);
        float clock = (float)typeof(BeachChapterMission).GetField("objectiveClock", hidden).GetValue(mission);
        check(clock == 1f, chapter + "/" + wave + " standing at actual relay advances timer");
        check(!mission.ObjectiveStatus.Contains("前往"), chapter + "/" + wave + " HUD does not send relay defender to old region");
        var region = layout.Route(chapter, wave);
        avatar.transform.position = relay.transform.position + Vector3.right * (region.arrivalRadius + 1f);
        mission.Tick(1f);
        check(
            (float)typeof(BeachChapterMission).GetField("objectiveClock", hidden).GetValue(mission) == clock,
            chapter + "/" + wave + " leaving actual relay radius pauses timer"
        );
        check(mission.ObjectiveStatus.Contains("前往中继"), chapter + "/" + wave + " HUD directs outside player to actual relay");
        avatar.transform.position = relay.transform.position + Vector3.up * 6f;
        mission.Tick(1f);
        check(
            (float)typeof(BeachChapterMission).GetField("objectiveClock", hidden).GetValue(mission) == clock,
            chapter + "/" + wave + " unrelated floor does not advance timer"
        );
        avatar.transform.position = relay.transform.position + Vector3.right * (region.arrivalRadius - 1f);
        mission.Tick(1f);
        check(
            (float)typeof(BeachChapterMission).GetField("objectiveClock", hidden).GetValue(mission) == clock + 1f,
            chapter + "/" + wave + " world-horizontal relay radius advances timer"
        );
        foreach (int fps in new[] { 30, 60 })
        {
            avatar.transform.position = relay.transform.position;
            mission.Begin(chapter, wave);
            relay = mission.ProtectedFacility;
            avatar.transform.position = relay.transform.position;
            hp.ResetHealth();
            relay.TakeDamage(relay.MaxHealth - 1f);
            for (int frame = 0; frame < fps * duration - 1; frame++)
            {
                mission.Tick(1f / fps);
            }

            check(
                !mission.ObjectiveComplete && string.IsNullOrEmpty(mission.FailureReason),
                chapter + "/" + wave + " not early at " + fps + " FPS steps"
            );
            mission.Tick(0.1f);
            check(
                mission.ObjectiveComplete && relay.CurrentHealth == 1f,
                chapter + "/" + wave + " completes on time with 1 HP at " + fps + " FPS steps"
            );
            float before = relay.CurrentHealth;
            relay.TakeDamage(1f);
            check(relay.CurrentHealth == before, chapter + "/" + wave + " completion protects relay");
        }

        mission.Begin(chapter, wave);
        relay = mission.ProtectedFacility;
        relay.TakeDamage(relay.MaxHealth);
        mission.Tick(duration + 1f);
        check(
            relay.IsDead && !mission.ObjectiveComplete && !string.IsNullOrEmpty(mission.FailureReason),
            chapter + "/" + wave + " destroyed relay cannot win by waiting"
        );
        mission.Begin(chapter, wave);
        relay = mission.ProtectedFacility;
        check(
            relay.CurrentHealth == maximum && string.IsNullOrEmpty(mission.FailureReason),
            chapter + "/" + wave + " restart resets full HP/failure"
        );
        relay.TakeDamage(100f);
        float damaged = relay.CurrentHealth;
        BeachChapterMission.SupportNearby(relay.transform.position, 6f, 45f, 0f, 0f);
        check(relay.CurrentHealth == damaged + 45f, chapter + "/" + wave + " actual Medic facility support heals 45");
        BeachChapterMission.SupportNearby(relay.transform.position, 6f, 0f, 60f, 6f);
        float shielded = relay.CurrentHealth;
        relay.TakeDamage(70f);
        check(
            relay.CurrentHealth == shielded - 10f && relay.Shield == 0f,
            chapter + "/" + wave + " actual Shield facility support absorbs 60"
        );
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

    var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>("Assets/Gameplay/BeachCharacters.asset");
    foreach (var entry in catalog.characters)
    {
        if (entry.Retired) continue;
        var ability = BeachCharacterAbilities.Get(entry.id);
        var energy = new BeachAbilityEnergy();
        energy.Restore(100, 100, false, false, 0, 2);
        check(
            energy.Spend(false, ability.Cost) && !energy.Spend(false, ability.Cost),
            entry.id + " two prior uses leave exactly one skill use, regardless of price"
        );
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
