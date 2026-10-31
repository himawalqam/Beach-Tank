# Independent integration review — 2026-10-31

Independent source review of the integrated combat replacement. No Unity calls. Findings were sent to the parent implementer; subsequent explicitly assigned edits changed campaign memories and the Resolution method only.

Status: **P2 corrected in source** by the reviewer; **P1 accepted for a parent-owned arrival-arming fix, pending source recheck**. Runtime QA items remain unverified by this reviewer.

## P1 — Arm combat scenario clocks only after the player can enter the fight

`BeachCombatScenario.Tick` increments `elapsed` immediately after Begin (`BeachCombatScenario.cs:194–198`), and its `CanRun` predicate checks activity / player life rather than player arrival (`:244`). The 4 second `ArrivalGrace` is only time since Begin. `ProjectObjective` in the mission projects to the authored region and verifies a complete route, but does not bound travel distance from the player's current position.

BatterySiege creates a 120 HP protected relay and two cycles offset 6 seconds apart. With no interrupts, the two guns fire at **9, 15, 21 and 27 seconds**, and the fourth 30 HP hit fails the wave. That budget starts before the player reaches the new region. Actual region changes include chapter 18 wave 2's battery in region 1 after wave 1 demolition in region 2, and chapter 21 wave 2's battery in region 2 after wave 1 convoy in region 1. Friendly escort endpoints before later waves can be farther still. Convoy similarly consumes its 50 second driving opportunity while the player travels to its start.

Suggested fix: an unarmed arrival phase with a visible “前往战斗区域” prompt and no scenario damage, scenario time, convoy movement, or ordinary enemy arrivals. Arm automatically when the player reaches an explicit reachable entry / legal combat position within about 12 meters, then run the existing 4 second preparation grace. Use the entry point rather than arbitrary proximity to any battery body, and keep success entirely combat-driven. Verify in each actual scene with normal player movement and the default weapon.

## P2 — Remove old mechanics from still-visible campaign memory and chapter results

`BeachStoryCatalog` now derives briefing and most stage lines from the new map. However `BeachCampaignCatalog.Briefing` always appends `definition.Memory` (`BeachCampaignCatalog.cs:120`), and `Memory` still returns the old array (`:76`). Examples: chapter 7 says to link devices and run a relay; chapter 12 says to find keys and open the chamber; chapter 18 says to carry chips; chapter 19 promises support selection; chapter 22 says to repair a route and cross a bridge. These are now nonexistent player actions.

`BeachStoryCatalog.Resolution` also still returns the old result verbatim (`BeachStoryCatalog.cs:291`), so chapter 11 tells the player to find keys next and chapter 21 tells them to repair the bridge next. This undermines the requested replacement even though the immediate HUD is correct.

Suggested fix: update changed chapter memories and result handoffs, preserving actual story milestones (chapter 12 intelligence, 18 gate opening, 22 return route, 23 map, 24 evacuation, 25 shutdown). Update act 4's old support/route choice theme. Run StoryValidation and layout validation after text replacement.

Applied: memories 6–24 now describe actual guard / escort / interception / battery actions, including Warden / Bomber / Hunter priority cues in their introduction chapters. Act 4 is now “遗迹破围” with a matching combat theme. Resolution handoffs for chapters 10, 11, 14, 15, 19, 20 and 21 no longer direct the player to removed capture, key, delivery, support-choice, beam or bridge-repair actions. Static inspection confirmed 25 memory entries and the changed entries fit 13–18 characters; Unity StoryValidation and layout checks are left to the parent.

## Runtime QA concerns, not yet source-proven failures

- Ammo: convoy body is 400 HP; both 40 HP engines each inflict 70 body damage. Batteries are 2×200 HP, interrupted 30 HP weakpoints cause 35 core damage. Regular enemy arrivals continue alongside these. Existing free ammo placement is random and usually at most one 24-round box. Verify a default, low-upgrade loadout can complete chapters 14–24 without rewarded supply or an ammo softlock. Existing total starting rifle ammunition is 180 rounds, shared across chapter waves.
- Placement: target points are complete dry NavMesh paths, but target bodies are ordinary BoxColliders. Convoy pathfinding precedes spawning extra interactive props, so a NavMesh-complete centerline does not itself prove clearance for the 3.6 m vehicle body or later props. Inspect real scenes for vehicle clipping, weakpoint sightlines and player passage.
- Late escort protection: new chapter 19/21/22 escorts use the generic 300 HP boat settings while late specialists can attack a protected facility. Existing same-asset route fallback and explicit ship model are correct, but hull survival needs actual runtime checking.
- Checkpoint policy intentionally restarts world simulation. New scenarios have no serialized world state, consistent with that policy. Confirm a resource-version-zero legacy fixture cannot disable a new scenario's target using stale objective masks.

## Reviewed paths without a blocking source defect

The scenario field survives the Region-copy constructor; Begin / Tick route new scenarios before generic Defend logic; Cleanup disposes the scenario; pause calls `SetActive`; `ProtectedFacility`, Prompt, Wait and help are scenario-aware; friendly combat targets reject player hits; damage gates stop scenario damage on pause / completion; new escort keys fall back within their bound scene asset and choose an actual ship model; new enemy unlocks and late compositions are budgeted through the director. Boss wave 3 contexts including chapter 23 are retained.
