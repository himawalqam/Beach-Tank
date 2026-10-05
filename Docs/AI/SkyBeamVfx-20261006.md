# Monster sky beam effects — 2026-10-06

Baseline: cleanup-branch / dd90af2. Only the user's new Free3DVFXSamplerVol2 import was untracked. Unity 2022.3.62f3c1 / URP 14, Android. No Play Mode was entered.

## Integration

- Artillery enemy: replace orange/red warning circle with an orange MagicCircle derivative, radius 2.5m, full boundary visible throughout the original 1.25s windup. Replace its source-to-target line and ground explosion with the imported LaserBeam derivative descending from 6m to the locked ground point. Original 18 damage / 4.5s cooldown retained.
- Tier 3 dragon Boss: each locked barrage point gets a 1.5m MagicCircle derivative; original 1.05s warning, .18s interval, 8 strikes, 12 damage and schedule retained. Release uses the same downward beam. Mechanic text now says leave the glyph area. Tier 1 slam, explosive enemy, charge, shield, healing and firearm effects remain distinct.
- The warning is owned by the attacking enemy/Boss, reused across attacks and destroyed with its owner. World position and radius remain fixed if the owner moves, rotates or scales. Cancel/death/disable/water refuge hide warnings; missing/dead player also cancels Boss telegraphs. Three ground meshes; no particles or vertical column during the warning.
- Strike duration .45s, no loops/replay delay, 10 short-lived sparks, no lights/collision/shadows. Existing BeachVfx pool now recognizes MeshFxPlayer lifetime and world-up authoring, resets on replay and clears particles on disable. Six strike slots, total burst pool cap 43 (previously 40). Saturation recycles a strike rather than dropping the newest damage feedback. One of each four combat impact prefabs totals 80 maximum particles (previously 95). Bounds, not measured device performance.
- Resources derivatives reference the imported meshes/textures/script; original prefabs, materials, demo and shaders were preserved. Standalone source import remains outside Resources. BeachSkyVfxSetup.Install is repeatable; BeachSemanticVfxSetup.Install delegates to it so regeneration keeps the new effect.
- Orange ground material uses alpha blending for contrast against pale sand. Beam core uses alpha blending; glow/hit retain additive blending. No post-processing or pipeline/package changes.

## Validation

- Unity Editor script compilation: no errors; pre-existing CS0414 warnings in PlayerCombat and SDK-conditional BeachRewardedAds.
- BeachSkyVfxValidation.Run: 78 checks, including shader errors/support, locked position/radius, continuously visible boundary, warning reuse/cancel, downward beam endpoints, six-object pool saturation/replay, lifetime, particle limits and expiry. Temporary objects are cleaned up.
- BeachSemanticVfxSetup.Validate: four combat effects / 80 particles / pool cap 43.
- BeachThreatValidation.Run: 51 checks; BeachMechanicChapterValidation.Run: 20 checks. The threat validator's old output mentions PlayMode; no PlayMode was run.
- Static rendering manually inspected on pale ground: Builds/Previews/sky-vfx-20261006.png. Left is warning, right is strike, separate samples. Both show their actual imported geometry/shaders. This is an Edit Mode preview, not live combat footage.
- Active scene remains BeachMainMenu, clean. Damage timing and actual phone readability/performance need user testing.

## Phone test

Use the developer chapter selector to reach artillery encounters and the dragon Boss. Check that the glyph locks before the attack, dodging outside its outer edge avoids damage, the beam ends at that same point, and pause/death/water refuge/return to camp leave no old warning or looping beam. Check consecutive barrage effects and readability on both streets and sand. Existing 0.3.1 gameplay fixes remain included.

Android build and integrity results are recorded below after packaging.
