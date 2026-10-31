using UnityEngine;

/// <summary>
/// Display-only snapshot of the mission's authoritative clock.
/// </summary>
public readonly struct BeachMissionWait
{
    public readonly string Caption;
    public readonly string BlockedBy;
    public readonly float Duration;
    public readonly float Remaining;
    public bool Visible => !string.IsNullOrEmpty(Caption) && Remaining > 0f;
    public bool Advancing => string.IsNullOrEmpty(BlockedBy);
    public float Progress => Duration > 0f ? Mathf.Clamp01(1f - Remaining / Duration) : 0f;

    public BeachMissionWait(string caption, float duration, float remaining, string blockedBy = null)
    {
        Caption = caption;
        Duration = Mathf.Max(0f, duration);
        Remaining = Mathf.Clamp(remaining, 0f, Duration);
        BlockedBy = blockedBy;
    }
}

public sealed partial class BeachChapterMission
{
    public BeachMissionWait Wait
    {
        get
        {
            if (!active || stage == null || ObjectiveComplete || !string.IsNullOrEmpty(FailureReason)) return default;
            if (combatScenario != null) return combatObjectiveArmed ? combatScenario.Wait : default;
            if (stage.Deadline > 0f)
            {
                return new BeachMissionWait("限时行动", stage.Deadline, stage.Deadline - objectiveClock);
            }
            if (InteractionInProgress)
            {
                return new BeachMissionWait(stage.Task == BeachTaskKind.RepairRoute ? "抢修装置" : stage.Task == BeachTaskKind.RelayTransfer ? "安装电池" : "联动节点",
                    InteractionSeconds, InteractionSeconds - taskHold, InteractionAdvancing ? null : "进度回退 · 靠近目标并按住互动");
            }
            if (gridWorking) return new BeachMissionWait("干扰主网", 2f, 2f - gridClock);
            if (repairActive) return new BeachMissionWait("修复装置", 3f, 3f - repairClock);
            if (craneActive) return new BeachMissionWait("操作起重机", 3f, 3f - craneClock);
            if (craneLowering && craneCargo != null)
            {
                float remaining = Vector3.Distance(craneCargo.position, craneLanding) / 4f;
                return new BeachMissionWait("货箱吊放", 1.25f, Mathf.Max(0.1f, remaining), remaining < 0.1f ? "请让出货箱落点" : null);
            }
            if (TaskActive)
            {
                if (stage.Task == BeachTaskKind.PreparedRoute)
                {
                    return new BeachMissionWait("占领通路信标", 4f, 4f - taskHold,
                        contested ? "先清除圈内敌人" : taskPoints.Count == 0 || !CloseTo(taskPoints[0]) ? "进入蓝圈后继续" : null);
                }
                if (stage.Task == BeachTaskKind.AutomaticExit && taskStarted && taskLaunch < stage.Seconds)
                {
                    bool inside = (townLayout == null || townLayout.Reached(player.position, RouteRegion)) && (refuge == null || !refuge.IsInWater);
                    return new BeachMissionWait("撤离出口启动", stage.Seconds, stage.Seconds - taskLaunch, inside ? null : "回到岸上撤离区后继续");
                }
                if (stage.Task == BeachTaskKind.Evacuation && taskStarted && taskLaunch < stage.Seconds)
                {
                    return new BeachMissionWait("保护撤离装置", stage.Seconds, stage.Seconds - taskLaunch);
                }
                if (stage.Task == BeachTaskKind.LinkedGates && taskIndex == 1)
                {
                    return new BeachMissionWait("联动窗口 · 启动节点 B", 20f, taskLaunch);
                }
                return default;
            }
            if (Escort != null) return Escort.Wait;
            if (operation != null) return default;
            if (missionType == BeachMissionType.Secure)
            {
                bool inside = player != null && Vector3.Distance(player.position, ObjectivePosition) <= stage.Radius;
                return new BeachMissionWait("占领信标", stage.Seconds, stage.Seconds - zoneClock,
                    contested ? "先清除圈内敌人" : !inside ? "进入蓝圈后继续" : null);
            }
            if (missionType == BeachMissionType.Defend || missionType == BeachMissionType.Survive)
            {
                return new BeachMissionWait(missionType == BeachMissionType.Defend ? "保护中继" : "区域生存", objectiveGoal,
                    objectiveGoal - objectiveClock, InTimedMissionArea() ? null : "回到目标区域后继续");
            }
            return default;
        }
    }
}
