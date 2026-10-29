if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Edit Mode only.");
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
System.Action<object, string, object> set = (owner, name, value) => owner.GetType().GetField(name, flags).SetValue(owner, value);
var report = new System.Collections.Generic.List<string>();
int failed = 0;
System.Action<bool, string> check = (ok, message) =>
{
    report.Add((ok ? "PASS " : "FAIL ") + message);
    if (!ok) failed++;
};
var root = new GameObject("Countdown and chapter four isolated checks");
try
{
    var director = root.AddComponent<EnemyDirector>();
    director.enabled = false;
    System.Func<BeachEnemyKind, GameObject> unit = kind =>
    {
        var item = new GameObject(kind.ToString());
        item.transform.SetParent(root.transform, false);
        item.AddComponent<Health>().SetEncounterMaxHealth(100f);
        var archetype = item.AddComponent<BeachEnemyArchetype>();
        set(archetype, "kind", kind);
        return item;
    };
    var healer = unit(BeachEnemyKind.Healer);
    set(director, "chapter", 4);
    set(director, "bossTier", 1);
    foreach (int wave in new[] { 1, 2, 3 })
    {
        set(director, "stageWave", wave);
        check(!director.CanDeployPrefab(healer), "chapter four wave " + wave + " rejects healer deployment");
    }
    set(director, "chapter", 6);
    check(director.CanDeployPrefab(healer), "chapter six still allows an unlocked healer");
    set(director, "chapter", 4);
    set(director, "stageWave", 3);
    set(director, "encounterControlled", true);
    set(director, "encounterRunning", true);
    set(director, "nextEncounterSpawn", 2000f);
    set(director, "currentEnemiesAlive", 3);
    set(director, "tacticalEnemyPrefabs", new[] { healer });
    var bossObject = new GameObject("Living chapter four boss");
    bossObject.transform.SetParent(root.transform, false);
    var bossHealth = bossObject.AddComponent<Health>();
    bossHealth.SetEncounterMaxHealth(1200f);
    var boss = bossObject.AddComponent<BeachBossController>();
    typeof(BeachBossController).GetProperty("Health").SetValue(boss, bossHealth);
    typeof(EnemyDirector).GetProperty("ActiveBoss").SetValue(director, boss);
    var owned = (System.Collections.Generic.List<GameObject>)typeof(EnemyDirector).GetField("ownedEnemies", flags).GetValue(director);
    owned.Add(bossObject);
    owned.Add(unit(BeachEnemyKind.Shooter));
    owned.Add(unit(BeachEnemyKind.Charge));
    director.TickEncounter(1000f, 1f);
    check(director.PendingCount == 0, "elapsed fourth boss encounter does not queue a healer behind living guards");
    owned.RemoveAt(2);
    director.TickEncounter(1001f, 1f);
    var threats = (BeachEnemyKind[])typeof(EnemyDirector).GetField("threatPlan", flags).GetValue(director);
    check(threats != null && threats.Length == 1 && threats[0] == BeachEnemyKind.Charge,
        "fourth boss encounter still replaces a missing charge guard");

    var mission = root.AddComponent<BeachChapterMission>();
    mission.enabled = false;
    set(mission, "active", true);
    set(mission, "player", root.transform);
    set(mission, "chapter", BeachChapterCatalog.Get(7));
    set(mission, "objectiveGoal", 38);
    set(mission, "objectiveClock", 10f);
    set(mission, "stage", new BeachStageDefinition(BeachMissionType.Defend, "test", seconds: 38f));
    set(mission, "missionType", BeachMissionType.Defend);
    System.Func<string, bool> hasSeconds = text => System.Text.RegularExpressions.Regex.IsMatch(text ?? "", @"\d+\s*(秒|s)(?=$|\s|·)");
    check(!hasSeconds(mission.Prompt.Progress), "defense task prompt has no duplicate live seconds");
    check(mission.Wait.Visible && mission.Wait.Remaining == 28f, "defense countdown retains the authoritative 28 seconds");
    set(mission, "objectiveGoal", 60);
    set(mission, "stage", new BeachStageDefinition(BeachMissionType.Survive, "test", seconds: 60f));
    set(mission, "missionType", BeachMissionType.Survive);
    check(!hasSeconds(mission.Prompt.Progress), "survival task prompt has no duplicate live seconds");
    check(mission.Wait.Remaining == 50f, "survival countdown keeps its real remaining time");
    set(mission, "stage", new BeachStageDefinition(BeachMissionType.Secure, "test", seconds: 9f));
    set(mission, "missionType", BeachMissionType.Secure);
    set(mission, "zoneClock", 3f);
    check(!hasSeconds(mission.Prompt.Progress), "capture task prompt has no duplicate live seconds");
    check(mission.Wait.Remaining == 6f, "capture countdown keeps its real remaining time");
    foreach (var kind in new[] { BeachTaskKind.PreparedRoute, BeachTaskKind.AutomaticExit, BeachTaskKind.Evacuation, BeachTaskKind.LinkedGates })
    {
        set(mission, "stage", new BeachStageDefinition(BeachMissionType.Sprint, "test", seconds: 12f, task: kind));
        set(mission, "taskStarted", true);
        set(mission, "taskIndex", kind == BeachTaskKind.LinkedGates ? 1 : 0);
        set(mission, "taskLaunch", 4f);
        set(mission, "taskHold", 1f);
        check(!hasSeconds(mission.Prompt.Progress), kind + " task prompt does not repeat countdown seconds");
        check(mission.Wait.Visible, kind + " keeps a visible dedicated countdown");
    }
    set(mission, "stage", new BeachStageDefinition(BeachMissionType.Recover, "test", deadline: 40f));
    set(mission, "missionType", BeachMissionType.Recover);
    set(mission, "objectiveClock", 15f);
    check(!hasSeconds(mission.Prompt.Progress), "stage deadline is absent from task progress text");
    check(mission.Wait.Visible && mission.Wait.Duration == 40f && mission.Wait.Remaining == 25f,
        "stage deadline remains visible in the dedicated countdown");
    set(mission, "stage", new BeachStageDefinition(BeachMissionType.Recover, "test", deadline: 40f, task: BeachTaskKind.RepairRoute));
    set(mission, "taskWorking", true);
    check(mission.Wait.Remaining == 25f, "hard stage deadline stays visible during a shorter interaction");
    set(mission, "active", false);
    check(!mission.Wait.Visible, "ended mission clears the countdown");

    var boat = new GameObject("Clock ownership boat");
    boat.transform.SetParent(root.transform, false);
    var avatar = new GameObject("Clock ownership escort player");
    avatar.transform.SetParent(root.transform, false);
    var hull = boat.AddComponent<Health>();
    hull.SetEncounterMaxHealth(300f);
    var escort = boat.AddComponent<BeachEscortMission>();
    set(escort, "health", hull);
    set(escort, "player", avatar.transform);
    set(escort, "route", new BeachEscortRoutes.Route { checkpointIndices = new[] { 1, 2 } });
    set(escort, "chapter", 9);
    set(escort, "scanClock", 999f);
    set(escort, "waitingAtDock", true);
    escort.Tick(1f);
    check(!hasSeconds(escort.Status), "dock work status does not repeat its live seconds");
    check(escort.Wait.Remaining == 3f, "dock work keeps three seconds in the dedicated countdown");
    avatar.transform.position = Vector3.right * 100f;
    escort.Tick(1f);
    check(escort.Wait.Remaining == 3f && !escort.Wait.Advancing, "blocked dock work freezes its actual remaining time");
    avatar.transform.position = Vector3.zero;
    set(escort, "chapter", 13);
    set(escort, "waitingAtDock", false);
    set(escort, "clock", 14f);
    escort.Tick(0.25f);
    check(!hasSeconds(escort.Status), "tide waiting status does not repeat its live seconds");
    check(escort.Wait.Remaining == 3.75f, "tide countdown keeps the actual navigation window");
}
finally
{
    UnityEngine.Object.DestroyImmediate(root);
}
System.IO.File.WriteAllLines("Docs/Testing/CountdownAndChapter4-20261029/logic-latest.txt", report.ToArray());
return new { checks = report.Count, failed, failures = report.FindAll(line => line.StartsWith("FAIL ", System.StringComparison.Ordinal)) };
