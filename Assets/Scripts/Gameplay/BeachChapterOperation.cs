using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Authored operations use the existing mission, weapon, director and checkpoint owners.
/// </summary>
public sealed partial class BeachChapterMission
{
    private BeachOperationState operation;
    private int operationCampaign;
    private int operationChapter;
    private bool operationRunning;
    private float beamCooldown;
    private float restoredBossHealth;
    private float repairClock;
    private float repairCooldown;
    private Vector3 repairStart;
    private readonly BeachGuidedStrike operationStrike = new BeachGuidedStrike();
    private readonly List<BeachOperationTarget> operationTargets = new List<BeachOperationTarget>();
    private readonly List<BeachOperationEnemy> operationEnemies = new List<BeachOperationEnemy>();
    private readonly BeachAttackWarning[] stripWarnings = new BeachAttackWarning[3];
    private readonly Vector3[] stripPoints = new Vector3[3];
    private BeachAttackWarning operationWarning;
    private Transform operationStation;
    private Transform operationCargo;
    private Transform operationEmitter;
    private GameObject carriedMedicine;
    private BeachBossController operationBoss;
    private LineRenderer armorLink;
    private LineRenderer supportLink;
    private LineRenderer armorOutline;
    private bool stripAttack;
    private bool repairActive;
    private bool lastLocked;
    private int stripReleaseIndex;
    private float stripReleaseClock;
    private readonly Transform[] gridInterfaces = new Transform[2];
    private bool gridWorking;
    private int gridNode = -1;
    private float gridClock;
    private float rescueIntegrity = 100f;

    public BeachOperationState Operation => operation;

    public IReadOnlyList<BeachOperationTarget> OperationTargets => operationTargets;

    public string LastOperationBeamEvent { get; private set; }

    public bool OperationRepairing => repairActive || craneActive || gridWorking;

    public bool MainGridReinforcementsStopped => chapter != null && chapter.Id == 8 && operation != null && operation.ReinforcementsStopped;

    public bool LocalGridReinforcementsStopped => chapter != null && chapter.Id == 8 && operation != null && operation.LocalGridReinforcementsStopped;

    public bool MainGridChargeAvailable => active && operationRunning && operation != null && operation.Kind == BeachOperationKind.TowerChoice && !operation.MainGridChoiceMade;

    public bool ContinuingDragon => active && operation != null && operation.IsDragon && operationBoss != null && !operationBoss.Health.IsDead;

    public bool OperationBossDefeated => operation != null && operation.IsDragon && operation.BossDown;

    public string OperationUrgency
    {
        get
        {
            if (UsesTacticalMedicine) return TacticalUrgency;
            if (gridWorking) return "干扰主网 " + Mathf.FloorToInt(gridClock / 2f * 100f) + "% · 受击或移动中断";
            if (repairActive) return "修复 " + Mathf.FloorToInt(repairClock / 3f * 100f) + "%";
            if (operationStrike.Phase == BeachStrikePhase.Locked) return stripAttack ? "离开轰击条带！" : "离开光圈！";
            if (operationStrike.Phase == BeachStrikePhase.Tracking) return "光圈跟踪中";
            foreach (var enemy in operationEnemies)
            {
                if (enemy != null && !enemy.Resolved && enemy.Role == BeachEncounterRole.Saboteur)
                {
                    return Vector3.Distance(enemy.transform.position, operationStation.position) < 7f ? "破坏者接近救护站！" : "拦截菱形目标";
                }
            }

            return operation != null && operation.IsMainGridOperation ? GridRiskHint : operation != null && operation.IsDragon && operation.ShieldSupplyStopped ? "护甲已破" : null;
        }
    }

    private bool CloseTo(Transform target)
    {
        if (target == null || player == null) return false;
        var body = target.GetComponent<Collider>();
        Vector3 eye = player.position + Vector3.up * 1.1f;
        Vector3 point = body != null ? body.ClosestPoint(eye) : target.position + Vector3.up * 0.5f;
        Vector3 delta = point - eye;
        if (delta.sqrMagnitude > 3.5f * 3.5f) return false;
        var hits = Physics.RaycastAll(eye, delta.normalized, delta.magnitude + 0.05f, ~0, QueryTriggerInteraction.Ignore);
        foreach (var hit in hits)
        {
            if (!hit.transform.IsChildOf(player) && !hit.transform.IsChildOf(target) && hit.distance < delta.magnitude - 0.1f)
            {
                return false;
            }
        }

        return true;
    }

    private int NearbyGridInterface
    {
        get
        {
            if (!MainGridChargeAvailable || gridWorking) return -1;
            for (int i = 0; i < gridInterfaces.Length; i++)
            {
                if (gridInterfaces[i] != null && CloseTo(gridInterfaces[i])) return i;
            }

            return -1;
        }
    }

    private string GridRiskHint
    {
        get
        {
            if (operation.Kind == BeachOperationKind.TowerChoice && !operation.Complete)
            {
                string traps = operation.LocalArtilleryStopped ? "本区陷阱已停止" : "炮台未毁 · 陷阱持续";
                string reinforcements = operation.LocalGridReinforcementsStopped ? "本区增援已停止" : "接收器未毁 · 增援持续";
                return traps + " · " + reinforcements;
            }

            if (operation.ArtilleryStopped && operation.ReinforcementsStopped) return "旧行动 · 两条主网均已关闭";
            if (operation.ArtilleryStopped) return "炮击主网已关闭 · 普通守军与精英仍会补充";
            if (operation.ReinforcementsStopped) return "增援主网已干扰 · 普通守军继续，炮击仍在";
            return "射毁本地设备只解除本区威胁 · 主网需使用唯一充能";
        }
    }

    public string OperationAction
    {
        get
        {
            if (combatScenario != null) return combatScenario.InteractionAction;
            if (TaskActive) return TaskAction;
            if (UsesTacticalMedicine) return TacticalAction;
            int node = NearbyGridInterface;
            if (node >= 0) return node == 0 ? "永久关闭炮击主网" : "永久干扰增援主网";
            return active && operation != null && !operation.Complete && !repairActive && repairCooldown <= 0f && (operation.Kind == BeachOperationKind.Intercept || operation.Kind == BeachOperationKind.RescueSignal) && CloseTo(operationStation) && operation.StationIntegrity < 100f && !operation.Failed ? "修复救护站" : null;
        }
    }

    public string OperationHint => combatScenario != null ? "恢复70耐久 · 本阶段限两次" : TimedInteractionTask ? "按住 " + InteractionSeconds.ToString("0.#") + " 秒完成 · 松开或离开时进度回退" : TaskActive ? "靠近目标并互动 · 完成后沿路标前进" : UsesTacticalMedicine ? "停留三秒 · 受击或移动中断 · 两项战术行动均可跳过" : MainGridChargeAvailable ? "充能只有一份 · 停留两秒 · 失败中断不消耗 · 后两阶段保留另一种风险" : repairActive ? "停留三秒完成修复" : operation != null && operation.Carrying ? "靠近救护站自动交付" : "修复需停留三秒";

    public void ResetOperationCampaign(int chapterId, BeachChapterCheckpoint checkpoint)
    {
        operationChapter = chapterId;
        operationCampaign = checkpoint != null && (checkpoint.resourceVersion == 1 || checkpoint.operationVersion == 2) ? checkpoint.operationCampaign : 0;
        rescueIntegrity = checkpoint != null && chapterId == 6 && checkpoint.rescueIntegrityKnown ? Mathf.Clamp(checkpoint.rescueIntegrity, 0f, 100f) : 100f;
        restoredBossHealth = checkpoint != null && chapterId == 25 ? checkpoint.finalBossHealth > 0f ? checkpoint.finalBossHealth : checkpoint.operationVersion == 2 ? checkpoint.operationBossHealth : 0f : 0f;
        operation = null;
    }

    private void BeginOperation()
    {
        if (operationChapter != chapter.Id)
        {
            operationChapter = chapter.Id;
            operationCampaign = 0;
            rescueIntegrity = 100f;
        }

        operation = new BeachOperationState(stage.Operation, operationCampaign);
        operationRunning = true;
        if (chapter.Id == 6)
        {
            operation.RestoreStationIntegrity(rescueIntegrity);
        }

        beamCooldown = 0.5f;
        repairClock = repairCooldown = 0f;
        repairActive = lastLocked = false;
        gridWorking = false;
        gridNode = -1;
        gridClock = 0f;
        enemies.MissionEnemySpawned += OperationEnemySpawned;
        playerHealth.OnTakeDamageEvent += OperationPlayerHit;
        switch (operation.Kind)
        {
            case BeachOperationKind.BeamLesson:
            case BeachOperationKind.Capacitor:
                OperationTarget(0, "cannon-mobile", 1, "光束炮台");
                operationEmitter = operationTargets[0].transform;
                break;
            case BeachOperationKind.Medicine:
                operationCargo = OperationProp("mission-cargo", 0, "药箱", false, false);
                operationStation = OperationProp("supply-depot", 2, "救护站", true, false);
                CreateDeliveryRing();
                CreateCarriedMedicine();
                break;
            case BeachOperationKind.TacticalMedicine:
                BeginTacticalMedicine();
                break;
            case BeachOperationKind.Intercept:
            case BeachOperationKind.RescueSignal:
                operationStation = OperationProp("supply-depot", chapter.Id == 6 ? 6 : 2, "救护站", true, false);
                RestoreRescuePreparation();
                break;
            case BeachOperationKind.TowerChoice:
            case BeachOperationKind.RemainingTower:
                CreateLocalGridTargets(false);
                if (operation.Kind == BeachOperationKind.TowerChoice && !operation.MainGridChoiceMade)
                {
                    gridInterfaces[0] = OperationProp("relay-terminal", 1, "离岸炮击接口\n一份充能 · 后两段停炮击", false, false);
                    gridInterfaces[1] = OperationProp("relay-terminal", 4, "离岸增援接口\n一份充能 · 后两段限精英", false, false);
                }

                break;
            case BeachOperationKind.InstallationCore:
                OperationTarget(0, "enemy-generator", 6, "据点核心");
                CreateLocalGridTargets(true);
                break;
            case BeachOperationKind.FinalChoice:
            case BeachOperationKind.DragonAnchors:
            case BeachOperationKind.DragonEscape:
                OperationTarget(0, "enemy-generator", 0, "护甲供能");
                OperationTarget(1, "relay-terminal", 3, "支援供能");
                break;
        }

        if (objectiveMarkerMaterial != null)
        {
            var marker = new GameObject("Operation objective beacon");
            marker.transform.SetParent(missionRoot.transform);
            beacon = marker.AddComponent<BeachObjectiveBeacon>();
            beacon.Initialize(objectiveMarkerMaterial, objectiveFont, 2f);
        }

        ApplyOperationNodes();
        SpawnInteractiveProps(stageWave);
        if (UsesTacticalMedicine)
        {
            Physics.SyncTransforms();
            CreateCraneCover();
        }

        RefreshOperation();
    }

    private void CreateLocalGridTargets(bool coreStage)
    {
        if (!operation.ArtilleryStopped)
        {
            OperationTarget(coreStage ? 1 : 0, "cannon-mobile", 0, "本区炮台\n射毁解除当前区域炮击");
            operationEmitter = operationTargets[operationTargets.Count - 1].transform;
        }

        if (!coreStage && !operation.ReinforcementsStopped)
        {
            OperationTarget(1, "enemy-generator", 3, operation.Kind == BeachOperationKind.TowerChoice ? "信号接收器\n射毁停止本阶段所有增援" : "本区信号塔\n射毁限制本区域补充");
        }
    }

    private Vector3 OperationPoint(int index)
    {
        Vector3 desired = townLayout != null ? townLayout.ObjectivePoint(stage.Region, index) : stageOrigin + new Vector3(index * 5f, 0f, 8f);
        NavMeshHit hit;
        NavMeshHit origin;
        var path = new NavMeshPath();
        if (NavMesh.SamplePosition(desired, out hit, 4f, NavMesh.AllAreas) && NavMesh.SamplePosition(player.position, out origin, 8f, NavMesh.AllAreas) && NavMesh.CalculatePath(origin.position, hit.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete && (refuge == null || refuge.WaterZone == null || refuge.WaterZone.IsDryGround(hit.position, 1f)))
        {
            return hit.position;
        }

        FailureReason = "任务路线不可达 · 请从当前阶段断点重试";
        Debug.LogError("Operation " + chapter.Id + "/" + stageWave + " has an unreachable required point " + index, this);
        return desired;
    }

    private Transform OperationProp(string model, int index, string label, bool solid, bool hittable)
    {
        Vector3 position = OperationPoint(index);
        var go = new GameObject(label);
        go.transform.SetParent(missionRoot.transform);
        go.transform.position = position;
        var visual = SpawnModel(model, position, Quaternion.identity);
        if (visual == null)
        {
            visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.transform.position = position;
        }

        visual.transform.SetParent(go.transform, true);
        // Model health scripts are visual sources only. Damage is owned by the target on the wrapper.
        foreach (var hp in visual.GetComponentsInChildren<Health>())
        {
            hp.SetMissionDamageGate(() => false);
        }

        Bounds bounds;
        if (BeachCollisionGeometry.TryLocalBounds(visual, out bounds))
        {
            float height = solid ? 2.3f : 0.65f;
            float width = model == "supply-depot" ? 3.2f : solid ? 2.8f : 0.9f;
            visual.transform.localScale *= Mathf.Min(
                height / Mathf.Max(0.1f, bounds.size.y),
                width / Mathf.Max(0.1f, Mathf.Max(bounds.size.x, bounds.size.z))
            );
            if (BeachCollisionGeometry.TryLocalBounds(go, out bounds))
            {
                visual.transform.position += Vector3.up * (position.y - go.transform.TransformPoint(bounds.min).y);
            }
        }
        // Keep authored solid bodies. Only pickup / effect queries are disabled; fallback boxes follow visible mesh bounds.
        bool authoredBody = false;
        foreach (var collider in visual.GetComponentsInChildren<Collider>())
        {
            if (!solid || collider.isTrigger)
            {
                collider.enabled = false;
            }
            else if (collider.enabled)
            {
                authoredBody = true;
            }
        }

        if (solid)
        {
            var body = go.AddComponent<BoxCollider>();
            BeachCollisionGeometry.FitBox(go, body);
            if (authoredBody)
            {
                body.enabled = true;
            }
            // A root proxy for interaction uses matching bounds while authored bodies retain physical blocking.
            if (authoredBody)
            {
                body.isTrigger = true;
            }

            var obstacle = go.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = body.center;
            obstacle.size = body.size;
            obstacle.carving = true;
            EnsureOperationClearance(go, position);
        }

        objectiveObjects.Add(go);
        var textRoot = new GameObject("Mission label");
        textRoot.transform.SetParent(go.transform, false);
        BeachCollisionGeometry.TryLocalBounds(go, out bounds);
        textRoot.transform.localPosition = Vector3.up * (bounds.max.y + 0.6f);
        var text = textRoot.AddComponent<TMPro.TextMeshPro>();
        text.font = objectiveFont;
        text.text = label;
        text.fontSize = 2.5f;
        text.alignment = TMPro.TextAlignmentOptions.Center;
        text.color = hittable ? new Color(1f, 0.65f, 0.2f) : new Color(0.3f, 0.9f, 1f);
        text.rectTransform.sizeDelta = new Vector2(7f, 1.2f);
        textRoot.AddComponent<BeachOperationLabel>();
        return go.transform;
    }

    private void EnsureOperationClearance(GameObject root, Vector3 authored)
    {
        var body = root.GetComponent<BoxCollider>();
        NavMeshHit origin;
        if (!NavMesh.SamplePosition(player.position, out origin, 6f, NavMesh.AllAreas)) return;
        var offsets = new[] {
            Vector3.zero,
            Vector3.left * 3f,
            Vector3.right * 3f,
            Vector3.forward * 3f,
            Vector3.back * 3f,
            new Vector3(-3, 0, 3),
            new Vector3(3, 0, 3),
            new Vector3(-3, 0, -3),
            new Vector3(3, 0, -3)
        };
        var path = new NavMeshPath();
        foreach (var offset in offsets)
        {
            NavMeshHit floor;
            if (!NavMesh.SamplePosition(authored + offset, out floor, 1f, NavMesh.AllAreas) || refuge != null && refuge.WaterZone != null && !refuge.WaterZone.IsDryGround(floor.position, 1f))
            {
                continue;
            }

            root.transform.position = floor.position;
            Physics.SyncTransforms();
            bool clear = true;
            foreach (var direction in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                Vector3 stand = body.bounds.center + Vector3.Scale(direction, body.bounds.extents + Vector3.one * 1.1f);
                stand.y = floor.position.y;
                NavMeshHit ground;
                if (!NavMesh.SamplePosition(stand, out ground, 0.5f, NavMesh.AllAreas) || Mathf.Abs(ground.position.y - floor.position.y) > 0.6f || !NavMesh.CalculatePath(origin.position, ground.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
                {
                    clear = false;
                    break;
                }

                foreach (var collider in Physics.OverlapCapsule(
                    ground.position + Vector3.up * 0.7f,
                    ground.position + Vector3.up * 1.3f,
                    0.35f,
                    ~0,
                    QueryTriggerInteraction.Ignore
                ))
                {
                    if (collider.transform.IsChildOf(root.transform) || collider.GetComponentInParent<PlayerController>() != null || collider.GetComponentInParent<EnemyAI>() != null)
                    {
                        continue;
                    }

                    clear = false;
                    break;
                }

                if (!clear) break;
            }

            if (clear) return;
        }

        root.transform.position = authored;
        Physics.SyncTransforms();
        Debug.LogWarning("Operation clearance needs device review: " + chapter.Id + "/" + stageWave + " " + root.name, this);
    }

    private void OperationTarget(int node, string model, int index, string label)
    {
        var root = OperationProp(model, index, label, true, true);
        var target = root.gameObject.AddComponent<BeachOperationTarget>();
        target.Initialize(this, node, false, operation.Kind == BeachOperationKind.InstallationCore && node == 0 ? 180f : 100f);
        operationTargets.Add(target);
    }

    private LineRenderer OperationLine(string name, Transform parent, Color color, float width)
    {
        var root = new GameObject(name);
        root.transform.SetParent(parent, false);
        var line = root.AddComponent<LineRenderer>();
        line.sharedMaterial = objectiveMarkerMaterial;
        line.widthMultiplier = width;
        line.startColor = line.endColor = color;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        return line;
    }

    private void CreateDeliveryRing()
    {
        var ring = OperationLine("交付区", operationStation, new Color(0.2f, 0.9f, 1f), 0.12f);
        ring.useWorldSpace = false;
        ring.positionCount = 49;
        var body = operationStation.GetComponent<BoxCollider>();
        float radius = body != null ? Mathf.Max(body.size.x, body.size.z) * 0.5f + 1.7f : 3f;
        for (int i = 0; i < 49; i++)
        {
            float angle = i * Mathf.PI * 2f / 48f;
            ring.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, 0.1f, Mathf.Sin(angle) * radius));
        }
    }

    private void CreateCarriedMedicine()
    {
        carriedMedicine = GameObject.CreatePrimitive(PrimitiveType.Cube);
        carriedMedicine.name = "携带药箱";
        carriedMedicine.transform.SetParent(player, false);
        carriedMedicine.transform.localPosition = new Vector3(0f, 1f, -0.4f);
        carriedMedicine.transform.localScale = new Vector3(0.45f, 0.5f, 0.25f);
        var collider = carriedMedicine.GetComponent<Collider>();
        collider.enabled = false;
        carriedMedicine.GetComponent<Renderer>().sharedMaterial = objectiveMarkerMaterial;
        carriedMedicine.SetActive(false);
    }

    private void OperationEnemySpawned(EnemyAI ai, BeachEncounterRole role)
    {
        if (!active || operation == null) return;
        var boss = ai.GetComponent<BeachBossController>();
        if (boss != null && operation.IsDragon)
        {
            operationBoss = boss;
            boss.SetMissionAirControl(true, "小心横向轰击");
            if (restoredBossHealth > 0f)
            {
                boss.Health.TakeDamage(Mathf.Max(0f, boss.Health.MaxHealth - restoredBossHealth));
            }

            boss.Health.SetMissionDamageGate(() => active && operationRunning);
            boss.Health.SetMissionDamageScale(() => operation.ShieldSupplyStopped ? 1f : 0.65f);
            boss.Health.OnDeath += OperationBossDied;
            armorLink = OperationLine("护甲供能连线", missionRoot.transform, Color.cyan, 0.08f);
            supportLink = OperationLine("支援供能连线", missionRoot.transform, new Color(1f, 0.65f, 0.2f), 0.08f);
            armorOutline = OperationLine("巨龙护甲", boss.transform, Color.cyan, 0.12f);
            armorOutline.useWorldSpace = false;
            armorOutline.positionCount = 33;
            for (int i = 0; i < 33; i++)
            {
                float a = i * Mathf.PI * 2 / 32;
                armorOutline.SetPosition(i, new Vector3(Mathf.Cos(a) * 2, 2 + Mathf.Sin(a) * 2, 0));
            }

            RefreshOperation();
            return;
        }

        if (role == BeachEncounterRole.None) return;
        var mark = ai.GetComponent<BeachOperationEnemy>();
        if (mark == null)
        {
            mark = ai.gameObject.AddComponent<BeachOperationEnemy>();
        }

        mark.Initialize(ai, role, operationStation, OperationEnemyResolved, enemies);
        operationEnemies.Add(mark);
        if (role == BeachEncounterRole.Commander)
        {
            var hp = ai.GetComponent<Health>();
            hp.SetEncounterMaxHealth(180f);
            if (operation.Kind == BeachOperationKind.Courier)
            {
                mark.ConfigureCourier(OperationPoint(6), OperationPoint(3));
            }
        }
    }

    private void OperationBossDied()
    {
        operation.RecordBossDeath();
        CancelOperationBeam();
        RefreshOperation();
    }

    private void OperationEnemyResolved(BeachOperationEnemy enemy, bool intercepted)
    {
        if (!active || operation == null) return;
        if (enemy.Role == BeachEncounterRole.Commander && intercepted)
        {
            operation.RecordCommanderDeath();
            if (operation.Kind == BeachOperationKind.Courier)
            {
                operationCargo = OperationProp("mission-cargo", 0, "通信情报 · 走近回收", false, false);
                NavMeshHit ground;
                operationCargo.position = NavMesh.SamplePosition(enemy.transform.position, out ground, 4f, NavMesh.AllAreas) ? ground.position : OperationPoint(0);
            }
        }
        else if (enemy.Role == BeachEncounterRole.Saboteur)
        {
            operation.ResolveSaboteur(intercepted);
        }

        if (chapter.Id == 6)
        {
            rescueIntegrity = operation.StationIntegrity;
        }

        operationCampaign = operation.CampaignMask;
        RefreshOperation();
    }

    public bool CanDamageOperationTarget(int node) => active && operationRunning && operation != null && (!operation.Complete || operation.IsDragon && !operation.BossDown);

    public bool OperationFacilityDestroyed(int node)
    {
        if (!CanDamageOperationTarget(node) || !operation.DestroyFacility(node)) return false;
        operationCampaign = operation.CampaignMask;
        if (UsesTacticalMedicine)
        {
            enemies.SuppressTacticalEliteArrivals();
        }

        if (operation.ReinforcementsStopped && !operation.IsMainGridOperation)
        {
            enemies.StopMissionReinforcements();
        }

        if (operation.LocalGridReinforcementsStopped)
        {
            if (operation.Kind == BeachOperationKind.TowerChoice)
            {
                enemies.StopMissionReinforcements();
            }
            else
            {
                enemies.CancelAnnouncedArrival();
            }
        }

        if (operation.Kind == BeachOperationKind.BeamLesson || operation.Kind == BeachOperationKind.Capacitor || operation.LocalArtilleryStopped)
        {
            CancelOperationBeam();
        }

        RefreshOperation();
        return true;
    }

    public bool OperationBeamHit(int node, int attack) => active && operationRunning && operation != null && operation.AcceptBeam(node, attack);

    private void ApplyOperationNodes()
    {
        foreach (var target in operationTargets)
        {
            target.gameObject.SetActive((operation.NodeMask & 1 << target.Node) == 0);
        }

        if (operationCargo != null)
        {
            operationCargo.gameObject.SetActive(!operation.Carrying && !operation.Complete);
        }

        if (carriedMedicine != null)
        {
            carriedMedicine.SetActive(operation.Carrying);
        }
    }

    private bool TryOperationInteract()
    {
        if (UsesTacticalMedicine) return TryTacticalInteract();
        if (!operationRunning || string.IsNullOrEmpty(OperationAction)) return false;
        int node = NearbyGridInterface;
        if (node >= 0)
        {
            gridWorking = true;
            gridNode = node;
            gridClock = 0f;
            repairStart = player.position;
            RefreshOperation();
            return true;
        }

        repairActive = true;
        repairClock = 0f;
        repairStart = player.position;
        RefreshOperation();
        return true;
    }

    private void OperationPlayerHit(float amount)
    {
        if (repairActive)
        {
            repairActive = false;
            repairClock = 0f;
            repairCooldown = 1f;
        }

        if (craneActive)
        {
            craneActive = false;
            craneClock = 0f;
        }

        if (gridWorking)
        {
            gridWorking = false;
            gridClock = 0f;
            gridNode = -1;
        }
    }

    private bool OperationHasBeam => BeachOperationPlan.HasBeam(operation.Kind) && !operation.BossDown && !operation.Complete && !(operation.IsMainGridOperation && (operation.ArtilleryStopped || operation.LocalArtilleryStopped || operationEmitter == null));

    private void TickOperation(float delta)
    {
        if (!operationRunning) return;
        if (UsesTacticalMedicine)
        {
            TickTacticalMedicine(delta);
            return;
        }

        operation.Tick(delta);
        repairCooldown = Mathf.Max(0f, repairCooldown - delta);
        if (gridWorking)
        {
            if (gridNode < 0 || !CloseTo(gridInterfaces[gridNode]) || (player.position - repairStart).sqrMagnitude > 0.36f || operation.Complete)
            {
                gridWorking = false;
                gridClock = 0f;
                gridNode = -1;
            }
            else if ((gridClock += delta) >= 2f)
            {
                operation.DisableMainGrid(gridNode);
                operationCampaign = operation.CampaignMask;
                gridWorking = false;
                gridNode = -1;
                gridClock = 0f;
                foreach (var terminal in gridInterfaces)
                {
                    if (terminal != null)
                    {
                        terminal.gameObject.SetActive(false);
                    }
                }

                CancelOperationBeam("Main grid choice completed");
                RefreshOperation();
                if (ObjectiveComplete) return;
            }
        }

        if (operation.Kind == BeachOperationKind.Courier && operation.CommanderDown && CloseTo(operationCargo))
        {
            operation.CollectCourierIntel();
            operationCargo.gameObject.SetActive(false);
            RefreshOperation();
        }

        if (operationBoss != null)
        {
            operation.RecordBossHealth(operationBoss.Health.CurrentHealth / operationBoss.Health.MaxHealth);
        }

        if (operation.Kind == BeachOperationKind.Medicine && !operation.Complete)
        {
            if (!operation.Carrying && CloseTo(operationCargo))
            {
                operation.ToggleCargo();
                ApplyOperationNodes();
            }

            if (operation.Carrying && CloseTo(operationStation))
            {
                operation.DeliverMedicine();
                ApplyOperationNodes();
                BeachVfx.Play(BeachVfx.Cue.Collect, operationStation.position, Vector3.up);
            }
        }

        if (repairActive)
        {
            if (!CloseTo(operationStation) || (player.position - repairStart).sqrMagnitude > 0.36f || operation.Complete || operation.Failed)
            {
                repairActive = false;
                repairClock = 0f;
            }
            else
            {
                repairClock += delta;
                if (repairClock >= 3f)
                {
                    operation.RepairStation();
                    rescueIntegrity = operation.StationIntegrity;
                    repairActive = false;
                    repairCooldown = 8f;
                }
            }
        }

        if (operation.Failed)
        {
            FailureReason = "救护站被破坏 · 重试本阶段";
            CancelOperationBeam();
            return;
        }

        if ((operation.Kind == BeachOperationKind.Intercept || operation.Kind == BeachOperationKind.RescueSignal) && !operation.Complete && enemies.PendingCount == 0 && enemies.LivingCount == 0 && operation.Interceptions < operation.RequiredInterceptions)
        {
            FailureReason = "破坏者逃脱 · 重试本阶段";
        }

        UpdateDragonLinks();
        if (!OperationHasBeam || refuge != null && refuge.IsInWater || operation.WindowRemaining > 0f || operation.IsDragon && operationBoss == null)
        {
            CancelOperationBeam(refuge != null && refuge.IsInWater ? "Water refuge" : "Source/phase/overload changed");
            RefreshOperation();
            return;
        }

        if (townLayout != null && !townLayout.Reached(player.position, stage.Region))
        {
            CancelOperationBeam("Outside operation region");
            RefreshOperation();
            return;
        }

        beamCooldown -= delta;
        if (operationStrike.Phase == BeachStrikePhase.Idle && beamCooldown <= 0f && (operationBoss == null || !operationBoss.DragonActionActive))
        {
            stripAttack = operation.IsDragon && (stageWave == 2 || stageWave == 3 && operationStrike.Identity % 2 == 0);
            operationStrike.Begin(GroundOperationPoint(player.position), stripAttack ? 1.8f : 1.4f);
            lastLocked = false;
            stripReleaseIndex = 0;
            stripReleaseClock = 0f;
            LastOperationBeamEvent = "Tracking attack " + operationStrike.Identity + "; ground=" + operationStrike.Point + "; source=" + (operationBoss != null ? operationBoss.name : operationEmitter != null ? operationEmitter.name : "none");
        }

        operationStrike.Tick(delta, GroundOperationPoint(player.position));
        if (operationStrike.Phase == BeachStrikePhase.Tracking || operationStrike.Phase == BeachStrikePhase.Locked)
        {
            bool locked = operationStrike.Phase == BeachStrikePhase.Locked;
            if (locked && !lastLocked)
            {
                LastOperationBeamEvent = "Locked attack " + operationStrike.Identity + "; ground=" + operationStrike.Point + "; radius=2.5; strip=" + stripAttack;
                var audio = FindObjectOfType<BeachAudio>();
                if (audio != null)
                {
                    audio.Play(BeachAudioCue.EnemyAttack, operationStrike.Point);
                }
            }

            if (stripAttack)
            {
                if (!lastLocked)
                {
                    Vector3 across = operationBoss != null ? Vector3.Cross(Vector3.up, player.position - operationBoss.transform.position).normalized : Vector3.right;
                    if (across.sqrMagnitude < 0.1f)
                    {
                        across = Vector3.right;
                    }

                    for (int i = 0; i < 3; i++)
                    {
                        stripPoints[i] = GroundOperationPoint(operationStrike.Point + across * (i - 1) * 4f);
                    }
                }

                for (int i = 0; i < 3; i++)
                {
                    BeachAttackWarning.Show(ref stripWarnings[i], missionRoot.transform, stripPoints[i], 2.5f, locked);
                }
            }
            else
            {
                BeachAttackWarning.Show(ref operationWarning, missionRoot.transform, operationStrike.Point, 2.5f, locked);
            }

            lastLocked = locked;
        }

        if (operationStrike.Phase == BeachStrikePhase.Released)
        {
            if (stripAttack)
            {
                stripReleaseClock -= delta;
                if (stripReleaseClock <= 0f)
                {
                    ReleaseOperationBeam(stripPoints[stripReleaseIndex]);
                    if (stripWarnings[stripReleaseIndex] != null)
                    {
                        stripWarnings[stripReleaseIndex].Hide();
                    }

                    stripReleaseIndex++;
                    stripReleaseClock = 0.25f;
                }

                if (stripReleaseIndex < 3)
                {
                    RefreshOperation();
                    return;
                }
            }
            else
            {
                ReleaseOperationBeam(operationStrike.Point);
            }

            operationStrike.Cancel();
            HideOperationWarnings();
            beamCooldown = operation.IsDragon ? stageWave == 3 ? 2.4f : 3f : 3.5f;
        }

        RefreshOperation();
    }

    private Vector3 GroundOperationPoint(Vector3 point)
    {
        NavMeshHit hit;
        return NavMesh.SamplePosition(point, out hit, 2f, NavMesh.AllAreas) ? hit.position : point;
    }

    private void ReleaseOperationBeam(Vector3 point)
    {
        Vector3 offset = player.position - point;
        offset.y = 0f;
        if (offset.sqrMagnitude <= 6.25f && Mathf.Abs(player.position.y - point.y) < 1.8f)
        {
            playerHealth.TakeDamage(14f);
        }
        else
        {
            operation.RecordDodge();
        }

        string receivers = "";
        foreach (var target in operationTargets)
        {
            if (target != null && target.gameObject.activeSelf)
            {
                bool overlaps = target.OverlapsBeam(point, 2.5f);
                float height = Mathf.Abs(point.y - target.BodyBounds.min.y);
                bool accepted = overlaps && target.ReceiveBeam(operationStrike.Identity);
                receivers += target.name + ": overlap=" + overlaps + ", groundDelta=" + height + ", accepted=" + accepted + "; ";
            }
        }

        LastOperationBeamEvent = "Released attack " + operationStrike.Identity + "; ground=" + point + "; " + receivers;
        // A vertical release shares the ground-circle location. No diagonal line implies a separate damage volume.
        BeachVfx.Play(BeachVfx.Cue.ArtilleryBurst, point, Vector3.up);
    }

    private void HideOperationWarnings()
    {
        if (operationWarning != null)
        {
            operationWarning.Hide();
        }

        foreach (var warning in stripWarnings)
        {
            if (warning != null)
            {
                warning.Hide();
            }
        }
    }

    private void CancelOperationBeam(string reason = "Source/phase changed")
    {
        if (operationStrike.Phase != BeachStrikePhase.Idle)
        {
            LastOperationBeamEvent = "Cancelled attack " + operationStrike.Identity + "; " + reason;
        }

        operationStrike.Cancel();
        HideOperationWarnings();
        beamCooldown = Mathf.Max(beamCooldown, 1f);
    }

    public void SetOperationActive(bool value)
    {
        combatPhaseActive = value;
        if (combatScenario != null) combatScenario.SetActive(value && combatObjectiveArmed);
        operationRunning = value;
        if (!value)
        {
            SetInteractionHeld(false);
            repairActive = craneActive = gridWorking = false;
            craneClock = gridClock = 0f;
            gridNode = -1;
            CancelOperationBeam();
        }
    }

    public void AdvanceDragonPhase(int wave)
    {
        stageWave = wave;
        stage = BeachStageCatalog.Get(chapter.Id, wave);
        operation = new BeachOperationState(stage.Operation, operation.CampaignMask);
        operation.RecordBossHealth(operationBoss.Health.CurrentHealth / operationBoss.Health.MaxHealth);
        pressureRelieved = false;
        playerHealth.SetStageSafe(false);
        CancelOperationBeam();
        FailureReason = null;
        operationRunning = true;
        RefreshOperation();
    }

    private void UpdateDragonLinks()
    {
        if (operationBoss == null) return;
        if (armorOutline != null)
        {
            armorOutline.enabled = !operation.ShieldSupplyStopped && !operation.BossDown;
        }

        for (int i = 0; i < operationTargets.Count; i++)
        {
            var link = i == 0 ? armorLink : supportLink;
            if (link == null) continue;
            link.enabled = operationTargets[i].gameObject.activeSelf && !operation.BossDown;
            link.positionCount = 2;
            link.SetPosition(0, operationTargets[i].transform.position + Vector3.up * 1.5f);
            link.SetPosition(1, operationBoss.transform.position + Vector3.up * 2f);
        }
    }

    public void ApplyOperationEncounterState()
    {
        if (operation == null) return;
        if (operation.Kind == BeachOperationKind.TowerChoice && operation.LocalGridReinforcementsStopped)
        {
            enemies.StopMissionReinforcements();
        }

        if (operation.ReinforcementsStopped && !operation.IsMainGridOperation)
        {
            enemies.StopMissionReinforcements(operation.IsDragon);
        }

        if (UsesTacticalMedicine && TacticalCommandDisabled)
        {
            enemies.SuppressTacticalEliteArrivals();
        }

        if (operation.BossDown)
        {
            enemies.CancelMissionBossArrival();
        }

        if (operation.CommanderDown)
        {
            enemies.CancelPendingMissionRole(BeachEncounterRole.Commander);
        }
    }

    public void CaptureOperation(BeachChapterCheckpoint checkpoint)
    {
        if (checkpoint.chapter == 6 && operationChapter == 6)
        {
            if (operation != null && (operation.Kind == BeachOperationKind.Intercept || operation.Kind == BeachOperationKind.RescueSignal))
            {
                rescueIntegrity = operation.StationIntegrity;
            }

            checkpoint.rescueIntegrityKnown = true;
            checkpoint.rescueIntegrity = rescueIntegrity;
        }

        if (operation == null || chapter.Id != checkpoint.chapter || stageWave != checkpoint.wave)
        {
            if (checkpoint.chapter == operationChapter && BeachStageCatalog.Get(checkpoint.chapter, checkpoint.wave).Operation != BeachOperationKind.None)
            {
                checkpoint.operationVersion = 2;
                checkpoint.operationStageId = checkpoint.chapter * 10 + checkpoint.wave;
                checkpoint.operationCampaign = operationCampaign;
                checkpoint.operationIntegrity = 100f;
            }

            return;
        }

        operation.Capture(checkpoint, chapter.Id * 10 + stageWave);
        checkpoint.operationBossHealth = operationBoss != null && !operationBoss.Health.IsDead ? operationBoss.Health.CurrentHealth : restoredBossHealth;
        if (chapter.Id == 25)
        {
            checkpoint.finalBossHealth = checkpoint.operationBossHealth;
        }
    }

    private void RestoreOperation(BeachChapterCheckpoint checkpoint)
    {
        if (operation.Restore(checkpoint, chapter.Id * 10 + stageWave))
        {
            operationCampaign = operation.CampaignMask;
            restoredBossHealth = checkpoint.finalBossHealth > 0f ? checkpoint.finalBossHealth : checkpoint.operationBossHealth;
        }

        if (chapter.Id == 6 && checkpoint.rescueIntegrityKnown)
        {
            rescueIntegrity = checkpoint.rescueIntegrity;
            operation.RestoreStationIntegrity(rescueIntegrity);
        }

        ApplyOperationNodes();
        RefreshOperation();
    }

    private void RefreshOperation()
    {
        if (UsesTacticalMedicine)
        {
            RefreshTacticalMedicine();
            return;
        }

        ObjectiveComplete = operation.Complete;
        if (ObjectiveComplete)
        {
            RelievePressure();
        }

        switch (operation.Kind)
        {
            case BeachOperationKind.BeamLesson:
                ObjectiveStatus = "击毁光束炮台 " + (operation.Complete ? 1 : 0) + "/2";
                break;
            case BeachOperationKind.Capacitor:
                ObjectiveStatus = "击毁光束炮台 " + (operation.Complete ? 2 : 1) + "/2";
                break;
            case BeachOperationKind.Commander:
            case BeachOperationKind.RemainingTower:
                ObjectiveStatus = "击败据点指挥官";
                break;
            case BeachOperationKind.Courier:
                ObjectiveStatus = operation.CommanderDown ? "走近掉落情报回收 · 无需清空护卫" : "追击通信官 · 橙色菱形目标正在转移";
                break;
            case BeachOperationKind.Medicine:
                ObjectiveStatus = operation.Carrying ? "把药箱送到救护站" : "靠近药箱自动拾取";
                break;
            case BeachOperationKind.Intercept:
            case BeachOperationKind.RescueSignal:
                ObjectiveStatus = "守住救护站 " + operation.Interceptions + "/" + operation.RequiredInterceptions + " · " + Mathf.CeilToInt(operation.StationIntegrity) + "%";
                break;
            case BeachOperationKind.TowerChoice:
                ObjectiveStatus = operation.MainGridChoiceMade ? "主网干扰完成 · " + GridRiskHint : "拆炮台停止陷阱 · 拆接收器停止增援 · 再选一处主网接口使用充能";
                break;
            case BeachOperationKind.InstallationCore:
                ObjectiveStatus = "摧毁据点核心";
                break;
            default:
                ObjectiveStatus = "击败岛心巨龙";
                break;
        }

        ObjectivePosition = operation.Kind == BeachOperationKind.Medicine ? operation.Carrying ? operationStation.position : operationCargo.position : operationStation != null ? operationStation.position : stageOrigin;
        if (operation.Kind == BeachOperationKind.Courier && operation.CommanderDown && operationCargo != null)
        {
            ObjectivePosition = operationCargo.position;
        }

        foreach (var target in operationTargets)
        {
            if (target.gameObject.activeSelf)
            {
                ObjectivePosition = target.transform.position;
                break;
            }
        }

        if (MainGridChargeAvailable)
        {
            float nearest = float.PositiveInfinity;
            foreach (var terminal in gridInterfaces)
            {
                if (terminal == null || !terminal.gameObject.activeSelf) continue;
                float distance = (terminal.position - player.position).sqrMagnitude;
                if (distance < nearest)
                {
                    nearest = distance;
                    ObjectivePosition = terminal.position;
                }
            }
        }

        if (operation.IsDragon && operationBoss != null)
        {
            ObjectivePosition = operationBoss.transform.position;
        }

        foreach (var enemy in operationEnemies)
        {
            if (enemy != null && !enemy.Resolved)
            {
                ObjectivePosition = enemy.transform.position;
                break;
            }
        }

        if (beacon != null)
        {
            beacon.gameObject.SetActive(!ObjectiveComplete);
            if (!ObjectiveComplete)
            {
                beacon.Show(
                    ObjectivePosition,
                    MainGridChargeAvailable ? "主网接口 · 仅可选择一项" : operation.IsDragon ? "巨龙" : operationStation != null ? "救护站" : "目标"
                );
            }
        }
    }

    private void CleanupOperation()
    {
        CleanupTacticalMedicine();
        if (operation != null)
        {
            operationCampaign = operation.CampaignMask;
        }

        if (chapter != null && chapter.Id == 6 && operation != null && (operation.Kind == BeachOperationKind.Intercept || operation.Kind == BeachOperationKind.RescueSignal))
        {
            rescueIntegrity = operation.StationIntegrity;
        }

        if (operationBoss != null && !operationBoss.Health.IsDead)
        {
            restoredBossHealth = operationBoss.Health.CurrentHealth;
        }

        if (enemies != null)
        {
            enemies.MissionEnemySpawned -= OperationEnemySpawned;
        }

        if (playerHealth != null)
        {
            playerHealth.OnTakeDamageEvent -= OperationPlayerHit;
        }

        foreach (var enemy in operationEnemies)
        {
            if (enemy != null)
            {
                enemy.Detach();
            }
        }

        operationEnemies.Clear();
        if (operationBoss != null)
        {
            operationBoss.Health.OnDeath -= OperationBossDied;
            operationBoss.Health.SetMissionDamageGate(null);
            operationBoss.Health.SetMissionDamageScale(null);
            operationBoss.SetMissionAirControl(false, null);
        }

        CancelOperationBeam();
        operationBoss = null;
        operationWarning = null;
        operationEmitter = operationStation = operationCargo = null;
        armorLink = supportLink = armorOutline = null;
        for (int i = 0; i < stripWarnings.Length; i++)
        {
            stripWarnings[i] = null;
        }

        if (carriedMedicine != null)
        {
            if (Application.isPlaying)
            {
                Destroy(carriedMedicine);
            }
            else
            {
                DestroyImmediate(carriedMedicine);
            }

            carriedMedicine = null;
        }

        operationTargets.Clear();
        operationRunning = false;
        repairActive = gridWorking = false;
        gridClock = 0f;
        gridNode = -1;
        for (int i = 0; i < gridInterfaces.Length; i++)
        {
            gridInterfaces[i] = null;
        }
    }
}
