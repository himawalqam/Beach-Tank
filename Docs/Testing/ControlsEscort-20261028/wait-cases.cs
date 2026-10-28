if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Edit Mode only");
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
Action<object, string, object> set = (owner, name, value) => owner.GetType().GetField(name, flags).SetValue(owner, value);
var report = new List<string>();
int failed = 0;
Action<bool, string> check = (ok, message) =>
{
    report.Add((ok ? "PASS " : "FAIL ") + message);
    if (!ok) failed++;
};
var root = new GameObject("Wait path validation");
try
{
    var mission = root.AddComponent<BeachChapterMission>();
    set(mission, "active", true);
    set(mission, "player", root.transform);
    set(mission, "chapter", BeachChapterCatalog.Get(10));
    var point = new GameObject("Wait interaction target");
    point.transform.SetParent(root.transform, false);
    ((List<Transform>)typeof(BeachChapterMission).GetField("taskPoints", flags).GetValue(mission)).Add(point.transform);
    foreach (var kind in new[] { BeachTaskKind.RepairRoute, BeachTaskKind.RelayTransfer, BeachTaskKind.LinkedGates })
    {
        set(mission, "stage", new BeachStageDefinition(BeachMissionType.Recover, "test", task: kind));
        set(mission, "taskIndex", kind == BeachTaskKind.RelayTransfer ? 1 : 0);
        set(mission, "taskWorking", true);
        set(mission, "taskAdvancing", true);
        set(mission, "taskHold", 0.5f);
        check(mission.Wait.Visible && mission.Wait.Advancing && Mathf.Abs(mission.Wait.Remaining - (mission.InteractionSeconds - 0.5f)) < 0.01f,
            kind + " countdown follows hold clock");
        set(mission, "taskAdvancing", false);
        check(mission.Wait.Visible && !mission.Wait.Advancing && mission.Wait.BlockedBy.Contains("回退"), kind + " release explains regression");
    }
    set(mission, "taskWorking", false);
    set(mission, "stage", new BeachStageDefinition(BeachMissionType.Recover, "test", task: BeachTaskKind.LinkedGates));
    set(mission, "taskIndex", 1);
    set(mission, "taskLaunch", 8f);
    check(mission.Wait.Duration == 20f && mission.Wait.Remaining == 8f, "linked-node window shows actual deadline");
    foreach (var kind in new[] { BeachTaskKind.Evacuation, BeachTaskKind.AutomaticExit })
    {
        set(mission, "stage", new BeachStageDefinition(BeachMissionType.Sprint, "test", seconds: 12f, task: kind));
        set(mission, "taskStarted", true);
        set(mission, "taskLaunch", 4f);
        check(mission.Wait.Visible && mission.Wait.Remaining == 8f, kind + " countdown follows launch clock");
        set(mission, "taskLaunch", 12f);
        check(!mission.Wait.Visible, kind + " completed launch hides wait");
    }
    set(mission, "stage", new BeachStageDefinition(BeachMissionType.Secure, "test", task: BeachTaskKind.PreparedRoute));
    set(mission, "taskHold", 1f);
    set(mission, "contested", true);
    check(mission.Wait.Remaining == 3f && !mission.Wait.Advancing, "contested prepared route explains blocked capture");
    set(mission, "contested", false);
    check(mission.Wait.Advancing, "clear prepared route resumes capture");
    set(mission, "stage", new BeachStageDefinition(BeachMissionType.Secure, "test", seconds: 9f));
    set(mission, "missionType", BeachMissionType.Secure);
    set(mission, "zoneClock", 3f);
    set(mission, "<ObjectivePosition>k__BackingField", Vector3.zero);
    check(mission.Wait.Remaining == 6f && mission.Wait.Advancing, "secure zone countdown");
    set(mission, "contested", true);
    check(!mission.Wait.Advancing, "secure zone contested reason");
    set(mission, "contested", false);
    set(mission, "missionType", BeachMissionType.Survive);
    set(mission, "objectiveGoal", 30);
    set(mission, "objectiveClock", 11f);
    check(mission.Wait.Remaining == 19f, "survival remaining duration");
    foreach (var pair in new[] { new[] { "gridWorking", "gridClock" }, new[] { "craneActive", "craneClock" }, new[] { "repairActive", "repairClock" } })
    {
        set(mission, pair[0], true);
        set(mission, pair[1], 0.7f);
        check(mission.Wait.Visible && mission.Wait.Remaining > 1f && mission.Wait.Remaining < 3f, pair[0] + " operation work countdown");
        set(mission, pair[0], false);
    }
    set(mission, "craneLowering", true);
    set(mission, "craneCargo", point.transform);
    set(mission, "craneLanding", Vector3.down * 2f);
    check(mission.Wait.Caption == "货箱吊放" && mission.Wait.Remaining == 0.5f, "cargo lowering ETA from actual distance and speed");
    set(mission, "craneLanding", point.transform.position);
    check(!mission.Wait.Advancing && mission.Wait.BlockedBy.Contains("落点"), "occupied landing explains indeterminate wait");
    set(mission, "<ObjectiveComplete>k__BackingField", true);
    check(!mission.Wait.Visible, "completed objective clears every work timer");
}
finally
{
    UnityEngine.Object.DestroyImmediate(root);
}
System.IO.File.WriteAllLines("Docs/Testing/ControlsEscort-20261028/wait-cases.txt", report);
return "Checks=" + report.Count + " failures=" + failed;
