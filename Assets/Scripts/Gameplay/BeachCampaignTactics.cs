using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Early chapters teach route preparation, extraction and a recoverable cargo window.
/// </summary>
public sealed partial class BeachChapterMission
{
    private Transform pilotRouteGate;
    private bool pilotCargoDropped;
    private Vector3 pilotCargoGround;
    private NavMeshPath pilotCargoPath;
    private float pilotGroundScan;

    private bool PilotTask => stage.Task == BeachTaskKind.PreparedRoute || stage.Task == BeachTaskKind.AutomaticExit || stage.Task == BeachTaskKind.CargoWindow;

    private string PilotTaskAction => stage.Task != BeachTaskKind.CargoWindow ? null : taskStarted ? "暂放货物 · 清路后再取" : pilotCargoDropped && CloseTo(taskPoints[0]) ? "拾起暂放货物" : null;

    private Vector3 PreparedCargoPoint => OperationPoint(2);

    private Vector3 PreparedGatePoint
    {
        get
        {
            var path = new NavMeshPath();
            Vector3 cargo = PreparedCargoPoint;
            if (NavMesh.CalculatePath(ProjectGround(stageOrigin), cargo, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete && path.corners.Length > 1)
            {
                Vector3 a = path.corners[path.corners.Length - 2];
                Vector3 b = path.corners[path.corners.Length - 1];
                return ProjectGround(Vector3.Lerp(a, b, 0.45f));
            }

            return ProjectGround(Vector3.Lerp(stageOrigin, cargo, 0.55f));
        }
    }

    private void BeginPilotTask()
    {
        pilotCargoDropped = false;
        pilotGroundScan = 0f;
        if (stage.Task == BeachTaskKind.PreparedRoute)
        {
            taskPoints.Add(OperationProp("relay-terminal", 0, "通路信标 · 清敌后占领，打开返程", false, false));
            pilotRouteGate = OperationProp("mission-cargo", 1, "待开启通路", true, false);
            pilotRouteGate.position = PreparedGatePoint;
        }
        else if (stage.Task == BeachTaskKind.AutomaticExit)
        {
            taskPoints.Add(OperationProp("route-beacon", 0, "撤离出口 · 自动启动", false, false));
            SpawnPreparedRouteCover();
        }
        else
        {
            taskPoints.Add(OperationProp("mission-cargo", 2, "关键物资 · 走近搬运", false, false));
            taskPoints.Add(OperationProp("supply-depot", 0, "交付点 · 可先清路", false, false));
            pilotCargoGround = taskPoints[0].position;
        }
    }

    private bool TryPilotTaskInteract()
    {
        if (stage.Task != BeachTaskKind.CargoWindow || ObjectiveComplete) return false;
        if (taskStarted)
        {
            taskStarted = false;
            pilotCargoDropped = true;
            RememberPilotCargoGround();
            taskPoints[0].position = pilotCargoGround;
            taskPoints[0].gameObject.SetActive(true);
            ShowTaskCargo(false);
            RefreshTask();
            return true;
        }

        if (!pilotCargoDropped || !CloseTo(taskPoints[0])) return false;
        PickUpPilotCargo();
        RefreshTask();
        return true;
    }

    private void PickUpPilotCargo()
    {
        taskStarted = true;
        pilotCargoDropped = false;
        taskPoints[0].gameObject.SetActive(false);
        ShowTaskCargo(true);
        BeachVfx.Play(BeachVfx.Cue.Collect, player.position + Vector3.up);
    }

    private void RememberPilotCargoGround()
    {
        if (pilotCargoPath == null)
        {
            pilotCargoPath = new NavMeshPath();
        }

        NavMeshHit ground;
        if (!NavMesh.SamplePosition(player.position, out ground, 1.5f, NavMesh.AllAreas) || refuge != null && refuge.WaterZone != null && !refuge.WaterZone.IsDryGround(ground.position, 1f) || !NavMesh.CalculatePath(taskPoints[1].position, ground.position, NavMesh.AllAreas, pilotCargoPath) || pilotCargoPath.status != NavMeshPathStatus.PathComplete)
        {
            return;
        }

        pilotCargoGround = ground.position;
    }

    private void TickPilotTask(float delta)
    {
        if (stage.Task == BeachTaskKind.PreparedRoute)
        {
            contested = false;
            foreach (var enemy in EnemyAI.ActiveEnemies)
            {
                if (enemy != null && enemy.gameObject.scene == gameObject.scene && enemy.State != EnemyAI.AIState.Dead && (enemy.transform.position - taskPoints[0].position).sqrMagnitude < 25f)
                {
                    contested = true;
                    break;
                }
            }

            bool occupying = CloseTo(taskPoints[0]) && !contested;
            taskHold = occupying ? taskHold + delta : Mathf.Max(0f, taskHold - delta * 0.35f);
            if (taskHold < 4f) return;
            if (pilotRouteGate != null)
            {
                pilotRouteGate.gameObject.SetActive(false);
            }

            taskIndex = 1;
            ObjectiveComplete = true;
            BeachVfx.Play(BeachVfx.Cue.Collect, taskPoints[0].position + Vector3.up);
            return;
        }

        if (stage.Task == BeachTaskKind.AutomaticExit)
        {
            if (townLayout == null || townLayout.Reached(player.position, RouteRegion))
            {
                taskStarted = true;
            }

            if (!taskStarted) return;
            if ((townLayout == null || townLayout.Reached(player.position, RouteRegion)) && (refuge == null || !refuge.IsInWater))
            {
                taskLaunch = Mathf.Min(stage.Seconds, taskLaunch + delta);
            }

            if (taskLaunch >= stage.Seconds && CloseTo(taskPoints[0]))
            {
                ObjectiveComplete = true;
            }

            return;
        }

        if (!taskStarted && !pilotCargoDropped && CloseTo(taskPoints[0]))
        {
            PickUpPilotCargo();
        }

        if (taskStarted && (pilotGroundScan -= delta) <= 0f)
        {
            RememberPilotCargoGround();
            pilotGroundScan = 0.25f;
        }

        if (taskStarted && CloseTo(taskPoints[1]))
        {
            ShowTaskCargo(false);
            taskStarted = false;
            taskIndex = 1;
            ObjectiveComplete = true;
            BeachVfx.Play(BeachVfx.Cue.Collect, taskPoints[1].position + Vector3.up);
        }
    }

    private void RefreshPilotTask()
    {
        if (stage.Task == BeachTaskKind.PreparedRoute)
        {
            ObjectivePosition = taskPoints[0].position;
            ObjectiveStatus = contested ? "通路信标 · 清除圈内敌人再开路" : "占领通路信标 " + Mathf.CeilToInt(Mathf.Max(0f, 4f - taskHold)) + "s · 下一段直接沿此路返程";
        }
        else if (stage.Task == BeachTaskKind.AutomaticExit)
        {
            ObjectivePosition = taskPoints[0].position;
            ObjectiveStatus = !taskStarted ? "前往撤离区 · 到达后自动启动" : taskLaunch < stage.Seconds ? "岸上出口启动 " + Mathf.CeilToInt(stage.Seconds - taskLaunch) + "s · 停火换位，离岸暂停" : "出口已开 · 到蓝标撤离，尾敌可甩开";
        }
        else
        {
            ObjectivePosition = taskPoints[taskStarted ? 1 : 0].position;
            ObjectiveStatus = taskStarted ? "携物资送往蓝标 · 可互动暂放，再清路" : pilotCargoDropped ? "物资已暂放 · 清路后互动取回" : "侧击盾卫打开窗口 · 走近蓝箱取货";
        }

        if (beacon != null)
        {
            beacon.Show(ObjectivePosition, ObjectiveStatus);
        }
    }

    private void SpawnPreparedRouteCover()
    {
        if (chapter.Id != 1 || stageWave < 2) return;
        Vector3 point = PreparedGatePoint;
        Vector3 heading = PreparedCargoPoint - stageOrigin;
        heading.y = 0f;
        if (heading.sqrMagnitude < 0.1f)
        {
            heading = Vector3.forward;
        }

        Vector3 side = Vector3.Cross(Vector3.up, heading.normalized);
        for (int i = 0; i < 2; i++)
        {
            Vector3 desired = point + side * (i == 0 ? -3f : 3f);
            NavMeshHit ground;
            if (!NavMesh.SamplePosition(desired, out ground, 1f, NavMesh.AllAreas)) continue;
            // Cover remains beside the opened line; the cargo and minimum through-route stay clear.
            Vector3 offset = ground.position - point;
            offset.y = 0f;
            if (Mathf.Abs(Vector3.Dot(offset, side)) < 2.5f) continue;
            var cover = OperationProp("mission-cargo", 1, "已开通路 · 侧翼掩体", true, false);
            objectiveObjects.Remove(cover.gameObject);
            cover.position = ground.position;
            cover.rotation = Quaternion.LookRotation(heading.normalized);
        }
    }
}
