using UnityEngine;
using UnityEngine.AI;

/// <summary>Transient combat state on one enemy, never persisted as player progression.</summary>
public sealed class BeachEnemyStatus : MonoBehaviour
{
    private NavMeshAgent agent;
    private float wetUntil, originalSpeed;
    private int hits;
    private bool slowed;
    public bool Wet => Time.time < wetUntil || GetComponent<EnemyHabitat>() != null && GetComponent<EnemyHabitat>().IsWater;
    private void Awake() => agent = GetComponent<NavMeshAgent>();
    public void TideHit() { if (++hits >= 3) { hits = 0; Drench(4f); } }
    public void Drench(float seconds)
    {
        wetUntil = Mathf.Max(wetUntil, Time.time + seconds);
        if (agent != null && !slowed) { originalSpeed = agent.speed; agent.speed *= .8f; slowed = true; }
        BeachVfx.Play(BeachVfx.Cue.Water, transform.position + Vector3.up);
    }
    private void Update() { if (slowed && Time.time >= wetUntil) RestoreSpeed(); }
    private void RestoreSpeed() { if (agent != null) agent.speed = originalSpeed; slowed = false; }
    private void OnDisable() { if (slowed) RestoreSpeed(); wetUntil = 0f; hits = 0; }
}
