using System;

/// <summary>
/// Clearing a travel route creates room to explore; timed defense and scripted encounters keep their pressure.
/// </summary>
public static class BeachEncounterRhythm
{
    public static bool AllowsRepeat(BeachStageDefinition stage, int completedBatches, bool preserveScriptedPressure)
    {
        if (preserveScriptedPressure || stage == null || stage.Operation != BeachOperationKind.None) return true;
        int limit;
        switch (stage.Mission)
        {
            case BeachMissionType.Recover:
            case BeachMissionType.Deliver:
            case BeachMissionType.Sprint:
                limit = 2;
                break;
            case BeachMissionType.Secure:
            case BeachMissionType.Demolish:
                limit = 3;
                break;
            default:
                return true;
        }

        return completedBatches < limit;
    }

    public static float Interval(BeachStageDefinition stage)
    {
        float authored = stage != null && stage.PressureInterval > 0f ? stage.PressureInterval : 8f;
        if (stage == null || stage.Operation != BeachOperationKind.None) return Math.Max(4f, authored);
        switch (stage.Mission)
        {
            case BeachMissionType.Recover:
            case BeachMissionType.Deliver:
            case BeachMissionType.Sprint:
                return Math.Max(18f, authored);
            case BeachMissionType.Secure:
            case BeachMissionType.Demolish:
                return Math.Max(14f, authored);
            default:
                return Math.Max(4f, authored);
        }
    }
}
