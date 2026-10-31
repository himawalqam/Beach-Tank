# Independent combat integration review — 2026-10-31

Scope: source-only critical review of the final combat campaign map, `BeachCombatScenario` / native target health, chapter lifecycle and prompt integration, Director targeting and specialist fallback, and the three `BeachEliteController` behaviors. No Unity calls, scene/prefab edits, production edits, tests, or Git mutations were performed by this reviewer.

## Resolved P2 — Preserve habitat context when ordinary enemies target dual relays

**Resolved and source-rechecked.** The parent changed the dual-relay redirection to `ai.ConfigureTarget(facilityTarget.transform, refuge)` (`Assets/Scripts/Enemy/EnemyDirector.cs`, near line 983). The reviewer reread the resulting source and confirmed the original habitat context is retained. No unresolved material finding remains from this review.

Original defect: `EnemyDirector.SpawnSingleEnemy` redirected two of every three ordinary arrivals with a null refuge. `EnemyAI.ConfigureTarget` assigns `waterZone` and `arena` from that second argument, clearing both when it is null. Consequently these enemies stopped enforcing their existing dry-ground and arena restrictions: `EnemyHabitat.Allows` explicitly accepts all land-enemy points when the water zone is null, and `EnemyTactics.TryNavigationPath` / `TryChargeDestination` pass those cleared values into path validation.

The affected nine dual-relay stages run on the same coast/town navigation system as ordinary encounters. This creates a new route into water or outside the legal combat boundary for facility-directed enemies when a proposed path/formation point crosses those regions. Existing Guard, Escort and task-facility redirection passes the original `refuge`.

Applied correction: pass `refuge` alongside the relay transform. `EnemyAI.TargetConcealedByWater` already requires the target transform to equal the refuge/player transform, so preserving this context does not conceal a relay when the player swims.

Validation: assert a redirected ordinary enemy keeps the original water zone and arena; check a wet/out-of-arena destination remains rejected while its combat target is each real relay. Recheck that the player entering water leaves relay targeting active.

Final source follow-up also inspected the specialist equipment material ownership change: one neutral material is reused by each controller's primitive parts and released in `OnDestroy`. Raised hunter fins do not alter combat state. No new lifecycle defect was identified. The parent reports clean compilation and passing catalog/threat/agility/story/rating/settlement/economy/hitscan/ballistics regressions; those checks were not independently rerun by this reviewer.

## Other reviewed behavior

- The fixed entry / 12 m arrival gate now blocks scenario time, target damage and ordinary enemy arrivals until approach. Reaching it only arms the fight; it does not satisfy the objective.
- Dual relays use native Health and actual enemy target-directed projectiles. Either death fails. Repairs are bounded and never complete the objective.
- Convoy completion requires actual hull death. Engines reduce hull HP and speed, while actual route completion or timeout fails.
- Battery gates distinguish windup weakpoints and exposed cores. Interrupting opens a real damage window; ignored volleys damage the friendly relay. Both gun deaths are required.
- The chapter routes new scenarios before generic Defend logic and disposes them before other stage cleanup. Pause/rest/revive uses the same activation owner; callbacks are gated after failure, completion and disposal.
- Specialist kinds append enum values and use explicit compatible model fallback. Elite Tick ownership prevents ordinary archetype combat from also running. Stun/death/disable/suspension cancels pending tells and restores a hidden hunter body.
- Warden protection selects real same-squad living enemy roots, bounded at two; its node is independently hittable. Bomber damage uses the locked area and actual target Health. Hunter revalidates native-agent binding and legal ground before Warp and damage.
- The apparent IronGuard child-node null dereference was investigated and withdrawn: with current weapon/module restrictions and the node's 38 HP, the relevant ordinary IronGuard hit sequence kills the node before the unchecked AI dereference. It is not counted as a finding.
- Resource-version-one resumes restart world simulation by policy. The legacy nonserialized world fields do not establish a current persisted scenario bypass.
- Catalog copying preserves the new objective field; rating branches account for the new objective time/kill budgets without altering reward thresholds.

## Limits

This review does not establish live movement, convoy body clearance along every route, default-loadout ammo balance across full chapters, successful native Hunter relocation, mobile readability/performance, or a full human playthrough. Parent-run Edit Mode checks are separate evidence and were not rerun by this reviewer. No other material source defect was identified in this review's scope.
