using UnityEngine;

/// <summary>
/// One reward per spawned enemy life. Removed enemies do not award kills.
/// </summary>
public sealed class BeachEnemyReward : MonoBehaviour
{
    private Health health;
    private BeachAdventure recipient;
    private bool paid;
    private bool boss;

    public bool PaidOrSuppressed => paid;

    public void Suppress()
    {
        paid = true;
        if (health != null)
        {
            health.OnDeath -= Defeated;
        }

        recipient = null;
    }

    public void Configure(BeachAdventure adventure, bool isBoss)
    {
        if (health != null)
        {
            health.OnDeath -= Defeated;
        }

        health = GetComponent<Health>();
        recipient = adventure;
        boss = isBoss;
        paid = false;
        health.OnDeath += Defeated;
    }

    private void Defeated()
    {
        if (paid) return;
        paid = true;
        if (recipient != null)
        {
            recipient.RecordDefeat(boss, transform.position);
            BeachAbilityRing.Create(transform.position, new Color(1f, 0.75f, 0.1f), 0.6f);
        }
    }

    private void OnDisable()
    {
        if (health != null)
        {
            health.OnDeath -= Defeated;
        }
    }
}
