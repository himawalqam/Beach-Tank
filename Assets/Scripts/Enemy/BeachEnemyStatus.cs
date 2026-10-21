using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Transient combat state on one enemy, never persisted as player progression.
/// </summary>
public sealed class BeachEnemyStatus : MonoBehaviour
{
    private NavMeshAgent agent;
    private float wetUntil;
    private float originalSpeed;
    private int hits;
    private bool slowed;
    private float frostUntil;
    private float frostFactor = 1f;
    private float slowUntil;
    private float slowFactor = 1f;
    private float electricUntil;
    private float electricImmuneUntil;
    private int electricHits;

    public int ElectricCharges => Time.time < electricUntil ? electricHits : 0;

    public void ClearElectricCharge()
    {
        electricHits = 0;
        electricUntil = 0f;
    }

    public float MovementFactor => Mathf.Min(
        Time.time < wetUntil ? 0.8f : 1f,
        Mathf.Min(Time.time < frostUntil ? frostFactor : 1f, Time.time < slowUntil ? slowFactor : 1f)
    );

    public void Slow(float seconds, float factor)
    {
        slowUntil = Mathf.Max(slowUntil, Time.time + seconds);
        slowFactor = Mathf.Clamp(factor, 0.5f, 1f);
        ApplySlow();
    }

    public bool ElectricHit(bool extended = false)
    {
        if (GetComponent<BeachBossController>() != null || Time.time < electricImmuneUntil) return false;
        if (Time.time >= electricUntil)
        {
            electricHits = 0;
        }

        electricUntil = Time.time + (extended ? 3f : 2f);
        if (++electricHits < 3)
        {
            BeachAbilityRing.Create(transform.position, new Color(0.3f, 0.8f, 1f), 0.3f + electricHits * 0.15f);
            return false;
        }

        electricHits = 0;
        electricImmuneUntil = Time.time + 4f;
        var enemy = GetComponent<EnemyAI>();
        if (enemy != null)
        {
            enemy.InterruptAttack(0.6f);
        }

        BeachAbilityRing.Create(transform.position, new Color(0.3f, 0.8f, 1f), 0.8f);
        return true;
    }

    public float BaseMovementSpeed => slowed ? originalSpeed : agent != null ? agent.speed : 0f;

    public void SetBaseMovementSpeed(float value)
    {
        if (agent == null)
        {
            agent = GetComponent<NavMeshAgent>();
        }

        if (slowed)
        {
            originalSpeed = value;
        }

        if (agent != null)
        {
            agent.speed = value * MovementFactor;
        }
    }

    public bool Wet => Time.time < wetUntil || GetComponent<EnemyHabitat>() != null && GetComponent<EnemyHabitat>().IsWater;

    private void Awake() => agent = GetComponent<NavMeshAgent>();

    public void TideHit()
    {
        if (++hits >= 3)
        {
            hits = 0;
            Drench(4f);
        }
    }

    public void Drench(float seconds)
    {
        wetUntil = Mathf.Max(wetUntil, Time.time + seconds);
        ApplySlow();
        BeachVfx.Play(BeachVfx.Cue.Water, transform.position + Vector3.up);
    }

    public void Freeze(float seconds, bool boss)
    {
        frostUntil = Mathf.Max(frostUntil, Time.time + seconds);
        frostFactor = boss ? 0.8f : 0.5f;
        ApplySlow();
    }

    private void ApplySlow()
    {
        if (agent == null) return;
        if (!slowed)
        {
            originalSpeed = agent.speed;
            slowed = true;
        }

        agent.speed = originalSpeed * MovementFactor;
    }

    private void Update()
    {
        if (!slowed) return;
        if (Time.time >= wetUntil && Time.time >= frostUntil && Time.time >= slowUntil)
        {
            RestoreSpeed();
        }
        else
        {
            ApplySlow();
        }
    }

    private void RestoreSpeed()
    {
        if (agent != null)
        {
            agent.speed = originalSpeed;
        }

        slowed = false;
    }

    private void OnDisable()
    {
        if (slowed)
        {
            RestoreSpeed();
        }

        wetUntil = frostUntil = slowUntil = electricUntil = electricImmuneUntil = 0f;
        hits = electricHits = 0;
    }
}
