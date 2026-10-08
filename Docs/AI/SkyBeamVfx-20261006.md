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

Use the developer chapter selector: artillery appears from chapter 11; the dragon Boss is in chapters 24 and 25, final stage. Check that the glyph locks before the attack, dodging outside its outer edge avoids damage, the beam ends at that same point, pausing/resuming creates no duplicate effects, and death/water refuge/return to camp leave no old warning or looping beam. Check consecutive barrage effects and readability on both streets and sand. Existing 0.3.1 gameplay fixes remain included.

## Android handoff

- Builds/Android/海岸行动-光束技能开发者版-0.3.2-20261006.apk, version 0.3.2 / code 6, com.beach.operations, Android 22–34, IL2CPP ARM64 + ARMv7, Development Build. 407,673,367 bytes (~407.7 MB / 388.8 MiB).
- Unity BuildReport: Succeeded, 0 errors / 4 existing warnings (BeachRound main object versus BeachSans filename; SDK XML metadata version; unused PlayerCombat.aimDamageBonus; DirichletAd auto-added Gradle repositories). No unresolved script/shader compilation error.
- Completed 2026-10-06 00:48:44 Shanghai; managed build job took ~682s, BuildReport pipeline ~672s. New runtime script required native rebuild.
- ZIP/CRC integrity and both libil2cpp.so ABIs verified; aapt confirms version, package and SDK; apksigner verifies v1/v2 signatures with the same signer as 0.3.1. Certificate SHA256: 788e71d5e43cd07d2e86efda1f23ba38546d9b46157f9ca20ea257136dda704b.
- APK SHA256: D26BDACB3B12890CC3D43DB034497D090FE50F15D936F62A5E166B9DF9F05DBC.
- Code/resources committed locally as b03986a. No remote push, installation, PlayMode or phone gameplay test. Scene remains clean BeachMainMenu.
- TMP's existing clear-dynamic-data-on-build hook regenerated the local BeachSans atlas cache; that generated font-only change is excluded from this feature commit. Source font, styling and configuration were not edited.
