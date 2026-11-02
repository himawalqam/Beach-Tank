using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>Place fixed mission devices on open, connected ground with room to approach them.</summary>
public static class BeachMissionPlacement
{
    public const float DeviceClearance = 3.25f;
    private static readonly Collider[] Obstacles = new Collider[128];

    public static bool TryFind(Vector3 desired, Vector3 connectedTo, ArenaBoundary arena, WaterRefugeZone water,
        Scene scene, IReadOnlyList<Vector3> occupied, out Vector3 position, float clearance = DeviceClearance)
    {
        var path = new NavMeshPath();
        position = default;
        if (!NavMesh.SamplePosition(connectedTo, out NavMeshHit origin, 8f, NavMesh.AllAreas)) return false;
        for (int attempt = 0; attempt < 145; attempt++)
        {
            float angle = attempt * 137.5f * Mathf.Deg2Rad;
            float radius = attempt == 0 ? 0f : 3f + (attempt - 1) / 18 * 3f;
            Vector3 candidate = desired + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 3f, NavMesh.AllAreas)
                || Mathf.Abs(hit.position.y - desired.y) > 3f || arena != null && !arena.Contains(hit.position, clearance + 1f)
                || water != null && !water.IsDryGround(hit.position, clearance)) continue;
            if (!IsClear(hit.position, scene, clearance) || !HasApproach(hit.position, clearance)) continue;
            bool crowded = false;
            if (occupied != null)
            {
                foreach (Vector3 other in occupied)
                {
                    Vector3 separation = other - hit.position;
                    separation.y = 0f;
                    if (separation.sqrMagnitude < 64f)
                    {
                        crowded = true;
                        break;
                    }
                }
            }
            if (crowded || !NavMesh.CalculatePath(origin.position, hit.position, NavMesh.AllAreas, path)
                || path.status != NavMeshPathStatus.PathComplete) continue;
            position = hit.position;
            return true;
        }
        return false;
    }

    public static bool IsClear(Vector3 ground, Scene scene, float clearance = DeviceClearance)
    {
        int count = Physics.OverlapBoxNonAlloc(ground + Vector3.up * 1.7f, new Vector3(clearance, 1.35f, clearance),
            Obstacles, Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (count == Obstacles.Length) return false;
        for (int i = 0; i < count; i++)
        {
            Collider obstacle = Obstacles[i];
            if (obstacle.gameObject.scene != scene || obstacle is TerrainCollider || obstacle.bounds.max.y <= ground.y + 0.35f) continue;
            if (obstacle.GetComponentInParent<EnemyAI>() != null || obstacle.GetComponentInParent<PlayerController>() != null) continue;
            return false;
        }
        return true;
    }

    private static bool HasApproach(Vector3 ground, float clearance)
    {
        for (int i = 0; i < 4; i++)
        {
            float angle = i * Mathf.PI * 0.5f;
            Vector3 edge = ground + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * clearance;
            if (!NavMesh.SamplePosition(edge, out NavMeshHit hit, 0.7f, NavMesh.AllAreas)
                || Mathf.Abs(hit.position.y - ground.y) > 0.65f) return false;
        }
        return true;
    }
}
