/// <summary>
/// Read-only instructions for the current mission state, shown while paused.
/// </summary>
public sealed partial class BeachChapterMission
{
    public string ObjectiveHelp
    {
        get
        {
            if (stage == null) return "";
            if (combatScenario != null)
            {
                return stage.CombatObjective == BeachCombatObjectiveKind.DualRelayDefense
                    ? "拦截分别攻击两座中继的敌人；可维修两次，任一中继被毁即失败。"
                    : stage.CombatObjective == BeachCombatObjectiveKind.ConvoyIntercept
                        ? "射击运输车，击毁侧面引擎可以减速；车辆抵达出口即失败。"
                        : "充能时射击橙色弱点打断炮击，冷却时攻击金色核心；友方中继被毁即失败。";
            }
            if (ObjectiveComplete && missionType != BeachMissionType.Eliminate)
            {
                return "当前目标已经完成。按屏幕上的结算或强化提示继续。";
            }

            if (TaskActive) return TaskHelp;
            if (operation != null) return OperationHelp;
            switch (missionType)
            {
                case BeachMissionType.Secure:
                    return "跟随目标标记找到信标，站进蓝圈。圈内有敌人时先清敌，再留在圈内等待占领完成。";
                case BeachMissionType.Recover:
                    return "跟随标记找到蓝色补给箱，走近就会自动回收。回收后继续找下一个标记，不用清空全部敌人。";
                case BeachMissionType.Demolish:
                    return "跟随标记找到蓝色目标设施，瞄准并射击，直到设施被摧毁。打敌人不会代替设施进度。";
                case BeachMissionType.Deliver:
                    return IsExplosiveCargo ? "把物资送到标记的蓝色仓库。携带时不能冲刺，可先清路再送货。" : cargoCarried
                        ? "物资已拿到，跟随新的目标标记送回蓝色仓库。走近交付点后，再去搬下一箱。"
                        : "跟随标记找到蓝色货箱，走近会自动拿起物资。拿到后，目标标记会改为交付仓库。";
                case BeachMissionType.Defend:
                    return "留在中继附近的蓝色范围内，清掉靠近的敌人。保护到倒计时结束，中继被摧毁会失败。";
                case BeachMissionType.Survive:
                    return "留在目标标记附近，躲开敌人与地面预警，撑到倒计时结束。";
                case BeachMissionType.Sprint:
                    return "沿目标标记依次穿过蓝色路标，经过一个就会指向下一个。以赶路为主，不必停下清空敌人。";
                case BeachMissionType.Escort:
                    return "沿蓝色岸线跟着船走，清理沿途威胁。船受损时靠近并使用维修操作，再继续护送。";
                default:
                    return chapter != null && chapter.BossTier > 0
                        ? "瞄准首领攻击，留意地面预警并及时躲避。降低首领生命值来推进战斗。"
                        : "先到达蓝色目标区域，再清理剩余敌人。没有任务标记时，按提示中的敌人方位寻找尾敌。";
            }
        }
    }

    private string TaskHelp
    {
        get
        {
            switch (stage.Task)
            {
                case BeachTaskKind.PreparedRoute:
                    return "跟随标记进入通路信标的蓝圈，清除圈内敌人并守住。占领后，下一处通路会成为新目标。";
                case BeachTaskKind.AutomaticExit:
                    if (taskStarted && taskLaunch >= stage.Seconds) return "出口已打开，跟随撤离标记离开，不用清空追兵。";
                    return !taskStarted ? "走进标记的撤离区会自动开始启动，不用点击装置。随后留在撤离区，等出口打开。"
                        : "留在蓝色撤离区等待启动；出口打开后跟随新标记离开，无需清空追兵。";
                case BeachTaskKind.CargoWindow:
                    return taskStarted ? "跟随交付标记把物资送到目的地。需要先清路时，可用互动暂放物资，再靠近互动取回。"
                        : pilotCargoDropped ? "物资已暂放，跟随标记回到物资旁，点击互动取回后继续交付。"
                        : "找到蓝色关键物资并走近拾取。留意盾卫，从侧面寻找安全的取货机会。";
                case BeachTaskKind.RelayTransfer:
                    return taskIndex % 2 == 0 ? "跟随标记找到供电电池，靠近后点击互动拾取。拿到后，标记会转向供电站。"
                        : "把电池带到标记的供电站，靠近后按住互动直到安装完成；松开会中断本次操作。";
                case BeachTaskKind.RepairRoute:
                    return "跟随标记找到控制装置，靠近后按住互动进行抢修。完成当前装置，再前往下一处。";
                case BeachTaskKind.BridgeEscape:
                    return "沿目标路标向前穿过潮汐桥。追兵会持续到来，优先赶路和躲避预警。";
                case BeachTaskKind.Evacuation:
                    if (taskStarted && taskLaunch >= stage.Seconds) return "出口已打开，跟随新的撤离标记离开。";
                    return !taskStarted ? "找到撤离装置，靠近后点击互动启动。启动后保护装置，等待出口打开。"
                        : "保护撤离装置撑过启动倒计时；出口打开后，立刻跟随新标记离开。";
                case BeachTaskKind.AlarmReturn:
                    return taskStarted ? "情报已取得，沿目标标记撤离。警报已经触发，优先通过返程路线。"
                        : "先找到标记的情报货舱，靠近后点击互动取情报。留意返程路线，拿到后需要撤离。";
                case BeachTaskKind.LureCrossing:
                    return taskStarted ? "敌群已被引开，赶到标记的侧翼通路，靠近后点击互动开路。"
                        : "找到信号器，靠近后点击互动引开敌群，再按新标记绕到侧翼。";
                case BeachTaskKind.LinkedGates:
                    return taskIndex == 0 ? "先到节点A，靠近后按住互动联动。完成后尽快前往节点B。"
                        : "跟随标记赶到节点B，倒计时结束前靠近并按住互动完成联动。";
                case BeachTaskKind.SupportChoice:
                    return taskStarted ? "支援已取得，接下来沿蓝色路标撤离，不用停下清空敌人。"
                        : "按目标标记靠近一处支援点，点击互动作出选择。选择后跟随新的撤离标记。";
                case BeachTaskKind.BeamCircuit:
                    return "找到标记的能量节点，射击或引导光束将其击毁。完成两个节点后继续前进。";
                case BeachTaskKind.TidalFork:
                    return taskStarted ? "已经过桥，沿目标标记前往汇合路标。"
                        : "主桥和海侧桥任选一条，穿过后跟随标记到汇合处。";
                default:
                    return "跟随目标标记前进，按当前动作完成这一步。";
            }
        }
    }

    private string OperationHelp
    {
        get
        {
            if (UsesTacticalMedicine)
            {
                return operation.Carrying ? "药箱已拿到，跟随标记送回救护站。沿途可利用指挥站与吊机提供支援。"
                    : "先跟随标记到药箱仓库，拿到药箱后送回救护站。指挥站与吊机可提供支援。";
            }

            switch (operation.Kind)
            {
                case BeachOperationKind.BeamLesson:
                case BeachOperationKind.Capacitor:
                    return "跟随标记找到光束炮台，瞄准并射击摧毁。完成后按新的目标标记继续。";
                case BeachOperationKind.Commander:
                case BeachOperationKind.RemainingTower:
                    return "按目标标记追上据点指挥官并集中攻击。击败指挥官即可推进，不必消灭所有护卫。";
                case BeachOperationKind.Courier:
                    return operation.CommanderDown ? "通信官已被击败，走近标记的掉落情报会自动回收。"
                        : "追上并击败标记的通信官，再走近回收掉落情报。无需清空护卫。";
                case BeachOperationKind.Medicine:
                    return operation.Carrying ? "药箱已经拿到，跟随新标记把它送到救护站。"
                        : "跟随标记找到任务药箱，走近自动拾取，再送到救护站。";
                case BeachOperationKind.Intercept:
                case BeachOperationKind.RescueSignal:
                    return "在救护站附近拦截来袭敌人，同时留意救护站耐久。完成提示中的拦截数量来推进。";
                case BeachOperationKind.TowerChoice:
                    return "只有一份充能，炮击与增援主网二选一。靠近所选接口点击互动；射毁本地装置只会解除本区威胁。";
                case BeachOperationKind.InstallationCore:
                    return "跟随标记找到据点核心，瞄准并射击摧毁。核心被摧毁后即可推进。";
                default:
                    return "瞄准岛心巨龙攻击，躲开地面预警。压低首领生命值来推进阶段。";
            }
        }
    }
}
