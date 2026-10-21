// MCP execute_code method body. Compare all 75 phase definitions with the captured pre-change table.
if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
{
    throw new System.InvalidOperationException("Edit Mode required");
}

var lines = System.IO.File.ReadAllLines("Docs/Testing/CampaignDifficulty-20261021/StageBaseline.tsv");
int passed = 0;
int failed = 0;
var log = new System.Text.StringBuilder();
for (int c = 1; c <= 25; c++)
{
    for (int w = 1; w <= 3; w++)
    {
        var s = BeachStageCatalog.Get(c, w);
        var p = BeachThreatPlan.Create(c, w);
        var before = lines[1 + (c - 1) * 3 + w - 1].Split('\t');
        if (c == 7 && w == 3)
        {
            before[5] = "33";
            before[15] = "350";
        }

        if (c == 9 && w == 3)
        {
            before[5] = "45";
            before[15] = "375";
        }

        if (c == 17 && w == 2)
        {
            before[5] = "55";
            before[15] = "450";
        }

        string hp = s.Mission == BeachMissionType.Defend && s.Task == BeachTaskKind.None ? (s.DefenseHealth > 0f ? s.DefenseHealth : 240f + c * 5f).ToString() : "";
        string now = c + "\t" + w + "\t" + s.Mission + "\t" + s.Title + "\t" + s.Count + "\t" + s.Seconds + "\t" + s.Deadline + "\t" + s.Radius + "\t" + s.PressureInterval + "\t" + s.Rules + "\t" + s.Operation + "\t" + s.Region + "\t" + s.Task + "\t" + BeachThreatPlan.Budget(c, w) + "\t" + string.Join(",", System.Array.ConvertAll(p, x => x.ToString())) + "\t" + hp;
        if (now == string.Join("\t", before))
        {
            passed++;
        }
        else
        {
            failed++;
            log.AppendLine("FAIL unexpected definition change " + c + "/" + w);
        }

        float expectedOverride = c == 7 && w == 3 ? 350f : c == 9 && w == 3 ? 375f : c == 17 && w == 2 ? 450f : 0f;
        if (s.DefenseHealth == expectedOverride)
        {
            passed++;
        }
        else
        {
            failed++;
            log.AppendLine("FAIL unexpected health override " + c + "/" + w);
        }
    }
}

return "passed=" + passed + " failed=" + failed + "; all 75 phases compared, only approved C7/3, C9/3, C17/2 duration and relay HP may differ.\n" + log;
