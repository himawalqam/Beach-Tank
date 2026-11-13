using System;
using UnityEngine;

/// <summary>
/// Bounded enemy penetration. World geometry always terminates a ray.
/// </summary>
public sealed class BeachWeaponBallistics
{
    private readonly HitscanWeapon query = new HitscanWeapon();
    private readonly Health[] penetrated = new Health[8];
    private readonly Predicate<Collider> filter;
    private int count;

    public BeachWeaponBallistics()
    {
        filter = IgnorePrevious;
    }

    private bool IgnorePrevious(Collider collider)
    {
        var hp = collider.GetComponentInParent<Health>();
        for (int i = 0; i < count; i++)
        {
            if (hp != null && penetrated[i] == hp) return true;
        }

        return false;
    }

    public int Cast(
        Ray ray,
        float range,
        int pierce,
        int mask,
        Transform owner,
        Action<RaycastHit> onHit,
        out Vector3 endPoint,
        out Vector3 normal,
        out bool surface
    )
    {
        bool waterSurface;
        return Cast(ray, range, pierce, mask, owner, onHit, out endPoint, out normal, out surface, null, out waterSurface);
    }

    public int Cast(
        Ray ray,
        float range,
        int pierce,
        int mask,
        Transform owner,
        Action<RaycastHit> onHit,
        out Vector3 endPoint,
        out Vector3 normal,
        out bool surface,
        WaterRefugeZone water,
        out bool waterSurface,
        Func<bool> stopAfterHit = null
    )
    {
        count = 0;
        endPoint = ray.GetPoint(range);
        normal = Vector3.zero;
        surface = false;
        int hits = 0;
        for (int i = 0; i <= Mathf.Clamp(pierce, 0, 6); i++)
        {
            RaycastHit hit;
            if (!query.TryGetHit(ray, range, mask, owner, out hit, filter)) break;
            surface = true;
            endPoint = hit.point;
            normal = hit.normal;
            var hp = hit.collider.GetComponentInParent<Health>();
            // Enemy components define penetration. No tag names or mission props act as hidden APIs.
            bool enemy = hp != null && hit.collider.GetComponentInParent<BeachEscortMission>() == null && hit.collider.GetComponentInParent<EnemyAI>() != null;
            if (hp != null && hp.IsDead)
            {
                if (count < penetrated.Length)
                {
                    penetrated[count++] = hp;
                }

                continue;
            }

            if (enemy && count < penetrated.Length)
            {
                penetrated[count++] = hp;
            }

            onHit?.Invoke(hit);
            hits++;
            if (!enemy || stopAfterHit != null && stopAfterHit()) break;
        }

        Array.Clear(penetrated, 0, count);
        // Water clips the visible trajectory, while underwater damage keeps the existing penetration rules.
        RaycastHit waterHit = default;
        waterSurface = range > 0f && water != null && water.TryRaycastSurface(ray, Vector3.Distance(ray.origin, endPoint), out waterHit);
        if (waterSurface)
        {
            endPoint = waterHit.point;
            normal = waterHit.normal;
            surface = true;
        }

        return hits;
    }

    public static Vector3 PelletDirection(Vector3 forward, int index, int pellets, float spread, float rotation)
    {
        if (spread <= 0f) return forward.normalized;
        float radius = pellets > 1 ? Mathf.Sqrt(index / (float)(pellets - 1)) : 1f;
        float angle = rotation + index * 2.39996323f;
        Quaternion basis = Quaternion.LookRotation(forward);
        float offset = Mathf.Tan(spread * Mathf.Deg2Rad) * radius;
        return (basis * new Vector3(Mathf.Cos(angle) * offset, Mathf.Sin(angle) * offset, 1f)).normalized;
    }
}
