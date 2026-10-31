# Recoil implementation / validation

Scope: `CameraFollow`, `PlayerWeaponPose`, recoil hooks in `PlayerCombat`, and one plain-math `BeachRecoil` source/meta. No scene, prefab, UI, audio, ratings, damage, ammo, or save changes.

## Contract

- Six weapons have distinct camera/held-gun pitch, lateral and backward feedback. Existing aim, run upgrades, mastery, character and overclock multipliers are shared with both consumers.
- Camera feedback is bounded and returns to zero; it does not write permanent pitch/yaw. Existing look input, follow and impact behavior remain owners of their base values.
- Humanoid weapon recoil is applied to the aimed wrist pose before the existing two-arm reach and IK pass. Native Iron Guard transforms both weapon helpers together in its existing native aiming path.
- Cancellation, disabling and new run clear recoil. Reload/unequip clears the weapon offset. Camera collision is checked again after all position offsets; nearby walls may shorten follow below the normal zoom minimum.
- Accepted-shot placement, ammunition, damage, spread, and hit authority remain unchanged. Weapon lateral alternation uses shot count and adds no random draws.

## Recorded checks

- RED, before implementation: `recoil-math.cs` executed by MCP returned `FAIL camera and weapon have a bounded return spring (feature absent)`. Initial test harness variable-shadowing error was corrected before recording RED.
- GREEN: `recoil-math-isolated.cs` in-memory compiled only the actual `BeachRecoil.cs` and the saved test body, with no project refresh. **0 failed / 15 checks**. This covers immediate angular/backward response, pause/negative delta, thousand-shot bounds, release return, equal 30/120 FPS elapsed time, no return overshoot, clear/reset, and six weapon distinctions.
- `git diff --check` for the three modified runtime files passed.

## Coordinated integration scripts

These are `execute_code` method bodies under `Docs`, not imported Editor scripts. Parent agent owns project compile and these runs:

1. `recoil-math.cs`: rerun against compiled project types.
2. `recoil-integration.cs`: disposable PreviewScene samples the default humanoid with five compatible guns at -25/0/35 camera pitch, tests visible kick and support-hand grip error under 4 cm; tests native Iron Guard helper/muzzle response, cancellation, disable and reset. Restores random/cursor and scene state.
3. `recoil-collision.cs`: disposable additive physics scene checks near-wall distance and the final kicked camera position. Restores original active scene, dirty state, random and cursor.

## Compiled integration follow-up

The parent coordinated project compilation and reported `recoil-math.cs` **15/15** and `recoil-collision.cs` **3/3** passing. The first integration run showed two fixture failures, reproduced and recorded in `recoil-integration-red.txt` (**2 failed / 54**).

`recoil-investigate.cs` / `.txt` isolates the causes:

- `CameraFollow` is not `ExecuteAlways`; changing its temporary component's `enabled` flag in Edit Mode did not dispatch `OnDisable`. Explicitly sampling the runtime callback cleared both springs. The integration fixture now invokes it explicitly, as it already does with `Awake`.
- The idle Editor reported `Time.deltaTime = 0.3333333`. Native recoil entered `HandleNativeWeaponAim` at `(4.3, 0.6, 0.06)` and decayed to about `(0.0746, 0.0104, 0.00104)` before the sampled pose. The muzzle did move, by `0.00085211 m`; a fixed 5 mm check at that residual phase was invalid. The fixture now checks the displacement normalized to the retained angle (full-kick equivalent **0.0491 m**, still requiring >5 mm), and separately requires a normal 60 Hz step to retain >3.8° and >5 cm of backward kick. Omitting the native pose transform still fails the measured displacement check.

No production changes were needed for these two findings. The corrected real-actor integration ran via MCP and passed **55/55**, recorded in `recoil-integration.txt`. Humanoid measured muzzle angles span **2.39°–9.07°**, with support-hand grip error rounded to **0.0000 m** at all three sampled camera pitches. Native hand-to-muzzle relations stayed within 2 mm.

The parent owns existing animation regression and visual captures. No Play Mode or device validation was performed by the recoil worker.

## Existing immediate-fire validator failure

`BeachAnimationOwnershipValidation.ValidateImmediateFire()` remains **failed** at its legacy `arisa/Single Firing keeps configured base pose without advancing time` assertion (line 321). It stops before entering `FireHitscanRoutine`; do not report the entire animation regression as passing.

`recoil-animation-triage.cs` and `recoil-animation-triage-grounded.txt` reproduce that assertion with the same explicitly grounded fixture. Both the old Arisa prefab and the current Futaba prefab give the same result, with **zero recoil offset** and **zero shots fired**, even with the entire `PlayerWeaponPose` component disabled. Thus the failure does not depend on the new recoil/IK path.

Two unchanged assumptions explain the failure:

1. The validator calls `PlayerAnimation.Awake()` and then `Animator.Rebind()`. Rebind resets the controller's `GraphEnabled` parameter to its serialized default `false`, leaving the base Idle state at 0.3. Normal `PlayerAnimation.ResetForRun()` re-enables the graph; the probe then enters `StandingFire_AR` immediately with no transition.
2. The validator expects `AnimatorStateInfo.normalizedTime == 0.1`. The unchanged StandingFire states use `ShotOffset` as a **cycle offset** (`m_CycleOffsetParameterActive: 1`, `m_TimeParameterActive: 0`). State time is 0 immediately after transition while the clip offset parameter is 0.1. These are different values. The original validator also iterates the legacy manifest Arisa prefab even though current catalog `default`/Arisa is retired with no playable prefab.

`PlayerAnimation.cs`, the shared controller, Arisa profile/override controller/prefab have no diff from the synced base. No production fix or validator rewrite was made in this task.

A focused replacement exercises the current playable contract: `recoil-current-fire.cs` / `.txt` passed **747/747 checks**, covering **9 available characters, 41 compatible character/weapon combinations, all six weapons**. It runs the real first-shot ammunition coroutine for hip fire and aim, checks accepted shots occur before the first yield, validates the existing 0.8 character × 0.45 aim recoil scaling in both camera and gun, verifies cancel adds no firing delay, and blocks reload/dead/empty/released shots without spending ammo or emitting recoil. Player roots, active scene and dirty state are preserved. An initial fixture run used the controller's default Falling state while expecting full grounded layer weight; that test-only setup was corrected to explicitly Grounded, matching the existing validator. Its output is retained in `recoil-current-fire-fixture-red.txt`.
