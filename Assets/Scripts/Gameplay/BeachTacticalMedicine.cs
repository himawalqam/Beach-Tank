using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Optional command suppression and crane cover never gate medicine delivery.
/// </summary>
public sealed partial class BeachChapterMission
{
    private Transform craneConsole;
    private Transform craneCargo;
    private BoxCollider craneBody;
    private NavMeshObstacle craneObstacle;
    private Vector3 craneLanding;
    private Vector3 craneStart;
    private bool craneActive;
    private bool craneLowering;
    private float craneClock;
    private float tacticalElapsed;

    public bool UsesTacticalMedicine => operation != null && operation.Kind == BeachOperationKind.TacticalMedicine;

    public bool IsTacticalPrototype => UsesTacticalMedicine && stage == BeachTacticalPlan.Stage;

    public bool TacticalCommandDisabled => UsesTacticalMedicine ? operation.TacticalCommandDisabled : chapter != null && chapter.Id == 6 && (operationCampaign & 8) != 0;

    public bool TacticalCraneDeployed => UsesTacticalMedicine ? operation.TacticalCraneDeployed : chapter != null && chapter.Id == 6 && (operationCampaign & 16) != 0;

    public string TacticalSummary => "用时 " + Mathf.CeilToInt(tacticalElapsed) + " 秒\n指挥站：" + (TacticalCommandDisabled ? "已压制" : "未处理") + " · 起重机：" + (TacticalCraneDeployed ? "已部署掩体" : "未使用");

    private string TacticalAction => active && operationRunning && !operation.Complete && !operation.TacticalCraneDeployed && !craneActive && !craneLowering && craneConsole != null && CloseTo(craneConsole) ? "操作起重机" : null;

    private string TacticalUrgency => craneActive ? "起重机操作 " + Mathf.FloorToInt(craneClock / 3f * 100f) + "% · 移动或受击中断" : craneLowering ? "货箱吊放中 · 请让出吊放区" : (TacticalCommandDisabled ? "精英增援已限制 · 普通守军持续补充" : "可选：射毁指挥站限制精英") + (operation.TacticalCraneDeployed ? " · 货箱掩体已落地" : " · 操作起重机获得掩体");

    private void BeginTacticalMedicine()
    {
        tacticalElapsed = craneClock = 0f;
        craneActive = craneLowering = false;
        operationCargo = OperationProp("mission-cargo", 1, "药箱仓库 · 靠近取药", false, false);
        operationStation = OperationProp("supply-depot", 6, "救护站 · 带药靠近交付", true, false);
        OperationTarget(0, "relay-terminal", 3, "可选 · 指挥站\n射毁限制装甲与炮兵增援");
        craneConsole = OperationProp("relay-terminal", 2, "可选 · 起重机\n交互并停留三秒形成掩体", true, false);
        CreateDeliveryRing();
        CreateCarriedMedicine();
    }

    private void CreateCraneCover()
    {
        Vector3 direction = operationCargo.position - operationStation.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.1f)
        {
            direction = Vector3.forward;
        }

        Quaternion rotation = Quaternion.LookRotation(direction);
        Vector3 middle = (operationCargo.position + operationStation.position) * 0.5f;
        // Prefer a clear portion of the delivery route. Leave walkable space on both sides of the box.
        var offsets = new[] {
            Vector3.zero,
            rotation * Vector3.right * 3f,
            rotation * Vector3.left * 3f,
            rotation * Vector3.forward * 4f,
            rotation * Vector3.back * 4f
        };
        bool found = false;
        foreach (var offset in offsets)
        {
            NavMeshHit ground;
            if (!NavMesh.SamplePosition(middle + offset, out ground, 2f, NavMesh.AllAreas)) continue;
            Vector3 center = ground.position + Vector3.up * 1.2f;
            if (Physics.OverlapBox(center, new Vector3(2.8f, 1f, 1.5f), rotation, ~0, QueryTriggerInteraction.Ignore).Length != 0)
            {
                continue;
            }

            bool sides = true;
            foreach (float side in new[] { -3.3f, 3.3f })
            {
                NavMeshHit stand;
                if (!NavMesh.SamplePosition(ground.position + rotation * Vector3.right * side, out stand, 0.6f, NavMesh.AllAreas))
                {
                    sides = false;
                    break;
                }
            }

            if (!sides) continue;
            craneLanding = ground.position;
            found = true;
            break;
        }

        if (!found)
        {
            if (craneConsole != null)
            {
                craneConsole.gameObject.SetActive(false);
            }

            Debug.LogWarning("Tactical sample: no clear crane landing; direct medicine delivery remains available.", this);
            return;
        }

        var root = new GameObject("起重机吊放货箱");
        root.transform.SetParent(missionRoot.transform);
        root.transform.SetPositionAndRotation(craneLanding + Vector3.up * 5f, rotation);
        craneCargo = root.transform;
        var visual = SpawnModel("crate", root.transform.position, rotation);
        if (visual == null)
        {
            visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        }

        visual.transform.SetParent(root.transform, false);
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;
        foreach (var collider in visual.GetComponentsInChildren<Collider>())
        {
            collider.enabled = false;
        }

        Bounds bounds;
        if (BeachCollisionGeometry.TryLocalBounds(visual, out bounds))
        {
            visual.transform.localScale = Vector3.Scale(
                visual.transform.localScale,
                new Vector3(
                    4.4f / Mathf.Max(0.1f, bounds.size.x),
                    2.2f / Mathf.Max(0.1f, bounds.size.y),
                    1.8f / Mathf.Max(0.1f, bounds.size.z)
                )
            );
            if (BeachCollisionGeometry.TryLocalBounds(root, out bounds))
            {
                visual.transform.localPosition -= bounds.center - Vector3.up * 1.1f;
            }
        }

        craneBody = root.AddComponent<BoxCollider>();
        craneBody.center = Vector3.up * 1.1f;
        craneBody.size = new Vector3(4.4f, 2.2f, 1.8f);
        craneBody.enabled = false;
        craneObstacle = root.AddComponent<NavMeshObstacle>();
        craneObstacle.shape = NavMeshObstacleShape.Box;
        craneObstacle.center = craneBody.center;
        craneObstacle.size = craneBody.size;
        craneObstacle.carving = true;
        craneObstacle.enabled = false;
        var mast = GameObject.CreatePrimitive(PrimitiveType.Cube);
        mast.name = "吊架立柱";
        mast.transform.SetParent(missionRoot.transform);
        mast.transform.position = craneLanding + rotation * Vector3.right * 3.6f + Vector3.up * 4f;
        mast.transform.localScale = new Vector3(0.25f, 8f, 0.25f);
        mast.GetComponent<Collider>().enabled = false;
        var boom = GameObject.CreatePrimitive(PrimitiveType.Cube);
        boom.name = "吊架横梁";
        boom.transform.SetParent(missionRoot.transform);
        boom.transform.SetPositionAndRotation(craneLanding + rotation * Vector3.right * 1.5f + Vector3.up * 8f, rotation);
        boom.transform.localScale = new Vector3(4.5f, 0.25f, 0.25f);
        boom.GetComponent<Collider>().enabled = false;
        var cable = OperationLine("吊索", root.transform, new Color(0.85f, 0.85f, 0.85f), 0.06f);
        cable.positionCount = 2;
        cable.SetPosition(0, craneLanding + Vector3.up * 8f);
        cable.SetPosition(1, craneLanding + Vector3.up * 7.2f);
        craneCable = cable;
        if (TacticalCraneDeployed)
        {
            RestoreCraneCover();
        }
    }

    private LineRenderer craneCable;

    private void RestoreCraneCover()
    {
        if (craneCargo == null) return;
        craneCargo.position = craneLanding;
        craneBody.enabled = craneObstacle.enabled = true;
        if (craneCable != null)
        {
            craneCable.SetPosition(1, craneLanding + Vector3.up * 2.2f);
        }

        Physics.SyncTransforms();
    }

    private void RestoreRescuePreparation()
    {
        if (chapter.Id != 6 || !TacticalCraneDeployed || operationStation == null) return;
        operationCargo = OperationProp("mission-cargo", 1, "药箱运输路线", false, false);
        Physics.SyncTransforms();
        CreateCraneCover();
        operationCargo.gameObject.SetActive(false);
    }

    private bool TryTacticalInteract()
    {
        if (string.IsNullOrEmpty(TacticalAction)) return false;
        craneActive = true;
        craneClock = 0f;
        craneStart = player.position;
        return true;
    }

    private void TickTacticalMedicine(float delta)
    {
        if (operation.Complete) return;
        tacticalElapsed += delta;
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

        if (craneActive)
        {
            if (!CloseTo(craneConsole) || (player.position - craneStart).sqrMagnitude > 0.36f || operation.Complete)
            {
                craneActive = false;
                craneClock = 0f;
            }
            else
            {
                craneClock += delta;
                if (craneClock >= 3f)
                {
                    craneActive = false;
                    craneLowering = true;
                }
            }
        }

        if (craneLowering && craneCargo != null && !operation.Complete)
        {
            Vector3 next = Vector3.MoveTowards(craneCargo.position, craneLanding, delta * 4f);
            bool landing = (next - craneLanding).sqrMagnitude < 0.0001f;
            // Wait above occupied ground instead of materializing a solid box inside a character.
            if (!landing || Physics.OverlapBox(
                craneLanding + Vector3.up * 1.2f,
                new Vector3(2.8f, 1f, 1.5f),
                craneCargo.rotation,
                ~0,
                QueryTriggerInteraction.Ignore
            ).Length == 0)
            {
                craneCargo.position = next;
                if (craneCable != null)
                {
                    craneCable.SetPosition(1, craneCargo.position + Vector3.up * 2.2f);
                }

                if (landing)
                {
                    craneBody.enabled = craneObstacle.enabled = true;
                    craneLowering = false;
                    operation.DeployTacticalCrane();
                    operationCampaign = operation.CampaignMask;
                    Physics.SyncTransforms();
                    BeachVfx.Play(BeachVfx.Cue.Collect, craneLanding + Vector3.up, Vector3.up);
                }
            }
        }

        RefreshTacticalMedicine();
    }

    private void RefreshTacticalMedicine()
    {
        ObjectiveComplete = operation.Complete;
        if (ObjectiveComplete)
        {
            RelievePressure();
            return;
        }

        ObjectiveStatus = (operation.Carrying ? "送药回救护站" : "前往仓库取药") + " · 指挥站" + (operation.TacticalCommandDisabled ? "已压制" : "未处理") + " · 掩体" + (operation.TacticalCraneDeployed ? "已部署" : "未部署");
        ObjectivePosition = operation.Carrying ? operationStation.position : operationCargo.position;
        if (beacon != null)
        {
            beacon.gameObject.SetActive(!ObjectiveComplete);
            if (!ObjectiveComplete)
            {
                beacon.Show(ObjectivePosition, operation.Carrying ? "救护站" : "药箱仓库");
            }
        }
    }

    private void CleanupTacticalMedicine()
    {
        craneActive = craneLowering = false;
        craneClock = 0f;
        craneConsole = craneCargo = null;
        craneBody = null;
        craneObstacle = null;
        craneCable = null;
    }
}
