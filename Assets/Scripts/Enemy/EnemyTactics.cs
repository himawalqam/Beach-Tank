using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Original steering helpers inspired by Reynolds separation and DetourCrowd profiles.
/// </summary>
public static class EnemyTactics
{
    public enum Role
    {
        Skirmisher,
        Flanker,
        Sentinel
    }

    public static float DecisionInterval(float configured, int chapter) => Mathf.Clamp(
        configured * (chapter >= 19 ? 0.43f : chapter >= 8 ? 0.5f : chapter >= 4 ? 0.55f : 0.6f),
        0.1f,
        0.2f
    );

    public static float MovementMultiplier(Role role, int chapter) => Mathf.Lerp(1.08f, 1.22f, Mathf.Clamp01((chapter - 1) / 24f)) * (role == Role.Flanker ? 1.12f : 1f);

    public static Vector3 FlankPoint(Vector3 center, Vector3 forward, int side, float radius)
    {
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.01f)
        {
            forward = Vector3.forward;
        }

        forward.Normalize();
        return center - forward * radius * 0.5f + Vector3.Cross(Vector3.up, forward) * (side < 0 ? -1f : 1f) * radius * 0.866f;
    }

    public static bool TryNavigationPath(
        Vector3 origin,
        Vector3 desired,
        int identity,
        NavMeshQueryFilter filter,
        EnemyHabitat habitat,
        WaterRefugeZone water,
        ArenaBoundary arena,
        NavMeshPath path
    )
    {
        NavMeshHit start;
        NavMeshHit hit;
        if (!NavMesh.SamplePosition(origin, out start, 4f, filter)) return false;
        if (arena != null)
        {
            desired = arena.Clamp(desired, 2f);
        }

        for (int i = 0; i < 5; i++)
        {
            Vector3 candidate = i == 0 ? desired : Slot(desired, identity + i, 1f + i * 0.7f, 0f);
            if (arena != null)
            {
                candidate = arena.Clamp(candidate, 2f);
            }

            if (habitat != null)
            {
                Vector3 projected;
                if (!habitat.TryProject(candidate, water, arena, filter.areaMask, out projected)) continue;
                candidate = projected;
            }

            if (!NavMesh.SamplePosition(candidate, out hit, 3f, filter)) continue;
            if (arena != null && !arena.Contains(hit.position, 1.5f)) continue;
            if (habitat != null ? !habitat.Allows(hit.position, water, arena) : water != null && !water.IsDryGround(hit.position))
            {
                continue;
            }

            if (!NavMesh.CalculatePath(start.position, hit.position, filter, path) || path.status != NavMeshPathStatus.PathComplete)
            {
                continue;
            }

            if (habitat != null && !habitat.AllowsPath(path, water, arena)) continue;
            return true;
        }

        return false;
    }

    public static bool TryChargeDestination(
        Vector3 origin,
        Vector3 direction,
        float distance,
        NavMeshQueryFilter filter,
        EnemyHabitat habitat,
        WaterRefugeZone water,
        ArenaBoundary arena,
        NavMeshPath path,
        out Vector3 destination
    )
    {
        destination = origin;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.01f) return false;
        direction.Normalize();
        NavMeshHit start;
        NavMeshHit end;
        NavMeshHit edge;
        if (!NavMesh.SamplePosition(origin, out start, 4f, filter)) return false;
        Vector3 desired = start.position + direction * distance;
        if (arena != null)
        {
            desired = arena.Clamp(desired, 2f);
        }

        if (NavMesh.Raycast(start.position, desired, out edge, filter))
        {
            desired = edge.position - direction * 0.7f;
        }

        if (!NavMesh.SamplePosition(desired, out end, 1.5f, filter)) return false;
        Vector3 step = end.position - start.position;
        step.y = 0f;
        if (step.magnitude < 3f || Vector3.Dot(step.normalized, direction) < 0.98f) return false;
        if (NavMesh.Raycast(start.position, end.position, out edge, filter)) return false;
        if (!NavMesh.CalculatePath(start.position, end.position, filter, path) || path.status != NavMeshPathStatus.PathComplete)
        {
            return false;
        }

        if (habitat != null && !habitat.AllowsPath(path, water, arena)) return false;
        destination = end.position;
        return true;
    }

    public static Vector3 Slot(Vector3 center, int identity, float radius, float angleOffset)
    {
        float angle = (identity * 137.50776f + angleOffset) * Mathf.Deg2Rad;
        return center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
    }

    public static bool SegmentsOverlapLane(Vector3 shotFrom, Vector3 shotTo, Vector3 laneFrom, Vector3 laneTo, float width)
    {
        Vector3 lane = laneTo - laneFrom;
        lane.y = 0f;
        float length = lane.magnitude;
        if (length < 0.1f) return false;
        Vector3 forward = lane / length;
        Vector3 side = Vector3.Cross(Vector3.up, forward);
        Vector3 start = shotFrom - laneFrom;
        Vector3 end = shotTo - laneFrom;
        float a = Vector3.Dot(start, side);
        float b = Vector3.Dot(end, side);
        if (a > width && b > width || a < -width && b < -width) return false;
        float alongA = Vector3.Dot(start, forward);
        float alongB = Vector3.Dot(end, forward);
        return Mathf.Max(alongA, alongB) >= 0f && Mathf.Min(alongA, alongB) <= length;
    }

    public static Vector3 Separation(Vector3 self, Vector3 neighbor, int selfId, int neighborId, float radius)
    {
        Vector3 delta = self - neighbor;
        delta.y = 0f;
        float distance = delta.magnitude;
        if (distance >= radius) return Vector3.zero;
        if (distance < 0.01f)
        {
            float angle = Mathf.Min(selfId, neighborId) * 137.50776f * Mathf.Deg2Rad;
            delta = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (selfId < neighborId ? 1f : -1f);
        }
        else
        {
            delta /= distance;
        }

        return delta * (1f - distance / radius);
    }
}
