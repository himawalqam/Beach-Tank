using System.Collections.Generic;
using UnityEngine;

public sealed partial class BeachChapterMission
{
    private readonly List<Vector3> facilityPositions = new List<Vector3>();

    private bool TryFacilityPoint(int index, out Vector3 position)
    {
        var region = townLayout != null ? townLayout.Stage(RouteRegion) : null;
        Vector3 desired = region != null && region.facilityPoints != null && region.facilityPoints.Length > 0
            ? region.facilityPoints[index % region.facilityPoints.Length] : ProjectObjective(index);
        if (!BeachMissionPlacement.TryFind(desired, player.position, refuge != null ? refuge.Arena : null,
            refuge != null ? refuge.WaterZone : null, gameObject.scene, facilityPositions, out position))
        {
            FailureReason = "装置部署区净空不足 · 重试当前阶段";
            active = false;
            return false;
        }
        facilityPositions.Add(position);
        return true;
    }

    private bool TooCloseToFacility(Vector3 position)
    {
        foreach (Vector3 facility in facilityPositions)
        {
            Vector3 offset = facility - position;
            offset.y = 0f;
            if (offset.sqrMagnitude < 49f) return true;
        }
        if (combatScenario == null || combatScenario.Kind != BeachCombatObjectiveKind.ConvoyIntercept) return false;
        var road = combatScenario.ConvoyRoute;
        for (int i = 1; i < road.Count; i++)
        {
            Vector3 segment = road[i] - road[i - 1];
            Vector3 offset = position - road[i - 1];
            segment.y = 0f;
            offset.y = 0f;
            float along = segment.sqrMagnitude > 0.001f ? Mathf.Clamp01(Vector3.Dot(offset, segment) / segment.sqrMagnitude) : 0f;
            if ((offset - segment * along).sqrMagnitude < 25f) return true;
        }
        return false;
    }
}
