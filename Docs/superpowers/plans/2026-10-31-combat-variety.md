# Combat Variety Implementation Plan

**Goal:** Replace mid/late collision errands with distinct sustained combat objectives and late specialist enemies.
**Authorization:** User explicitly requests implementation and permits new enemy/chapter frameworks; ongoing autonomous implementation preference retained.
**Architecture:** BeachCombatScenario is a new objective runtime owned by BeachChapterMission's existing phase lifecycle. BeachElite specialists own their distinct combat states while base AI retains targeting/navigation/death. Catalog selects objective kind; existing run/reward authority remains.
**Tech stack:** Unity2022.3.62f3c1, existing NavMesh/uGUI/TMP/Health/ballistics/asset library, no packages.

## Acceptance
- First5 chapters remain introductory;6..24 replace repeated pickup/relay/run-through errands with combat decisions.
- New3objective types: dual-relay siege defense, moving enemy convoy interdiction, artillery weakpoint/opening battle. Increase meaningful escort/relaydefense chapters.
- New3late specialist kinds appended after existing8enumvalues: protective conduit weakpoint, interruptible siege bombardment, telegraphed burrow hunter; distinct visible tells/counters.
- Real HP/death, transport escape, objective failure, phase victory, pause/rest/revive cancellation, target damage and resource limits are connected.
- Players cannot clear these objectives by collision, holding interact or just visiting markers. No progress while paused/dead; no leaked callbacks/warnings afterstageend.
- Preserve existing profile/save/reward/score thresholds and25chapter/3stage progression. Update objective-specific scoretargets and concise briefing/prompt text.
- Existing scenes/prefabs unchanged when runtimeassemblysufficient; navigation validation uses actualcoast/town data.
- No automatic PlayMode per existingproject constraint; disclose EditMode/state/nav/runtime sampling vs full-play balance.

## Ownership
- Parent: StageCatalog/ChapterMission/Prompt/Wait/Rating/Story andintegration.
- combat_runtime: new scenario enum/state/runtime/support only.
- late_elites: EnemyAI/Director/Archetype/ThreatPlan +neweliteframework.
- campaign_audit: readonly composition/route compatibility audit.

## Tasks
- [x] Inspect phase/catalog/enemyspawn and playerfeedback;confirmEditorcorrect/clean/nonPlay.
- [x] Record old mission distribution and failing desiredmechanics/counters beforecode.
- [x] Author replacementmapandnewobjectives withclearcounterplay/health/failure.
- [x] Implement neweliteframeworkandlateencountercomposition withboundedpressure.
- [x] Integrate phasecontrol/HUD/ratings/story/navigationandactualdamagefeedback.
- [x] Compile, isolate state/health/input/pause/cleanup tests;inspect actualsceneNavMesh/assetbinding.
- [x] Regression reward/health/ordinaryenemy/phaseflow; independentreview and reportunverifiedfull-play/devicebalance.

最终证据Docs/Testing/CombatVariety-20261031/README.md；NativeAgent的成功Warp/全战役平衡未验证，不能视为完整实玩通过。
