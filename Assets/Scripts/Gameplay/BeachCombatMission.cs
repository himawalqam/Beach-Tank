using UnityEngine;
using UnityEngine.AI;

/// <summary>Combat scenarios have their own clocks and targets; the chapter owns their phase.</summary>
public sealed partial class BeachChapterMission
{
    private BeachCombatScenario combatScenario;
    private bool combatObjectiveArmed;
    private bool combatPhaseActive = true;
    private bool combatSalvageGranted;
    private Vector3 combatEntry;
    public bool CombatObjectiveArmed => combatObjectiveArmed;
    private BeachMissionPrompt CombatPrompt => combatObjectiveArmed ? combatScenario.Prompt
        : new BeachMissionPrompt("前往战斗区域", "部署地点", "抵达后展开行动");
    public BeachCombatScenario CombatScenario => combatScenario;
    public Health FacilityTargetFor(int selector) => combatScenario != null ? combatScenario.FacilityTargetFor(selector) : null;

    private void BeginCombatObjective()
    {
        var points = new Vector3[5];
        var convoyPoints = townLayout != null && stage.CombatObjective == BeachCombatObjectiveKind.ConvoyIntercept
            ? townLayout.Stage(RouteRegion).convoyPoints : null;
        for (int i = 0; i < points.Length; i++)
        {
            if (convoyPoints != null && convoyPoints.Length >= 2)
            {
                points[i] = convoyPoints[i % convoyPoints.Length];
                continue;
            }
            if (stage.CombatObjective == BeachCombatObjectiveKind.DualRelayDefense
                || stage.CombatObjective == BeachCombatObjectiveKind.BatterySiege)
            {
                int count = stage.CombatObjective == BeachCombatObjectiveKind.DualRelayDefense ? 2 : 3;
                if (i >= count)
                {
                    points[i] = points[i % count];
                }
                else if (!TryFacilityPoint(i, out points[i])) return;
                continue;
            }
            points[i] = ProjectObjective(i);
            for (int attempt = 0; attempt < 32; attempt++)
            {
                bool crowded = false;
                if (i > 0 && (points[i] - points[0]).sqrMagnitude > 900f) crowded = true;
                for (int j = 0; j < i; j++) crowded |= (points[j] - points[i]).sqrMagnitude < 49f;
                if (!crowded) break;
                float angle = (i * 137.5f + attempt * 47f) * Mathf.Deg2Rad;
                Vector3 desired = stageOrigin + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (12f + attempt % 4 * 4f);
                NavMeshHit ground;
                var path = new NavMeshPath();
                if (NavMesh.SamplePosition(desired, out ground, 4f, NavMesh.AllAreas)
                    && (refuge == null || refuge.WaterZone == null || refuge.WaterZone.IsDryGround(ground.position, 1f))
                    && NavMesh.CalculatePath(player.position, ground.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
                {
                    points[i] = ground.position;
                }
            }
        }

        combatScenario = new BeachCombatScenario(stage.CombatObjective, missionRoot.transform, playerHealth, enemies,
            index => points[Mathf.Clamp(index, 0, points.Length - 1)], SpawnModel, objectiveMarkerMaterial, objectiveFont, stage.Seconds,
            chapter.Id == 14 && stageWave == 3);
        combatEntry = combatScenario.ObjectivePosition;
        combatObjectiveArmed = false;
        combatSalvageGranted = false;
        combatPhaseActive = operationRunning;
        combatScenario.SetActive(false);
        foreach (var target in combatScenario.Targets)
        {
            var marker = target != null ? target.GetComponent<BeachCombatTarget>() : null;
            if (marker != null && !marker.Friendly) objectiveObjects.Add(target.gameObject);
        }
        SpawnInteractiveProps(stageWave);
        if (objectiveMarkerMaterial != null)
        {
            var marker = new GameObject("Combat objective guide");
            marker.transform.SetParent(missionRoot.transform, false);
            beacon = marker.AddComponent<BeachObjectiveBeacon>();
            beacon.Initialize(objectiveMarkerMaterial, objectiveFont, 2f);
        }
        RefreshCombatObjective();
    }

    private void TickCombatObjective(float delta)
    {
        if (!combatPhaseActive) return;
        if (!combatObjectiveArmed && !combatScenario.HasFailed)
        {
            Vector3 approach = player.position - combatEntry;
            if (new Vector2(approach.x, approach.z).sqrMagnitude > 144f || Mathf.Abs(approach.y) > 5f)
            {
                RefreshCombatObjective();
                return;
            }
            combatObjectiveArmed = true;
            combatScenario.SetActive(true);
        }
        combatScenario.Tick(delta);
        RefreshCombatObjective();
        if (ObjectiveComplete && !combatSalvageGranted)
        {
            // Native objective targets consume ammunition but grant no enemy death drops.
            combatSalvageGranted = true;
            if (combat != null) combat.AddReserveAmmo(30);
        }
        if (ObjectiveComplete) RelievePressure();
    }

    private void RefreshCombatObjective()
    {
        ObjectiveComplete = combatScenario.ObjectiveComplete;
        FailureReason = combatScenario.FailureReason;
        var prompt = CombatPrompt;
        ObjectivePosition = combatObjectiveArmed ? combatScenario.ObjectivePosition : combatEntry;
        ObjectiveStatus = prompt.Action + (string.IsNullOrEmpty(prompt.Progress) ? "" : " · " + prompt.Progress);
        if (beacon != null && !ObjectiveComplete && string.IsNullOrEmpty(FailureReason)) beacon.Show(ObjectivePosition, prompt.Target);
    }
}
