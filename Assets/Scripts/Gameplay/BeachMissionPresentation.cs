using UnityEngine;

/// <summary>
/// A read-only view of the current action. Countdown and health changes do not advance Step.
/// </summary>
public readonly struct BeachMissionPrompt
{
    public readonly string Action;
    public readonly string Target;
    public readonly string Progress;
    public readonly int Step;

    public BeachMissionPrompt(string action, string target, string progress, int step = 0)
    {
        Action = action;
        Target = target;
        Progress = progress;
        Step = step;
    }
}

public sealed partial class BeachChapterMission
{
    public BeachMissionPrompt Prompt
    {
        get
        {
            var prompt = CurrentPrompt;
            var wait = Wait;
            if (!wait.Visible) return prompt;
            if (stage.Deadline > 0f)
            {
                string progress = string.IsNullOrEmpty(prompt.Progress) ? "限时行动" : "限时 · " + prompt.Progress;
                return new BeachMissionPrompt(prompt.Action, prompt.Target, progress, prompt.Step);
            }
            if (!wait.Advancing)
            {
                return new BeachMissionPrompt(wait.BlockedBy, prompt.Target, prompt.Progress, prompt.Step);
            }
            if (gridWorking || repairActive || craneActive || craneLowering || Escort != null && Escort.Wait.Visible)
            {
                return new BeachMissionPrompt(wait.Caption, prompt.Target, prompt.Progress, prompt.Step);
            }
            return prompt;
        }
    }

    private BeachMissionPrompt CurrentPrompt
    {
        get
        {
            if (stage == null) return default;
            if (combatScenario != null) return CombatPrompt;
            // Elimination still requires the enemies to be cleared after visiting its region.
            if (ObjectiveComplete && missionType != BeachMissionType.Eliminate)
            {
                return new BeachMissionPrompt("目标完成", "下一阶段", "选择强化后继续", int.MaxValue);
            }

            if (TaskActive) return TaskPrompt;
            if (operation != null) return OperationPrompt;
            int step = objectiveCount * 4 + (cargoCarried ? 1 : 0);
            string progress = "已完成 " + objectiveCount + "/" + objectiveGoal;
            switch (missionType)
            {
                case BeachMissionType.Recover:
                    return new BeachMissionPrompt("走近蓝箱自动回收", "任务补给箱", progress, step);
                case BeachMissionType.Demolish:
                    return new BeachMissionPrompt("射击摧毁蓝色设施", "敌方设施", progress, step);
                case BeachMissionType.Secure:
                    return new BeachMissionPrompt(contested ? "先清除蓝圈内敌人" : "进入蓝圈并守住", "信标 " + Mathf.Min(objectiveCount + 1, objectiveGoal),
                        progress, step);
                case BeachMissionType.Deliver:
                    return new BeachMissionPrompt(cargoCarried ? "把物资送回蓝色仓库" : "走近蓝箱拾取物资", cargoCarried ? "转运仓库" : "任务货箱",
                        progress + (IsExplosiveCargo ? " · 携带时无法冲刺" : ""), step);
                case BeachMissionType.Defend:
                    return new BeachMissionPrompt("保护蓝色中继", "中继装置",
                        defenseHealth != null ? "耐久 " + Mathf.CeilToInt(defenseHealth.CurrentHealth) : "", step);
                case BeachMissionType.Survive:
                    return new BeachMissionPrompt("留在目标区域内生存", "生存区域", "", step);
                case BeachMissionType.Sprint:
                    return new BeachMissionPrompt("依次穿过蓝色路标", "撤离路标 " + Mathf.Min(objectiveCount + 1, objectiveGoal), progress, step);
                case BeachMissionType.Escort:
                    return new BeachMissionPrompt(Escort != null && !Escort.RequiresCloseEscort ? "保护灯塔补给船" : "沿蓝色岸线跟随船只",
                        "护送岸线", Escort != null ? Escort.Status : "前往码头接船",
                        Escort != null ? Escort.CompletedStops : 0);
                default:
                    bool boss = chapter != null && chapter.BossTier > 0;
                    return new BeachMissionPrompt(boss ? "瞄准并击败首领" : RequiresRegionVisit && !ObjectiveComplete ? "前往蓝色路标并清敌" : "清除本区域全部敌人",
                        boss ? "区域首领" : RequiresRegionVisit && !ObjectiveComplete ? "目标区域" : "剩余敌人", boss ? "护卫无需全部击杀" : "", ObjectiveComplete ? 1 : 0);
            }
        }
    }

    private BeachMissionPrompt TaskPrompt
    {
        get
        {
            int step = taskIndex * 4 + (taskStarted ? 1 : 0) + (pilotCargoDropped ? 2 : 0);
            string hold = InteractionInProgress ? " · " + InteractionCaption + " " + Mathf.FloorToInt(InteractionProgress * 100f) + "%" : "";
            switch (stage.Task)
            {
                case BeachTaskKind.PreparedRoute:
                    return new BeachMissionPrompt(contested ? "先清除信标圈内敌人" : "进入蓝圈占领通路信标", "通路信标", "", step);
                case BeachTaskKind.AutomaticExit:
                    return new BeachMissionPrompt(!taskStarted ? "前往蓝色撤离区" : taskLaunch < stage.Seconds ? "留在蓝色撤离区内等待启动" : "出口已开 · 走到蓝色路标", "撤离出口",
                        !taskStarted ? "到达后自动启动" : taskLaunch < stage.Seconds ? "出口正在启动" : "无需清空尾敌", step + (taskStarted && taskLaunch >= stage.Seconds ? 2 : 0));
                case BeachTaskKind.CargoWindow:
                    return new BeachMissionPrompt(taskStarted ? "把物资送到蓝色交付点" : pilotCargoDropped ? "靠近物资并点击互动取回" : "走近蓝箱拾取关键物资",
                        taskStarted ? "物资交付点" : "关键物资", taskStarted ? "携带中 · 可互动暂放清路" : pilotCargoDropped ? "物资已暂放 · 可清路后再取" : "侧击盾卫打开取货窗口", step);
                case BeachTaskKind.RelayTransfer:
                    return new BeachMissionPrompt(taskIndex % 2 == 0 ? "走近电池并点击互动拾取" : "靠近供电站并按住安装",
                        taskIndex % 2 == 0 ? "供电电池" : "浮标供电站", "已供电 " + taskIndex / 2 + "/2" + hold, step);
                case BeachTaskKind.RepairRoute:
                    return new BeachMissionPrompt("靠近控制装置并按住抢修", taskIndex == 0 ? "街口控制装置" : "桥梁通路控制", "已抢修 " + taskIndex + "/2" + hold, step);
                case BeachTaskKind.BridgeEscape:
                    return new BeachMissionPrompt("沿蓝色路标穿过潮汐桥", "桥梁路标 " + (taskIndex + 1), "已通过 " + taskIndex + "/" + taskPoints.Count, step);
                case BeachTaskKind.Evacuation:
                    return new BeachMissionPrompt(!taskStarted ? "靠近装置并点击互动启动" : taskLaunch < stage.Seconds ? "保护撤离装置" : "前往已开启的撤离出口",
                        taskStarted && taskLaunch >= stage.Seconds ? "撤离出口" : "撤离装置",
                        !taskStarted ? "启动后保护装置" : taskLaunch < stage.Seconds ? "出口正在启动"
                        + (taskFacility != null ? " · 耐久 " + Mathf.CeilToInt(taskFacility.CurrentHealth) : "") : "出口已开 · 立即撤离", step + (taskStarted && taskLaunch >= stage.Seconds ? 2 : 0));
                case BeachTaskKind.AlarmReturn:
                    return new BeachMissionPrompt(taskStarted ? "携情报沿原路撤离" : "靠近货舱并点击互动取情报", taskStarted ? "返程出口" : "情报货舱", taskStarted ? "已取得情报 · 警报已触发" : "先观察返程路线", step);
                case BeachTaskKind.LureCrossing:
                    return new BeachMissionPrompt(taskStarted ? "赶往侧翼并点击互动开路" : "靠近信号器并点击互动启动", taskStarted ? "侧翼通路" : "诱敌信号器", taskStarted ? "敌群已被引开" : "启动后绕过正面敌群", step);
                case BeachTaskKind.LinkedGates:
                    return new BeachMissionPrompt("靠近节点 " + (taskIndex == 0 ? "A" : "B") + " 并按住联动", "联动节点 " + (taskIndex == 0 ? "A" : "B"),
                        (taskIndex == 0 ? "先 A 后 B" : "在窗口结束前启动 B") + hold, step);
                case BeachTaskKind.SupportChoice:
                    return new BeachMissionPrompt(taskStarted ? "沿蓝色路标撤离" : "靠近支援点并点击互动选择", taskStarted ? "撤离路标" : "支援选择点",
                        taskStarted ? "已取得支援" : chapter != null && chapter.Id == 20 ? "左：弹药 · 右：切断治疗" : "左：情报弹药 · 右：治疗防护", step);
                case BeachTaskKind.BeamCircuit:
                    return new BeachMissionPrompt("射击或引导光束击毁节点", "能量节点 " + (taskIndex + 1), "已断开 " + taskIndex + "/2", step);
                case BeachTaskKind.TidalFork:
                    return new BeachMissionPrompt(taskStarted ? "前往蓝色汇合路标" : "选择一座桥并穿过", taskStarted ? "汇合路标" : "过桥路线", taskStarted ? "已过桥" : "主桥 / 海侧桥任选", step);
                default:
                    return new BeachMissionPrompt("前往蓝色目标", "任务目标", CompactStatus, step);
            }
        }
    }

    private BeachMissionPrompt OperationPrompt
    {
        get
        {
            int step = (operation.Carrying ? 1 : 0) + (operation.CommanderDown ? 2 : 0);
            if (UsesTacticalMedicine)
            {
                return new BeachMissionPrompt(operation.Carrying ? "把药箱送回救护站" : "前往仓库拾取药箱", operation.Carrying ? "救护站" : "药箱仓库", "指挥站与吊机可提供支援", step);
            }

            switch (operation.Kind)
            {
                case BeachOperationKind.BeamLesson:
                case BeachOperationKind.Capacitor:
                    return new BeachMissionPrompt("射击摧毁光束炮台", "光束炮台", "已摧毁 " + (operation.Kind == BeachOperationKind.Capacitor ? 1 : 0) + "/2", step);
                case BeachOperationKind.Commander:
                case BeachOperationKind.RemainingTower:
                    return new BeachMissionPrompt("追击并击败据点指挥官", "据点指挥官", "护卫无需全部击杀", step);
                case BeachOperationKind.Courier:
                    return new BeachMissionPrompt(operation.CommanderDown ? "走近掉落情报自动回收" : "追击并击败通信官", operation.CommanderDown ? "掉落情报" : "通信官", "无需清空护卫", step);
                case BeachOperationKind.Medicine:
                    return new BeachMissionPrompt(operation.Carrying ? "把药箱送到救护站" : "走近药箱自动拾取", operation.Carrying ? "救护站" : "任务药箱", operation.Carrying ? "药箱已拾取" : "药箱待回收", step);
                case BeachOperationKind.Intercept:
                case BeachOperationKind.RescueSignal:
                    return new BeachMissionPrompt("保护救护站并拦截敌人", "救护站", "已拦截 " + operation.Interceptions + "/" + operation.RequiredInterceptions + " · 耐久 " + Mathf.CeilToInt(operation.StationIntegrity) + "%", step);
                case BeachOperationKind.TowerChoice:
                    string target = "主网接口";
                    for (int i = 0; i < gridInterfaces.Length; i++)
                    {
                        if (gridInterfaces[i] != null && (gridInterfaces[i].position - ObjectivePosition).sqrMagnitude < 0.1f)
                        {
                            target = i == 0 ? "炮击主网接口" : "增援主网接口";
                        }
                    }
                    return new BeachMissionPrompt("靠近主网接口并点击互动", target, "唯一充能 · 炮击 / 增援二选一", step);
                case BeachOperationKind.InstallationCore:
                    return new BeachMissionPrompt("射击摧毁据点核心", "据点核心", "摧毁核心即可推进", step);
                default:
                    return new BeachMissionPrompt("瞄准并击败岛心巨龙", "岛心巨龙", "压低首领生命推进阶段", step);
            }
        }
    }
}
