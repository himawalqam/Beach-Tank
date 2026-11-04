# Boss tactics implementation evidence

2026-11-03. Task 5 of `docs/superpowers/plans/2026-11-03-weapon-boss-ai.md`.

## Verified in this worker

- Read-only Unity baseline: `BeachBossTactics` absent; runtime still called fixed `DragonSkillAt` sequence.
- `baseline.txt`: self-contained C# reflection validator ran before production rules existed and reported all 17 initial fixtures missing. The standalone harness supplies only an empty controller class to locate the compiled rules assembly; it does not simulate Unity runtime.
- `rules.txt`: real `BeachBossTactics.cs` compiled together with the same validator using PowerShell `Add-Type`; all 21 deterministic decision/route fixtures pass. No Unity stubs substitute for rule behavior.
- `git diff --check` completed without whitespace errors for modified tracked Boss files.

## Runtime integration

- `BeachBossLocomotion.cs` owns idle dragon movement through existing `EnemyAI.ArchetypeMove` (complete path, habitat, boundary checks) and `BossActionStop`; additional candidate sample height bound is 2.5m.
- A 0.2s observation loop keeps at most 2.4s of last visible location. No player input or future position is read. Locomotion exposes `MovementIntent`, `TacticalDestination`, `TacticalRouteFailures`, `LastTacticalAttack`.
- Nightmare approaches into melee, seeks strafe/reposition angles, charges only with validated corridor and player escape lane, and retains locked tell and fixed recovery. Chapter4 armor health thresholds, 4s stun, damage factors and cooldowns remain.
- SoulEater prefers defense while linked, orbits nearby healing sources, and uses fireballs/tail attacks after protection loss; link loss adds a 3s stationary exposure. A single guard request retains the existing limit of3. `CanReceiveGuardHealing` exposes a total12% max-health healing allowance for SoulEater; the healer candidate selection now filters with it (single authorized change in BeachEnemyArchetype.cs).
- TerrorBringer holds medium range, alternates breath/wind gap or finite landing attacks, and uses larger lateral transitions.
- Usurper starts with pursuit/charge, changes to ranged command at two-thirds health and pressure at one-third, and requests at most one group of2 guards.
- Moving routes monitor actual progress, arrival and5s timeout. Failed destinations are avoided for4s, side steps try alternate full paths, and repeated failures back off1.2s. Damage reactions are delayed0.65s with5s cooldown.
- Existing committed damage shapes, warning durations, rear openings and HornRush recovery remain. New tactical owner participates in the existing `OwnsCombat` gate. Legacy non-dragon warnings also suppress ordinary fire/movement and lock facing. Pause, cancellation, disable and death cancel warnings and release special pressure ownership.

## Final Unity verification

The worker did not import assets, change scenes or enter PlayMode. Unified Unity compilation succeeded; final Console errors were zero. Run() passed21 cases and RunRuntime() passed116 actual-map/runtime checks; see runtime.txt and editor-final.txt. BeachMainMenu was restored as the sole loaded scene, dirtyFalse, PlayModeFalse. The additional authorized healer filter is in BeachEnemyArchetype.cs. BeachBossTacticsValidation.RunRuntime() ran successfully in the root-granted Editor mutation window: it uses disposable copies of both actual baked map NavMeshes and actual dragon prefabs, restores scene/random state and saves no scenes. It checks map path topology and manually ticks runtime intent/commit/recovery/lifecycle decisions, with native agents disabled. It does not simulate native frame locomotion. The pure rule suite is not proof of full simulated battle, real-time locomotion animation quality, frame rate, device performance or final balance. Those require integrated Editor checks and authorized playtesting.


