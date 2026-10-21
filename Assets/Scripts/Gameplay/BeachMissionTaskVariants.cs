using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Small task modules create distinct decisions without replacing movement, weapons or progression.
/// </summary>
public sealed partial class BeachChapterMission
{
    private LineRenderer taskLink;
    private GameObject taskCargoView;
    private float tideClock;
    private float tideWarning;
    private int tideLane;

    private bool HasTaskVariant => stage != null && stage.Task >= BeachTaskKind.RelayTransfer && stage.Task <= BeachTaskKind.TidalFork;

    private int TaskNearPoint
    {
        get
        {
            for (int i = 0; i < taskPoints.Count; i++)
            {
                if (taskPoints[i].gameObject.activeSelf && CloseTo(taskPoints[i])) return i;
            }

            return -1;
        }
    }

    private string TaskVariantAction
    {
        get
        {
            int near = TaskNearPoint;
            if (near < 0) return null;
            switch (stage.Task)
            {
                case BeachTaskKind.RelayTransfer:
                    return near != taskIndex ? null : taskIndex % 2 == 0 ? "拾取供电电池" : taskWorking ? InteractionCaption : "按住安装电池";
                case BeachTaskKind.AlarmReturn:
                    return !taskStarted && near == 0 ? "开舱取出情报" : null;
                case BeachTaskKind.LureCrossing:
                    return near == 0 ? "启动诱敌信号" : taskStarted ? "解锁侧翼通路" : null;
                case BeachTaskKind.LinkedGates:
                    return near == taskIndex ? taskWorking ? InteractionCaption : "按住联动节点" : null;
                case BeachTaskKind.SupportChoice:
                    return !taskStarted && near < 2 ? near == 0 ? "选择情报与弹药" : "选择治疗与防护" : null;
                default:
                    return null;
            }
        }
    }

    private bool BeginTaskVariant()
    {
        if (!HasTaskVariant) return false;
        switch (stage.Task)
        {
            case BeachTaskKind.TidalFork:
                tideClock = tideWarning = 0f;
                tideLane = 0;
                foreach (var point in new[] {
                    new Vector3(26, -12, -1),
                    new Vector3(77, -12, -1),
                    new Vector3(27, -10, 20)
                })
                {
                    var marker = OperationProp(
                        "route-beacon",
                        0,
                        taskPoints.Count == 2 ? "汇合路标" : taskPoints.Count == 0 ? "主桥路线" : "海侧桥路线",
                        false,
                        false
                    );
                    NavMeshHit ground;
                    if (NavMesh.SamplePosition(point, out ground, 3f, NavMesh.AllAreas))
                    {
                        marker.position = ground.position;
                    }
                    else
                    {
                        FailureReason = "潮汐桥路线不可达";
                    }

                    taskPoints.Add(marker);
                }

                taskPoints[2].gameObject.SetActive(false);
                break;
            case BeachTaskKind.RelayTransfer:
                for (int i = 0; i < 4; i++)
                {
                    taskPoints.Add(OperationProp(
                        i % 2 == 0 ? "mission-cargo" : "relay-terminal",
                        i * 2,
                        i % 2 == 0 ? "供电电池" : "浮标供电站",
                        false,
                        false
                    ));
                }

                break;
            case BeachTaskKind.AlarmReturn:
                taskPoints.Add(OperationProp("mission-cargo", 3, "密舱情报 · 开启会触发警报", false, false));
                taskPoints.Add(OperationProp("route-beacon", 0, "原路撤离", false, false));
                NavMeshHit start;
                if (NavMesh.SamplePosition(player.position, out start, 2f, NavMesh.AllAreas))
                {
                    taskPoints[1].position = start.position;
                }

                taskPoints[1].gameObject.SetActive(false);
                break;
            case BeachTaskKind.LureCrossing:
                taskPoints.Add(OperationProp("relay-terminal", 1, "诱敌信号 · 引开普通敌群", false, false));
                var lureHP = taskPoints[0].gameObject.AddComponent<Health>();
                lureHP.SetEncounterMaxHealth(10000f);
                lureHP.SetMissionDamageGate(() => false);
                var lureBody = taskPoints[0].gameObject.AddComponent<CapsuleCollider>();
                lureBody.height = 1.8f;
                lureBody.radius = 0.4f;
                lureBody.center = Vector3.up * 0.9f;
                taskPoints.Add(OperationProp("route-beacon", 6, "侧翼通路控制", false, false));
                break;
            case BeachTaskKind.LinkedGates:
                taskPoints.Add(OperationProp("relay-terminal", 0, "压力节点 A", false, false));
                taskPoints.Add(OperationProp("relay-terminal", 2, "压力节点 B", false, false));
                break;
            case BeachTaskKind.SupportChoice:
                taskPoints.Add(OperationProp("mission-cargo", 0, chapter.Id == 20 ? "弹药补给" : "情报与弹药", false, false));
                taskPoints.Add(OperationProp(
                    chapter.Id == 20 ? "relay-terminal" : "medical-case",
                    3,
                    chapter.Id == 20 ? "切断治疗支援" : "治疗与防护",
                    false,
                    false
                ));
                taskPoints.Add(OperationProp("route-beacon", 6, "撤离路标", false, false));
                taskPoints[2].gameObject.SetActive(false);
                break;
            case BeachTaskKind.BeamCircuit:
                for (int i = 0; i < 2; i++)
                {
                    int node = i;
                    var target = OperationProp("enemy-generator", i * 3, "能量节点 " + (i + 1) + " · 光束或枪械破解", true, true);
                    taskPoints.Add(target);
                    var hp = target.gameObject.AddComponent<Health>();
                    hp.SetEncounterMaxHealth(80f);
                    hp.SetMissionDamageGate(() => active && !pressureRelieved && taskIndex == node);
                    hp.OnDeath += () => TaskCircuitDestroyed(node);
                }

                beamCooldown = 1f;
                break;
        }

        if (stage.Task == BeachTaskKind.LinkedGates || stage.Task == BeachTaskKind.BeamCircuit)
        {
            taskLink = OperationLine("节点能量连接", missionRoot.transform, Color.cyan, 0.12f);
            taskLink.positionCount = 2;
            taskLink.SetPosition(0, taskPoints[0].position + Vector3.up);
            taskLink.SetPosition(1, taskPoints[1].position + Vector3.up);
        }

        return true;
    }

    private bool TryTaskVariantInteract()
    {
        if (string.IsNullOrEmpty(TaskVariantAction) || taskWorking) return false;
        int near = TaskNearPoint;
        switch (stage.Task)
        {
            case BeachTaskKind.RelayTransfer:
                if (taskIndex % 2 == 0)
                {
                    taskPoints[taskIndex].gameObject.SetActive(false);
                    taskIndex++;
                    ShowTaskCargo(true);
                }
                else
                {
                    taskWorking = true;
                    taskHold = 0f;
                }

                break;
            case BeachTaskKind.AlarmReturn:
                taskStarted = true;
                taskPoints[0].gameObject.SetActive(false);
                taskPoints[1].gameObject.SetActive(true);
                ShowTaskCargo(true);
                enemies.TryAddMissionPressure(2);
                break;
            case BeachTaskKind.LureCrossing:
                if (near == 0)
                {
                    taskStarted = true;
                    foreach (var enemy in EnemyAI.ActiveEnemies)
                    {
                        if (enemy != null && enemy.gameObject.scene == gameObject.scene && (enemy.transform.position - taskPoints[0].position).sqrMagnitude < 576f)
                        {
                            enemy.TryDecoy(taskPoints[0], Time.time + 7f);
                        }
                    }
                }
                else
                {
                    ObjectiveComplete = true;
                }

                break;
            case BeachTaskKind.LinkedGates:
                taskWorking = true;
                taskHold = 0f;
                break;
            case BeachTaskKind.SupportChoice:
                taskStarted = true;
                taskIndex = near;
                taskPoints[0].gameObject.SetActive(false);
                taskPoints[1].gameObject.SetActive(false);
                taskPoints[2].gameObject.SetActive(true);
                if (near == 0 && combat != null)
                {
                    combat.AddReserveAmmo(40);
                }
                else
                {
                    playerHealth.Heal(30f);
                    playerHealth.GiveShield(30f, 6f);
                    if (chapter.Id == 20)
                    {
                        operationCampaign |= 4;
                    }
                }

                break;
        }

        if (ObjectiveComplete)
        {
            RelievePressure();
        }

        RefreshTask();
        return true;
    }

    private void TickTaskVariant(float delta)
    {
        if (stage.Task == BeachTaskKind.TidalFork)
        {
            if (!taskStarted && (CloseTo(taskPoints[0]) || CloseTo(taskPoints[1])))
            {
                taskStarted = true;
                taskPoints[0].gameObject.SetActive(false);
                taskPoints[1].gameObject.SetActive(false);
                taskPoints[2].gameObject.SetActive(true);
            }

            if (taskStarted && CloseTo(taskPoints[2]))
            {
                ObjectiveComplete = true;
                return;
            }

            tideClock += delta;
            Vector3 hazard = GroundOperationPoint(new Vector3(tideLane == 0 ? 26 : 77, -12, -10));
            if (tideWarning > 0f)
            {
                tideWarning -= delta;
                if (tideWarning <= 0f)
                {
                    if (BeachBossController.PulseHits(player.position, hazard, 3.5f))
                    {
                        playerHealth.TakeDamage(16f);
                    }

                    BeachVfx.Play(BeachVfx.Cue.Water, hazard);
                    HideOperationWarnings();
                    tideLane = 1 - tideLane;
                }
            }
            else if (tideClock >= 12f)
            {
                tideClock = 0f;
                tideWarning = 1.6f;
                BeachAttackWarning.Show(ref operationWarning, missionRoot.transform, hazard, 3.5f, true);
            }
        }

        if (stage.Task == BeachTaskKind.AlarmReturn && taskStarted && CloseTo(taskPoints[1]) || stage.Task == BeachTaskKind.SupportChoice && taskStarted && CloseTo(taskPoints[2]))
        {
            ObjectiveComplete = true;
        }

        if (stage.Task == BeachTaskKind.LinkedGates && taskIndex == 1)
        {
            taskLaunch -= delta;
            if (taskLaunch <= 0f)
            {
                taskIndex = 0;
                taskWorking = taskAdvancing = false;
                taskHold = 0f;
                taskPoints[0].gameObject.SetActive(true);
            }
        }

        if (taskWorking)
        {
            if (TickInteractionHold(delta))
            {
                taskPoints[taskIndex].gameObject.SetActive(false);
                taskIndex++;
                taskWorking = taskAdvancing = false;
                taskHold = 0f;
                if (stage.Task == BeachTaskKind.RelayTransfer)
                {
                    ShowTaskCargo(false);
                }

                if (taskIndex == taskPoints.Count)
                {
                    ObjectiveComplete = true;
                }
                else if (stage.Task == BeachTaskKind.LinkedGates)
                {
                    taskLaunch = 20f;
                }
            }
        }

        if (stage.Task == BeachTaskKind.BeamCircuit && !ObjectiveComplete)
        {
            beamCooldown -= delta;
            if (operationStrike.Phase == BeachStrikePhase.Idle && beamCooldown <= 0f)
            {
                operationStrike.Begin(GroundOperationPoint(player.position), 1.4f);
            }

            operationStrike.Tick(delta, GroundOperationPoint(player.position));
            if (operationStrike.Phase == BeachStrikePhase.Tracking || operationStrike.Phase == BeachStrikePhase.Locked)
            {
                BeachAttackWarning.Show(
                    ref operationWarning,
                    missionRoot.transform,
                    operationStrike.Point,
                    2.5f,
                    operationStrike.Phase == BeachStrikePhase.Locked
                );
            }

            if (operationStrike.Phase == BeachStrikePhase.Released)
            {
                Vector3 point = operationStrike.Point;
                if (BeachBossController.PulseHits(player.position, point, 2.5f))
                {
                    playerHealth.TakeDamage(14f);
                }

                for (int i = 0; i < taskPoints.Count; i++)
                {
                    if (taskPoints[i].gameObject.activeSelf && Vector3.ProjectOnPlane(taskPoints[i].position - point, Vector3.up).sqrMagnitude <= 6.25f)
                    {
                        taskPoints[i].GetComponent<Health>().TakeDamage(40f);
                    }
                }

                BeachVfx.Play(BeachVfx.Cue.ArtilleryBurst, point);
                operationStrike.Cancel();
                HideOperationWarnings();
                beamCooldown = 4f;
            }
        }
    }

    private void TaskCircuitDestroyed(int node)
    {
        if (node != taskIndex || ObjectiveComplete) return;
        taskPoints[node].gameObject.SetActive(false);
        taskIndex++;
        if (taskIndex == taskPoints.Count)
        {
            ObjectiveComplete = true;
            RelievePressure();
        }

        if (taskLink != null)
        {
            taskLink.enabled = !ObjectiveComplete;
        }

        RefreshTask();
    }

    private void RefreshTaskVariant()
    {
        int point = stage.Task == BeachTaskKind.TidalFork ? taskStarted ? 2 : Vector3.Distance(player.position, taskPoints[0].position) <= Vector3.Distance(player.position, taskPoints[1].position) ? 0 : 1 : stage.Task == BeachTaskKind.SupportChoice ? taskStarted ? 2 : 0 : stage.Task == BeachTaskKind.AlarmReturn || stage.Task == BeachTaskKind.LureCrossing ? taskStarted ? 1 : 0 : Mathf.Min(taskIndex, taskPoints.Count - 1);
        ObjectivePosition = taskPoints[point].position;
        ObjectiveStatus = stage.Task == BeachTaskKind.TidalFork ? taskStarted ? "已过桥 · 前往汇合路标" : "主桥 / 海侧桥任选 · " + (tideLane == 0 ? "主桥" : "海侧桥") + "即将受潮汐冲击" : stage.Task == BeachTaskKind.RelayTransfer ? taskIndex % 2 == 0 ? "拾取供电电池 · 已供电 " + taskIndex / 2 + "/2" : "携带电池 · 靠近下一站按住安装" : stage.Task == BeachTaskKind.AlarmReturn ? taskStarted ? "警报已触发 · 带着情报从原路撤离" : "开舱取情报 · 先观察返程路线" : stage.Task == BeachTaskKind.LureCrossing ? taskStarted ? "敌群已被引开 · 赶往侧翼通路并互动" : "启动诱敌信号 · 绕过正面敌群" : stage.Task == BeachTaskKind.LinkedGates ? taskIndex == 0 ? "启动压力节点 A · 随后赶往节点 B" : "节点 A 将失效 · " + Mathf.CeilToInt(taskLaunch) + " 秒内启动 B" : stage.Task == BeachTaskKind.SupportChoice ? taskStarted ? "支援已取得 · 沿路标撤离" : chapter.Id == 20 ? "左侧弹药补给 / 右侧切断巨兽治疗支援 · 二选一" : "左侧情报与弹药 / 右侧治疗与防护 · 二选一" : "断开能量节点 " + taskIndex + "/2 · 枪械射击或引导光束命中";
        if (taskWorking)
        {
            ObjectiveStatus += " · " + InteractionCaption + " " + Mathf.FloorToInt(InteractionProgress * 100f) + "%";
        }

        if (beacon != null)
        {
            beacon.Show(ObjectivePosition, ObjectiveStatus);
        }
    }

    private void ShowTaskCargo(bool show)
    {
        if (taskCargoView != null)
        {
            RemoveObject(taskCargoView);
            taskCargoView = null;
        }

        if (!show) return;
        taskCargoView = GameObject.CreatePrimitive(PrimitiveType.Cube);
        taskCargoView.name = "携带任务物资";
        taskCargoView.transform.SetParent(player, false);
        taskCargoView.transform.localPosition = new Vector3(0.45f, 0.8f, -0.35f);
        taskCargoView.transform.localScale = Vector3.one * 0.3f;
        RemoveObject(taskCargoView.GetComponent<Collider>());
        taskCargoView.GetComponent<Renderer>().sharedMaterial = objectiveMarkerMaterial;
    }
}
