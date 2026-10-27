if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Edit Mode only");
var property = typeof(BeachChapterMission).GetProperty("ObjectiveHelp");
if (property == null) throw new Exception("Missing state-aware ObjectiveHelp: players cannot inspect how to complete the current step.");
var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var report = new List<string>();
int failures = 0;
Action<bool, string> check = (ok, label) =>
{
    report.Add((ok ? "PASS " : "FAIL ") + label);
    if (!ok) failures++;
};
var fixture = new GameObject("Isolated objective help probe");
var mission = fixture.AddComponent<BeachChapterMission>();
Action<string, object> set = (name, value) => typeof(BeachChapterMission).GetField(name, flags).SetValue(mission, value);
Func<string> help = () => (string)property.GetValue(mission);
try
{
    check(string.IsNullOrEmpty(help()), "Uninitialized mission gives no invented instruction");
    set("stage", new BeachStageDefinition(BeachMissionType.Secure, "守点"));
    set("missionType", BeachMissionType.Secure);
    check(help().Contains("蓝圈") && help().Contains("敌人"), "Secure explains where to stand and contested enemies");
    set("missionType", BeachMissionType.Recover);
    check(help().Contains("自动"), "Recovery describes automatic pickup, not a nonexistent interaction");
    set("missionType", BeachMissionType.Demolish);
    check(help().Contains("射击"), "Demolition describes shooting the facility");
    set("missionType", BeachMissionType.Deliver);
    set("cargoCarried", false);
    string pickup = help();
    set("cargoCarried", true);
    check(help() != pickup && help().Contains("仓库"), "Carrying cargo switches from pickup to delivery guidance");
    set("stage", new BeachStageDefinition(BeachMissionType.Recover, "修复", task: BeachTaskKind.RepairRoute));
    check(help().Contains("按住"), "Repair explains sustained interaction");
    set("stage", new BeachStageDefinition(BeachMissionType.Recover, "供电", task: BeachTaskKind.RelayTransfer));
    set("taskIndex", 0);
    check(help().Contains("点击"), "Relay pickup explains click");
    set("taskIndex", 1);
    check(help().Contains("按住"), "Relay installation explains hold");
    set("stage", new BeachStageDefinition(BeachMissionType.Sprint, "撤离", task: BeachTaskKind.AutomaticExit));
    set("taskStarted", false);
    check(help().Contains("自动"), "Automatic exit is not presented as a manual button");
    set("taskStarted", true);
    set("taskLaunch", 100f);
    check(help().StartsWith("出口已打开"), "Open exit no longer tells the player to wait");
    set("stage", new BeachStageDefinition(BeachMissionType.Sprint, "撤离", task: BeachTaskKind.Evacuation));
    check(help().StartsWith("出口已打开"), "Protected evacuation switches to leaving when launch finishes");
    foreach (BeachMissionType kind in Enum.GetValues(typeof(BeachMissionType)))
    {
        set("stage", new BeachStageDefinition(kind, "说明覆盖"));
        set("missionType", kind);
        check(!string.IsNullOrEmpty(help()), "Mission explanation exists: " + kind);
    }

    foreach (BeachTaskKind task in Enum.GetValues(typeof(BeachTaskKind)))
    {
        if (task == BeachTaskKind.None) continue;
        set("stage", new BeachStageDefinition(BeachMissionType.Recover, "说明覆盖", task: task));
        check(!string.IsNullOrEmpty(help()), "Task explanation exists: " + task);
    }

    set("stage", new BeachStageDefinition(BeachMissionType.Recover, "操作说明覆盖"));
    foreach (BeachOperationKind kind in Enum.GetValues(typeof(BeachOperationKind)))
    {
        if (kind == BeachOperationKind.None) continue;
        set("operation", new BeachOperationState(kind));
        check(!string.IsNullOrEmpty(help()), "Operation explanation exists: " + kind);
    }

    var medicine = new BeachOperationState(BeachOperationKind.Medicine);
    set("operation", medicine);
    string beforeCargo = help();
    medicine.ToggleCargo();
    check(help() != beforeCargo && help().Contains("已经拿到"), "Medicine help follows the actual cargo state");
    var courier = new BeachOperationState(BeachOperationKind.Courier);
    set("operation", courier);
    courier.RecordCommanderDeath();
    check(help().Contains("自动回收"), "Courier death changes chase instruction to collection");
    set("operation", new BeachOperationState(BeachOperationKind.TowerChoice));
    check(help().Contains("二选一") && help().Contains("本区"), "Main grid distinguishes the single choice from local destruction");
}
finally
{
    UnityEngine.Object.DestroyImmediate(fixture);
}

report.Add("SUMMARY checks=" + report.Count + " failures=" + failures);
System.IO.File.WriteAllLines("Docs/Testing/ObjectiveGuidance-20261027/guidance-logic.txt", report);
return report.Last();
