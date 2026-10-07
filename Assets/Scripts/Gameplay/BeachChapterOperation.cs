using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Runtime adapter for the first four authored chapter operations.</summary>
public sealed partial class BeachChapterMission
{
    private BeachOperationState operation;
    private int operationCampaign, operationChapter;
    private bool operationRunning;
    private float operationClock, beamCooldown, beamFlash, restoredBossHealth;
    private readonly BeachGuidedStrike operationStrike = new BeachGuidedStrike();
    private readonly List<BeachOperationTarget> operationTargets = new List<BeachOperationTarget>();
    private readonly List<BeachOperationEnemy> operationEnemies = new List<BeachOperationEnemy>();
    private BeachAttackWarning operationWarning;
    private Transform operationStation, operationCargo, operationSignal, operationEmitter;
    private LineRenderer operationBeam;
    private BeachBossController operationBoss;
    public BeachOperationState Operation => operation;
    public IReadOnlyList<BeachOperationTarget> OperationTargets => operationTargets;
    private bool CloseTo(Transform target) => target != null && player != null && (player.position - target.position).sqrMagnitude < 3.5f * 3.5f;
    public string OperationAction
    {
        get
        {
            if (!active || operation == null || ObjectiveComplete) return null;
            if (operation.Kind == BeachOperationKind.Medicine)
                return operation.Carrying ? CloseTo(operationStation) ? "交付药箱" : "放下药箱" : CloseTo(operationCargo) ? "拾取药箱" : null;
            if ((operation.Kind == BeachOperationKind.Intercept || operation.Kind == BeachOperationKind.RescueSignal) && CloseTo(operationStation) && operation.StationIntegrity < 100f && !operation.Failed && !operation.Complete) return "修复救护站";
            if (CloseTo(operationSignal) && (operation.Kind == BeachOperationKind.BeamLesson && operation.Dodged || operation.Kind == BeachOperationKind.RescueSignal && operation.Interceptions >= 1 || operation.Kind == BeachOperationKind.DragonEscape && operation.BossDown)) return "启动撤离信号";
            return null;
        }
    }
    public string OperationHint => operation != null && operation.Carrying ? "将药箱送到蓝色救护站；可随时放下再拾取" : "靠近蓝色装置并点击交互；橙色菱形标记优先目标";
    public void ResetOperationCampaign(int chapterId, BeachChapterCheckpoint checkpoint)
    {
        operationChapter = chapterId; operationCampaign = checkpoint != null && checkpoint.operationVersion == 1 ? checkpoint.operationCampaign : 0;
        operation = null;
    }
    private void BeginOperation()
    {
        if (operationChapter != chapter.Id) { operationChapter = chapter.Id; operationCampaign = 0; }
        operation = new BeachOperationState(stage.Operation, operationCampaign); operationRunning = true;
        operationClock = 0f; beamCooldown = 3f; beamFlash = 0f; restoredBossHealth = 0f;
        enemies.MissionEnemySpawned += OperationEnemySpawned;
        switch (operation.Kind)
        {
            case BeachOperationKind.BeamLesson:
                operationSignal = OperationProp("relay-terminal", 2, "躲过锁定光束后 · 启动撤离信号", false); break;
            case BeachOperationKind.Capacitor:
            case BeachOperationKind.Commander:
                OperationTarget(0, "enemy-generator", 1, "蓄能器 · 引导光束命中", true); break;
            case BeachOperationKind.Medicine:
                operationCargo = OperationProp("mission-cargo", 0, "药箱 · 靠近拾取", false);
                operationStation = OperationProp("supply-depot", 2, "救护站 · 交付药箱", false); break;
            case BeachOperationKind.Intercept:
            case BeachOperationKind.RescueSignal:
                operationStation = OperationProp("supply-depot", 2, "救护站 · 拦截橙色破坏者", false);
                if (operation.Kind == BeachOperationKind.RescueSignal) operationSignal = OperationProp("relay-terminal", 4, "撤离信号 · 最后一次拦截后手动启动", false); break;
            case BeachOperationKind.TowerChoice:
            case BeachOperationKind.RemainingTower:
                OperationTarget(0, "cannon-mobile", 0, "炮击塔 · 摧毁关闭光束", false);
                OperationTarget(1, "enemy-generator", 3, "增援塔 · 摧毁停止新增敌人", false); break;
            case BeachOperationKind.InstallationCore:
                OperationTarget(0, "enemy-generator", 6, "核心 · 先击败橙色指挥官", false); break;
            case BeachOperationKind.FinalChoice:
                OperationTarget(0, "enemy-generator", 0, "护盾供能 · 摧毁延长幼龙弱点窗口", false);
                OperationTarget(1, "relay-terminal", 3, "增援塔 · 摧毁停止新增敌人", false); break;
            case BeachOperationKind.DragonAnchors:
                OperationTarget(0, "enemy-generator", 0, "护盾锚点 A · 引导幼龙光束", true);
                OperationTarget(1, "enemy-generator", 3, "护盾锚点 B · A 失效后引导光束", true); break;
            case BeachOperationKind.DragonEscape:
                OperationTarget(0, "enemy-generator", 4, "过载蓄能器 · 引导光束打开弱点", true);
                operationSignal = OperationProp("relay-terminal", 5, "撤离信号 · 击败幼龙后手动启动", false); break;
        }
        if (operation.Kind == BeachOperationKind.TowerChoice || operation.Kind == BeachOperationKind.RemainingTower) operationEmitter = operationTargets[0].transform;
        else if (BeachOperationPlan.HasBeam(operation.Kind) && operation.Kind != BeachOperationKind.DragonAnchors && operation.Kind != BeachOperationKind.DragonEscape)
            operationEmitter = OperationProp("cannon-mobile", 7, "光束发射器 · 无敌引导源", false);
        if (objectiveMarkerMaterial != null)
        {
            var marker = new GameObject("Operation objective beacon"); marker.transform.SetParent(missionRoot.transform);
            beacon = marker.AddComponent<BeachObjectiveBeacon>(); beacon.Initialize(objectiveMarkerMaterial, objectiveFont, 2f);
        }
        ApplyOperationNodes();
        SpawnInteractiveProps(stageWave);
    }
    private Vector3 OperationPoint(int index)
    {
        Vector3 desired = townLayout != null ? townLayout.ObjectivePoint(stage.Region, index) : stageOrigin + new Vector3(index * 5f, 0f, 8f);
        NavMeshHit hit, origin; var path = new NavMeshPath();
        if (NavMesh.SamplePosition(desired, out hit, 4f, NavMesh.AllAreas) && NavMesh.SamplePosition(player.position, out origin, 8f, NavMesh.AllAreas)
            && NavMesh.CalculatePath(origin.position, hit.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete
            && (refuge == null || refuge.WaterZone == null || refuge.WaterZone.IsDryGround(hit.position, 1f))) return hit.position;
        FailureReason = "任务路线不可达 · 请从当前阶段断点重试";
        Debug.LogError("Operation " + chapter.Id + "/" + stageWave + " has an unreachable required point " + index, this);
        return desired;
    }
    private Transform OperationProp(string model, int index, string label, bool hittable)
    {
        Vector3 position = OperationPoint(index); var go = new GameObject(label); go.transform.SetParent(missionRoot.transform); go.transform.position = position;
        var visual = SpawnModel(model, position, Quaternion.identity);
        if (visual == null) { Debug.LogWarning("Missing operation art: " + model, this); visual = GameObject.CreatePrimitive(PrimitiveType.Cube); visual.transform.position = position; }
        visual.transform.SetParent(go.transform, true);
        foreach (var hp in visual.GetComponentsInChildren<Health>()) hp.SetMissionDamageGate(() => false);
        foreach (var collider in visual.GetComponentsInChildren<Collider>()) collider.enabled = false;
        var renderers = visual.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds bounds = renderers[0].bounds; foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            visual.transform.localScale *= Mathf.Min(3f / Mathf.Max(.1f, bounds.size.y), 4f / Mathf.Max(.1f, Mathf.Max(bounds.size.x, bounds.size.z)));
            bounds = renderers[0].bounds; foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            visual.transform.position += Vector3.up * (position.y - bounds.min.y);
        }
        objectiveObjects.Add(go);
        if (hittable) { var hit = go.AddComponent<BoxCollider>(); hit.size = new Vector3(2f, 3f, 2f); hit.center = Vector3.up * 1.5f; }
        var textRoot = new GameObject("Mission label"); textRoot.transform.SetParent(go.transform, false); textRoot.transform.localPosition = Vector3.up * 4f;
        var text = textRoot.AddComponent<TMPro.TextMeshPro>(); text.font = objectiveFont; text.text = label; text.fontSize = 3f; text.alignment = TMPro.TextAlignmentOptions.Center;
        text.color = hittable ? new Color(1f, .65f, .2f) : new Color(.3f, .9f, 1f); text.rectTransform.sizeDelta = new Vector2(18f, 3f);
        textRoot.AddComponent<BeachOperationLabel>();
        return go.transform;
    }
    private void OperationTarget(int node, string model, int index, string label, bool beamOnly)
    {
        var root = OperationProp(model, index, label, true); var target = root.gameObject.AddComponent<BeachOperationTarget>();
        target.Initialize(this, node, beamOnly, operation.Kind == BeachOperationKind.InstallationCore ? 180f : 100f); operationTargets.Add(target);
        if (beamOnly) root.GetComponentInChildren<TMPro.TextMeshPro>().color = new Color(.3f, .9f, 1f);
    }
    private void OperationEnemySpawned(EnemyAI ai, BeachEncounterRole role)
    {
        if (!active || operation == null) return;
        var boss = ai.GetComponent<BeachBossController>();
        if (boss != null && (operation.Kind == BeachOperationKind.DragonAnchors || operation.Kind == BeachOperationKind.DragonEscape))
        {
            operationBoss = boss; boss.SetMissionAirControl(true, "引导单束光束命中蓝色蓄能器 · 弱点窗口内集火");
            if (restoredBossHealth > 0f && operation.Kind == BeachOperationKind.DragonEscape) boss.Health.TakeDamage(Mathf.Max(0f, boss.Health.MaxHealth - restoredBossHealth));
            boss.Health.SetMissionDamageGate(() => active && operationRunning && operation.Kind == BeachOperationKind.DragonEscape && operation.AnchorsOpen && operation.WindowRemaining > 0f);
            boss.Health.OnDeath += OperationBossDied; return;
        }
        if (role == BeachEncounterRole.None) return;
        var mark = ai.GetComponent<BeachOperationEnemy>(); if (mark == null) mark = ai.gameObject.AddComponent<BeachOperationEnemy>();
        mark.Initialize(ai, role, operationStation, OperationEnemyResolved); operationEnemies.Add(mark);
        if (role == BeachEncounterRole.Commander)
        {
            var hp = ai.GetComponent<Health>(); hp.SetEncounterMaxHealth(180f);
            if (operation.Kind == BeachOperationKind.Commander) hp.SetMissionDamageGate(() => active && operationRunning && operation.WindowRemaining > 0f);
            if (operation.CommanderDown) { mark.Detach(); hp.TakeDamage(hp.MaxHealth + 1f); }
        }
    }
    private void OperationBossDied() { operation.RecordBossDeath(); CancelOperationBeam(); RefreshOperation(); }
    private void OperationEnemyResolved(BeachOperationEnemy enemy, bool intercepted)
    {
        if (!active || operation == null) return;
        if (enemy.Role == BeachEncounterRole.Commander) operation.RecordCommanderDeath();
        else operation.ResolveSaboteur(intercepted);
        operationCampaign = operation.CampaignMask; RefreshOperation();
    }
    public bool CanDamageOperationTarget(int node) => active && operationRunning && operation != null && !operation.Complete && (operation.Kind != BeachOperationKind.InstallationCore || operation.CommanderDown);
    public bool OperationFacilityDestroyed(int node)
    {
        if (!CanDamageOperationTarget(node) || !operation.DestroyFacility(node)) return false;
        operationCampaign = operation.CampaignMask;
        if (operation.ReinforcementsStopped) enemies.StopMissionReinforcements();
        if (operation.ArtilleryStopped) CancelOperationBeam();
        RefreshOperation(); return true;
    }
    public bool OperationBeamHit(int node, int attack)
    {
        if (!active || !operationRunning || operation == null || !operation.AcceptBeam(node, attack)) return false;
        operationCampaign = operation.CampaignMask; ApplyOperationNodes(); RefreshOperation(); return true;
    }
    private void ApplyOperationNodes()
    {
        foreach (var target in operationTargets)
        {
            bool completed = operation.Kind == BeachOperationKind.RemainingTower ? (operation.CampaignMask & (target.Node == 0 ? 1 : 2)) != 0
                : operation.Kind == BeachOperationKind.DragonAnchors ? (operation.CampaignMask & (target.Node == 0 ? 8 : 16)) != 0 : (operation.NodeMask & 1 << target.Node) != 0;
            target.gameObject.SetActive(!completed);
        }
        if (operationCargo != null) operationCargo.gameObject.SetActive(!operation.Carrying && !operation.Complete);
    }
    private bool TryOperationInteract()
    {
        if (!operationRunning || string.IsNullOrEmpty(OperationAction)) return false;
        bool accepted;
        if (operation.Kind == BeachOperationKind.Medicine)
        {
            if (operation.Carrying && CloseTo(operationStation)) accepted = operation.DeliverMedicine();
            else
            {
                if (operation.Carrying)
                {
                    NavMeshHit hit; var path = new NavMeshPath();
                    if (!NavMesh.SamplePosition(player.position, out hit, 2f, NavMesh.AllAreas) || refuge != null && (refuge.IsInWater || refuge.WaterZone != null && !refuge.WaterZone.IsDryGround(hit.position, 1f))
                        || !NavMesh.CalculatePath(hit.position, operationStation.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) return false;
                    operationCargo.position = hit.position;
                }
                accepted = operation.ToggleCargo();
            }
            ApplyOperationNodes();
        }
        else if (CloseTo(operationStation) && operation.StationIntegrity < 100f) accepted = operation.RepairStation();
        else accepted = operation.SendSignal();
        RefreshOperation(); return accepted;
    }
    private bool OperationHasBeam => BeachOperationPlan.HasBeam(operation.Kind) && !operation.BossDown && !operation.Complete
        && !(operation.ArtilleryStopped && (operation.Kind == BeachOperationKind.TowerChoice || operation.Kind == BeachOperationKind.RemainingTower));
    private void TickOperation(float delta)
    {
        if (!operationRunning) return;
        operation.Tick(delta); operationClock += delta;
        if (operation.Failed) { FailureReason = "救护站被破坏 · 下次优先拦截橙色菱形目标，靠近救护站可修复"; CancelOperationBeam(); return; }
        if ((operation.Kind == BeachOperationKind.Intercept || operation.Kind == BeachOperationKind.RescueSignal) && !operation.Complete
            && enemies.PendingCount == 0 && enemies.LivingCount == 0 && operation.Interceptions < operation.RequiredInterceptions)
            FailureReason = "破坏者已逃脱 · 从本阶段断点重新拦截";
        bool pressure = operation.Kind == BeachOperationKind.TowerChoice || operation.Kind == BeachOperationKind.RemainingTower || operation.Kind == BeachOperationKind.FinalChoice || operation.Kind == BeachOperationKind.DragonAnchors || operation.Kind == BeachOperationKind.DragonEscape;
        if (pressure && !operation.ReinforcementsStopped && !operation.BossDown && !operation.Complete && operationClock >= 12f && pressurePulses < 6)
        { operationClock = 0f; if (enemies.TryAddMissionPressure(2)) pressurePulses++; }
        if (beamFlash > 0f) { beamFlash -= delta; if (beamFlash <= 0f && operationBeam != null) operationBeam.enabled = false; }
        if (!OperationHasBeam || refuge != null && refuge.IsInWater || operation.WindowRemaining > 0f
            || (operation.Kind == BeachOperationKind.DragonAnchors || operation.Kind == BeachOperationKind.DragonEscape) && operationBoss == null)
        { CancelOperationBeam(); RefreshOperation(); return; }
        bool inRegion = townLayout == null || townLayout.Reached(player.position, stage.Region);
        if (!inRegion) { CancelOperationBeam(); RefreshOperation(); return; }
        beamCooldown -= delta;
        if (operationStrike.Phase == BeachStrikePhase.Idle && beamCooldown <= 0f) operationStrike.Begin(player.position);
        operationStrike.Tick(delta, player.position);
        if (operationStrike.Phase == BeachStrikePhase.Tracking || operationStrike.Phase == BeachStrikePhase.Locked)
            BeachAttackWarning.Show(ref operationWarning, missionRoot.transform, operationStrike.Point, 2.5f);
        if (operationStrike.Phase == BeachStrikePhase.Released)
        {
            Vector3 point = operationStrike.Point; Vector3 offset = player.position - point; float horizontal = offset.x * offset.x + offset.z * offset.z;
            bool hit = horizontal <= 6.25f && Mathf.Abs(offset.y) < 1.2f;
            if (hit) playerHealth.TakeDamage(14f); else operation.RecordDodge();
            foreach (var target in operationTargets)
            {
                if (!target.gameObject.activeSelf) continue;
                Vector3 separation = target.transform.position - point;
                if (separation.x * separation.x + separation.z * separation.z <= 6.25f && Mathf.Abs(separation.y) < 1.2f && target.ReceiveBeam(operationStrike.Identity)) break;
            }
            ShowOperationBeam(point); BeachVfx.Play(BeachVfx.Cue.ArtilleryBurst, point, Vector3.up);
            operationStrike.Cancel(); if (operationWarning != null) operationWarning.Hide(); beamCooldown = 3f;
        }
        RefreshOperation();
    }
    private void ShowOperationBeam(Vector3 point)
    {
        if (operationBeam == null)
        {
            var root = new GameObject("Single guided beam"); root.transform.SetParent(missionRoot.transform);
            operationBeam = root.AddComponent<LineRenderer>(); operationBeam.positionCount = 2; operationBeam.useWorldSpace = true;
            operationBeam.sharedMaterial = objectiveMarkerMaterial; operationBeam.widthMultiplier = .55f;
            operationBeam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; operationBeam.receiveShadows = false;
        }
        operationBeam.SetPosition(0, operationBoss != null ? operationBoss.transform.position + Vector3.up * 3f : operationEmitter != null ? operationEmitter.position + Vector3.up * 3f : point + Vector3.up * 18f);
        operationBeam.SetPosition(1, point + Vector3.up * .1f); operationBeam.enabled = true; beamFlash = .3f;
    }
    private void CancelOperationBeam() { operationStrike.Cancel(); if (operationWarning != null) operationWarning.Hide(); if (operationBeam != null) operationBeam.enabled = false; beamCooldown = Mathf.Max(beamCooldown, 1f); }
    public void SetOperationActive(bool value) { operationRunning = value; if (!value) CancelOperationBeam(); }
    public void ApplyOperationEncounterState()
    {
        if (operation == null) return;
        if (operation.ReinforcementsStopped) enemies.StopMissionReinforcements();
        if (operation.BossDown) enemies.CancelMissionBossArrival();
    }
    public void CaptureOperation(BeachChapterCheckpoint checkpoint)
    {
        if (operation == null || chapter.Id != checkpoint.chapter || stageWave != checkpoint.wave)
        {
            if (checkpoint.chapter == operationChapter && BeachStageCatalog.Get(checkpoint.chapter, checkpoint.wave).Operation != BeachOperationKind.None)
            { checkpoint.operationVersion = 1; checkpoint.operationStageId = checkpoint.chapter * 10 + checkpoint.wave; checkpoint.operationCampaign = operationCampaign; checkpoint.operationIntegrity = 100f; }
            return;
        }
        operation.Capture(checkpoint, chapter.Id * 10 + stageWave);
        checkpoint.operationBossHealth = operationBoss != null && !operationBoss.Health.IsDead ? operationBoss.Health.CurrentHealth : restoredBossHealth;
    }
    private void RestoreOperation(BeachChapterCheckpoint checkpoint)
    {
        if (operation.Restore(checkpoint, chapter.Id * 10 + stageWave)) { operationCampaign = operation.CampaignMask; restoredBossHealth = checkpoint.operationBossHealth; }
        // Legacy saves deliberately start this short mechanism node with the current chapter's new rules.
        ApplyOperationNodes(); RefreshOperation();
    }
    private void RefreshOperation()
    {
        ObjectiveComplete = operation.Complete;
        string window = operation.WindowRemaining > 0f ? " · 停火窗口 " + Mathf.CeilToInt(operation.WindowRemaining) + " 秒" : "";
        switch (operation.Kind)
        {
            case BeachOperationKind.BeamLesson: ObjectiveStatus = operation.Dodged ? "已躲过光束 · 前往蓝色终端启动信号" : "单束教学 · 法阵锁定后离开红圈"; break;
            case BeachOperationKind.Capacitor: ObjectiveStatus = "站到蓝色蓄能器旁 · 锁定后离开，让光束命中装置"; break;
            case BeachOperationKind.Commander: ObjectiveStatus = "引导光束命中蓄能器 · 停火时击败橙色指挥官" + window; break;
            case BeachOperationKind.Medicine: ObjectiveStatus = operation.Carrying ? "药箱已携带 · 前往救护站交付，可放下再拾取" : "前往药箱 · 点击交互拾取并送至救护站"; break;
            case BeachOperationKind.Intercept:
            case BeachOperationKind.RescueSignal: ObjectiveStatus = "拦截橙色破坏者 " + operation.Interceptions + "/" + operation.RequiredInterceptions + " · 救护站 " + Mathf.CeilToInt(operation.StationIntegrity) + "%" + (operation.Kind == BeachOperationKind.RescueSignal && operation.Interceptions >= 1 ? " · 手动启动撤离信号" : " · 可靠近修复"); break;
            case BeachOperationKind.TowerChoice: ObjectiveStatus = "选择拆除：炮击塔停止光束 / 增援塔停止新敌人"; break;
            case BeachOperationKind.RemainingTower: ObjectiveStatus = operation.ArtilleryStopped ? "炮击已关闭 · 拆除剩余增援塔" : "增援已关闭 · 躲光束并拆除剩余炮击塔"; break;
            case BeachOperationKind.InstallationCore: ObjectiveStatus = operation.CommanderDown ? "指挥官已倒下 · 摧毁核心" : "核心护盾开启 · 先击败橙色指挥官"; break;
            case BeachOperationKind.FinalChoice: ObjectiveStatus = "选择拆除：护盾供能延长弱点窗口 / 增援塔停止新敌人"; break;
            case BeachOperationKind.DragonAnchors: ObjectiveStatus = (operation.CampaignMask & 8) == 0 ? "幼龙护盾不可伤 · 引导单束光束命中锚点 A" : "锚点 A 失效 · 引导下一束命中锚点 B"; break;
            case BeachOperationKind.DragonEscape: ObjectiveStatus = operation.BossDown ? "幼龙已击败 · 前往终端手动启动撤离信号" : "引导幼龙光束命中蓄能器 · 弱点窗口内集火" + window; break;
        }
        if (operationStrike.Phase == BeachStrikePhase.Tracking) ObjectiveStatus += " · 光束跟踪中";
        else if (operationStrike.Phase == BeachStrikePhase.Locked) ObjectiveStatus += " · 已锁定，立即离开法阵！";
        ObjectivePosition = operationSignal != null && (operation.Dodged || operation.BossDown || operation.Interceptions >= operation.RequiredInterceptions) ? operationSignal.position
            : operation.Kind == BeachOperationKind.Medicine ? operation.Carrying ? operationStation.position : operationCargo.position
            : operationStation != null ? operationStation.position : stageOrigin;
        foreach (var target in operationTargets) if (target.gameObject.activeSelf) { ObjectivePosition = target.transform.position; break; }
        if (beacon != null) { beacon.gameObject.SetActive(!ObjectiveComplete); if (!ObjectiveComplete) beacon.Show(ObjectivePosition, ObjectiveStatus); }
    }
    private void CleanupOperation()
    {
        if (operation != null) operationCampaign = operation.CampaignMask;
        if (operationBoss != null && !operationBoss.Health.IsDead) restoredBossHealth = operationBoss.Health.CurrentHealth;
        if (enemies != null) enemies.MissionEnemySpawned -= OperationEnemySpawned;
        foreach (var enemy in operationEnemies) if (enemy != null) enemy.Detach(); operationEnemies.Clear();
        if (operationBoss != null) { operationBoss.Health.OnDeath -= OperationBossDied; operationBoss.Health.SetMissionDamageGate(null); operationBoss.SetMissionAirControl(false, null); }
        CancelOperationBeam(); operationBoss = null; operationWarning = null; operationBeam = null; operationEmitter = operationStation = operationCargo = operationSignal = null;
        operationTargets.Clear(); operationRunning = false;
    }
}
