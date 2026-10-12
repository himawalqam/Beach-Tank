using UnityEngine;
using UnityEngine.AI;

/// <summary>Transient combat state on one enemy, never persisted as player progression.</summary>
public sealed class BeachEnemyStatus : MonoBehaviour
{
    private NavMeshAgent agent;
    private float wetUntil, originalSpeed;
    private int hits;
    private bool slowed;
    private float frostUntil, frostFactor = 1f;
    public float MovementFactor => Mathf.Min(Time.time < wetUntil ? .8f : 1f,Time.time < frostUntil ? frostFactor : 1f);
    public float BaseMovementSpeed => slowed ? originalSpeed : agent != null ? agent.speed : 0f;
    public void SetBaseMovementSpeed(float value)
    {
        if (agent == null) agent = GetComponent<NavMeshAgent>();
        if (slowed) originalSpeed = value;
        if (agent != null) agent.speed = value*MovementFactor;
    }
    public bool Wet => Time.time < wetUntil || GetComponent<EnemyHabitat>() != null && GetComponent<EnemyHabitat>().IsWater;
    private void Awake() => agent = GetComponent<NavMeshAgent>();
    public void TideHit() { if (++hits >= 3) { hits = 0; Drench(4f); } }
    public void Drench(float seconds)
    {
        wetUntil = Mathf.Max(wetUntil, Time.time + seconds);
        ApplySlow();
        BeachVfx.Play(BeachVfx.Cue.Water, transform.position + Vector3.up);
    }
    public void Freeze(float seconds, bool boss)
    { frostUntil = Mathf.Max(frostUntil, Time.time + seconds); frostFactor = boss ? .8f : .5f; ApplySlow(); }
    private void ApplySlow()
    {
        if (agent == null) return;
        if (!slowed) { originalSpeed = agent.speed; slowed = true; }
        agent.speed = originalSpeed * Mathf.Min(Time.time < wetUntil ? .8f : 1f, Time.time < frostUntil ? frostFactor : 1f);
    }
    private void Update() { if (!slowed) return; if (Time.time >= wetUntil && Time.time >= frostUntil) RestoreSpeed(); else ApplySlow(); }
    private void RestoreSpeed() { if (agent != null) agent.speed = originalSpeed; slowed = false; }
    private void OnDisable() { if (slowed) RestoreSpeed(); wetUntil = frostUntil = 0f; hits = 0; }
}
