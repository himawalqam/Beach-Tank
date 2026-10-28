if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Edit Mode only");
var report = new List<string>();
int failed = 0;
Action<bool, string> check = (ok, message) =>
{
    report.Add((ok ? "PASS " : "FAIL ") + message);
    if (!ok) failed++;
};
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
Action<object, string, object> set = (owner, name, value) => owner.GetType().GetField(name, flags).SetValue(owner, value);
var root = new GameObject("Isolated countdown validation");
try
{
    var input = root.AddComponent<PlayerInputRouter>();
    input.ApplySettings(new BeachProfile { invertLookY = true });
    check(!input.InvertLookY, "legacy inverted profile cannot reverse camera input");
    var mission = root.AddComponent<BeachChapterMission>();
    set(mission, "active", true);
    set(mission, "stage", BeachStageCatalog.Get(7, 3));
    set(mission, "chapter", BeachChapterCatalog.Get(7));
    set(mission, "missionType", BeachMissionType.Defend);
    set(mission, "objectiveGoal", 38);
    set(mission, "objectiveClock", 10f);
    check(mission.Wait.Visible && Mathf.Abs(mission.Wait.Remaining - 28f) < 0.01f, "defense uses actual remaining duration");
    set(mission, "repairActive", true);
    set(mission, "repairClock", 1f);
    check(mission.Wait.Caption == "修复装置" && mission.Wait.Remaining == 2f, "repair overrides long defense clock");
    set(mission, "repairActive", false);
    set(mission, "active", false);
    check(!mission.Wait.Visible, "ended mission clears countdown");

    var ship = new GameObject("Validation ship");
    ship.transform.SetParent(root.transform, false);
    var avatar = new GameObject("Validation escort player");
    avatar.transform.SetParent(root.transform, false);
    var model = new GameObject("VesselModel");
    model.transform.SetParent(ship.transform, false);
    var health = ship.AddComponent<Health>();
    health.SetEncounterMaxHealth(300f);
    var escort = ship.AddComponent<BeachEscortMission>();
    var route = new BeachEscortRoutes.Route
    {
        waterPoints = new[] { Vector3.zero, Vector3.forward, Vector3.forward * 2f },
        shorePoints = new[] { Vector3.right * 5f, Vector3.right * 5f + Vector3.forward, Vector3.right * 5f + Vector3.forward * 2f },
        checkpointIndices = new[] { 1, 2 }
    };
    var crew = ship.AddComponent<BeachEscortCrew>();
    crew.Initialize(model.transform, 9);
    set(escort, "route", route);
    set(escort, "player", avatar.transform);
    set(escort, "visual", model.transform);
    set(escort, "modelRotation", Quaternion.identity);
    set(escort, "health", health);
    set(escort, "chapter", 9);
    set(escort, "pointIndex", 1);
    set(escort, "crew", crew);
    escort.Tick(0.5f);
    check(escort.WaitingAtDock && escort.Wait.Remaining == 4f, "boat reaches dock and starts a 4 second work event");
    check(crew.GetComponentsInChildren<SkinnedMeshRenderer>().Length == 3, "three downloaded rigged crew members spawned");
    escort.Tick(1f);
    check(escort.Wait.Remaining == 3f && escort.Wait.Advancing, "dock clock advances with work");
    avatar.transform.position = Vector3.right * 100f;
    escort.Tick(2f);
    check(escort.Wait.Remaining == 3f && !escort.Wait.Advancing && escort.Wait.BlockedBy.Contains("跟上"), "distance pauses work without losing progress");
    avatar.transform.position = Vector3.zero;
    escort.Tick(3f);
    check(escort.CompletedStops == 1 && !escort.WaitingAtDock, "returning completes dock work from remaining time");
    check(crew.GetComponentsInChildren<SkinnedMeshRenderer>().Length == 3, "crew remains aboard after departure");
    escort.RestoreStops(1);
    check(!escort.Wait.Visible && escort.CompletedStops == 1, "restored stop clears stale countdown");
    check(crew.GetComponentsInChildren<SkinnedMeshRenderer>().Length == 3, "restored checkpoint reconstructs crew without duplicates");
    set(escort, "chapter", 13);
    set(escort, "clock", 14f);
    set(escort, "waitingAtDock", false);
    check(escort.Wait.Caption == "等待潮汐通航" && escort.Wait.Remaining == 4f, "tide window uses navigation clock");
    escort.Tick(0f);
    check(escort.Wait.Remaining == 4f, "paused zero delta leaves countdown unchanged");

    foreach (var name in new[] { "Idle", "Walk" })
    {
        var clip = Resources.Load<AnimationClip>("BeachCrew/" + name);
        check(clip != null && AnimationUtility.GetCurveBindings(clip).Length > 100, name + " has real rig animation curves");
    }
    var actor = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("BeachCrew/Sailor"), root.transform);
    var moving = Resources.Load<AnimationClip>("BeachCrew/Walk");
    var leg = actor.GetComponentsInChildren<Transform>().First(t => t.name == "LeftUpLeg");
    moving.SampleAnimation(actor, 0f);
    Quaternion first = leg.localRotation;
    moving.SampleAnimation(actor, 0.2f);
    check(Quaternion.Angle(first, leg.localRotation) > 10f, "downloaded movement clip animates the actual leg bones");
    check(actor.GetComponentInChildren<SkinnedMeshRenderer>().bounds.size.y > 1.3f, "animation preserves human scale");
}
finally
{
    UnityEngine.Object.DestroyImmediate(root);
}
System.IO.File.WriteAllLines("Docs/Testing/ControlsEscort-20261028/logic.txt", report);
return "Checks=" + report.Count + " failures=" + failed;
