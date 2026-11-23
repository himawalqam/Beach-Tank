using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Combat-time escort: coastal sailing, enemy interception, dock work and finite repairs.
/// </summary>
public sealed class BeachEscortMission : MonoBehaviour
{
    private BeachEscortRoutes.Route route;
    private Transform player;
    private Transform visual;
    private Quaternion modelRotation;
    private PlayerWaterRefuge refuge;
    private WaterRefugeZone water;
    private Health health;
    private readonly HashSet<EnemyAI> attackers = new HashSet<EnemyAI>();
    private static readonly System.Predicate<EnemyAI> ExpiredAttacker = enemy => enemy == null || !enemy.isActiveAndEnabled || enemy.State == EnemyAI.AIState.Dead;
    private readonly List<GameObject> dockMarkers = new List<GameObject>();
    private int chapter;
    private int pointIndex;
    private int checkpoint;
    private int repairs;
    private float clock;
    private float scanClock;
    private float dockClock;
    private float repairClock;
    private float lastDamageAt;
    private float barHeight = 2.2f;
    private bool joined;
    private bool waitingAtDock;
    private string state;
    private string waitBlockedBy;
    private BeachEscortCrew crew;

    public float DockSeconds => chapter == 16 ? 6f : chapter == 24 ? 5f : 4f;
    public bool WaitingAtDock => waitingAtDock;
    public string DockActivity => chapter == 16 ? "海员登船" : chapter == 9 ? "搬运物资" : "海员检查泊位";
    public BeachMissionWait Wait => Failed || Complete ? default : waitingAtDock
        ? new BeachMissionWait(DockActivity, DockSeconds, DockSeconds - dockClock, waitBlockedBy)
        : chapter == 13 && joined && clock % 18f >= 12f
            ? new BeachMissionWait("等待潮汐通航", 6f, 18f - clock % 18f) : default;

    public Health Hull => health;

    public int CompletedStops => checkpoint;

    public void RestoreStops(int stops)
    {
        checkpoint = Mathf.Clamp(stops, 0, route.checkpointIndices.Length);
        joined = checkpoint > 0;
        waitingAtDock = false;
        dockClock = 0;
        waitBlockedBy = null;
        if (crew != null) crew.ResetDock();
        int previous = checkpoint > 0 ? route.checkpointIndices[checkpoint - 1] : 0;
        transform.position = route.waterPoints[previous];
        pointIndex = Mathf.Min(previous + 1, route.waterPoints.Length - 1);
        if (checkpoint > 0 && crew != null)
        {
            crew.BeginDock(route.shorePoints[previous]);
            crew.FinishDock();
        }
        for (int i = 0; i < dockMarkers.Count; i++)
        {
            dockMarkers[i].SetActive(i > checkpoint || i == 0 && !joined);
        }

        Complete = checkpoint == route.checkpointIndices.Length;
        state = Complete ? "船只安全抵达" : "继续护航 · 前往蓝色标记";
    }

    public bool Complete { get; private set; }

    public bool Failed => health == null || health.IsDead;

    public string Status => "护航 " + checkpoint + "/" + route.checkpointIndices.Length + " · " + state;

    public Vector3 GuidePosition => route.shorePoints[GuideIndex];

    private int GuideIndex => waitingAtDock ? route.checkpointIndices[checkpoint] : joined ? pointIndex : 0;

    public bool RequiresCloseEscort => chapter != 7;

    public Vector3 BarPosition => transform.position + Vector3.up * barHeight;

    public bool CanRepair => !Failed && !Complete && repairs > 0 && health.CurrentHealth < health.MaxHealth && Nearby(9f) && clock - lastDamageAt >= 2f && repairClock <= 0f;

    private BeachLoadoutRuntime equipment;

    private float RepairAmount => 60f * (equipment != null ? equipment.RepairMultiplier : 1f);

    public string RepairHint => "船体 +" + Mathf.RoundToInt(RepairAmount) + " · " + BeachEconomy.BoatRepairCost + " 金币 · 剩余 " + repairs + " 次";

    public void Initialize(
        BeachEscortRoutes.Route path,
        int chapterId,
        Transform avatar,
        PlayerWaterRefuge environment,
        Transform model,
        Material markerMaterial
    )
    {
        route = path;
        chapter = chapterId;
        player = avatar;
        refuge = environment;
        water = environment.WaterZone;
        visual = model;
        crew = gameObject.AddComponent<BeachEscortCrew>();
        crew.Initialize(visual, chapterId);
        equipment = avatar.GetComponent<BeachLoadoutRuntime>();
        modelRotation = visual.localRotation;
        health = GetComponent<Health>();
        health.SetEncounterMaxHealth(chapter == 24 ? 420f : chapter == 16 ? 360f : 300f);
        health.OnTakeDamageEvent += OnDamaged;
        repairs = chapter == 16 ? 2 : 3;
        pointIndex = 1;
        state = RequiresCloseEscort ? "前往码头接船" : "保护灯塔补给船";
        Vector3 forward = route.waterPoints[1] - route.waterPoints[0];
        forward.y = 0f;
        transform.rotation = Quaternion.LookRotation(forward);
        foreach (var renderer in visual.GetComponentsInChildren<MeshRenderer>())
        {
            barHeight = Mathf.Max(barHeight, renderer.bounds.max.y - transform.position.y + 0.4f);
        }

        if (markerMaterial != null)
        {
            AddDockMarker(path.shorePoints[0], markerMaterial, "接船码头");
            for (int i = 0; i < path.checkpointIndices.Length; i++)
            {
                AddDockMarker(path.shorePoints[path.checkpointIndices[i]], markerMaterial, "停靠站 " + (i + 1));
            }
        }
    }

    public bool TryRepair()
    {
        if (!CanRepair) return false;
        health.Heal(RepairAmount);
        repairs--;
        repairClock = 6f;
        return true;
    }

    public void Tick(float deltaTime)
    {
        if (deltaTime <= 0f || Failed || Complete) return;
        clock += deltaTime;
        scanClock -= deltaTime;
        repairClock = Mathf.Max(0f, repairClock - deltaTime);
        if (crew != null) crew.TickAboard(deltaTime);
        if (scanClock <= 0f)
        {
            scanClock = 0.75f;
            if (joined)
            {
                AssignAttackers();
            }
        }

        if (visual != null)
        {
            visual.localRotation = modelRotation * Quaternion.Euler(Mathf.Sin(clock * 1.4f) * 1.1f, 0f, Mathf.Sin(clock * 1.8f) * 1.8f);
        }

        if (RequiresCloseEscort && !Nearby(chapter == 16 ? 21f : 19f))
        {
            waitBlockedBy = "等待护航员跟上 · 靠近船只后继续";
            if (crew != null) crew.Pause();
            state = joined ? "等待护航员跟上" : "前往码头接船";
            return;
        }

        joined = true;
        if (dockMarkers.Count > 0)
        {
            dockMarkers[0].SetActive(false);
        }

        if (RequiresCloseEscort && HasBlockade())
        {
            waitBlockedBy = "作业暂停 · 清除船边拦截者";
            if (crew != null) crew.Pause();
            state = "清除船边拦截者";
            return;
        }

        if (waitingAtDock)
        {
            waitBlockedBy = null;
            dockClock += deltaTime;
            float hold = DockSeconds;
            state = DockActivity;
            if (crew != null) crew.ShowProgress(dockClock / hold, deltaTime);
            if (dockClock < hold) return;
            checkpoint++;
            waitingAtDock = false;
            dockClock = 0f;
            if (crew != null) crew.FinishDock();
            if (checkpoint < dockMarkers.Count)
            {
                dockMarkers[checkpoint].SetActive(false);
            }

            if (chapter == 9)
            {
                health.Heal(25f);
            }

            if (checkpoint >= route.checkpointIndices.Length)
            {
                Complete = true;
                state = "船只安全抵达";
                RestoreTargets();
                return;
            }
            // This tick was spent working at the dock; sailing resumes on the next tick.
            return;
        }

        if (chapter == 13 && clock % 18f >= 12f)
        {
            state = "等待潮汐通航";
            return;
        }

        Vector3 destination = route.waterPoints[pointIndex];
        float speed = chapter == 16 ? 2.9f : chapter == 24 ? 2.1f : 2.4f;
        bool damagedEngine = chapter == 24 && health.CurrentHealth < health.MaxHealth * 0.3f;
        if (damagedEngine)
        {
            speed *= 0.45f;
        }

        Vector3 next = Vector3.MoveTowards(transform.position, destination, speed * deltaTime);
        Vector3 surface;
        if (water != null && water.TryGetSurfacePoint(next, out surface))
        {
            next.y = surface.y + 0.08f;
        }

        Vector3 direction = destination - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.02f)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 90f * deltaTime);
        }

        transform.position = next;
        state = damagedEngine ? "重创减速 · 请维修" : "沿岸航行";
        if ((transform.position - destination).sqrMagnitude > 0.1f) return;
        if (pointIndex == route.checkpointIndices[checkpoint])
        {
            waitingAtDock = true;
            waitBlockedBy = null;
            if (crew != null) crew.BeginDock(route.shorePoints[pointIndex]);
        }

        if (pointIndex < route.waterPoints.Length - 1)
        {
            pointIndex++;
        }
    }

    private bool Nearby(float radius)
    {
        if (player == null) return false;
        Vector3 delta = player.position - transform.position;
        delta.y = 0f;
        return delta.sqrMagnitude <= radius * radius;
    }

    private void AddDockMarker(Vector3 position, Material material, string title)
    {
        var marker = new GameObject(title);
        marker.transform.SetParent(transform.parent, false);
        marker.transform.position = position + Vector3.up * 0.15f;
        var ring = marker.AddComponent<LineRenderer>();
        ring.sharedMaterial = material;
        ring.useWorldSpace = false;
        ring.positionCount = 33;
        ring.widthMultiplier = 0.1f;
        ring.startColor = ring.endColor = new Color(1f, 0.82f, 0.3f);
        ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ring.receiveShadows = false;
        for (int i = 0; i < 33; i++)
        {
            float angle = i * Mathf.PI / 16f;
            ring.SetPosition(i, new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 1.3f);
        }

        dockMarkers.Add(marker);
    }

    private bool HasBlockade()
    {
        foreach (var enemy in attackers)
        {
            if (enemy == null || !enemy.isActiveAndEnabled || enemy.State == EnemyAI.AIState.Dead) continue;
            Vector3 delta = enemy.transform.position - transform.position;
            delta.y = 0f;
            if (delta.sqrMagnitude < 10f * 10f) return true;
        }

        return false;
    }

    private void AssignAttackers()
    {
        attackers.RemoveWhere(ExpiredAttacker);
        foreach (var enemy in EnemyAI.ActiveEnemies)
        {
            if (enemy == null || enemy.State == EnemyAI.AIState.Dead || enemy.HabitatSettings == null || !enemy.HabitatSettings.IsWater)
            {
                continue;
            }

            if (enemy.GetComponent<BeachBossController>() != null) continue;
            Vector3 delta = enemy.transform.position - transform.position;
            delta.y = 0f;
            if (delta.sqrMagnitude <= 32f * 32f)
            {
                attackers.Add(enemy);
                if (enemy.CombatTarget != transform)
                {
                    enemy.ConfigureTarget(transform, refuge);
                }
            }
            else if (attackers.Remove(enemy))
            {
                enemy.ConfigureTarget(player, refuge);
            }
        }
    }

    private void OnDamaged(float amount) => lastDamageAt = clock;

    public void RestoreTargets()
    {
        foreach (var enemy in attackers)
        {
            if (enemy != null && enemy.State != EnemyAI.AIState.Dead)
            {
                enemy.ConfigureTarget(player, refuge);
            }
        }

        attackers.Clear();
    }

    private void OnDestroy()
    {
        if (health != null)
        {
            health.OnTakeDamageEvent -= OnDamaged;
        }

        RestoreTargets();
    }
}
