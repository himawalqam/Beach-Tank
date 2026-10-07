using System;
using UnityEngine;
using UnityEngine.AI;

/// <summary>A marked saboteur is steered by the existing AI tick; other enemies retain player targeting.</summary>
public sealed class BeachOperationEnemy : MonoBehaviour
{
    private EnemyAI ai;
    private Health health;
    private Transform station;
    private Action<BeachOperationEnemy, bool> resolved;
    private bool finished;
    private float attackClock;
    private LineRenderer marker;
    public BeachEncounterRole Role { get; private set; }
    public bool Resolved => finished;
    public void Initialize(EnemyAI owner, BeachEncounterRole role, Transform target, Action<BeachOperationEnemy, bool> callback)
    {
        ai = owner; health = GetComponent<Health>(); Role = role; station = target; resolved = callback; finished = false; attackClock = 0f;
        health.OnDeath += Died;
        ai.BindOperation(this);
        var root = new GameObject(role == BeachEncounterRole.Saboteur ? "破坏者 · 拦截" : "指挥官 · 优先目标"); root.transform.SetParent(transform, false);
        marker = root.AddComponent<LineRenderer>(); marker.sharedMaterial = Resources.Load<Material>("BeachAdventure/AbilityGlow");
        marker.useWorldSpace = false; marker.positionCount = 5; marker.widthMultiplier = .12f; marker.startColor = marker.endColor = new Color(1f, .5f, .1f);
        marker.SetPositions(new[] { new Vector3(0, 3, 0), new Vector3(-.6f, 3.6f, 0), new Vector3(0, 4.2f, 0), new Vector3(.6f, 3.6f, 0), new Vector3(0, 3, 0) });
        marker.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; marker.receiveShadows = false;
    }
    public bool Tick(float delta)
    {
        if (finished || Role != BeachEncounterRole.Saboteur || station == null) return false;
        if (delta <= 0f) return true;
        Vector3 offset = station.position - transform.position; offset.y = 0f;
        if (offset.sqrMagnitude > 2.8f * 2.8f) { attackClock = 0f; ai.ArchetypeMove(station.position); }
        else
        {
            ai.ArchetypeStop(); ai.ArchetypeFace(offset); attackClock += delta;
            if (attackClock >= 1.8f)
            {
                finished = true; resolved?.Invoke(this, false); health.SetMissionDamageGate(null);
                // The successful saboteur retreats from the mission; health/death accounting remains in the director.
                health.TakeDamage(health.MaxHealth + 1f);
            }
        }
        return true;
    }
    private void Died() { if (finished) return; finished = true; resolved?.Invoke(this, true); }
    public void Detach() { if (health != null) { health.OnDeath -= Died; health.SetMissionDamageGate(null); } if (ai != null) ai.BindOperation(null); resolved = null; station = null; if (marker != null) marker.enabled = false; finished = true; }
    private void OnDisable() => Detach();
}
