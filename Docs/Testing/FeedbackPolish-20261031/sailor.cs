// Execute through the existing C# evaluation tool after the coordinated script refresh.
// Edit Mode only. No scene load, Play Mode, storage access, or permanent asset creation.
// This checks the real one-shot interaction result used by the controller to grant support.
// Use existing BeachFieldRestValidation.Flow() separately to recheck actual health/ammo wiring.
if (UnityEngine.Application.isPlaying) throw new System.InvalidOperationException("Edit Mode only");
int checks = 0;
var report = new System.Text.StringBuilder();
System.Action<bool, string> require = (ok, message) =>
{
    checks++;
    if (!ok) throw new System.InvalidOperationException("Sailor copy: " + message);
};
System.Action<string, int, int, string> shortText = (value, maxLine, maxLines, scope) =>
{
    require(!string.IsNullOrEmpty(value), scope + " must have visible copy");
    var lines = value.Split('\n');
    require(lines.Length <= maxLines, scope + " has too many lines: " + value);
    foreach (string line in lines) require(line.Length <= maxLine, scope + " line too long: " + line);
};
var hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var restType = typeof(BeachFieldRest);
var host = new UnityEngine.GameObject("Disposable sailor copy checks");
host.SetActive(false);
host.hideFlags = UnityEngine.HideFlags.HideAndDontSave;
BeachFieldRest rest = null;
string continueCopy = null;
try
{
    var controller = host.AddComponent<BeachRunController>();
    var avatar = new UnityEngine.GameObject("Avatar").transform;
    avatar.SetParent(host.transform, false);
    for (int selected = 0; selected <= 2; selected++)
    {
        rest = new BeachFieldRest();
        require(rest.Begin(2, 1, 0), "fresh detour begins");
        typeof(BeachRunController).GetField("fieldRest", hidden).SetValue(controller, rest);
        restType.GetField("player", hidden).SetValue(rest, avatar);
        var points = (UnityEngine.GameObject[])restType.GetField("points", hidden).GetValue(rest);
        var labels = (TMPro.TextMeshPro[])restType.GetField("labels", hidden).GetValue(rest);
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = new UnityEngine.GameObject("Point " + selected + " " + i);
            points[i].transform.SetParent(host.transform, false);
            points[i].transform.position = UnityEngine.Vector3.right * (10f * i);
            var caption = new UnityEngine.GameObject("Caption");
            caption.transform.SetParent(points[i].transform, false);
            labels[i] = caption.AddComponent<TMPro.TextMeshPro>();
        }

        restType.GetProperty("ExitPosition").SetValue(rest, points[0].transform.position);
        restType.GetProperty("MedicalPosition").SetValue(rest, points[1].transform.position);
        restType.GetProperty("SupplyPosition").SetValue(rest, points[2].transform.position);
        var prompt = controller.FieldRestPrompt;
        shortText(prompt.Action, 12, 1, "task title");
        shortText(prompt.Target, 6, 1, "marker title");
        shortText(prompt.Progress, 12, 1, "choice instruction");
        require(prompt.Progress.Contains("二选一") && prompt.Progress.Contains("可跳过"), "optional exclusive support is explicit");
        require(prompt.Step == 0 && !rest.ContinueRequested && rest.Choice == 0, "copy reads cannot advance or choose");
        avatar.position = points[0].transform.position;
        shortText(rest.Action, 10, 1, "continue button");
        shortText(rest.Hint, 12, 1, "continue hint");
        continueCopy = rest.Hint;
        require(rest.Hint.Contains("继续") && rest.Hint.Contains("可跳过"), "handoff explains continue and skip");
        avatar.position = points[1].transform.position;
        require(rest.Action.Contains("25%"), "medical reward remains visible");
        shortText(rest.Action, 10, 1, "medical button");
        shortText(rest.Hint, 12, 1, "support hint");
        require(rest.Hint.Contains("仅选一项"), "support is a single choice");
        avatar.position = points[2].transform.position;
        require(rest.Action.Contains("+30"), "reserve ammo reward remains visible");
        shortText(rest.Action, 10, 1, "ammo button");
        if (selected != 0)
        {
            avatar.position = points[selected].transform.position;
            require(rest.TryInteract() == selected && rest.Choice == selected, "chosen support emits its grant exactly once");
            require(rest.TryInteract() == 0, "repeat interaction grants nothing");
            avatar.position = points[3 - selected].transform.position;
            require(rest.TryInteract() == 0 && rest.Action == null, "other support is unavailable after choice");
            shortText(labels[1].text, 12, 1, "medical state label");
            shortText(labels[2].text, 12, 1, "ammo state label");
            prompt = controller.FieldRestPrompt;
            shortText(prompt.Progress, 12, 1, "claimed instruction");
            require(prompt.Step == selected && prompt.Progress.Contains("已领取"), "claimed state matches the real selection");
        }

        shortText(rest.Status, 16, 1, "status fallback");
        shortText(rest.Directions, 40, 1, "distance guidance");
        avatar.position = points[0].transform.position;
        require(rest.TryInteract() == -1 && rest.ContinueRequested, "handoff explicitly continues with or without support");
        require(rest.Choice == selected && rest.TryInteract() == 0, "continue repeats neither support nor progression");
        require(!rest.SelectSupport(1) && !rest.SelectSupport(2), "no grant after continue");
        rest.End();
        require(!rest.Active, "detour cleanup retains its existing state contract");
        rest = null;
    }

    string source = System.IO.File.ReadAllText(System.IO.Path.Combine(UnityEngine.Application.dataPath, "Scripts/Gameplay/BeachFieldRest.cs"));
    require(!source.Contains("BeachStoryCatalog.Aftermath"), "handoff must not repeat a story paragraph");
    var world = System.Text.RegularExpressions.Regex.Matches(source,
        "points\\[[012]\\] = MakePoint\\(\"[^\"]*\", (?:exit|point), \"(?<copy>(?:\\\\.|[^\"])*)\"(?<hint> \\+ aftermath)?, font\\);");
    require(world.Count == 3, "inspect all three authored world captions");
    foreach (System.Text.RegularExpressions.Match caption in world)
    {
        string text = caption.Groups["copy"].Value.Replace("\\n", "\n");
        if (caption.Groups["hint"].Success) text += continueCopy;
        shortText(text, 14, 2, "world caption");
        require(text.Split('\n').Length == 2, "world caption is title plus one instruction");
        report.AppendLine(text.Replace("\n", " / "));
    }

    require(BeachFieldRestValidation.Validate().StartsWith("PASS"), "existing eligibility/restored-choice/state regression");
    return "PASS " + checks + " sailor copy/state checks.\n" + report;
}
finally
{
    if (rest != null) rest.End();
    UnityEngine.Object.DestroyImmediate(host);
}
