using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;

public enum BeachCombatObjectiveKind
{
    None,
    DualRelayDefense,
    ConvoyIntercept,
    BatterySiege
}

/// <summary>
/// Stage-owned combat objectives. Gun/AI damage remains authoritative Health damage;
/// proximity never completes an objective. The chapter owns enemy arrivals and pause.
/// </summary>
public sealed class BeachCombatScenario : IDisposable
{
    private sealed class Battery
    {
        public Health core;
        public Health weakpoint;
        public BeachCombatTarget coreMarker;
        public BeachCombatTarget weakMarker;
        public BeachBatteryCycle cycle;
        public LineRenderer telegraph;
        public Action onShot;
        public Action onWindup;
    }

    private const float ArrivalGrace = 4f;
    private static readonly Color FriendlyColor = new Color(0.25f, 0.95f, 0.85f);
    private static readonly Color DangerColor = new Color(1f, 0.35f, 0.12f);
    private static readonly Color ExposedColor = new Color(1f, 0.85f, 0.25f);
    private readonly Health player;
    private readonly Transform root;
    private readonly Func<string, Vector3, Quaternion, GameObject> spawnModel;
    private readonly Material markerMaterial;
    private readonly TMP_FontAsset font;
    private readonly List<Health> targets = new List<Health>();
    private readonly List<Health> relays = new List<Health>(2);
    private readonly List<BeachCombatTarget> relayMarkers = new List<BeachCombatTarget>(2);
    private readonly List<Battery> batteries = new List<Battery>(2);
    private readonly List<Vector3> convoyRoute = new List<Vector3>();
    private Health transport;
    private BeachCombatTarget transportMarker;
    private Health siegeRelay;
    private float elapsed;
    private float duration;
    private float convoySpeed;
    private float convoyTravelled;
    private float convoyDistance;
    private int convoyCorner;
    private int brokenEngines;
    private int repairs = 2;
    private bool active = true;
    private bool disposed;
    private bool artilleryDamage;
    private float repairCooldown;

    public BeachCombatObjectiveKind Kind { get; }
    public bool ObjectiveComplete { get; private set; }
    public string FailureReason { get; private set; }
    public bool HasFailed => !string.IsNullOrEmpty(FailureReason);
    public float Remaining => Mathf.Max(0f, duration - elapsed);
    public float Elapsed => elapsed;
    public int DestroyedTargets
    {
        get
        {
            if (Kind == BeachCombatObjectiveKind.ConvoyIntercept) return transport != null && transport.IsDead ? 1 : 0;
            int dead = 0;
            for (int i = 0; i < batteries.Count; i++) if (batteries[i].core.IsDead) dead++;
            return dead;
        }
    }
    public IReadOnlyList<Health> Targets => targets;
    public IReadOnlyList<Vector3> ConvoyRoute => convoyRoute;
    public Health ProtectedFacility => Kind == BeachCombatObjectiveKind.DualRelayDefense
        ? relays.Count > 0 ? relays[Mathf.FloorToInt(elapsed / 8f) % relays.Count] : null : siegeRelay;
    public float FacilityIntegrity
    {
        get
        {
            if (Kind == BeachCombatObjectiveKind.DualRelayDefense)
            {
                float lowest = 1f;
                for (int i = 0; i < relays.Count; i++) lowest = Mathf.Min(lowest, relays[i].CurrentHealth / relays[i].MaxHealth);
                return lowest;
            }
            return siegeRelay != null ? siegeRelay.CurrentHealth / siegeRelay.MaxHealth : 1f;
        }
    }
    public string InteractionAction => RepairTarget() != null ? "修复中继 · 剩" + repairs + "次" : null;

    public BeachCombatScenario(
        BeachCombatObjectiveKind kind,
        Transform parent,
        Health playerHealth,
        EnemyDirector director,
        Func<int, Vector3> point,
        Func<string, Vector3, Quaternion, GameObject> modelFactory,
        Material material = null,
        TMP_FontAsset objectiveFont = null,
        float seconds = 75f)
    {
        Kind = kind;
        player = playerHealth;
        spawnModel = modelFactory;
        markerMaterial = material;
        font = objectiveFont;
        var container = new GameObject("Combat objective " + kind);
        root = container.transform;
        root.SetParent(parent, false);
        duration = kind == BeachCombatObjectiveKind.DualRelayDefense ? Mathf.Clamp(seconds, 45f, 85f)
            : kind == BeachCombatObjectiveKind.ConvoyIntercept ? 68f : 100f;
        if (player == null || point == null || kind == BeachCombatObjectiveKind.None)
        {
            Fail("战斗目标未就绪");
            return;
        }
        // The director deliberately remains the sole owner of enemy budgets and arrivals.
        if (kind == BeachCombatObjectiveKind.DualRelayDefense) BeginRelays(point);
        else if (kind == BeachCombatObjectiveKind.ConvoyIntercept) BeginConvoy(point);
        else BeginBatteries(point);
    }

    public Health FacilityTargetFor(int selector)
    {
        if (Kind != BeachCombatObjectiveKind.DualRelayDefense || relays.Count == 0 || disposed || ObjectiveComplete || HasFailed) return null;
        return relays[(selector & int.MaxValue) % relays.Count];
    }

    public Vector3 ObjectivePosition
    {
        get
        {
            if (Kind == BeachCombatObjectiveKind.ConvoyIntercept && transport != null) return transport.transform.position;
            if (Kind == BeachCombatObjectiveKind.DualRelayDefense && relays.Count > 0)
            {
                Health weakest = relays[0];
                for (int i = 1; i < relays.Count; i++) if (relays[i].CurrentHealth < weakest.CurrentHealth) weakest = relays[i];
                return weakest.transform.position;
            }
            Battery selected = FocusBattery();
            return selected != null ? (selected.cycle.Phase == BeachBatteryPhase.Windup ? selected.weakpoint : selected.core).transform.position
                : root != null ? root.position : Vector3.zero;
        }
    }

    public BeachMissionWait Wait
    {
        get
        {
            if (disposed || ObjectiveComplete || HasFailed) return default;
            return new BeachMissionWait(Kind == BeachCombatObjectiveKind.DualRelayDefense ? "守住双中继"
                : Kind == BeachCombatObjectiveKind.ConvoyIntercept ? "拦截运输车" : "阻止炮击", duration, Remaining,
                !active || player == null || player.IsDead ? "战斗暂停" : null);
        }
    }

    public BeachMissionPrompt Prompt
    {
        get
        {
            if (ObjectiveComplete) return new BeachMissionPrompt("目标完成", "下一阶段", "危险解除", int.MaxValue);
            if (HasFailed) return new BeachMissionPrompt(FailureReason, "行动失败", "", int.MaxValue - 1);
            if (Kind == BeachCombatObjectiveKind.DualRelayDefense)
                return new BeachMissionPrompt("保护两座中继 · 优先击退进攻者", "中继 A / B", RelayStatus(), 0);
            if (Kind == BeachCombatObjectiveKind.ConvoyIntercept)
                return new BeachMissionPrompt(elapsed < ArrivalGrace ? "准备拦截运输车" : "射击运输车 · 打爆侧面引擎减速", "敌方运输车",
                    "耐久 " + HealthValue(transport) + " · 路程 " + Mathf.FloorToInt(ConvoyProgress * 100f) + "%", brokenEngines);
            Battery focus = FocusBattery();
            bool windup = focus != null && focus.cycle.Phase == BeachBatteryPhase.Windup;
            bool exposed = focus != null && focus.cycle.CoreExposed;
            return new BeachMissionPrompt(windup ? "射击橙色弱点 · 打断炮击" : exposed ? "核心已开 · 集火炮台" : "准备迎击下一轮炮击",
                "岸防炮 " + Mathf.Min(2, DestroyedTargets + 1) + "/2", "已摧毁 " + DestroyedTargets + "/2 · 中继 " + HealthValue(siegeRelay),
                DestroyedTargets * 4 + (windup ? 1 : exposed ? 2 : 0));
        }
    }

    public float ConvoyProgress => convoyDistance > 0f ? Mathf.Clamp01(convoyTravelled / convoyDistance) : 0f;

    public void SetActive(bool value)
    {
        if (disposed) return;
        active = value;
    }

    public void Tick(float delta)
    {
        if (!CanRun || delta <= 0f || float.IsNaN(delta) || float.IsInfinity(delta)) return;
        // The remaining mission budget bounds simulation after unusually long frames.
        delta = Mathf.Min(delta, Remaining);
        float before = elapsed;
        elapsed += delta;
        repairCooldown = Mathf.Max(0f, repairCooldown - delta);
        if (Kind == BeachCombatObjectiveKind.DualRelayDefense)
        {
            for (int i = 0; i < relays.Count; i++)
            {
                if (relays[i].IsDead) { Fail("中继 " + (i == 0 ? "A" : "B") + " 被摧毁"); return; }
                relayMarkers[i].SetState(elapsed < ArrivalGrace ? "准备防守" : "保护目标");
            }
            if (elapsed >= duration) Complete();
        }
        else if (Kind == BeachCombatObjectiveKind.ConvoyIntercept)
        {
            if (transport == null) { Fail("运输车目标丢失"); return; }
            if (transport.IsDead) { Complete(); return; }
            float movementDelta = Mathf.Max(0f, elapsed - ArrivalGrace) - Mathf.Max(0f, before - ArrivalGrace);
            TickConvoy(movementDelta);
            transportMarker.SetState(elapsed < ArrivalGrace ? "即将出发" : brokenEngines > 0 ? "引擎受损 · 已减速" : "正在撤离");
            if (!HasFailed && elapsed >= duration) Fail("拦截超时 · 运输车已撤离");
        }
        else
        {
            if (siegeRelay == null || siegeRelay.IsDead) { Fail("炮击摧毁了友方中继"); return; }
            for (int i = 0; i < batteries.Count; i++)
            {
                Battery battery = batteries[i];
                if (battery.core.IsDead) continue;
                battery.cycle.Tick(delta, battery.onShot, battery.onWindup);
                RefreshBattery(battery);
                if (siegeRelay.IsDead) { Fail("炮击摧毁了友方中继"); return; }
            }
            if (DestroyedTargets == batteries.Count) Complete();
            else if (elapsed >= duration) Fail("未能及时摧毁岸防炮");
        }
    }

    public bool TryInteract()
    {
        Health target = RepairTarget();
        if (target == null) return false;
        target.Heal(70f);
        repairs--;
        repairCooldown = 10f;
        return true;
    }

    private bool CanRun => !disposed && active && root != null && root.gameObject.activeInHierarchy
        && !ObjectiveComplete && !HasFailed && player != null && player.gameObject.activeInHierarchy && !player.IsDead;
    private bool CanReceiveDamage => CanRun && elapsed >= ArrivalGrace;

    private Health RepairTarget()
    {
        if (!CanRun || Kind != BeachCombatObjectiveKind.DualRelayDefense || repairs <= 0 || repairCooldown > 0f) return null;
        for (int i = 0; i < relays.Count; i++)
        {
            Health relay = relays[i];
            if (relay != null && !relay.IsDead && relay.CurrentHealth < relay.MaxHealth && (player.transform.position - relay.transform.position).sqrMagnitude <= 25f) return relay;
        }
        return null;
    }

    private void BeginRelays(Func<int, Vector3> point)
    {
        Vector3 a = point(0);
        Vector3 b = point(1);
        float farthest = (a - b).sqrMagnitude;
        for (int i = 2; i < 5; i++)
        {
            Vector3 candidate = point(i);
            float distance = (candidate - a).sqrMagnitude;
            if (distance > farthest && distance <= 900f) { b = candidate; farthest = distance; }
        }
        if (farthest < 36f) { Fail("双中继部署点距离不足"); return; }
        for (int i = 0; i < 2; i++)
        {
            GameObject relay = Model("relay-terminal", "友方中继 " + (i == 0 ? "A" : "B"), i == 0 ? a : b, 2.1f);
            Health health = AddHealth(relay, 320f, true, "中继 " + (i == 0 ? "A" : "B"), out BeachCombatTarget marker);
            health.SetMissionDamageGate(() => CanReceiveDamage);
            health.OnDeath += RelayDestroyed;
            marker.SetColor(FriendlyColor);
            relays.Add(health);
            relayMarkers.Add(marker);
        }
    }

    private void RelayDestroyed()
    {
        if (!disposed && !ObjectiveComplete && !HasFailed) Fail("一座中继被摧毁");
    }

    private void BeginConvoy(Func<int, Vector3> point)
    {
        var candidates = new Vector3[5];
        for (int i = 0; i < candidates.Length; i++) candidates[i] = point(i);
        if (!TryBuildConvoyRoute(candidates, convoyRoute, out convoyDistance))
        {
            Fail("运输车通路未就绪");
            return;
        }
        GameObject body = Model("cannon-mobile", "敌方运输车", convoyRoute[0], 3.6f);
        transport = AddHealth(body, 400f, false, "运输车", out transportMarker);
        transport.SetMissionDamageGate(() => CanReceiveDamage);
        transport.OnDeath += ConvoyDestroyed;
        convoyCorner = 1;
        // Every valid layout provides about 50 seconds of moving interception opportunity.
        convoySpeed = convoyDistance / 50f;
        body.transform.rotation = Quaternion.LookRotation(Flat(convoyRoute[1] - convoyRoute[0]));
        GameObject cargo = Model("mission-cargo", "运输车货箱", body.transform.position, 1.35f);
        cargo.transform.SetParent(body.transform, false);
        cargo.transform.localPosition = new Vector3(0f, 0.85f, 0.8f);
        for (int i = 0; i < 2; i++)
        {
            GameObject engine = Model("enemy-generator", "运输车侧面引擎 " + (i + 1), body.transform.position, 0.8f);
            engine.transform.SetParent(body.transform, false);
            engine.transform.localPosition = new Vector3(i == 0 ? -1.6f : 1.6f, 0.45f, -0.6f);
            Health engineHealth = AddHealth(engine, 40f, false, "引擎", out BeachCombatTarget engineMarker);
            engineHealth.SetMissionDamageGate(() => CanReceiveDamage && !transport.IsDead);
            engineMarker.SetState("击毁减速");
            engineHealth.OnDeath += () =>
            {
                brokenEngines++;
                transport.TakeDamage(70f);
                engine.SetActive(false);
            };
        }
        AddRouteLine(convoyRoute);
    }

    private void ConvoyDestroyed()
    {
        if (!CanRun) return;
        Complete();
    }

    /// <summary>Find a complete route on the loaded NavMesh, retaining real corners around walls/water.</summary>
    public static bool TryBuildConvoyRoute(IReadOnlyList<Vector3> points, List<Vector3> result, out float distance)
    {
        distance = 0f;
        result.Clear();
        if (points == null || points.Count < 2) return false;
        var path = new NavMeshPath();
        for (int a = 0; a < points.Count; a++)
        {
            NavMeshHit start;
            if (!NavMesh.SamplePosition(points[a], out start, 2f, NavMesh.AllAreas)) continue;
            for (int b = a + 1; b < points.Count; b++)
            {
                NavMeshHit end;
                if (!NavMesh.SamplePosition(points[b], out end, 2f, NavMesh.AllAreas)
                    || !NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path)
                    || path.status != NavMeshPathStatus.PathComplete || path.corners.Length < 2) continue;
                Vector3[] corners = path.corners;
                float length = 0f;
                for (int c = 1; c < corners.Length; c++) length += Vector3.Distance(corners[c - 1], corners[c]);
                if (length <= distance || length > 125f) continue;
                distance = length;
                result.Clear();
                result.AddRange(corners);
            }
        }
        // A very short drive would collapse into a stationary shooting objective.
        return distance >= 16f && result.Count >= 2;
    }

    private void TickConvoy(float delta)
    {
        float movement = convoySpeed * Mathf.Max(0.45f, 1f - brokenEngines * 0.25f) * delta;
        while (movement > 0f && convoyCorner < convoyRoute.Count)
        {
            Vector3 current = transport.transform.position;
            Vector3 target = convoyRoute[convoyCorner];
            float distance = Vector3.Distance(current, target);
            float travel = Mathf.Min(movement, distance);
            Vector3 next = Vector3.MoveTowards(current, target, travel);
            NavMeshHit obstruction;
            if (NavMesh.Raycast(current, next, out obstruction, NavMesh.AllAreas))
            {
                Fail("运输车通路被阻断");
                return;
            }
            transport.transform.position = next;
            Vector3 forward = Flat(target - current);
            if (forward.sqrMagnitude > 0.001f) transport.transform.rotation = Quaternion.LookRotation(forward);
            convoyTravelled += travel;
            movement -= travel;
            if (distance <= travel + 0.001f) convoyCorner++;
            else break;
        }
        if (convoyCorner >= convoyRoute.Count) Fail("运输车抵达出口");
    }

    private void BeginBatteries(Func<int, Vector3> point)
    {
        GameObject relay = Model("relay-terminal", "炮击目标 · 友方中继", point(0), 2.1f);
        siegeRelay = AddHealth(relay, 120f, true, "友方中继", out BeachCombatTarget relayMarker);
        siegeRelay.SetMissionDamageGate(() => CanReceiveDamage && artilleryDamage);
        relayMarker.SetState("最多承受三次炮击");
        for (int i = 0; i < 2; i++)
        {
            int number = i + 1;
            GameObject cannon = Model("cannon", "岸防炮 " + number, point(i + 1), 3.4f);
            var battery = new Battery { cycle = new BeachBatteryCycle(ArrivalGrace + i * 6f) };
            battery.core = AddHealth(cannon, 200f, false, "炮台 " + number, out battery.coreMarker);
            battery.core.SetMissionDamageGate(() => CanReceiveDamage && battery.cycle.CoreExposed);
            GameObject weak = Model("enemy-generator", "炮台 " + number + " 充能弱点", cannon.transform.position, 0.95f);
            weak.transform.SetParent(cannon.transform, false);
            // Above the chassis: the large core collider cannot conceal the interrupt target.
            float chassisTop = cannon.GetComponent<Collider>().bounds.max.y - cannon.transform.position.y;
            weak.transform.localPosition = new Vector3(0f, chassisTop + 0.25f, -0.35f);
            battery.weakpoint = AddHealth(weak, 30f, false, "充能弱点", out battery.weakMarker);
            battery.weakpoint.SetMissionDamageGate(() => CanReceiveDamage && !battery.core.IsDead && battery.cycle.Phase == BeachBatteryPhase.Windup);
            battery.weakpoint.OnDeath += () =>
            {
                if (!battery.cycle.Interrupt()) return;
                battery.core.TakeDamage(35f);
                RefreshBattery(battery);
            };
            battery.core.OnDeath += () =>
            {
                battery.cycle.Destroy();
                battery.weakpoint.gameObject.SetActive(false);
                if (battery.telegraph != null) battery.telegraph.enabled = false;
                Collider collider = battery.core.GetComponent<Collider>();
                if (collider != null) collider.enabled = false;
                battery.coreMarker.SetState("已摧毁");
                if (DestroyedTargets == batteries.Count && batteries.Count == 2) Complete();
            };
            battery.onWindup = () =>
            {
                battery.weakpoint.ResetHealth();
                RefreshBattery(battery);
            };
            battery.onShot = () =>
            {
                if (!CanRun || siegeRelay.IsDead) return;
                artilleryDamage = true;
                siegeRelay.TakeDamage(30f);
                artilleryDamage = false;
                if (siegeRelay.IsDead) Fail("炮击摧毁了友方中继");
            };
            if (markerMaterial != null)
            {
                var warning = new GameObject("炮击预警 · " + number);
                warning.transform.SetParent(root, false);
                battery.telegraph = warning.AddComponent<LineRenderer>();
                battery.telegraph.sharedMaterial = markerMaterial;
                battery.telegraph.positionCount = 2;
                battery.telegraph.useWorldSpace = true;
                battery.telegraph.startColor = battery.telegraph.endColor = DangerColor;
                battery.telegraph.SetPosition(0, cannon.transform.position + Vector3.up * 1.5f);
                battery.telegraph.SetPosition(1, siegeRelay.transform.position + Vector3.up);
                battery.telegraph.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            batteries.Add(battery);
            RefreshBattery(battery);
        }
    }

    private void RefreshBattery(Battery battery)
    {
        bool winding = battery.cycle.Phase == BeachBatteryPhase.Windup;
        bool exposed = battery.cycle.CoreExposed;
        if (battery.telegraph != null)
        {
            battery.telegraph.enabled = winding && !battery.core.IsDead;
            battery.telegraph.widthMultiplier = 0.06f + 0.18f * (1f - battery.cycle.Remaining / BeachBatteryCycle.WindupSeconds);
        }
        battery.weakMarker.SetState(winding ? "射击打断" : "等待充能");
        battery.weakMarker.SetColor(winding ? DangerColor : Color.gray);
        battery.coreMarker.SetState(battery.core.IsDead ? "已摧毁" : winding ? "正在瞄准中继" : exposed ? "核心暴露 · 集火" : "护甲闭合");
        battery.coreMarker.SetColor(exposed ? ExposedColor : Color.gray);
    }

    private Battery FocusBattery()
    {
        Battery fallback = null;
        for (int i = 0; i < batteries.Count; i++)
        {
            Battery battery = batteries[i];
            if (battery.core.IsDead) continue;
            if (battery.cycle.Phase == BeachBatteryPhase.Windup) return battery;
            if (fallback == null || battery.cycle.CoreExposed) fallback = battery;
        }
        return fallback;
    }

    private GameObject Model(string model, string name, Vector3 position, float width)
    {
        var target = new GameObject(name);
        target.transform.SetParent(root, false);
        target.transform.position = position;
        GameObject visual = spawnModel != null ? spawnModel(model, position, Quaternion.identity) : null;
        if (visual != null)
        {
            visual.transform.SetParent(target.transform, true);
            foreach (var collider in visual.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            Bounds bounds;
            if (BeachCollisionGeometry.TryLocalBounds(target, out bounds))
            {
                visual.transform.localScale *= width / Mathf.Max(0.1f, Mathf.Max(bounds.size.x, bounds.size.z));
                if (BeachCollisionGeometry.TryLocalBounds(target, out bounds))
                    visual.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            }
        }
        else
        {
            // Missing content is a visible setup failure, never an invisible objective.
            Fail("战斗模型缺失：" + model);
        }
        var body = target.AddComponent<BoxCollider>();
        BeachCollisionGeometry.FitBox(target, body);
        body.size = Vector3.Max(body.size, new Vector3(0.6f, 0.65f, 0.6f));
        return target;
    }

    private Health AddHealth(GameObject target, float maximum, bool friendly, string title, out BeachCombatTarget marker)
    {
        Health health = target.AddComponent<Health>();
        health.SetEncounterMaxHealth(maximum);
        marker = target.AddComponent<BeachCombatTarget>();
        marker.Initialize(health, friendly, title, markerMaterial, font);
        targets.Add(health);
        return health;
    }

    private void AddRouteLine(List<Vector3> route)
    {
        if (markerMaterial == null) return;
        var go = new GameObject("运输车撤离通路");
        go.transform.SetParent(root, false);
        var line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = markerMaterial;
        line.useWorldSpace = true;
        line.positionCount = route.Count;
        line.widthMultiplier = 0.055f;
        line.startColor = line.endColor = new Color(1f, 0.65f, 0.2f, 0.65f);
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        for (int i = 0; i < route.Count; i++) line.SetPosition(i, route[i] + Vector3.up * 0.08f);
    }

    private string RelayStatus() => relays.Count < 2 ? "部署中" : "A " + HealthValue(relays[0]) + " · B " + HealthValue(relays[1]);
    private static string HealthValue(Health health) => health != null ? Mathf.CeilToInt(health.CurrentHealth).ToString() : "0";
    private static Vector3 Flat(Vector3 value) { value.y = 0f; return value; }

    private void Complete()
    {
        if (disposed || HasFailed) return;
        ObjectiveComplete = true;
        for (int i = 0; i < batteries.Count; i++) if (batteries[i].telegraph != null) batteries[i].telegraph.enabled = false;
    }

    private void Fail(string reason)
    {
        if (disposed || ObjectiveComplete || HasFailed) return;
        FailureReason = reason;
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        active = false;
        for (int i = 0; i < targets.Count; i++)
        {
            Health health = targets[i];
            if (health == null) continue;
            health.SetMissionDamageGate(() => false);
            health.OnDeath -= RelayDestroyed;
            health.OnDeath -= ConvoyDestroyed;
        }
        if (root != null)
        {
            root.gameObject.SetActive(false);
            if (Application.isPlaying) UnityEngine.Object.Destroy(root.gameObject);
            else UnityEngine.Object.DestroyImmediate(root.gameObject);
        }
    }
}
