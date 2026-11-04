# Weapon Boss AI Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Independent AI domains may use superpowers:dispatching-parallel-agents with disjoint file ownership; root owns integration and Unity asset operations.

**Goal:** Deliver three complete unusual weapons, responsive mobile Boss tactics, and coordinated behavior for all enemy roles.

**Architecture:** Keep weapon IDs, permanent inventory and existing combat owners. Separate new ballistic/charge/projectile rules from PlayerCombat; add Boss decisions/movement to its partial controller; extend director-owned squad scheduling and EnemyAI role steering. Preserve navigation, damage, pool and task contracts.

**Tech Stack:** Unity 2022.3.62f3c1, C#, URP, NavMesh, existing input router and Edit Mode validation helpers; no new packages.

**Spec:** Docs/Design/WeaponBossAI-20261103.md (approved revised version).

## Global Constraints

- No proactive PlayMode. No new third-party dependency.
- Allman C#; one statement per line; localized edits; preserve unrelated changes.
- Keep weapon indices 0–5, ownership/mastery/module/contract IDs; rifle0/electric4/IronGuard5 unchanged; electric price 3 crystals.
- Preserve fourth-chapter difficulty relief and existing permanent prices.
- Editor-supported prefab/scene/reference edits only, no manual YAML patches.

## Review Focus

- Pausing/releasing touch input must not fire a saved charged shot on resume (Task 3).
- Delayed explosives must not damage a recycled target/owner or survive scene cleanup (Task 2).
- Changed weapon slots must retain inventory/module/contract semantics and old saved progress (Task 4).
- Boss commitments and recovery must survive interruption without frozen NavMesh or hidden warnings (Task 5).
- Dead/pooled units must release team pressure and role reservations; facilities retain assigned attackers (Task 6).

## Ownership and execution

Root owns Tasks 1–4 and 7 (weapons, visuals, assets, integration). Boss domain owns only BeachBoss*.cs plus its new decision files/tests. Squad domain owns EnemyAI.cs, EnemySquadCoordinator.cs, EnemyTactics.cs and new coordination files/tests. EnemyDirector.cs edits, if needed, are communicated to root first. Never change another domain's files or Unity scenes concurrently. Existing Editor targets this checkout; implement in place on current non-main branch, record changes without unsolicited commits.

### Task 1: Shot rules and ricochet weapon

**Files:** Weapon/BeachWeaponBallistics.cs; new Weapon/BeachExoticWeaponRules.cs; Player/PlayerCombat.cs; Gameplay/BeachWeaponCatalog.cs; Editor/BeachExoticWeaponValidation.cs.

**Interfaces:** Produce pure helpers for bounded ricochet direction/damage, penetration attenuation and charge normalization. Retain Cast's existing world-stopping behavior for all unchanged weapons. Integrate slot1 with one hard-surface reflection and per-shot victim deduplication.

- [x] Write/run failing rules and integration cases for reflected direction, same target deduplication, wall blocking, invalid direction and preserved old weapons.
- [x] Implement slot1 as visible pulsed fire with bounded hard-surface reflection; test direct vs reflected damage and ammunition.
- [x] Compile and run BeachExoticWeaponValidation.Run via execute_code; require no new compilation errors and all declared checks pass.

### Task 2: Sticky explosive projectile

**Files:** new Weapon/BeachStickyProjectile.cs; Player/PlayerCombat.cs; Gameplay/BeachWeaponCatalog.cs; Task1 validation.

**Interfaces:** Produce Configure(owner, shot context, velocity, fuse) and deterministic Tick/cleanup entry points; primary combat owner owns projectile lifetime. Explosion applies bounded radius falloff once, checks world cover, and uses existing enemy/boss modifiers and mission target protection.

- [x] Write/run failing attachment, fuse, falloff, line-of-sight, destroyed target, duplicate contact and owner cleanup cases.
- [x] Integrate slot2 launch/attachment/explosion with active projectile cap and reset/disposal; preserve kill/ammo-drop accounting.
- [x] Verify explosives contribute to existing armor-opening rules; no player or friendly facility damage; secondary procs do not recurse.

### Task 3: Charge/penetration weapon

**Files:** Player/PlayerCombat.cs; Player/PlayerController.cs only if a small movement factor hook is needed; UI/CombatHUD.cs or BeachRunUI.cs for charge feedback; Task1 validation.

**Interfaces:** Consume PlayerInputRouter.FirePressed/FireHeld/FireReleased; expose read-only ChargeProgress/IsChargingWeapon for feedback. Full charge has bounded penetration and falloff; walls stop rays.

- [x] Write/run failing press/hold/release/short-tap, ammo, pause/reload/death/disable/cut-input cancellation cases.
- [x] Implement charge timing, capped hold, visible charge readiness, movement penalty and release shot; zero deferred shot after cancellation.
- [x] Verify multi-target damage attenuation, head/body hit eligibility and preserved rifle/electric/IronGuard firing.

### Task 4: Assets, modules, trials and saves

**Files:** Editor/BeachEditorAssets.cs; Gameplay/BeachLoadoutCatalog.cs; Player/PlayerCombat.cs; Gameplay/BeachWeaponCatalog.cs; associated native weapon prefabs, character catalogs and shop art references via Unity Editor.

**Interfaces:** Slots1/2/3 retain IDs; model lookup points at same-pack rifle2/launcher1/rifle3-or-sniper. Existing module slots gain documented new semantics while contracts retain IDs and completion flags.

- [x] Validate old inventory/mastery/module/contract snapshots before/after mapping, and unchanged price tables.
- [x] Replace models through prefab APIs, bind muzzle/grips, update shop pictures, description and trial loadouts.
- [x] Capture three weapons equipped on existing compatible characters; verify zero missing scripts/references and no IronGuard/rifle/electric asset changes.

### Task 5: Boss selection, identity and agility

**Files:** Enemy/BeachBossController.cs, BeachBossDragon.cs, BeachBossVariants.cs, BeachBossOpenings.cs as needed; new Enemy/BeachBossTactics.cs or partial movement file; Editor/BeachBossTacticsValidation.cs.

**Interfaces:** Pure context-driven action choice consumes distance, visibility, health phase, path validity, recent actions and cooldown. Runtime movement uses existing EnemyAI.ArchetypeMove/ArchetypeStop/TryChargeDestination/TryChargeRepositionDestination APIs. Expose a read-only decision/movement diagnostic for validation. No EnemyAI.cs ownership here.

- [x] Write/run failing near/far/blocked path/repeated skill/stall/phase cases from approved spec.
- [x] Implement four distinct movement and main-attack loops, conditional choice instead of fixed sequence, and finite support/phase rules. Early fourth-chapter pressure preserved.
- [x] Preserve tell locking, escape lanes, recovery windows, pause/death/disable/pool cleanup; validate actual per-kind decisions and locomotion intents on both map navigation fixtures.
- [x] Notify root of any required EnemyDirector/squad API changes; do not independently edit shared ownership files.

### Task 6: All-enemy coordination

**Files:** Enemy/EnemySquadCoordinator.cs; Enemy/EnemyAI.cs; Enemy/EnemyTactics.cs; new team rules if needed; Editor/BeachSquadTacticsValidation.cs.

**Interfaces:** Extend coordinator-owned role assignment, observed memory, fire/special leases and pressure budget. Runtime units consume a role/goal compatible with their archetype, habitat and mission role. Boss pressure detection may use existing Boss.Telegraphing/DragonActionActive; don't require new Boss domain API unless agreed.

- [x] Write/run failing mixed melee/shooter/shield/support/elite composition, lost sight, member death/reuse, blocked goal and mission priority cases.
- [x] Implement front/flank/crossfire/protection/retreat/regroup strategies with hysteresis, bounded scans and role release; all active types have capability-appropriate participation.
- [x] Integrate water pressure as one shared role scenario: safe shoreline exits, allowed habitats, limited attackers and entry grace.
- [x] Verify elite/Boss high-pressure action arbitration, chapter difficulty tiers and task attackers retained; no instant precise information behind walls.

### Task 7: Integration, review and delivery

**Files:** Docs/Testing/WeaponBossAI-20261103/; approved spec; task ledger; any minimal integration fixes.

- [x] Compile all systems; run all new validators plus relevant existing weapon/build/AI regressions, and inspect output rather than claiming unchecked passes.
- [x] Editor-configure assets and validate both actual maps; capture UI/weapon/Boss behavior evidence without PlayMode.
- [x] Run independent full-change review; fix important findings and re-run affected checks.
- [x] Restore source scene/editor context and unrelated generated font caches. Review diff and record honest limits: no PlayMode/full-battle balance/device profiling.
- [x] Deliver concise results, gameplay changes, evidence and any concrete remaining limitation; do not stop after only a subset of this approved scope.
