using UnityEngine;

/// <summary>Only direct weapon hits initiate procs. Secondary damage cannot recursively trigger these cards.</summary>
public sealed class BeachBuildCombat : MonoBehaviour
{
    private BeachBuildState build;
    private Health playerHealth, focused;
    private PlayerCombat combat;
    private int focusedHits, shots, kills;
    private float lastShot = -10f, nextChain, dashUntil;
    public void Bind(BeachBuildState state, PlayerCombat weapon, Health hp) { build = state; combat = weapon; playerHealth = hp; }
    public void ResetRun() { focused = null; focusedHits = shots = kills = 0; lastShot = -10f; nextChain = dashUntil = 0f; BeachAmmoPickup.Clear(); }
    public bool LowHealth => build != null && build.Has(BeachBuild.LastStand) && playerHealth.CurrentHealth < playerHealth.MaxHealth * .35f;
    public float IntervalFactor => LowHealth ? .8f : 1f;
    public int ExtraPierce => build != null && build.Has(BeachBuild.PiercingRounds) ? 1 : 0;
    public float BeginShot()
    {
        shots = Time.time - lastShot > .5f ? 1 : shots + 1; lastShot = Time.time;
        return build != null && build.Has(BeachBuild.SustainedFire) ? 1f - Mathf.Min(.45f, shots * .025f) : 1f;
    }
    public void Miss() { focused = null; focusedHits = 0; }
    public float Damage(float value, Health target, float distance)
    {
        if (build == null) return value;
        if (build.Has(BeachBuild.ShoreHunter) && distance <= 6f) value *= 1.3f;
        if (build.Has(BeachBuild.HuntingInstinct) && target != null && target == focused) value *= 1f + Mathf.Min(.3f, focusedHits * .03f);
        return value;
    }
    public void Hit(Health target, float damage, bool wasAlive)
    {
        if (build == null || target == null || !wasAlive || target.GetComponent<EnemyAI>() == null) return;
        if (target == focused) focusedHits++; else { focused = target; focusedHits = 1; }
        var status = target.GetComponent<BeachEnemyStatus>();
        if (status == null) status = target.gameObject.AddComponent<BeachEnemyStatus>();
        if (build.Has(BeachBuild.TideRounds)) status.TideHit();
        if (build.Has(BeachBuild.ShoreHunter) && Time.time < dashUntil) status.Drench(2f);
        if (build.Has(BeachBuild.ElectricEel) && status.Wet && Time.time >= nextChain)
        {
            nextChain = Time.time + .6f; int links = 0;
            Vector3 origin = target.transform.position;
            for (int i = EnemyAI.ActiveEnemies.Count - 1; i >= 0 && links < 3; i--)
            {
                if (i >= EnemyAI.ActiveEnemies.Count) continue;
                var enemy = EnemyAI.ActiveEnemies[i];
                if (enemy == null || enemy.gameObject == target.gameObject || enemy.State == EnemyAI.AIState.Dead || (enemy.transform.position-origin).sqrMagnitude > 36f) continue;
                BeachCombatBeam.Pulse(origin + Vector3.up, enemy.transform.position + Vector3.up, new Color(.2f,.8f,1f));
                enemy.GetComponent<Health>().TakeDamage(Mathf.Min(14f, damage * .7f)); links++;
            }
        }
        if (!target.IsDead) return;
        kills++;
        if (build.Has(BeachBuild.PowderRounds)) Explode(target.transform.position, 3f, 18f, build.Has(BeachBuild.ChainPowder));
        if (build.Has(BeachBuild.EmergencySupply) && kills % 3 == 0) BeachAmmoPickup.Drop(target.transform.position, combat);
    }
    public void Dash() { dashUntil = Time.time + 2f; if (build != null && build.Has(BeachBuild.TacticalReload)) combat.TacticalReload(); }
    public float NovaProtection => build != null && build.Has(BeachBuild.TidalShield) ? 1.5f : 0f;
    public void NovaHit(Health enemy) { if (build != null && build.Has(BeachBuild.TidalShield)) { var status = enemy.GetComponent<BeachEnemyStatus>(); if (status == null) status = enemy.gameObject.AddComponent<BeachEnemyStatus>(); status.Drench(4f); } }
    public bool ChainPowder => build != null && build.Has(BeachBuild.ChainPowder);
    public static void Explode(Vector3 point, float radius, float damage, bool barrels, BeachVfx.Cue cue = BeachVfx.Cue.PowderBlast)
    {
        BeachChapterMission.BlastObjectives(point,radius,damage);
        BeachVfx.Play(cue, point + Vector3.up * .5f);
        BeachAbilityRing.Create(point, cue==BeachVfx.Cue.FishBlast?new Color(1f,.35f,.1f):new Color(1f,.75f,.15f),radius);
        for (int i = EnemyAI.ActiveEnemies.Count - 1; i >= 0; i--)
        {
            if (i >= EnemyAI.ActiveEnemies.Count) continue;
            var enemy = EnemyAI.ActiveEnemies[i];
            if (enemy != null && enemy.State != EnemyAI.AIState.Dead && (enemy.transform.position-point).sqrMagnitude <= radius*radius)
            { var boss=enemy.GetComponent<BeachBossController>();if(boss!=null)boss.BreakArmor();enemy.GetComponent<Health>().TakeDamage(damage); }
        }
        if (barrels) BeachInteractiveProp.DetonateNear(point, radius);
    }
}
