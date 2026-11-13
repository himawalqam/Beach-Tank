using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>Exercises production weapon state, hit resolution and projectile clocks without Play Mode.</summary>
public static class BeachExoticWeaponValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    public static string Run() => RunRules() + "\n" + RunRuntime();

    public static string RunRules()
    {
        var report = new Report();
        var charge = new BeachWeaponCharge();
        float power;
        report.Check(!charge.Step(true, true, false, true, 0.1f, 1f, out power) && charge.Active, "press begins charge without firing");
        report.Check(charge.Step(false, false, true, true, 0f, 1f, out power) && Near(power, 0.1f), "short release emits measured weak charge");
        report.Check(!charge.Step(false, false, true, true, 0f, 1f, out power), "duplicate release cannot fire");
        charge.Step(true, true, false, true, 9f, 1f, out power);
        report.Check(charge.Progress == 1f, "hold duration is capped");
        report.Check(charge.Step(false, false, true, true, 0f, 1f, out power) && power == 1f, "full release emits once");
        foreach (string reason in new[] { "pause", "reload", "death", "switch", "cut input" })
        {
            charge.Step(false, false, false, true, 0f, 1f, out power);
            charge.Step(true, true, false, true, 0.5f, 1f, out power);
            report.Check(charge.Active, reason + " fixture is charging before cancellation");
            charge.Step(false, true, false, false, 0f, 1f, out power);
            report.Check(!charge.Active && charge.Progress == 0f, reason + " cancels charge");
            report.Check(!charge.Step(true, true, false, true, 1f, 1f, out power), reason + " held trigger cannot rearm");
            report.Check(!charge.Step(false, false, true, true, 0f, 1f, out power), reason + " late release cannot shoot");
            charge.Step(true, true, false, true, 0.2f, 1f, out power);
            report.Check(charge.Step(false, false, true, true, 0f, 1f, out power), reason + " fresh press rearms after release");
        }
        charge.Step(false, false, false, true, 0f, 1f, out power);
        charge.Step(true, true, false, true, 0.5f, 1f, out power);
        report.Check(charge.Active, "explicit cancel fixture begins active");
        charge.Cancel();
        report.Check(!charge.Active && charge.Progress == 0f, "explicit cancellation resets progress");
        charge.Step(false, false, false, true, 0f, 1f, out power);
        charge.Step(true, true, false, true, 0.5f, 1f, out power);
        report.Check(!charge.Step(false, false, false, true, 0.1f, 1f, out power) && !charge.Active,
            "lost release edge cancels when trigger is no longer held");
        report.Check(!charge.Step(false, false, true, true, 0f, 1f, out power), "late release after lost edge cannot fire saved charge");
        report.Check(BeachExoticWeaponRules.Reflect(Vector3.forward, Vector3.back) == Vector3.back, "reflection follows surface normal");
        report.Check(BeachExoticWeaponRules.Reflect(Vector3.zero, Vector3.up) == Vector3.zero, "invalid ballistic direction rejected");
        report.Check(BeachExoticWeaponRules.ChargePierce(0.1f, 0) == 0 && BeachExoticWeaponRules.ChargePierce(1f, 0) == 2, "charge governs finite piercing");
        report.Check(BeachExoticWeaponRules.ChargePierce(1f, 2) == 3, "mastery piercing remains bounded");
        report.Check(BeachExoticWeaponRules.BlastDamage(4f, 3f) == 0f, "blast outside radius does no damage");
        report.Check(BeachExoticWeaponRules.BlastDamage(0f, 3f) > BeachExoticWeaponRules.BlastDamage(2f, 3f), "blast falls with distance");
        report.Check(BeachExoticWeaponRules.PenetrationDamage(2, 0) < BeachExoticWeaponRules.PenetrationDamage(1, 0), "penetration attenuates each subsequent victim");
        report.Check(BeachWeaponCatalog.Count == 6 && BeachWeaponCatalog.Cost(4) == 3, "six saved slots and electric three-crystal cost remain");
        return report.Result("exotic rules");
    }

    public static string RunRuntime()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException("Edit Mode required");
        }
        var report = new Report();
        using (new BeachValidationStorageScope())
        {
            ValidateRays(report);
            ValidateStickyMotion(report);
            ValidateStickyDamage(report);
            ValidateOwnerLifecycle(report);
            ValidatePreservedWeapons(report);
            ValidateModules(report);
            ValidateBuildAndSaveCompatibility(report);
        }
        return report.Result("exotic runtime");
    }

    private static void ValidateRays(Report report)
    {
        using (var f = new Fixture())
        {
            var direct = f.Enemy(new Vector3(0f, 0f, 4f));
            f.Fire(1, Vector3.forward);
            report.Check(Near(f.Loss(direct), 10f), "pulse direct hit deals one baseline hit");
            report.Check(f.Owner.ActiveStickyCount == 0, "pulse does not create sticky projectiles");
        }
        using (var f = new Fixture())
        {
            var mirror = f.Wall(new Vector3(0f, 0f, 5f), new Vector3(8f, 4f, 0.2f));
            mirror.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            mirror.AddComponent<BeachReflectiveSurface>();
            var bounced = f.Enemy(new Vector3(-5f, 0f, 5f));
            f.Fire(1, Vector3.forward);
            f.TickRicochets();
            report.Check(Near(f.Loss(bounced), 10f * BeachExoticWeaponRules.RicochetDamage(0)), "real reflective wall redirects and rewards pulse hit");
        }
        using (var f = new Fixture())
        {
            f.Wall(new Vector3(0f, 0f, 3f), new Vector3(6f, 6f, 0.3f));
            var hidden = f.Enemy(new Vector3(0f, 0f, 6f));
            f.Fire(1, Vector3.forward);
            report.Check(f.Loss(hidden) == 0f, "pulse cannot damage through world wall");
        }
        using (var f = new Fixture())
        {
            var wall = f.Wall(new Vector3(0f, 0f, 5f), new Vector3(8f, 4f, 0.2f));
            wall.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            var victim = f.Enemy(new Vector3(-5f, 0f, 5f));
            f.Fire(1, Vector3.forward);
            f.TickRicochets();
            report.Check(Near(f.Loss(victim), 10f * BeachExoticWeaponRules.RicochetDamage(0)),
                "pulse physically ricochets from unmarked solid vertical wall");
        }
        ValidateGuidedRicochets(report);
        using (var f = new Fixture())
        {
            var one = f.Enemy(new Vector3(0f, 0f, 3f));
            var extra = new GameObject("Second hitbox");
            extra.transform.SetParent(one.transform, false);
            extra.AddComponent<BoxCollider>().size = new Vector3(1f, 1f, 0.8f);
            var two = f.Enemy(new Vector3(0f, 0f, 6f));
            var three = f.Enemy(new Vector3(0f, 0f, 9f));
            var capped = f.Enemy(new Vector3(0f, 0f, 12f));
            f.Fire(3, Vector3.forward, 1f);
            float full = 10f * BeachExoticWeaponRules.ChargeDamage(1f);
            report.Check(Near(f.Loss(one), full), "compound hitboxes receive one charged hit");
            report.Check(Near(f.Loss(two), full * 0.72f), "second charged victim receives attenuation");
            report.Check(Near(f.Loss(three), full * 0.72f * 0.72f), "third charged victim receives further attenuation");
            report.Check(f.Loss(capped) == 0f, "charged victim cap stops fourth target at base mastery");
        }
        using (var f = new Fixture())
        {
            var first = f.Enemy(new Vector3(0f, 0f, 3f));
            f.Wall(new Vector3(0f, 0f, 5f), new Vector3(8f, 5f, 0.3f));
            var behind = f.Enemy(new Vector3(0f, 0f, 7f));
            f.Fire(3, Vector3.forward, 1f);
            report.Check(f.Loss(first) > 0f && f.Loss(behind) == 0f, "charged penetration stops at an actual wall");
        }
    }

    public static string RunRicochets()
    {
        var report = new Report();
        ValidateGuidedRicochets(report);
        return report.Result("pulse ricochets");
    }

    private static void ValidateGuidedRicochets(Report report)
    {
        float bounceDamage = 10f * BeachExoticWeaponRules.RicochetDamage(0);
        using (var f = new Fixture())
        {
            var shield = f.Shield(new Vector3(0f, 0f, 5f));
            var nearest = f.Enemy(new Vector3(3f, 0f, 2.7f));
            var farther = f.Enemy(new Vector3(-6f, 0f, 1f));
            BeachCombatImpact shieldImpact = default;
            BeachCombatImpact bounceImpact = default;
            int hits = 0;
            shield.OnTakeDamageEvent += _ => shieldImpact = shield.ActiveImpact;
            nearest.OnTakeDamageEvent += _ => { bounceImpact = nearest.ActiveImpact; hits++; };
            f.Fire(1, Vector3.forward);
            report.Check(Near(f.Loss(shield), 2f), "frontal shield retains its reduced direct damage");
            f.TickRicochets(0.04f);
            report.Check(f.Loss(nearest) == 0f, "the second enemy takes no damage before the pulse reaches it");
            f.TickRicochets();
            report.Check(Near(f.Loss(nearest), bounceDamage) && f.Loss(farther) == 0f && Near(f.Loss(shield), 2f),
                "shield steers one bounce to the nearest exposed enemy without double hitting the shield bearer");
            f.TickRicochets();
            report.Check(hits == 1 && shieldImpact.ShieldContact && !shieldImpact.Ricochet && bounceImpact.Ricochet
                && !bounceImpact.ShieldContact && bounceImpact.Shot == shieldImpact.Shot && bounceImpact.Direction.x > 0.5f,
                "shield and ricochet publish distinct feedback for the same shot and only one bounce hit");
        }
        using (var f = new Fixture())
        {
            f.Wall(new Vector3(0f, 0f, 6f), new Vector3(12f, 4f, 0.2f));
            var target = f.Enemy(new Vector3(4f, 0f, 3f));
            var alternate = f.Enemy(new Vector3(-5f, 0f, 3f));
            f.Fire(1, Vector3.forward);
            f.TickRicochets(0.05f);
            target.transform.position += Vector3.up * 4f;
            f.TickRicochets();
            report.Check(f.Loss(target) == 0f && f.Loss(alternate) == 0f, "moving out of the locked line misses without retargeting");
        }
        using (var f = new Fixture())
        {
            f.Wall(new Vector3(0f, 0f, 6f), new Vector3(12f, 4f, 0.2f));
            var covered = f.Enemy(new Vector3(4f, 0f, 3f));
            f.Wall(new Vector3(2f, 0f, 4.45f), new Vector3(0.4f, 3f, 0.7f));
            var exposed = f.Enemy(new Vector3(-6f, 0f, 3f));
            f.Fire(1, Vector3.forward);
            f.TickRicochets();
            report.Check(f.Loss(covered) == 0f && Near(f.Loss(exposed), bounceDamage),
                "wall bounce chooses an exposed enemy off the mirror angle over the nearer covered one");
        }
        using (var f = new Fixture())
        {
            f.Shield(new Vector3(0f, 0f, 5f));
            var target = f.Enemy(new Vector3(4f, 0f, 2f));
            f.Fire(1, Vector3.forward);
            f.Wall(new Vector3(2f, 0f, 3.35f), new Vector3(0.6f, 3f, 0.8f));
            f.TickRicochets();
            report.Check(f.Loss(target) == 0f, "cover entering the flight path stops the bounce");
        }
        using (var f = new Fixture())
        {
            var shield = f.Shield(new Vector3(0f, 0f, 5f));
            var target = f.Enemy(new Vector3(4f, 0f, 2f));
            shield.GetComponent<BeachEnemyArchetype>().BreakShield(5f);
            f.Fire(1, Vector3.forward);
            f.TickRicochets();
            report.Check(Near(f.Loss(shield), 10f) && f.Loss(target) == 0f, "a broken shield gives no bounce");
        }
        using (var f = new Fixture())
        {
            var shield = f.Shield(new Vector3(0f, 0f, 5f));
            shield.transform.rotation = Quaternion.identity;
            var target = f.Enemy(new Vector3(4f, 0f, 2f));
            f.Fire(1, Vector3.forward);
            f.TickRicochets();
            report.Check(Near(f.Loss(shield), 10f) && f.Loss(target) == 0f, "rear hit bypasses the frontal shield and does not bounce");
        }
        using (var f = new Fixture())
        {
            f.Shield(new Vector3(0f, 0f, 5f));
            var friendly = f.Enemy(new Vector3(2f, 0f, 2.9f));
            var tag = friendly.gameObject.AddComponent<BeachCombatTarget>();
            typeof(BeachCombatTarget).GetField("<Friendly>k__BackingField", Hidden).SetValue(tag, true);
            var target = f.Enemy(new Vector3(-4f, 0f, 2f));
            f.Fire(1, Vector3.forward);
            f.TickRicochets();
            report.Check(f.Loss(friendly) == 0f && Near(f.Loss(target), bounceDamage), "bounce ignores friendly candidates");
        }
        using (var f = new Fixture())
        {
            f.Shield(new Vector3(0f, 0f, 5f));
            var throughShield = f.Enemy(new Vector3(0f, 0f, 8f));
            var ricochetTarget = f.Enemy(new Vector3(4f, 0f, 2f));
            var cards = new BeachBuildState();
            cards.Pick(BeachBuild.PiercingRounds);
            var build = f.Owner.gameObject.AddComponent<BeachBuildCombat>();
            build.Bind(cards, f.Owner, f.Owner.GetComponent<Health>());
            f.Owner.BindBuild(build);
            f.Fire(1, Vector3.forward);
            f.TickRicochets();
            report.Check(f.Loss(throughShield) == 0f && Near(f.Loss(ricochetTarget), bounceDamage),
                "frontal shield redirects the pulse even when a build adds piercing");
        }
        using (var f = new Fixture())
        {
            f.Shield(new Vector3(0f, 0f, 5f));
            var target = f.Enemy(new Vector3(4f, 0f, 2f));
            f.Fire(1, Vector3.forward);
            Time.timeScale = 0f;
            f.TickRicochets();
            report.Check(f.Loss(target) == 0f, "paused bounce cannot deal damage");
            Time.timeScale = 1f;
            Set(f.Owner, "playerAnimation", f.Owner.GetComponent<PlayerAnimation>() ?? f.Owner.gameObject.AddComponent<PlayerAnimation>());
            f.Owner.CancelActions();
            f.TickRicochets();
            report.Check(f.Loss(target) == 0f, "ending combat cancels the pending bounce");
        }
    }

    private static void ValidateStickyMotion(Report report)
    {
        using (var f = new Fixture())
        {
            var victim = f.Enemy(new Vector3(0f, 0f, 3f));
            var round = f.Round(Vector3.zero);
            Physics.SyncTransforms();
            round.Tick(0.15f);
            report.Check(round.Attached && round.Active, "swept flight attaches to actual enemy collider");
            Vector3 at = round.transform.position;
            victim.transform.position += Vector3.right * 2f;
            Physics.SyncTransforms();
            round.Tick(0.1f);
            report.Check(Vector3.Distance(round.transform.position, at + Vector3.right * 2f) < 0.01f, "attached round follows moving target local point");
            report.Check(f.Loss(victim) == 0f, "attachment does not deal instant damage");
            round.Tick(1.1f);
            float loss = f.Loss(victim);
            report.Check(loss > 0f && !round.Active, "attachment fuse causes one delayed explosion");
            round.Detonate();
            round.Tick(2f);
            report.Check(Near(f.Loss(victim), loss), "duplicate detonation cannot settle twice");
        }
        using (var f = new Fixture())
        {
            var victim = f.Enemy(new Vector3(0f, 0f, 3f));
            var round = f.Round(Vector3.zero);
            Physics.SyncTransforms();
            round.Tick(0.15f);
            Vector3 at = round.transform.position;
            UnityEngine.Object.DestroyImmediate(victim.gameObject);
            round.Tick(0.1f);
            report.Check(round.Active && Vector3.Distance(at, round.transform.position) < 0.01f, "destroyed attachment leaves fuse at last world point");
            round.Tick(1.1f);
            report.Check(!round.Active, "destroyed attachment still resolves and returns inactive");
        }
        using (var f = new Fixture())
        {
            var victim = f.Enemy(new Vector3(0f, 0f, 3f));
            var round = f.Round(Vector3.zero);
            Physics.SyncTransforms();
            round.Tick(0.15f);
            var stamp = victim.GetComponent<BeachStickyLifeStamp>();
            int original = stamp.Version;
            Call(stamp, "OnDisable");
            Call(stamp, "OnEnable");
            victim.ResetHealth();
            report.Check(stamp.Version != original && round.IsRecycledAttachment(victim), "pool life version invalidates old attachment");
            round.Tick(1.2f);
            report.Check(f.Loss(victim) == 0f, "old attached bomb does not damage recycled actor life");
        }
        using (var f = new Fixture())
        {
            var round = f.Round(Vector3.zero);
            float scale = Time.timeScale;
            try
            {
                Time.timeScale = 0f;
                round.Tick(5f);
                report.Check(round.Active && round.transform.position == f.Origin, "paused clock does not move or detonate round");
            }
            finally
            {
                Time.timeScale = scale;
            }
            round.Tick(BeachExoticWeaponRules.StickyFlightLifetime + 0.1f);
            report.Check(!round.Active, "unattached round has finite flight lifetime");
        }
    }

    private static void ValidateStickyDamage(Report report)
    {
        using (var f = new Fixture())
        {
            var near = f.Enemy(new Vector3(1f, 0f, 0f));
            var far = f.Enemy(new Vector3(-2.5f, 0f, 0f));
            var outside = f.Enemy(new Vector3(5f, 0f, 0f));
            var friendly = f.Enemy(new Vector3(0f, 0f, 1.5f));
            var tag = friendly.gameObject.AddComponent<BeachCombatTarget>();
            typeof(BeachCombatTarget).GetField("<Friendly>k__BackingField", Hidden).SetValue(tag, true);
            var civilian = f.Box("Friendly facility without EnemyAI", new Vector3(0f, 0f, -1.5f), Vector3.one).AddComponent<Health>();
            civilian.SetEncounterMaxHealth(1000f);
            var extra = new GameObject("Compound explosion hitbox");
            extra.transform.SetParent(near.transform, false);
            extra.AddComponent<BoxCollider>().size = Vector3.one * 0.7f;
            Physics.SyncTransforms();
            var round = f.Round(Vector3.zero, 100f);
            round.Detonate();
            float distance = Vector3.Distance(near.GetComponent<Collider>().ClosestPoint(f.Origin), f.Origin);
            float expected = 100f * BeachExoticWeaponRules.BlastDamage(distance, round.Radius);
            report.Check(Near(f.Loss(near), expected), "blast deduplicates compound enemy hitboxes");
            report.Check(f.Loss(near) > f.Loss(far) && f.Loss(far) > 0f, "actual blast applies radial falloff");
            report.Check(f.Loss(outside) == 0f, "out of radius actor remains untouched");
            report.Check(f.Loss(friendly) == 0f && civilian.CurrentHealth == 1000f, "blast protects friendly marked actor and facility");
            report.Check(f.Owner.GetComponent<Health>().CurrentHealth == 1000f, "blast does not damage owner");
        }
        using (var f = new Fixture())
        {
            f.Wall(new Vector3(1f, 0f, 0f), new Vector3(0.2f, 5f, 5f));
            var covered = f.Enemy(new Vector3(2f, 0f, 0f));
            var exposed = f.Enemy(new Vector3(-2f, 0f, 0f));
            Physics.SyncTransforms();
            f.Round(Vector3.zero, 100f).Detonate();
            report.Check(f.Loss(covered) == 0f && f.Loss(exposed) > 0f, "world cover blocks explosion damage");
        }
    }

    private static void ValidateOwnerLifecycle(Report report)
    {
        using (var f = new Fixture())
        {
            for (int i = 0; i < BeachExoticWeaponRules.StickyCapacity; i++)
            {
                report.Check((bool)Call(f.Owner, "LaunchStickyRound", f.Origin, Vector3.forward, 10f), "owner pool accepts bounded round " + i);
            }
            report.Check(f.Owner.ActiveStickyCount == 8 && !f.Owner.HasStickyCapacity, "owner pool has eight live rounds maximum");
            Set(f.Owner, "equippedWeapon", 2);
            f.Owner.RestoreAmmo(5, 0);
            report.Check(!(bool)Call(f.Owner, "TrySpendShotAmmo") && f.Owner.CurrentAmmo == 5, "full sticky pool rejects shot without spending ammo");
            report.Check(!(bool)Call(f.Owner, "LaunchStickyRound", f.Origin, Vector3.forward, 10f), "ninth round is rejected");
            f.Owner.CancelExoticProjectiles();
            report.Check(f.Owner.ActiveStickyCount == 0, "explicit cancellation releases all live rounds");
            report.Check((bool)Call(f.Owner, "TrySpendShotAmmo") && f.Owner.CurrentAmmo == 4, "released sticky capacity spends one round normally");
            report.Check((bool)Call(f.Owner, "LaunchStickyRound", f.Origin, Vector3.forward, 10f), "cancelled slot is reusable");
            f.Owner.enabled = false;
            Call(f.Owner, "OnDisable");
            report.Check(f.Owner.ActiveStickyCount == 0, "owner disable disposes active rounds");
        }
        using (var f = new Fixture())
        {
            var round = f.Round(Vector3.zero);
            Set(f.Owner.GetComponent<Health>(), "isDead", true);
            round.Tick(0.1f);
            report.Check(!round.Active, "owner death cancels projectile before damage");
        }
        using (var f = new Fixture())
        {
            Set(f.Owner, "equippedWeapon", 3);
            var state = (BeachWeaponCharge)typeof(PlayerCombat).GetField("exoticCharge", Hidden).GetValue(f.Owner);
            float power;
            state.Step(true, true, false, true, 0.5f, 1f, out power);
            report.Check(f.Owner.IsChargingWeapon && Near(f.Owner.ChargeMovementFactor, 0.72f), "owner exposes active charge and movement penalty");
            f.Owner.SuspendShooting();
            report.Check(!f.Owner.IsChargingWeapon, "input suspension cancels actual owner charge");
            state.Step(false, false, false, true, 0f, 1f, out power);
            state.Step(true, true, false, true, 0.5f, 1f, out power);
            f.Owner.ConfigureAdventure(0, 0);
            report.Check(!state.Active, "switching actual owner weapon cancels charge");
            Set(f.Owner, "equippedWeapon", 3);
            state.Step(false, false, false, true, 0f, 1f, out power);
            state.Step(true, true, false, true, 0.5f, 1f, out power);
            Set(f.Owner, "<IsReloading>k__BackingField", true);
            Call(f.Owner, "TickExoticState");
            report.Check(!state.Active, "actual reload state clears charge before release");
            Set(f.Owner, "<IsReloading>k__BackingField", false);
            state.Step(false, false, false, true, 0f, 1f, out power);
            state.Step(true, true, false, true, 0.5f, 1f, out power);
            var animation = f.Owner.GetComponent<PlayerAnimation>();
            Set(f.Owner, "playerAnimation", animation);
            Set(animation, "hitRemaining", 0.5f);
            Call(f.Owner, "TickExoticState");
            report.Check(!state.Active && !f.Owner.IsChargingWeapon, "actual player hit reaction cancels owner charge");
            report.Check(!state.Step(false, false, true, true, 0f, 1f, out power), "release after player hit cannot emit deferred shot");
        }
    }

    private static void ValidatePreservedWeapons(Report report)
    {
        using (var f = new Fixture())
        {
            var victim = f.Enemy(new Vector3(0f, 0f, 4f));
            f.Fire(0, Vector3.forward);
            report.Check(Near(f.Loss(victim), 10f), "rifle direct damage remains unchanged");
        }
        using (var f = new Fixture())
        {
            var primary = f.Enemy(new Vector3(0f, 0f, 4f));
            var chained = f.Enemy(new Vector3(2f, 0f, 4f));
            f.Fire(4, Vector3.forward);
            report.Check(Near(f.Loss(primary), 10f), "electric primary damage remains unchanged");
            report.Check(Near(f.Loss(chained), 4.5f), "electric nearby chain still deals forty-five percent once");
        }
        using (var f = new Fixture())
        {
            var victim = f.Enemy(new Vector3(0f, 0f, 4f));
            f.Fire(5, Vector3.forward);
            f.Fire(5, Vector3.forward);
            f.Fire(5, Vector3.forward);
            report.Check(Near(f.Loss(victim), 40f), "IronGuard three-hit suppression bonus remains unchanged");
        }
    }

    private static void ValidateModules(Report report)
    {
        ValidateDashModule(report);
        ValidateStickyModule(report);
        ValidateChargeModule(report);
    }

    private static void ValidateDashModule(Report report)
    {
        using (var f = new Fixture())
        {
            var module = f.Loadout(1);
            var victim = f.Enemy(new Vector3(0f, 0f, 4f));
            Set(f.Owner, "equippedWeapon", 1);
            Set(f.Owner, "shotDamage", 10f);
            Set(f.Owner, "currentFireMode", FireMode.Single);
            f.Owner.RestoreAmmo(5, 0);
            var muzzle = new GameObject("Module pulse muzzle").transform;
            muzzle.SetParent(f.Owner.transform, false);
            Set(f.Owner, "firePoint", muzzle);
            var camera = new GameObject("Module deterministic aim").AddComponent<Camera>();
            camera.enabled = false;
            camera.transform.position = f.Origin - Vector3.forward * 2f;
            Set(f.Owner, "aimCamera", camera);
            module.Dash();
            Physics.SyncTransforms();
            var shot = (IEnumerator)Call(f.Owner, "FireHitscanRoutine", 1, 0.2f);
            while (shot.MoveNext())
            {
            }
            report.Check(f.Owner.CurrentAmmo == 4 && f.Owner.ShotsFired == 1, "dash pulse module consumes one shot and one round instead of five fan rounds");
            report.Check(Near(f.Loss(victim), 14.5f), "dash module boosts the single actual pulse damage");
            shot = (IEnumerator)Call(f.Owner, "FireHitscanRoutine", 1, 0.2f);
            while (shot.MoveNext())
            {
            }
            report.Check(Near(f.Loss(victim), 24.5f), "dash module boost is consumed after first pulse");
        }
    }

    private static void ValidateStickyModule(Report report)
    {
        using (var f = new Fixture())
        {
            var module = f.Loadout(2);
            Set(f.Owner, "equippedWeapon", 2);
            var first = f.Enemy(new Vector3(1f, 0f, 0f));
            f.Enemy(new Vector3(-1f, 0f, 0f));
            f.Enemy(new Vector3(0f, 0f, 1f));
            Physics.SyncTransforms();
            for (int i = 1; i <= 3; i++)
            {
                var movement = f.Owner.GetComponent<PlayerController>();
                var movementState = typeof(PlayerController).GetField("movementState", Hidden);
                movementState.SetValue(movement, Enum.Parse(movementState.FieldType, "Falling"));
                report.Check((bool)Call(f.Owner, "LaunchStickyRound", f.Origin, Vector3.forward, 10f), "airborne module round launches through actual owner " + i);
                var round = Array.Find(Get<BeachStickyProjectile[]>(f.Owner, "stickyProjectiles"), item => item != null && item.Active);
                movementState.SetValue(movement, Enum.Parse(movementState.FieldType, "Grounded"));
                report.Check(round.AirborneAtLaunch && round.ModuleAtLaunch, "landing before detonation preserves airborne module launch flags " + i);
                round.Detonate();
                report.Check(Get<int>(module, "airHits") == i, "airborne sticky training counts separate projectile " + i);
                report.Check(((module.TrainingMask & 2) != 0) == (i == 3), "airborne sticky contract needs three rounds rather than three blast victims " + i);
                round.Detonate();
                report.Check(Get<int>(module, "airHits") == i, "duplicate sticky resolution cannot increment training " + i);
            }
            module.StickyHit(first, false, true);
            module.StickyHit(first, true, false);
            report.Check(Get<int>(module, "airHits") == 3, "grounded or nonmodule launches do not count airborne training");
        }
    }

    private static void ValidateChargeModule(Report report)
    {
        using (var f = new Fixture())
        {
            var module = f.Loadout(3);
            var first = f.Enemy(new Vector3(0f, 0f, 3f));
            var second = f.Enemy(new Vector3(0f, 0f, 6f));
            var third = f.Enemy(new Vector3(0f, 0f, 9f));
            f.Fire(3, Vector3.forward, 0.4f);
            report.Check(Get<float>(module, "anchorUntil") == 0f, "short charge does not create module slow zone");
            first.ResetHealth();
            f.Fire(3, Vector3.forward, 1f);
            report.Check(Get<float>(module, "anchorUntil") > Time.time, "full charged hit creates module slow zone");
            report.Check(Get<Vector3>(module, "anchorPoint") == first.transform.position, "module slow zone uses first full-charge victim only");
            report.Check(f.Loss(second) > 0f && f.Loss(third) > 0f, "slow-zone module preserves base charged penetration target count");
            report.Check(Near(f.Loss(second), 21.5f * 0.72f) && Near(f.Loss(third), 21.5f * 0.72f * 0.72f), "slow-zone module adds no penetration damage penalty");
        }
    }

    private static void ValidateBuildAndSaveCompatibility(Report report)
    {
        using (var f = new Fixture())
        {
            var state = new BeachBuildState();
            state.Pick(BeachBuild.TideRounds);
            state.Pick(BeachBuild.EmergencySupply);
            var build = f.Owner.gameObject.AddComponent<BeachBuildCombat>();
            build.Bind(state, f.Owner, f.Owner.GetComponent<Health>());
            f.Owner.BindBuild(build);
            var victim = f.Enemy(new Vector3(1f, 0f, 0f));
            var hitbox = new GameObject("Build compound victim collider");
            hitbox.transform.SetParent(victim.transform, false);
            hitbox.AddComponent<BoxCollider>();
            var reward = victim.gameObject.AddComponent<BeachEnemyReward>();
            reward.Configure(null, false);
            int deaths = 0;
            victim.OnDeath += () =>
            {
                deaths++;
                build.RecordDefeat(victim.transform.position);
            };
            Physics.SyncTransforms();
            var round = f.Round(Vector3.zero, 3000f);
            round.Detonate();
            report.Check(victim.IsDead && deaths == 1 && reward.PaidOrSuppressed, "sticky kill emits once-only death and reward resolution");
            report.Check(Get<int>(build, "focusedHits") == 1 && Get<int>(build, "kills") == 1, "compound sticky hit runs build proc and kill accounting once");
            round.Detonate();
            victim.TakeDamage(3000f);
            report.Check(deaths == 1 && Get<int>(build, "kills") == 1, "duplicate damage cannot award another build kill");
        }
        int[] mastery = { 0, 1, 2, 3, 1, 2 };
        var old = new BeachProgress(1000, 0, 63, 3, 17, 12, mastery,
            loadout: new BeachLoadoutState(1023, 14, 6, 8, 3, 31, 7, 13));
        var snapshotType = typeof(BeachSaveRepository).GetNestedType("Snapshot", BindingFlags.NonPublic);
        object snapshot = JsonUtility.FromJson(BeachSaveRepository.Encode(old), snapshotType);
        snapshotType.GetField("version").SetValue(snapshot, 10);
        string checksum = (string)typeof(BeachSaveRepository).GetMethod("CurrentChecksum", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new[] { snapshot });
        snapshotType.GetField("checksum").SetValue(snapshot, checksum);
        BeachProgress loaded;
        bool future;
        report.Check(BeachSaveRepository.Decode(JsonUtility.ToJson(snapshot), out loaded, out future) && !future, "prechange v10 wallet migrates with valid legacy checksum");
        report.Check(loaded.WeaponMask == 63 && loaded.SelectedWeapon == 3, "saved ownership and equipped weapon slot remain unchanged");
        for (int i = 0; i < mastery.Length; i++)
        {
            report.Check(loaded.Mastery(i) == mastery[i], "saved weapon mastery remains at slot " + i);
        }
        report.Check(loaded.Loadout.ModuleMask == 14 && loaded.Loadout.TrainingMask == 3 && loaded.Loadout.ClaimedMask == 13,
            "saved modules training and claimed contracts survive weapon remapping");
    }

    private static bool Near(float a, float b) => Mathf.Abs(a - b) < 0.06f;
    private static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, Hidden).GetValue(target);
    private static void Set(object target, string name, object value) => target.GetType().GetField(name, Hidden).SetValue(target, value);
    private static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Hidden).Invoke(target, args);

    private sealed class Report
    {
        private readonly List<string> passed = new List<string>();
        public void Check(bool valid, string label)
        {
            if (!valid)
            {
                throw new InvalidOperationException(label);
            }
            passed.Add("PASS " + label);
        }
        public string Result(string title) => title + ": " + passed.Count + " checks passed\n" + string.Join("\n", passed);
    }

    private sealed class Fixture : IDisposable
    {
        private readonly Scene original;
        private readonly Scene scene;
        private readonly UnityEngine.Random.State random;
        private readonly float timeScale;
        private readonly List<EnemyAI> enemies = new List<EnemyAI>();
        private readonly FieldInfo missionField;
        private readonly object previousMission;
        public readonly PlayerCombat Owner;
        public readonly Vector3 Origin = new Vector3(30000f, 10000f, 30000f);

        public Fixture()
        {
            original = SceneManager.GetActiveScene();
            random = UnityEngine.Random.state;
            timeScale = Time.timeScale;
            Time.timeScale = 1f;
            // Additive default-physics scene ensures production Physics queries see only these remote fixtures.
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            missionField = typeof(BeachChapterMission).GetField("current", BindingFlags.Static | BindingFlags.NonPublic);
            if (missionField != null)
            {
                previousMission = missionField.GetValue(null);
                missionField.SetValue(null, null);
            }
            var actor = new GameObject("Disposable exotic weapon owner");
            actor.transform.position = Origin;
            actor.AddComponent<Health>().SetEncounterMaxHealth(1000f);
            Owner = actor.AddComponent<PlayerCombat>();
            Call(Owner, "Awake");
            Set(Owner, "inputSource", null);
            Set(Owner, "hitMask", (LayerMask)Physics.DefaultRaycastLayers);
            Set(Owner, "shotFeedback", null);
            Set(Owner, "playerAnimation", null);
        }

        public GameObject Box(string name, Vector3 offset, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.position = Origin + offset;
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        public GameObject Wall(Vector3 offset, Vector3 size) => Box("Disposable world wall", offset, size);

        public Health Enemy(Vector3 offset)
        {
            var go = Box("Disposable enemy", offset, new Vector3(1.2f, 1.2f, 0.6f));
            var ai = go.AddComponent<EnemyAI>();
            go.GetComponent<NavMeshAgent>().enabled = false;
            ai.TrainingDummy = true;
            Call(ai, "Awake");
            var hp = go.GetComponent<Health>();
            hp.SetEncounterMaxHealth(1000f);
            var active = (IList)typeof(EnemyAI).GetField("activeEnemies", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            if (!active.Contains(ai))
            {
                active.Add(ai);
            }
            enemies.Add(ai);
            return hp;
        }

        public float Loss(Health hp) => 1000f - hp.CurrentHealth;

        public Health Shield(Vector3 offset)
        {
            var hp = Enemy(offset);
            hp.transform.rotation = Quaternion.LookRotation(Vector3.back);
            hp.gameObject.AddComponent<BeachEnemyArchetype>().ConfigureRuntimeKind(BeachEnemyKind.Shield);
            return hp;
        }

        public void TickRicochets(float delta = 1f)
        {
            Physics.SyncTransforms();
            Call(Owner, "TickPulseRicochets", delta);
        }

        public BeachLoadoutRuntime Loadout(int module)
        {
            var movement = Owner.gameObject.AddComponent<PlayerController>();
            Set(movement, "health", Owner.GetComponent<Health>());
            var runtime = Owner.gameObject.AddComponent<BeachLoadoutRuntime>();
            Set(runtime, "state", new BeachLoadoutState(15, 1 << module));
            Set(runtime, "combat", Owner);
            Set(runtime, "player", movement);
            Set(runtime, "health", Owner.GetComponent<Health>());
            Set(Owner, "playerController", movement);
            Owner.BindLoadout(runtime);
            return runtime;
        }

        public void Fire(int slot, Vector3 direction, float charge = 1f)
        {
            Set(Owner, "equippedWeapon", slot);
            Set(Owner, "mastery", 0);
            Set(Owner, "shotDamage", 10f);
            Set(Owner, "releasedChargePower", charge);
            Physics.SyncTransforms();
            Owner.FirePattern(Origin, direction, false, false);
        }

        public BeachStickyProjectile Round(Vector3 offset, float damage = 10f)
        {
            var go = new GameObject("Disposable sticky round");
            var round = go.AddComponent<BeachStickyProjectile>();
            round.Launch(Owner, Origin + offset, Vector3.forward, damage, 0, false);
            return round;
        }

        public void Dispose()
        {
            Owner.DisposeExoticProjectiles();
            var active = (IList)typeof(EnemyAI).GetField("activeEnemies", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            foreach (var enemy in enemies)
            {
                active.Remove(enemy);
            }
            if (missionField != null)
            {
                missionField.SetValue(null, previousMission);
            }
            Time.timeScale = timeScale;
            UnityEngine.Random.state = random;
            if (original.IsValid() && original.isLoaded)
            {
                SceneManager.SetActiveScene(original);
            }
            EditorSceneManager.CloseScene(scene, true);
        }
    }
}
