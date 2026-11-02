# KingdomBattle Expansion Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox syntax for tracking.

**Goal:** Expand KingdomBattle into its authored outer areas and make new mission and elite behavior understandable, with visible boarding walk animation.

**Architecture:** Extend BeachTownLayout scene configuration and existing mission/director consumers. Keep Health and existing clocks authoritative; add presentation at their existing boundaries. Author scenes, navigation, prefabs and animations through the connected Editor.

**Tech Stack:** Unity 2022.3.62f3c1, C#, URP14, AI Navigation1.1.7, existing CLI/Pipeline, EditMode validation.

**Spec:** Docs/superpowers/specs/2026-11-02-kingdom-expansion-design.md (approved 2026-11-02).

## Global Constraints

- Preserve user's KingdomBattle hidden-state edits and existing serialized references.
- No PlayMode: user explicitly selected EditMode-only validation.
- No purchases, package installs, commits or pushes.
- Keep save format, economy, elite unlocks/budgets and existing boss mechanics.
- Work against the existing open Editor/project; back up affected scene/navigation/route assets before modification.
- Allman C#, one independent statement per line; local diffs.

## Review Focus

- Restored chapter checkpoint must not be moved to the new fresh-entry position.
- Mission and EnemyDirector must resolve the same chapter/wave region, including boss/escort entry gates.
- Newly reachable water must preserve dry-land rejection and correct water-refuge detection.
- Delayed animation updates and freeze/resume must not replace walking with a static pose or leave detached actors.
- Pooled specialist models must reset animation, weakpoint, support beams and warnings on reuse/death.

### Task 1: Chapter layout and navigable world

**Files:** BeachTownLayout.cs, EnemyDirector.cs, BeachRunController.cs and relevant run setup partial; new Editor/BeachKingdomLayoutTools.cs; KingdomBattle.unity; KingdomTown navigation and route assets; Docs/Testing/KingdomExpansion-20261102/ layout checks.

**Interfaces:** Add serializable BeachTownLayout.ChapterRoute (chapter, entry, regions), TryGetChapterEntry(int chapter, out Vector3 point), ConfigureChapterRoutes(ChapterRoute[] value); RegionFor(int chapter,int wave) honors authored routes then existing fallback. Director resolves via RegionFor. Region gains optional boss gates only if required by actual spawn ownership. Existing scenes without new routes preserve old behavior.

- [ ] Add/run failing actual-scene checks: bounds contain northern camp (0,13,80), southern village (-80,13,-210), riverbay (90,13,-210); layout has at least seven valid regions; chapter14 differs from chapter17.
- [ ] Back up user scene and bound nav/escort assets, capture all original object activeSelf states and transforms.
- [ ] Implement route configuration and unified consumers; fresh-entry applies only on new chapter starts, not restored state or phase advances.
- [ ] Author outer boundary initial X=-150…210 Z=-305…150, synchronized nav/water volumes, region points/gates, required collision fixes and fresh entries using Editor API with Undo.
- [ ] Bake navigation, test all 39 stage points and candidate gates for dry ground, body clearance and complete paths. Adjust actual anchors from terrain geometry.
- [ ] Author southern escort routes only in open water with boat width, wet surface and dry shore path checks; retain legacy port routes.

### Task 2: New-mission teaching and combat feedback

**Files:** BeachCombatScenario.cs, BeachCombatTarget.cs, BeachBatteryCycle.cs if first-introduction configuration needs it; BeachCombatMission.cs, BeachMissionGuidance.cs, BeachRunUI.cs or a focused HUD companion; mission validation scripts.

**Interfaces:** Expose read-only scenario teaching/status from authoritative state; constructor accepts optional first-lesson configuration selected by chapter14/wave3. Existing callers retain default behavior. Reuse BeachMissionPrompt/ObjectiveHelp and existing TMP font/material references.

- [ ] Add failing scenario checks for readable allied/enemy identities, inactive armor feedback and first-lesson timing versus default cycle.
- [ ] Add battlefield two-line instructions, individual A/B facility health, real window/weakpoint feedback and explicit failure conditions; support convoy-engine feedback and repair availability.
- [ ] Introduce first-lesson preparation/shot staggering without removing either gun or making armored core damageable; record chosen parameters.
- [ ] Validate pause, retry, disposed/complete states, target switching and all new mission help text against actual state; render HUD at narrow/wide sizes.

### Task 3: Boarding animation root cause and fix

**Files:** BeachEscortCrew.cs; optional focused BeachCrewAnimation.cs if a playable lifecycle owner is needed; existing Sailor prefab/Walk/Idle only when proven necessary; boarding validation.

**Interfaces:** Keep Initialize/BeginDock/ShowProgress/Pause/FinishDock/ResetDock/TickAboard APIs. Preserve phase ownership and scaled mission clock; no new autonomous movement authority.

- [ ] Reproduce continuous actor movement with a real BeachEscortCrew fixture; compare leg transforms AND baked skinned vertices at successive timestamps, plus renderer updates/culling and stop/resume.
- [ ] Fix the confirmed playback failure; synchronize stride to path displacement, preserve crate upper-body pose and three-person offset.
- [ ] Verify pause freeze, resume, dock reset, parent-to-vessel and cleanup; render successive poses. No PlayMode claim.

### Task 4: Dedicated specialist assets and telegraphs

**Files:** new selected Quaternius mechanical/monster source assets and license records; three specialist prefabs/controllers; EnemyDirector.cs prefab mapping, BeachEliteController.cs and specialist partials for visible capability feedback; both scene prefab references if needed.

**Interfaces:** Fill enum-indexed tacticalEnemyPrefabs entries for ConduitWarden/SiegeBomber/BurrowHunter, preserving original eight entries and other specialist config APIs. Dedicated models use existing EnemyAI locomotion/attack/death parameter contract.

- [ ] Test current prefab mappings resolve distinct assets rather than old Healer/Artillery/Leaper bodies; verify required state/clip coverage.
- [ ] Retrieve publisher downloads, inspect archive/license, import only selected two mechanicals and low-profile monster with required animations/materials.
- [ ] Create URP materials, fitted colliders, animation mappings and dedicated prefabs through Editor APIs; bind both Directors automatically.
- [ ] Replace temporary silhouette cubes for dedicated assets; show actual support links and destructible node, artillery windup/ground danger, continuous burrow warning and reappearance.
- [ ] Check pooled reuse, cancel/death/disable, reward/HP/unlock budget invariants; render three enemies/ability states for comparison.

### Task 5: Integration and handoff

**Files:** focused validation scripts/reports and updated project context.

- [ ] Compile and check Console. Run scoped existing scenario, threat, story, collision and mission regressions with isolated save state.
- [ ] Recheck all original object hidden states/transforms, serialized references and missing scripts; review every changed asset and source diff.
- [ ] Obtain fresh whole-change review, fix important findings with reproductions, rerun affected checks.
- [ ] Deliver area overview, mission and enemy/boarding screenshots, exact verification scope and remaining runtime-only limits. Keep changes uncommitted.
