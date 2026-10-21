using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Ground deployment uses navigation and physical floor agreement, never a roof hit as a floor seed.
/// </summary>
public sealed class BeachSkillGround
{
    private readonly HitscanWeapon query = new HitscanWeapon();
    private NavMeshPath path;
    private readonly Collider[] blockers = new Collider[32];

    public static bool IsFloor(Collider collider) => collider != null && (collider is TerrainCollider || collider.GetComponentInParent<BeachSkillSurface>() != null);

    private static bool IgnoreActor(Collider collider) => collider.GetComponentInParent<EnemyAI>() != null || collider.GetComponentInParent<PlayerController>() != null;

    public bool TryPlace(Transform owner, Vector3 aim, float range, out Vector3 point)
    {
        point = default(Vector3);
        if (path == null)
        {
            path = new NavMeshPath();
        }

        NavMeshHit source;
        if (owner == null || !NavMesh.SamplePosition(owner.position, out source, 1.2f, NavMesh.AllAreas)) return false;
        Vector3 direction = aim - owner.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.01f)
        {
            direction = owner.forward;
            direction.y = 0f;
        }

        direction.Normalize();
        Vector3 origin = source.position + Vector3.up;
        RaycastHit obstruction;
        float distance = Mathf.Min(range, Mathf.Max(1f, Vector3.ProjectOnPlane(aim - owner.position, Vector3.up).magnitude));
        if (query.TryGetHit(
            new Ray(origin, direction),
            distance,
            Physics.DefaultRaycastLayers,
            owner,
            out obstruction,
            IgnoreActor
        ) && !IsFloor(obstruction.collider))
        {
            distance = Mathf.Max(0f, obstruction.distance - 0.8f);
        }

        var refuge = owner.GetComponent<PlayerWaterRefuge>();
        for (float d = distance; d >= 0.8f; d -= 0.6f)
        {
            NavMeshHit ground;
            Vector3 desired = source.position + direction * d;
            if (!NavMesh.SamplePosition(desired, out ground, 3f, NavMesh.AllAreas) || Vector3.ProjectOnPlane(ground.position - desired, Vector3.up).sqrMagnitude > 0.64f)
            {
                continue;
            }

            if (!TryFloor(owner, ground.position, out point)) continue;
            if (refuge != null && (refuge.WaterZone != null && !refuge.WaterZone.IsDryGround(point) || refuge.Arena != null && !refuge.Arena.Contains(point)))
            {
                continue;
            }

            if (!NavMesh.CalculatePath(source.position, ground.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
            {
                continue;
            }

            float length = 0f;
            var corners = path.corners;
            for (int i = 1; i < corners.Length; i++)
            {
                length += Vector3.Distance(corners[i - 1], corners[i]);
            }

            if (length > range * 1.7f + 2f || !Clear(owner, origin, point + Vector3.up * 0.6f)) continue;
            int count = Physics.OverlapCapsuleNonAlloc(
                point + Vector3.up * 0.5f,
                point + Vector3.up * 1.4f,
                0.35f,
                blockers,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore
            );
            bool blocked = count == blockers.Length;
            for (int i = 0; i < count; i++)
            {
                if (!IsFloor(blockers[i]) && !IgnoreActor(blockers[i]) && !blockers[i].transform.IsChildOf(owner))
                {
                    blocked = true;
                }
            }

            if (!blocked) return true;
        }

        point = default(Vector3);
        return false;
    }

    public bool TryFloor(Transform owner, Vector3 navigable, out Vector3 point)
    {
        point = default(Vector3);
        RaycastHit hit;
        if (!query.TryGetHit(
            new Ray(navigable + Vector3.up * 0.65f, Vector3.down),
            1.3f,
            Physics.DefaultRaycastLayers,
            owner,
            out hit,
            IgnoreActor
        ) || !IsFloor(hit.collider) || hit.normal.y < Mathf.Cos(45f * Mathf.Deg2Rad) || Mathf.Abs(hit.point.y - navigable.y) > 0.45f)
        {
            return false;
        }

        point = hit.point;
        return true;
    }

    public bool TrySurface(Transform owner, Vector3 center, Vector3 desired, out Vector3 point)
    {
        point = default(Vector3);
        NavMeshHit origin;
        NavMeshHit sample;
        NavMeshHit edge;
        if (!NavMesh.SamplePosition(center, out origin, 0.6f, NavMesh.AllAreas) || !NavMesh.SamplePosition(desired, out sample, 3f, NavMesh.AllAreas) || Vector3.ProjectOnPlane(sample.position - desired, Vector3.up).sqrMagnitude > 0.16f || NavMesh.Raycast(origin.position, sample.position, out edge, NavMesh.AllAreas) || !TryFloor(owner, sample.position, out point))
        {
            return false;
        }

        return Clear(owner, center + Vector3.up * 0.7f, point + Vector3.up * 0.7f);
    }

    private bool Clear(Transform owner, Vector3 origin, Vector3 target)
    {
        Vector3 delta = target - origin;
        RaycastHit hit;
        return delta.sqrMagnitude < 0.01f || !query.TryGetHit(
            new Ray(origin, delta.normalized),
            Mathf.Max(0f, delta.magnitude - 0.15f),
            Physics.DefaultRaycastLayers,
            owner,
            out hit,
            IgnoreActor
        );
    }

    public bool Contains(Transform owner, Vector3 center, Vector3 target, float radius)
    {
        if (Vector3.ProjectOnPlane(target - center, Vector3.up).sqrMagnitude > radius * radius) return false;
        Vector3 floor;
        return TrySurface(owner, center, target, out floor) && Mathf.Abs(target.y - floor.y) < 3f;
    }
}
