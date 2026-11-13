using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public partial class PlayerCombat
{
    private readonly BeachWeaponCharge exoticCharge = new BeachWeaponCharge();
    private readonly BeachStickyProjectile[] stickyProjectiles = new BeachStickyProjectile[BeachExoticWeaponRules.StickyCapacity];
    private readonly Dictionary<Health, Collider> stickyBodies = new Dictionary<Health, Collider>();
    private readonly HitscanWeapon stickySight = new HitscanWeapon();
    private GameObject stickyPoolRoot;
    private float releasedChargePower = 1f;
    private bool releasingFullCharge;

    public float ChargeProgress => exoticCharge.Progress;
    public float LastShotCharge => releasedChargePower;
    public bool IsChargingWeapon => equippedWeapon == 3 && exoticCharge.Active;
    public float ChargeMovementFactor => IsChargingWeapon ? 0.72f : 1f;
    public bool ExoticOwnerAlive => isActiveAndEnabled && (health == null || !health.IsDead);
    public bool ExoticWorldEnabled => ExoticOwnerAlive && Time.timeScale > 0f
        && (inputSource == null || inputSource.GameplayEnabled);
    public int ActiveStickyCount
    {
        get
        {
            int count = 0;
            foreach (var projectile in stickyProjectiles)
            {
                if (projectile != null && projectile.Active) count++;
            }

            return count;
        }
    }

    public bool HasStickyCapacity => ActiveStickyCount < BeachExoticWeaponRules.StickyCapacity;

    private void HandleChargeWeapon(bool pressed, bool held, bool released)
    {
        bool allowed = ExoticWorldEnabled && equippedWeapon == 3 && !IsReloading && HasShotAmmo
            && !IsShooting && Time.time >= nextFireTime;
        float duration = BeachExoticWeaponRules.ChargeDuration(mastery, loadout != null && loadout.Module(3));
        float power;
        if (!exoticCharge.Step(pressed, held, released, allowed, Time.deltaTime, duration, out power)) return;
        releasedChargePower = power;
        releasingFullCharge = power >= 0.98f;
        try
        {
            Shoot();
        }
        finally
        {
            releasingFullCharge = false;
            releasedChargePower = 1f;
        }
    }

    public void CancelCharge()
    {
        exoticCharge.Cancel();
        releasedChargePower = 1f;
    }

    private void TickExoticState()
    {
        if (!ExoticWorldEnabled || equippedWeapon != 3 || IsReloading
            || playerAnimation != null && playerAnimation.IsGettingHit
            || inputSource != null && inputSource.SkillTargeting)
        {
            CancelCharge();
        }

        if (!ExoticOwnerAlive)
        {
            CancelExoticProjectiles();
        }
    }

    private bool LaunchStickyRound(Vector3 origin, Vector3 direction, float damageSnapshot)
    {
        if (!ExoticOwnerAlive || direction.sqrMagnitude < 0.0001f || float.IsNaN(damageSnapshot)
            || float.IsInfinity(damageSnapshot) || damageSnapshot <= 0f) return false;
        BeachStickyProjectile available = null;
        for (int i = 0; i < stickyProjectiles.Length; i++)
        {
            if (stickyProjectiles[i] == null)
            {
                stickyProjectiles[i] = CreateStickyRound();
            }

            if (!stickyProjectiles[i].Active)
            {
                available = stickyProjectiles[i];
                break;
            }
        }

        if (available == null) return false;
        bool airborne = playerController != null && playerController.IsAirborne;
        bool module = loadout != null && loadout.Module(2);
        available.Launch(this, origin, direction, damageSnapshot, mastery, airborne, module);
        return true;
    }

    private BeachStickyProjectile CreateStickyRound()
    {
        if (stickyPoolRoot == null)
        {
            stickyPoolRoot = new GameObject("Owner sticky projectile pool");
            SceneManager.MoveGameObjectToScene(stickyPoolRoot, gameObject.scene);
        }

        var round = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        round.name = "Tidal sticky round";
        round.transform.SetParent(stickyPoolRoot.transform, false);
        round.transform.localScale = Vector3.one * 0.22f;
        var collider = round.GetComponent<Collider>();
        collider.enabled = false;
        if (Application.isPlaying)
        {
            Destroy(collider);
        }
        else
        {
            DestroyImmediate(collider);
        }

        var renderer = round.GetComponent<Renderer>();
        var material = Resources.Load<Material>("BeachAdventure/AbilityGlow");
        if (material != null) renderer.sharedMaterial = material;
        var tint = new MaterialPropertyBlock();
        tint.SetColor("_BaseColor", new Color(0.15f, 0.85f, 1f));
        tint.SetColor("_Color", new Color(0.15f, 0.85f, 1f));
        renderer.SetPropertyBlock(tint);
        var projectile = round.AddComponent<BeachStickyProjectile>();
        round.SetActive(false);
        return projectile;
    }

    public void CancelExoticProjectiles()
    {
        CancelPulseRicochets();
        foreach (var projectile in stickyProjectiles)
        {
            if (projectile != null) projectile.Cancel();
        }
    }

    public void DisposeExoticProjectiles()
    {
        CancelCharge();
        CancelExoticProjectiles();
        if (stickyPoolRoot != null)
        {
            if (Application.isPlaying)
            {
                Destroy(stickyPoolRoot);
            }
            else
            {
                DestroyImmediate(stickyPoolRoot);
            }
        }

        stickyPoolRoot = null;
        System.Array.Clear(stickyProjectiles, 0, stickyProjectiles.Length);
    }

    public void ResolveStickyExplosion(BeachStickyProjectile projectile)
    {
        if (projectile == null || projectile.Owner != this || !ExoticOwnerAlive || !projectile.TryClaimResolution()) return;
        Vector3 center = projectile.transform.position;
        float radius = projectile.Radius;
        stickyBodies.Clear();
        Collider[] bodies = Physics.OverlapSphere(center, radius, hitMask, QueryTriggerInteraction.Ignore);
        foreach (var body in bodies)
        {
            var hp = body.GetComponentInParent<Health>();
            var enemy = body.GetComponentInParent<EnemyAI>();
            var combatTarget = body.GetComponentInParent<BeachCombatTarget>();
            if (hp == null || enemy == null || hp.IsDead || enemy.State == EnemyAI.AIState.Dead
                || enemy.gameObject.scene != gameObject.scene || projectile.IsRecycledAttachment(hp)
                || body.GetComponentInParent<BeachEscortMission>() != null || combatTarget != null && combatTarget.Friendly) continue;
            Collider previous;
            if (!stickyBodies.TryGetValue(hp, out previous)
                || (body.ClosestPoint(center) - center).sqrMagnitude < (previous.ClosestPoint(center) - center).sqrMagnitude)
            {
                stickyBodies[hp] = body;
            }
        }

        Health trainingTarget = null;
        int shot = BeachCombatImpact.NextShot();
        var weapon = BeachWeaponCatalog.Get(2);
        foreach (var victim in stickyBodies)
        {
            Health hp = victim.Key;
            Collider body = victim.Value;
            if (hp == null || hp.IsDead || body == null) continue;
            Vector3 nearest = body.ClosestPoint(center);
            float factor = BeachExoticWeaponRules.BlastDamage(Vector3.Distance(nearest, center), radius);
            if (factor <= 0f || !StickyHasLineOfSight(center, body.bounds.center, hp.transform)) continue;
            float damage = projectile.Damage * factor;
            var archetype = hp.GetComponent<BeachEnemyArchetype>();
            if (archetype != null) damage *= archetype.DirectDamageFactor(projectile.LaunchOrigin);
            var boss = hp.GetComponent<BeachBossController>();
            if (boss != null)
            {
                boss.BreakArmor();
                damage *= boss.DamageFactorFrom(projectile.LaunchOrigin);
            }

            if (build != null) damage = build.Damage(damage, hp, Vector3.Distance(projectile.LaunchOrigin, nearest));
            var impact = BeachCombatImpact.Explosion(center, nearest, body.bounds.center, shot, weapon.HitPush * factor, weapon.HitSparkScale);
            float loss = hp.TakeDamage(damage, impact);
            ConfirmImpact(hp, loss, impact);
            if (build != null) build.Hit(hp, damage, true, loss > 0f);
            if (trainingTarget == null) trainingTarget = hp;
        }

        if (loadout != null && trainingTarget != null)
        {
            loadout.StickyHit(trainingTarget, projectile.AirborneAtLaunch, projectile.ModuleAtLaunch);
        }

        BeachChapterMission.BlastObjectives(center, radius, projectile.Damage,
            distance => BeachExoticWeaponRules.BlastDamage(distance, radius));
        if (Application.isPlaying)
        {
            BeachVfx.PlayCombat(BeachVfx.Cue.CombatShock, center, Vector3.up, radius,
                new Color(0.24f, 0.83f, 1f), BeachImpactLook.Blast);
            soundscape?.Play(BeachAudioCue.BlastImpact, center);
        }
    }

    private bool StickyHasLineOfSight(Vector3 origin, Vector3 destination, Transform victim)
    {
        Vector3 delta = destination - origin;
        RaycastHit obstruction;
        return delta.sqrMagnitude < 0.01f || !stickySight.TryGetHit(new Ray(origin, delta.normalized),
            Mathf.Max(0f, delta.magnitude - 0.05f), hitMask, transform, out obstruction,
            collider => collider.transform.IsChildOf(victim) || collider.GetComponentInParent<EnemyAI>() != null
                || collider.GetComponentInParent<PlayerController>() != null);
    }
}
