using UnityEngine;

/// <summary>
/// Reusable ray query: ignore the shooter, but never skip a wall or the nearest target.
/// </summary>
public sealed class HitscanWeapon
{
    private RaycastHit[] hits = new RaycastHit[32];

    public bool TryGetHit(
        Ray ray,
        float range,
        int layerMask,
        Transform owner,
        out RaycastHit nearest,
        System.Predicate<Collider> ignoreForPerception = null
    )
    {
        nearest = default;
        if (range <= 0f || ray.direction.sqrMagnitude < 0.0001f) return false;
        int count;
        // NonAlloc results are unordered. A full buffer can omit the closest hit,
        // so grow and retry; retain the buffer for subsequent shots.
        while (true)
        {
            count = Physics.RaycastNonAlloc(ray, hits, range, layerMask, QueryTriggerInteraction.Ignore);
            if (count < hits.Length) break;
            System.Array.Resize(ref hits, hits.Length * 2);
        }

        float distance = float.PositiveInfinity;
        bool found = false;
        for (int i = 0; i < count; i++)
        {
            Collider collider = hits[i].collider;
            if (collider == null || (owner != null && collider.transform.IsChildOf(owner))) continue;
            if (ignoreForPerception != null && ignoreForPerception(collider)) continue;
            if (hits[i].distance >= distance) continue;
            distance = hits[i].distance;
            nearest = hits[i];
            found = true;
        }

        return found;
    }

    public static bool ApplyDamage(RaycastHit hit, float damage, Transform requiredTarget = null)
        => ApplyDamage(hit, damage, default, out _, requiredTarget);

    public static bool ApplyDamage(RaycastHit hit, float damage, BeachCombatImpact impact, out float healthLost, Transform requiredTarget = null)
    {
        healthLost = 0f;
        if (hit.collider == null || damage <= 0f) return false;
        IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
        if (target == null) return false;
        // The rescue vessel receives enemy target-directed fire, not the player's untargeted shots.
        if (requiredTarget == null && hit.collider.GetComponentInParent<BeachEscortMission>() != null) return false;
        var combatTarget = hit.collider.GetComponentInParent<BeachCombatTarget>();
        if (requiredTarget == null && combatTarget != null && combatTarget.Friendly) return false;
        // Enemies may be intercepted by another enemy, but must not damage allies.
        if (requiredTarget != null)
        {
            Component component = target as Component;
            if (component == null || !component.transform.IsChildOf(requiredTarget)) return false;
        }

        if (target is Health health) healthLost = health.TakeDamage(damage, impact);
        else target.TakeDamage(damage);
        return true;
    }
}
