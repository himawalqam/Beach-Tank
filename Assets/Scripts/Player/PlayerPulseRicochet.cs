using System;
using System.Collections.Generic;
using UnityEngine;

public partial class PlayerCombat
{
    private const float PulseRicochetSpeed = 32f;
    private const float PulseContactOffset = 0.035f;
    private readonly HitscanWeapon pulseSight = new HitscanWeapon();
    // 38 m maximum flight, at least 0.18 seconds between pulses before upgrades.
    private readonly PulseRicochet[] pulseRicochets = new PulseRicochet[16];
    private bool pulseShieldImpact;
    private Func<bool> stopAtPulseShield;

    private sealed class PulseRicochet
    {
        public readonly HashSet<Health> DirectVictims = new HashSet<Health>();
        public Vector3 ShotOrigin;
        public Vector3 Origin;
        public Vector3 Position;
        public Vector3 Direction;
        public float Remaining;
        public float Damage;
        public int Shot;
        public bool HadDirectHit;
        public BeachCombatBeam Trail;
    }

    private static bool IsPulseShieldContact(Collider body, Health hp, BeachEnemyArchetype archetype, Vector3 incomingFrom)
        => (hp.Shield > 0f || archetype != null && archetype.BlocksWithShield(incomingFrom))
            && IsPulseEnemy(body);

    private static bool IsPulseEnemy(Collider body) => body.GetComponentInParent<EnemyAI>() != null
        && body.GetComponentInParent<BeachEscortMission>() == null
        && !(body.GetComponentInParent<BeachCombatTarget>() is BeachCombatTarget target && target.Friendly);

    private bool TryLaunchPulseRicochet(RaycastHit contact, float range)
    {
        Vector3 start = contact.point + contact.normal * PulseContactOffset;
        range -= PulseContactOffset;
        if (range <= 0.1f) return false;
        var source = contact.collider.GetComponentInParent<Health>();
        Vector3 direction = Vector3.zero;
        float nearest = range * range;
        foreach (var enemy in EnemyAI.ActiveEnemies)
        {
            if (enemy == null || !enemy.isActiveAndEnabled || enemy.State == EnemyAI.AIState.Dead || enemy.gameObject.scene != gameObject.scene) continue;
            var hp = enemy.GetComponent<Health>();
            if (hp == null || hp == source || hp.IsDead || shotVictims.Contains(hp)) continue;
            var body = enemy.GetComponent<Collider>();
            if (body == null) body = enemy.GetComponentInChildren<Collider>();
            if (body == null || !body.enabled || body.isTrigger || !IsPulseEnemy(body)) continue;
            Vector3 offset = body.bounds.center - start;
            if (offset.sqrMagnitude >= nearest || offset.sqrMagnitude < 0.01f) continue;
            Vector3 aim = offset.normalized;
            if (Vector3.Dot(aim, contact.normal) <= 0.025f) continue;
            if (!pulseSight.TryGetHit(new Ray(start, aim), offset.magnitude, hitMask, transform, out var sightHit)
                || sightHit.collider.GetComponentInParent<Health>() != hp) continue;
            nearest = offset.sqrMagnitude;
            direction = aim;
        }

        if (direction == Vector3.zero) return false;
        for (int i = 0; i < pulseRicochets.Length; i++)
        {
            var round = pulseRicochets[i] ?? (pulseRicochets[i] = new PulseRicochet());
            if (round.Remaining > 0f) continue;
            round.ShotOrigin = shotOrigin;
            round.Origin = round.Position = start;
            round.Direction = direction;
            round.Remaining = range;
            round.Damage = shotDamage * patternDamage * BeachExoticWeaponRules.RicochetDamage(mastery)
                * (shotAiming ? 1f + Definition.AimBonus : 1f);
            round.Shot = impactShot;
            round.HadDirectHit = pelletDamaged;
            round.DirectVictims.UnionWith(shotVictims);
            if (source != null) round.DirectVictims.Add(source);
            round.Trail = BeachCombatBeam.BeginRicochet(start, direction);
            if (!pulseShieldImpact) PresentPulseContact(contact, false);
            return true;
        }

        return false;
    }

    private void TickPulseRicochets(float delta)
    {
        if (!ExoticWorldEnabled || delta <= 0f) return;
        foreach (var round in pulseRicochets)
        {
            if (round == null || round.Remaining <= 0f) continue;
            float step = Mathf.Min(round.Remaining, PulseRicochetSpeed * delta);
            var ray = new Ray(round.Position, round.Direction);
            bool collided = pulseSight.TryGetHit(ray, step, hitMask, transform, out var hit);
            round.Position = collided ? hit.point : ray.GetPoint(step);
            if (round.Trail != null) round.Trail.MoveRicochet(round.Origin, round.Position, round.Direction);
            if (!collided && step < round.Remaining)
            {
                round.Remaining -= step;
                continue;
            }

            bool damaged = collided && ResolvePulseRicochet(round, hit);
            if (collided && !damaged) PresentPulseContact(hit, false);
            if (!damaged && !round.HadDirectHit && round.Shot == impactShot) MissPattern();
            FinishPulseRicochet(round);
        }
    }

    private bool ResolvePulseRicochet(PulseRicochet round, RaycastHit hit)
    {
        var hp = hit.collider.GetComponentInParent<Health>();
        if (hp == null || hp.IsDead || round.DirectVictims.Contains(hp) || !IsPulseEnemy(hit.collider)) return false;
        var archetype = hp.GetComponent<BeachEnemyArchetype>();
        bool shield = IsPulseShieldContact(hit.collider, hp, archetype, round.Origin);
        float damage = round.Damage;
        if (archetype != null) damage *= archetype.DirectDamageFactor(round.Origin);
        var boss = hp.GetComponent<BeachBossController>();
        if (boss != null) damage *= boss.DamageFactorFrom(round.Origin);
        if (hp == markedTarget && Time.time < markUntil) damage *= 1.45f;
        if (build != null) damage = build.Damage(damage, hp, Vector3.Distance(round.ShotOrigin, hit.point));
        var impact = new BeachCombatImpact(hit.point, hit.normal, round.Direction, BeachImpactKind.Bullet,
            0f, 1.2f, round.Shot, ricochet: true, shieldContact: shield);
        if (!HitscanWeapon.ApplyDamage(hit, damage, impact, out float loss)) return false;
        if (loss <= 0f)
        {
            if (shield) PresentPulseContact(hit, true);
            return shield;
        }
        ConfirmImpact(hp, loss, impact);
        build?.Hit(hp, damage, true);
        loadout?.RecordRicochetHit();
        return true;
    }

    private void PresentPulseContact(RaycastHit hit, bool shield)
    {
        if (!Application.isPlaying) return;
        BeachVfx.PlayCombat(BeachVfx.Cue.CombatHit, hit.point, hit.normal, shield ? 1.2f : 1f,
            shield ? new Color(0.55f, 0.88f, 1f) : new Color(0.85f, 0.9f, 1f), shield ? BeachImpactLook.Armor : BeachImpactLook.Surface);
        soundscape?.Play(shield ? BeachAudioCue.ArmorHit : BeachAudioCue.WorldHit, hit.point);
    }

    private static void FinishPulseRicochet(PulseRicochet round)
    {
        round.Remaining = 0f;
        round.DirectVictims.Clear();
        if (round.Trail != null) round.Trail.EndRicochet();
        round.Trail = null;
    }

    private void CancelPulseRicochets()
    {
        foreach (var round in pulseRicochets)
            if (round != null && round.Remaining > 0f) FinishPulseRicochet(round);
    }
}
