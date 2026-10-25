# VFX source audit · preparation

Static inspection at baseline `4f8cdbd1`; no live Editor validation performed by the preparation agent. This is a call-site and invariant checklist for the owning agent, not a claim that final effects were executed.

## Existing route coverage

| Trigger | Production route | Existing cue/resource |
| --- | --- | --- |
| Player firing, including misses, close obstruction and all pellets | `PlayerCombat.FireHitscan` / `FirePattern` → `ShotFeedback.ShowShot`; `emitMuzzle` true for pellet zero | `BeachAnime/Muzzle` |
| Player target or world surface hit | `ShotFeedback` delays `PresentImpact` to visual tracer arrival, preserving world point and normal | `BeachAnime/Impact` |
| Player water surface | `FirePattern` passes `waterSurface`; `PresentImpact` suppresses fallback ring for water | `BeachCombat/WaterImpact` |
| Enemy firing | `EnemyAI` uses muzzle cue at fire point; shot feedback / pooled bolt handles travel | `BeachAnime/Muzzle` |
| Enemy projectile collision | `BeachEnemyBolt.Tick` applies `HitscanWeapon.ApplyDamage`, then effect at collision point; water crossing has its own surface cue | `BeachAnime/Impact`, `BeachCombat/WaterImpact` |
| Enemy fireball collision | `BeachEnemyBolt.Tick` uses scaled boss rain cue | `BeachBoss/BossRain` |
| Chain/powder/barrel/fish explosion | `BeachBuildCombat.Explode`, `BeachCharacterSkillRuntime`, `BeachEnemyArchetype`, `BeachBossArmor`, `BeachPropBurst` | `BeachCombat/PowderBlast`, `FishBlast`, `ArtilleryBurst` |
| Mission objective hit/destruction | `BeachChapterMission`, `BeachOperationTarget` | `BeachAnime/Impact`, `Blast` |
| Ground slam | `BeachBossController` | `BeachCombat/GroundSlam` |
| Artillery/air strike | `BeachChapterMission`, `BeachChapterOperation`, `BeachMissionTaskVariants`, `BeachEnemyArchetype` | `BeachCombat/ArtilleryBurst`; `SkyWarning` is separate warning resource |
| Drench/hazard water | `BeachEnemyStatus`, `BeachMissionTaskVariants` | `BeachAnime/Water` |
| Pickups/objective completion/supplies | Ammo pickup, boss supplies, campaign tactics, interactive props, chapter operations/missions, tactical medicine | `BeachAnime/Collect` |
| Dragon skill casts | `BeachBossFeedback.SkillEffect` / `PlayBoss`: claw/tail, slam, roar, gust, charge, guard, breath, rain | All eight `BeachBoss/Boss*` cue prefabs |

All 18 enum cues have matching files in the expected `Resources/BeachAnime` (first five), `BeachCombat` (next five), or `BeachBoss` (last eight) folders. Separate `SkyWarning` and `Fireball` resources also exist. Static file presence does not establish shader support or runtime shape.

## Invariants to retain and verify

- Presentation must not edit weapon definitions, shot cadence, pellet count/spread, shot range, reload times, ammo spending, target selection, damage multipliers, enemy attack schedules, boss hit windows, chapter unlocks, catalog prices or save envelopes.
- `BeachVfx` owns rendering only. Existing code has no Health damage, physics query, force, or gameplay event authority. Preserve this boundary when adding mesh/particle presentation.
- Current shared object cap is **73**. Per-cue capacities sum to 73: Impact/WaterImpact 12 each; Muzzle/ArtilleryBurst 6 each; Blast/PowderBlast 4 each; GroundSlam 2; Water/Collect/FishBlast 3 each; BossClaw/Slam/Roar/Breath 2 each; BossGust/Rain 4 each; BossCharge/Guard 1 each. Saturation reuses oldest Impact/Muzzle/ArtilleryBurst/WaterImpact rather than allocating beyond the cap.
- `ShowShot` keeps world hit point and surface normal, with 0.04 world-unit normal offset, visual travel duration 0.04–0.22 seconds, and a short tracer tail; ensure effect restyling does not turn the actual hitscan into delayed damage.
- Muzzle is emitted once for a multi-pellet shot. Per-pellet impact is expected; retain water/ordinary surface distinction and no impact for a miss.
- Charge may still use the procedural muzzle/tracer separately from normal shot VFX. Include cancel/disable coverage if this renderer path changes.
- Pool duration must include all authored `MeshFxPlayer` and particle layers. Expiration, replay clearing, owner cancellation, and scene cleanup need live coverage.

## Suggested evidence

Capture player muzzle, target/world impact, water hit, enemy bolt impact, one ordinary blast, artillery warning/strike, and representative boss casts at deterministic simulation ages. Inspect at least one real combat camera frame as well as isolated effect closeups. Record shader compilation, finite duration, actual bounds/ground alignment, and saturated reuse at the retained pool cap. Run existing hitscan/weapon tests and compare the final diff against these authority files.
