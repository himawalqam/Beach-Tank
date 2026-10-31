# Combat scenario runtime

New runtime files: `BeachCombatScenario`, `BeachCombatTarget`, `BeachBatteryCycle`.

- Dual relay: two independent 320 HP native `Health` targets. The chapter chooses a 45–85 second budget (default 75). Both must survive; either death fails immediately. A four-second arrival grace prevents opening damage. Two optional 70 HP repairs share a ten-second cooldown. EnemyDirector owns arrivals and assigns real enemy attacks to both facilities; the scenario never subtracts health for enemy proximity.
- Convoy: a 400 HP mobile artillery wagon carries a real cargo model. Its route is the longest complete NavMesh path among the supplied five stage points, including corners around obstacles, at least 16 m and at most 125 m. It takes 50 seconds of normal movement to reach the exit after the arrival grace. Two 40 HP engine targets each remove 70 hull HP and 25% movement speed. The player must shoot the actual hull to finish; reaching the exit or the 68-second deadline fails.
- Siege: two 200 HP batteries alternate five-second orange charging telegraphs. A 30 HP weakpoint is hittable above the chassis during windup. Killing it cancels that volley, removes 35 core HP and exposes the core for six seconds. An ignored windup fires a 30 HP volley at the 120 HP friendly relay and also opens the cooling core. Closed cores reject damage. Four ignored volleys destroy the relay. Both guns must be destroyed before that or the 100-second ceiling.

All state clocks consume the chapter's supplied delta. Pausing, disabling the hierarchy, player death, completion and disposal block objective damage and progression. Stage disposal disables and destroys all owned targets; it never touches scene assets or other enemies. Friendly target classification is exposed for the existing weapon/skill friendly-fire filters. Target bars, short state labels, colored models, artillery aim lines and the convoy's route communicate the live combat rules.

## Verification

`scenario-cycle-tests.ps1`: 26 deterministic artillery timing checks passed under PowerShell. This checks arrival grace, full windup, interrupt/no-shot behavior, six-second core exposure, reloading, alternating guns, destruction, invalid delta and timestep partitioning.

All three runtime files and `scenario-validation.cs` compiled successfully with the installed Unity 2022.3 Roslyn compiler against the actual Unity/Assembly-CSharp references. This is compilation evidence only, not a Play Mode run.

`scenario-validation.cs` is an external Editor-host validation source, intentionally outside Assets. Its `Run(Vector3[] points)` consumes five real stage NavMesh positions and checks real `Health` damage, pause/death gating, optional repair, immediate relay failure, physical hits through the existing hitscan damage path, actual route movement/escape, engine effects, artillery armor/interrupt/opening, four-volley failure and cleanup. Parent integration owns executing it in the loaded scene and reporting its result. It does not open/save scenes, enter Play Mode or write assets.

Remaining integration validation: stage points in both production scenes; enemy LOS/fire reaching both relays; readability and cover at representative chapters; complete human combat playthrough and mobile performance. No claim of those checks is made by this runtime-only evidence.
