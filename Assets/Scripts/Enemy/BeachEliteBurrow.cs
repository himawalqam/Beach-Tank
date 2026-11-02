using UnityEngine;
using UnityEngine.AI;

public sealed partial class BeachEliteController
{
    private const float BurrowRadius = 2.7f;
    private Vector3 burrowOrigin;
    private LineRenderer burrowTrail;

    private void TickBurrow(float delta)
    {
        int phase = cycle.Phase;
        bool expired = cycle.Advance(delta);
        if (phase == BeachEliteCycle.Windup)
        {
            ai.BeginSkillTell();
            if (!IsLiving(lockedTarget))
            {
                Cancel();
                return;
            }

            if (expired)
            {
                HideBurrowBody();
                cycle.Begin(BeachEliteCycle.Travelling, 0.55f);
            }

            return;
        }

        if (phase == BeachEliteCycle.Travelling)
        {
            ai.BossActionStop();
            ShowBurrowTrail(1f - cycle.Remaining / 0.55f);
            if (!expired) return;
            NavMeshHit ground;
            // Revalidate the locked endpoint; there is never a damaging swept charge path.
            if (!IsLiving(lockedTarget) || agent == null || !agent.isActiveAndEnabled || !agent.isOnNavMesh || !NavMesh.SamplePosition(lockedPoint, out ground, 0.6f, agent.areaMask) || !LegalBurrowGround(ground.position) || !agent.Warp(ground.position))
            {
                Cancel();
                return;
            }

            RestoreBurrowBody();
            HideWarnings();
            DamageLockedArea(BurrowRadius, 20f);
            BeachVfx.Play(BeachVfx.Cue.Impact, lockedPoint);
            ai.EndSpecialAttack();
            cycle.Reset(3.6f);
            ai.ArchetypeRecover();
            return;
        }

        if (cycle.Phase == BeachEliteCycle.Recovery)
        {
            ai.ArchetypeRecover();
            return;
        }

        var target = TargetHealth;
        if (!IsLiving(target))
        {
            ai.BossActionStop();
            return;
        }

        Vector3 distance = target.transform.position - transform.position;
        distance.y = 0f;
        if (!ai.TargetVisible || distance.sqrMagnitude > 324f)
        {
            ai.ArchetypeMove(ai.SearchDestination);
            return;
        }

        Vector3 endpoint;
        if (!cycle.Ready || !TryBurrowPoint(target, out endpoint) || !ai.TrySpecialAttack(Time.time, 2.1f))
        {
            ai.ArchetypeStop();
            return;
        }

        lockedTarget = target;
        lockedPoint = endpoint;
        burrowOrigin = GroundPoint(transform.position);
        cycle.Begin(BeachEliteCycle.Windup, 1.3f);
        ai.BeginSkillTell();
        BeachAttackWarning.Show(ref warning, transform, lockedPoint, BurrowRadius, true);
        BeachAttackWarning.Show(ref originWarning, transform, GroundPoint(transform.position), 1f, false);
    }

    private void ShowBurrowTrail(float progress)
    {
        if (warning == null) return;
        if (burrowTrail == null)
        {
            var trail = new GameObject("Underground disturbance trail");
            trail.transform.SetParent(warning.transform, false);
            burrowTrail = trail.AddComponent<LineRenderer>();
            burrowTrail.useWorldSpace = true;
            burrowTrail.positionCount = 2;
            burrowTrail.widthMultiplier = 0.55f;
            burrowTrail.sharedMaterial = Resources.Load<Material>("BeachAdventure/AbilityGlow");
            burrowTrail.startColor = new Color(0.9f, 0.55f, 0.16f, 0.35f);
            burrowTrail.endColor = new Color(1f, 0.8f, 0.3f, 0.9f);
            burrowTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        burrowTrail.enabled = true;
        burrowTrail.SetPosition(0, Vector3.Lerp(burrowOrigin, lockedPoint, Mathf.Clamp01(progress - 0.2f)) + Vector3.up * 0.1f);
        burrowTrail.SetPosition(1, Vector3.Lerp(burrowOrigin, lockedPoint, Mathf.Clamp01(progress)) + Vector3.up * 0.1f);
    }

    private bool TryBurrowPoint(Health target, out Vector3 point)
    {
        point = transform.position;
        if (agent == null || !agent.isActiveAndEnabled || !agent.isOnNavMesh) return false;
        Vector3 side = Vector3.Cross(Vector3.up, target.transform.position - transform.position).normalized;
        for (int i = 0; i < 4; i++)
        {
            Vector3 candidate = target.transform.position + side * (i % 2 == 0 ? 1.3f : -1.3f);
            NavMeshHit hit;
            if (!NavMesh.SamplePosition(candidate, out hit, 1f, agent.areaMask) || !LegalBurrowGround(hit.position)) continue;
            Vector3 travel = hit.position - transform.position;
            travel.y = 0f;
            if (travel.sqrMagnitude < 16f || travel.sqrMagnitude > 400f) continue;
            bool crowded = false;
            foreach (var enemy in EnemyAI.ActiveEnemies)
            {
                if (enemy != null && enemy != ai && enemy.State != EnemyAI.AIState.Dead && (enemy.transform.position - hit.position).sqrMagnitude < 4f)
                {
                    crowded = true;
                    break;
                }
            }

            if (crowded || Physics.CheckCapsule(hit.position + Vector3.up * 0.6f, hit.position + Vector3.up * 1.4f, 0.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            point = hit.position;
            return true;
        }

        return false;
    }

    private bool LegalBurrowGround(Vector3 point)
    {
        var habitat = ai.HabitatSettings;
        return habitat == null || habitat.Allows(point, refuge != null ? refuge.WaterZone : null, refuge != null ? refuge.Arena : null);
    }

    private void HideBurrowBody()
    {
        if (hidden) return;
        burrowRenderers = GetComponentsInChildren<Renderer>();
        burrowVisibility = new bool[burrowRenderers.Length];
        burrowColliders = GetComponentsInChildren<Collider>();
        burrowCollision = new bool[burrowColliders.Length];
        for (int i = 0; i < burrowRenderers.Length; i++)
        {
            // Destination/origin telegraphs remain visible during underground travel.
            if (burrowRenderers[i].GetComponentInParent<BeachAttackWarning>() != null) continue;
            burrowVisibility[i] = burrowRenderers[i].enabled;
            burrowRenderers[i].enabled = false;
        }

        for (int i = 0; i < burrowColliders.Length; i++)
        {
            burrowCollision[i] = burrowColliders[i].enabled;
            burrowColliders[i].enabled = false;
        }

        hidden = true;
    }

    private void RestoreBurrowBody()
    {
        if (!hidden) return;
        bool alive = health != null && !health.IsDead && health.CurrentHealth > 0f;
        for (int i = 0; i < burrowRenderers.Length; i++)
        {
            if (burrowRenderers[i] != null && burrowRenderers[i].GetComponentInParent<BeachAttackWarning>() == null) burrowRenderers[i].enabled = burrowVisibility[i];
        }

        for (int i = 0; i < burrowColliders.Length; i++)
        {
            if (burrowColliders[i] != null) burrowColliders[i].enabled = alive && burrowCollision[i];
        }

        hidden = false;
    }
}
