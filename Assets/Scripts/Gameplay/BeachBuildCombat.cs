using UnityEngine;

/// <summary>
/// Only direct weapon hits initiate damage procs. Supply kills use the once-only death reward.
/// </summary>
public sealed class BeachBuildCombat : MonoBehaviour
{
    private BeachBuildState build;
    private Health playerHealth;
    private Health focused;
    private EnemyAI focusedActor;
    private int focusedLife;
    private PlayerCombat combat;
    private int focusedHits;
    private int shots;
    private int kills;
    private float lastShot = -10f;
    private float nextChain;
    private float dashUntil;
    private float nextTideFeed;
    private bool breakwaterArmed;

    public void Bind(BeachBuildState state, PlayerCombat weapon, Health hp)
    {
        build = state;
        combat = weapon;
        playerHealth = hp;
    }

    public void ResetRun()
    {
        focused = null;
        focusedActor = null;
        focusedHits = shots = kills = 0;
        lastShot = -10f;
        nextChain = dashUntil = nextTideFeed = 0f;
        breakwaterArmed = false;
        BeachAmmoPickup.Clear();
    }

    public bool LowHealth => build != null && build.Has(BeachBuild.LastStand) && playerHealth.CurrentHealth < playerHealth.MaxHealth * 0.35f;

    public float IntervalFactor => LowHealth ? 0.8f : 1f;

    public int ExtraPierce => build != null && build.Has(BeachBuild.PiercingRounds) ? 1 : 0;

    public float BeginShot()
    {
        shots = Time.time - lastShot > 0.5f ? 1 : shots + 1;
        lastShot = Time.time;
        return build != null && build.Has(BeachBuild.SustainedFire) ? 1f - Mathf.Min(0.45f, shots * 0.025f) : 1f;
    }

    public void Miss()
    {
        focused = null;
        focusedActor = null;
        focusedHits = 0;
    }

    public float Damage(float value, Health target, float distance)
    {
        if (build == null) return value;
        if (build.Has(BeachBuild.ShoreHunter) && distance <= 6f)
        {
            value *= 1.3f;
        }

        if (build.Has(BeachBuild.HuntingInstinct) && target != null && target == focused
            && focusedActor != null && focusedActor.SpawnIdentity == focusedLife)
        {
            value *= 1f + Mathf.Min(0.3f, focusedHits * 0.03f);
        }

        return value;
    }

    public void Hit(Health target, float damage, bool wasAlive, bool damaged = true)
    {
        if (build == null || target == null || !wasAlive) return;
        var actor = target.GetComponent<EnemyAI>();
        if (actor == null) return;
        if (target == focused && actor.SpawnIdentity == focusedLife)
        {
            focusedHits++;
        }
        else
        {
            focused = target;
            focusedActor = actor;
            focusedLife = actor.SpawnIdentity;
            focusedHits = 1;
        }

        var status = target.GetComponent<BeachEnemyStatus>();
        if (status == null)
        {
            status = target.gameObject.AddComponent<BeachEnemyStatus>();
        }

        if (build.Has(BeachBuild.TideRounds))
        {
            status.TideHit();
        }

        if (build.Has(BeachBuild.ShoreHunter) && Time.time < dashUntil)
        {
            status.Drench(2f);
        }

        if (damaged && status.Wet && build.Has(BeachBuild.TideFeed) && Time.time >= nextTideFeed
            && combat != null && combat.FeedMagazine() > 0)
        {
            nextTideFeed = Time.time + 1f;
        }

        if (damaged && breakwaterArmed && Time.time < dashUntil)
        {
            breakwaterArmed = false;
            if (playerHealth != null && playerHealth.Shield < 20f)
            {
                playerHealth.GiveShield(20f, Mathf.Max(4f, playerHealth.ShieldRemaining));
                BeachAbilityRing.Create(playerHealth.transform.position, new Color(0.3f, 0.8f, 1f), 1.2f);
            }
        }

        if (build.Has(BeachBuild.ElectricEel) && status.Wet && Time.time >= nextChain)
        {
            nextChain = Time.time + 0.6f;
            int links = 0;
            int shot = BeachCombatImpact.NextShot();
            Vector3 origin = target.transform.position;
            for (int i = EnemyAI.ActiveEnemies.Count - 1; i >= 0 && links < 3; i--)
            {
                if (i >= EnemyAI.ActiveEnemies.Count) continue;
                var enemy = EnemyAI.ActiveEnemies[i];
                if (enemy == null || enemy.gameObject == target.gameObject || enemy.State == EnemyAI.AIState.Dead || (enemy.transform.position - origin).sqrMagnitude > 36f)
                {
                    continue;
                }

                Vector3 point = enemy.transform.position + Vector3.up;
                Vector3 direction = (enemy.transform.position - origin).normalized;
                BeachCombatBeam.Electric(origin + Vector3.up, point);
                enemy.GetComponent<Health>().TakeDamage(Mathf.Min(14f, damage * 0.7f),
                    new BeachCombatImpact(point, -direction, direction, BeachImpactKind.Electric, 0f, 0.85f, shot));
                links++;
            }
        }

        if (!target.IsDead) return;
        bool powder = build.Has(BeachBuild.PowderRounds);
        bool steam = damaged && status.Wet && build.Has(BeachBuild.SteamBurst);
        if (powder || steam)
        {
            Explode(target.transform.position, 3f, powder && steam ? 28f : powder ? 18f : 14f, build.Has(BeachBuild.ChainPowder));
        }
    }

    public void RecordDefeat(Vector3 position)
    {
        if (build == null || !build.Has(BeachBuild.EmergencySupply)) return;
        kills++;
        if (kills % 3 == 0)
        {
            BeachAmmoPickup.Drop(position, combat);
        }
    }

    public void Dash()
    {
        dashUntil = Time.time + 2f;
        breakwaterArmed = build != null && build.Has(BeachBuild.Breakwater);
        if (build != null && build.Has(BeachBuild.TacticalReload))
        {
            combat.TacticalReload();
        }
    }

    public float NovaProtection => build != null && build.Has(BeachBuild.TidalShield) ? 1.5f : 0f;

    public void NovaHit(Health enemy)
    {
        if (build != null && build.Has(BeachBuild.TidalShield))
        {
            var status = enemy.GetComponent<BeachEnemyStatus>();
            if (status == null)
            {
                status = enemy.gameObject.AddComponent<BeachEnemyStatus>();
            }

            status.Drench(4f);
        }
    }

    public bool ChainPowder => build != null && build.Has(BeachBuild.ChainPowder);

    public static void Explode(Vector3 point, float radius, float damage, bool barrels, BeachVfx.Cue cue = BeachVfx.Cue.PowderBlast)
    {
        BeachChapterMission.BlastObjectives(point, radius, damage);
        BeachVfx.Play(cue, point + Vector3.up * 0.5f);
        Color blastTint = cue == BeachVfx.Cue.FishBlast ? new Color(1f, 0.35f, 0.1f) : new Color(1f, 0.75f, 0.15f);
        BeachVfx.PlayCombat(BeachVfx.Cue.CombatShock, point, Vector3.up, radius, blastTint, BeachImpactLook.Blast);
        int shot = BeachCombatImpact.NextShot();
        for (int i = EnemyAI.ActiveEnemies.Count - 1; i >= 0; i--)
        {
            if (i >= EnemyAI.ActiveEnemies.Count) continue;
            var enemy = EnemyAI.ActiveEnemies[i];
            if (enemy != null && enemy.State != EnemyAI.AIState.Dead && (enemy.transform.position - point).sqrMagnitude <= radius * radius)
            {
                var boss = enemy.GetComponent<BeachBossController>();
                if (boss != null)
                {
                    boss.BreakArmor();
                }

                var body = enemy.GetComponent<Collider>();
                Vector3 center = body != null ? body.bounds.center : enemy.transform.position;
                Vector3 contact = body != null ? body.ClosestPoint(point) : center;
                enemy.GetComponent<Health>().TakeDamage(damage, BeachCombatImpact.Explosion(point, contact, center, shot));
            }
        }

        if (barrels)
        {
            BeachInteractiveProp.DetonateNear(point, radius);
        }
    }
}
