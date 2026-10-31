2026-10-31 additional Editor evidence

Executed in Unity2022.3.62f3c1 through the existing MCP in-memory C# host. Both production battle scenes were opened one at a time additively and closed without saving. Every actor, Health target, camera and light was temporary. Play Mode was never entered. The original BeachMainMenu scene was restored. Console after execution contained only the two baseline CS0414 warnings for PlayerCombat.aimDamageBonus and BeachRewardedAds.nativeLoadTimeout.

The native-agent attempt is preserved in `enemy-nav-native-limit.txt`. Coast had3469NavMesh vertices,207sampled candidates and160legal dry sources; town had15308vertices,205sampled candidates and178legal dry sources. An enabled NavMeshAgent remained `isOnNavMesh=false`; every attempted `Warp` returned false in Edit Mode. Consequently production `TryBurrowPoint` correctly returned at its native-agent guard. This is a fixture/environment limitation, not evidence of a broken runtime landing. Successful native relocation, eruption damage and ordinary live navigation remain unverified without an allowed runtime session. Existing BeachThreatValidation.Agility explicitly records the same native Warp/SetPath limitation.

The extended fixture then independently found clear dry endpoints and complete real NavMesh routes in each loaded map. It seeded an already-locked windup boundary through reflection and exercised production Tick logic against real models, colliders, warnings and native Health. This is deliberately labeled separately from native relocation success.

`enemy-nav-results.txt`:34checks passed, no action-state/geometry failures. They establish:

- Production1.3second windup stays visible and stationary before release.
- Production0.55second transit hides the actual mesh and colliders while keeping the destination warning visible.
- Moving the target preserves the locked destination.
- An unbound native agent cancels at release without illegal teleportation or false eruption damage.
- EnemyAI.InterruptAttack, encounter suspension and component disable clear warnings and restore the original renderer/collider enabled states during underground transit.
- Real coast and town geometry admit clear legal endpoints and complete routes. Example coast source(25,-12.13,-43), target(25,-12.13,-34), endpoint(23.7,-12.13,-34); town source(-40,13.49,-4), target(-40,13.37,5), endpoint(-41.3,13.27,5).

Four1920×1080camera renders use the actual cloned authored models and runtime specialist decorations: `enemy-silhouette-front.png`, `enemy-silhouette-rear.png`, `enemy-silhouette-high-oblique.png`, `enemy-silhouette-low-oblique.png`. The final renders were regenerated and visually inspected after a presentation correction: specialist equipment now owns a neutral URP/Lit material instead of stretching the character atlas across primitive parts, and Hunter dorsal fins are raised above its head. The fork/external orb, three raised barrels and forward digging wedge give distinct shapes. The owned equipment material is released with the instance. No production prefab or material asset was edited; the existing character models are reused.

Reproduce native and guarded-state checks by executing `run-enemy-nav.cs` in the MCP C# host; it compiles `enemy-nav-validation.cs` in memory. `run-enemy-visual.cs` reproduces the four temporary-scene camera renders. None of these files belong under Assets or require a new Editor script.
