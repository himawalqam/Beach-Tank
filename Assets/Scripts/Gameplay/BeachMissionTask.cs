using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Action, pursuit and extraction share the existing mission lifecycle and resource checkpoints.
/// </summary>
public sealed partial class BeachChapterMission
{
    private readonly List<Transform> taskPoints = new List<Transform>();
    private float taskHold;
    private float taskLaunch;
    private float taskRepairCooldown;
    private bool taskWorking;
    private bool taskStarted;
    private bool pressureRelieved;
    private bool taskInteractionHeld;
    private bool taskAdvancing;
    private int taskIndex;
    private Health taskFacility;

    public Health ProtectedFacility => combatScenario != null ? combatScenario.ProtectedFacility : taskFacility != null ? taskFacility : defenseHealth != null ? defenseHealth : Escort != null ? Escort.Hull : null;

    public bool HealingSupplyDisabled => chapter != null && chapter.Id == 20 && (operationCampaign & 4) != 0;

    public void RegisterBossDefeat()
    {
        if (!active || operation != null || chapter == null || chapter.BossTier <= 0) return;
        ObjectiveComplete = true;
        RelievePressure();
    }

    public static void InterruptBossAttack(BeachBossController boss)
    {
        if (current != null && current.operationBoss == boss)
        {
            current.CancelOperationBeam("Hunter mark interrupted attack");
        }
    }

    private void BeginBossRescue()
    {
        var ship = OperationProp("ship-pirate-medium", 1, "救援船 · 把空袭引离船体", false, false);
        Vector3 desired = townLayout != null && townLayout.RescueVesselPoint != null ? townLayout.RescueVesselPoint.position : new Vector3(86, -13, 65);
        Vector3 surface;
        if (refuge != null && refuge.WaterZone != null && refuge.WaterZone.TryGetSurfacePoint(desired, out surface))
        {
            desired.y = surface.y + 0.08f;
        }

        ship.position = desired;
        Bounds visible;
        if (BeachCollisionGeometry.TryLocalBounds(ship.gameObject, out visible))
        {
            ship.GetChild(0).localScale *= 5f / Mathf.Max(0.1f, Mathf.Max(visible.size.x, visible.size.z));
        }

        taskFacility = ship.gameObject.AddComponent<Health>();
        taskFacility.SetEncounterMaxHealth(320f);
        var body = ship.gameObject.AddComponent<BoxCollider>();
        BeachCollisionGeometry.FitBox(ship.gameObject, body);
        taskFacility.OnDeath += TaskFacilityDestroyed;
    }

    private bool TaskActive => stage != null && stage.Task != BeachTaskKind.None;

    private bool TimedInteractionTask => TaskActive && (stage.Task == BeachTaskKind.RepairRoute || stage.Task == BeachTaskKind.LinkedGates || stage.Task == BeachTaskKind.RelayTransfer && taskIndex % 2 == 1);

    public float InteractionSeconds => BeachMissionPacing.InstallationSeconds(chapter != null ? chapter.Id : 1);

    public bool HoldInteractionAvailable => active && !ObjectiveComplete && TimedInteractionTask && taskIndex < taskPoints.Count && CloseTo(taskPoints[taskIndex]);

    public bool InteractionInProgress => taskWorking && TimedInteractionTask && !ObjectiveComplete;

    public float InteractionProgress => InteractionInProgress ? Mathf.Clamp01(taskHold / InteractionSeconds) : 0f;

    public bool InteractionAdvancing => InteractionInProgress && taskAdvancing;

    public string InteractionCaption => !InteractionAdvancing ? "进度回退" : stage.Task == BeachTaskKind.RelayTransfer ? "安装中" : stage.Task == BeachTaskKind.RepairRoute ? "抢修中" : "联动中";

    public void SetInteractionHeld(bool held)
    {
        if (taskInteractionHeld == held) return;
        taskInteractionHeld = held;
        if (!held)
        {
            taskAdvancing = false;
            return;
        }

        if (HoldInteractionAvailable && !taskWorking)
        {
            TryTaskInteract();
        }
    }

    private bool TickInteractionHold(float delta)
    {
        taskAdvancing = taskInteractionHeld && HoldInteractionAvailable;
        taskHold = Mathf.Clamp(taskHold + (taskAdvancing ? delta : -delta), 0f, InteractionSeconds);
        if (!taskAdvancing && taskHold <= 0f)
        {
            taskWorking = false;
        }

        return taskAdvancing && taskHold >= InteractionSeconds;
    }

    private string TaskCompactStatus
    {
        get
        {
            if (ObjectiveComplete) return "任务完成 · 危险解除";
            if (InteractionInProgress) return InteractionCaption + " " + Mathf.FloorToInt(InteractionProgress * 100f) + "%";
            switch (stage.Task)
            {
                case BeachTaskKind.RepairRoute:
                    return "抢修装置 " + taskIndex + "/2";
                case BeachTaskKind.BridgeEscape:
                    return "过桥突围 " + taskIndex + "/" + taskPoints.Count;
                case BeachTaskKind.Evacuation:
                    return !taskStarted ? "启动撤离装置" : taskLaunch < stage.Seconds ? "保护撤离 " + Mathf.CeilToInt(stage.Seconds - taskLaunch) + "s · 耐久" + Mathf.CeilToInt(taskFacility.CurrentHealth) : "赶往撤离出口";
                case BeachTaskKind.RelayTransfer:
                    return (taskIndex % 2 == 0 ? "拾取电池 " : "安装电池 ") + taskIndex / 2 + "/2";
                case BeachTaskKind.AlarmReturn:
                    return taskStarted ? "携情报原路撤离" : "开舱取出情报";
                case BeachTaskKind.LureCrossing:
                    return taskStarted ? "打开侧翼通路" : "启动诱敌信号";
                case BeachTaskKind.LinkedGates:
                    return taskIndex == 0 ? "联动节点 A" : "联动 B · 剩" + Mathf.CeilToInt(taskLaunch) + "s";
                case BeachTaskKind.SupportChoice:
                    return taskStarted ? "取得支援 · 撤离" : chapter.Id == 20 ? "弹药 / 切断治疗" : "情报 / 治疗";
                case BeachTaskKind.BeamCircuit:
                    return "破解能量节点 " + taskIndex + "/2";
                case BeachTaskKind.TidalFork:
                    return taskStarted ? "前往汇合路标" : "主桥 / 海侧桥";
                default:
                    return ObjectiveStatus;
            }
        }
    }

    public bool UsesAuthoredEntries => TaskActive;

    public int ClosedEntryLane => TaskActive && stage.Task == BeachTaskKind.RepairRoute && taskIndex > 0 ? 0 : -1;

    private string TaskAction => !active || !TaskActive || ObjectiveComplete ? null : PilotTask ? PilotTaskAction : HasTaskVariant ? TaskVariantAction : stage.Task == BeachTaskKind.RepairRoute && taskIndex < taskPoints.Count && CloseTo(taskPoints[taskIndex]) ? taskWorking ? InteractionCaption : "按住抢修装置" : stage.Task == BeachTaskKind.Evacuation && CloseTo(taskPoints[0]) ? !taskStarted ? "启动撤离装置" : taskFacility != null && taskFacility.CurrentHealth < taskFacility.MaxHealth && taskRepairCooldown <= 0f ? "维修撤离装置" : null : null;

    private void BeginTask()
    {
        taskIndex = 0;
        taskHold = taskLaunch = taskRepairCooldown = 0f;
        taskWorking = taskStarted = taskInteractionHeld = taskAdvancing = false;
        if (PilotTask)
        {
            BeginPilotTask();
            CreateTaskBeacon();
            SpawnInteractiveProps(stageWave);
            RefreshTask();
            return;
        }

        if (BeginTaskVariant())
        {
            CreateTaskBeacon();
            SpawnInteractiveProps(stageWave);
            RefreshTask();
            return;
        }

        if (stage.Task == BeachTaskKind.RepairRoute)
        {
            taskPoints.Add(OperationProp("relay-terminal", 5, "街口控制装置", false, false));
            taskPoints.Add(OperationProp("relay-terminal", 2, "桥梁通路控制", false, false));
        }
        else if (stage.Task == BeachTaskKind.BridgeEscape)
        {
            var route = townLayout != null && townLayout.BridgeEscapePoints != null && townLayout.BridgeEscapePoints.Length > 0 ? townLayout.BridgeEscapePoints : new[] {
                new Vector3(26, -12, -18),
                new Vector3(26, -12, -10),
                new Vector3(26, -12, -1),
                new Vector3(26, -10, 10),
                new Vector3(27, -10, 20)
            };
            foreach (var p in route)
            {
                NavMeshHit hit;
                var path = new NavMeshPath();
                NavMeshHit origin;
                if (!NavMesh.SamplePosition(p, out hit, 3f, NavMesh.AllAreas) || !NavMesh.SamplePosition(player.position, out origin, 2f, NavMesh.AllAreas) || !NavMesh.CalculatePath(origin.position, hit.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
                {
                    FailureReason = "通路不可达 · 重试当前阶段";
                    hit.position = p;
                }

                var point = SpawnModel("route-beacon", hit.position, Quaternion.identity);
                if (point == null)
                {
                    point = new GameObject("桥梁路标");
                    point.transform.SetParent(missionRoot.transform, false);
                    point.transform.position = hit.position;
                }

                foreach (var body in point.GetComponentsInChildren<Collider>())
                {
                    body.enabled = false;
                }

                objectiveObjects.Add(point);
                taskPoints.Add(point.transform);
            }
        }
        else
        {
            if (!TryFacilityPoint(0, out Vector3 facilityPoint)) return;
            taskPoints.Add(OperationProp("relay-terminal", 0, "撤离装置", false, false));
            taskPoints[0].position = facilityPoint;
            taskFacility = taskPoints[0].gameObject.AddComponent<Health>();
            taskFacility.SetEncounterMaxHealth(360f);
            var body = taskPoints[0].gameObject.AddComponent<BoxCollider>();
            BeachCollisionGeometry.FitBox(taskPoints[0].gameObject, body);
            taskFacility.SetMissionDamageGate(() => active && taskStarted && !pressureRelieved);
            taskFacility.OnDeath += TaskFacilityDestroyed;
            taskPoints.Add(OperationProp("route-beacon", 3, "撤离出口", false, false));
            taskPoints[1].gameObject.SetActive(false);
        }

        CreateTaskBeacon();
        SpawnInteractiveProps(stageWave);
        RefreshTask();
    }

    private bool TryTaskInteract()
    {
        if (TimedInteractionTask && !taskInteractionHeld) return false;
        if (PilotTask) return TryPilotTaskInteract();
        if (HasTaskVariant) return TryTaskVariantInteract();
        if (TaskAction == null || taskWorking) return false;
        if (stage.Task == BeachTaskKind.RepairRoute)
        {
            taskWorking = true;
            taskHold = 0f;
        }
        else if (!taskStarted)
        {
            taskStarted = true;
            enemies.TryAddMissionPressure(2);
        }
        else
        {
            taskFacility.Heal(80f);
            taskRepairCooldown = 8f;
        }

        RefreshTask();
        return true;
    }

    private void TickTask(float delta)
    {
        if (PilotTask)
        {
            TickPilotTask(delta);
            if (ObjectiveComplete)
            {
                RelievePressure();
            }

            RefreshTask();
            return;
        }

        if (HasTaskVariant)
        {
            TickTaskVariant(delta);
            if (ObjectiveComplete)
            {
                RelievePressure();
            }

            RefreshTask();
            return;
        }

        taskRepairCooldown = Mathf.Max(0f, taskRepairCooldown - delta);
        if (stage.Task == BeachTaskKind.RepairRoute && taskWorking)
        {
            if (TickInteractionHold(delta))
            {
                taskPoints[taskIndex].gameObject.SetActive(false);
                taskIndex++;
                taskWorking = taskAdvancing = false;
                taskHold = 0f;
                enemies.CancelAnnouncedArrival();
                if (taskIndex == taskPoints.Count)
                {
                    ObjectiveComplete = true;
                }
            }
        }
        else if (stage.Task == BeachTaskKind.BridgeEscape && taskIndex < taskPoints.Count && Vector3.Distance(player.position, taskPoints[taskIndex].position) <= 3f)
        {
            taskPoints[taskIndex].gameObject.SetActive(false);
            taskIndex++;
            if (taskIndex == taskPoints.Count)
            {
                ObjectiveComplete = true;
            }
        }
        else if (stage.Task == BeachTaskKind.Evacuation && taskStarted && taskFacility != null && !taskFacility.IsDead)
        {
            taskLaunch += delta;
            foreach (var enemy in EnemyAI.ActiveEnemies)
            {
                if (enemy != null && !enemy.IsDecoyed && enemy.State != EnemyAI.AIState.Dead && enemy.gameObject.scene == gameObject.scene && enemy.GetComponent<BeachBossController>() == null && enemy.TacticalRole == EnemyTactics.Role.Sentinel)
                {
                    enemy.ConfigureTarget(taskLaunch < stage.Seconds ? taskPoints[0] : player, refuge);
                }
            }

            if (taskLaunch >= stage.Seconds)
            {
                taskPoints[1].gameObject.SetActive(true);
                if (CloseTo(taskPoints[1]))
                {
                    ObjectiveComplete = true;
                }
            }
        }

        if (ObjectiveComplete)
        {
            RelievePressure();
        }

        RefreshTask();
    }

    private void RefreshTask()
    {
        if (ObjectiveComplete)
        {
            ObjectiveStatus = "任务完成 · 增援停止 · 危险解除";
            if (beacon != null)
            {
                beacon.gameObject.SetActive(false);
            }

            return;
        }

        if (PilotTask)
        {
            RefreshPilotTask();
            return;
        }

        if (HasTaskVariant)
        {
            RefreshTaskVariant();
            return;
        }

        int index = stage.Task == BeachTaskKind.Evacuation ? taskLaunch >= stage.Seconds ? 1 : 0 : Mathf.Min(taskIndex, taskPoints.Count - 1);
        ObjectivePosition = taskPoints[index].position;
        ObjectiveStatus = stage.Task == BeachTaskKind.RepairRoute ? "抢修通路 " + taskIndex + "/2 · " + (taskWorking ? InteractionCaption + " " + Mathf.FloorToInt(InteractionProgress * 100f) + "%" : "靠近控制装置并按住抢修") : stage.Task == BeachTaskKind.BridgeEscape ? "继续前进 " + taskIndex + "/" + taskPoints.Count + " · 追兵不会停止，穿过潮汐桥" : !taskStarted ? "靠近装置并启动撤离" : taskLaunch < stage.Seconds ? "保护启动流程 " + Mathf.CeilToInt(stage.Seconds - taskLaunch) + " 秒 · 装置耐久 " + Mathf.CeilToInt(taskFacility.CurrentHealth) : "撤离路线已打开 · 立即抵达出口";
        if (beacon != null)
        {
            beacon.Show(ObjectivePosition, ObjectiveStatus);
        }
    }

    private void TaskFacilityDestroyed() => FailureReason = "撤离装置被毁 · 重试当前阶段";

    public static void SupportNearby(Vector3 point, float radius, float healing, float shield, float seconds)
    {
        if (current == null || !current.active) return;
        foreach (var hp in new[] {
            current.taskFacility,
            current.defenseHealth,
            current.Escort != null ? current.Escort.GetComponent<Health>() : null
        })
        {
            if (hp != null && !hp.IsDead && Vector3.Distance(point, hp.transform.position) <= radius)
            {
                if (healing > 0f)
                {
                    hp.Heal(healing);
                }

                if (shield > 0f)
                {
                    hp.GiveShield(shield, seconds);
                }
            }
        }

        if (healing > 0f && current.operation != null && current.operationStation != null && Vector3.Distance(point, current.operationStation.position) <= radius)
        {
            current.operation.RepairStation();
        }
    }

    public void RelievePressure()
    {
        if (pressureRelieved) return;
        pressureRelieved = true;
        playerHealth.SetStageSafe(true);
        barrage.Cancel();
        if (ProtectedFacility != null)
        {
            ProtectedFacility.SetStageSafe(true);
        }

        foreach (var marker in barrageMarkers)
        {
            if (marker != null)
            {
                marker.SetActive(false);
            }
        }

        if (heatMarker != null)
        {
            heatMarker.SetActive(false);
        }

        heatWarning = 0f;
        CancelOperationBeam("Objective completed");
        if (enemies != null)
        {
            enemies.ResolveStagePressure(ContinuingDragon);
        }

        ObjectiveStatus = "任务完成 · 增援停止 · 危险解除";
        if (Application.isPlaying)
        {
            var audio = BeachAudio.FindInScene(this);
            if (audio != null)
            {
                audio.Play(BeachAudioCue.Collect);
            }
        }
    }

    private void CleanupTask()
    {
        ShowTaskCargo(false);
        if (taskFacility != null)
        {
            taskFacility.OnDeath -= TaskFacilityDestroyed;
        }

        taskPoints.Clear();
        taskFacility = null;
        taskWorking = taskStarted = taskInteractionHeld = taskAdvancing = false;
        taskHold = 0f;
        taskLink = null;
    }

    private void CreateTaskBeacon()
    {
        var marker = new GameObject("任务行动路标");
        marker.transform.SetParent(missionRoot.transform, false);
        beacon = marker.AddComponent<BeachObjectiveBeacon>();
        beacon.Initialize(objectiveMarkerMaterial, objectiveFont, 2f);
    }
}
