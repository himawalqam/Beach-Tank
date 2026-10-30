# Chapter Star Rewards Implementation Plan

**Goal:** Replace repeatable kill/stage currency with chapter star rewards and improvement-only payouts, without changing encounter content or difficulty settings.

**Architecture:** Extend BeachProgress and BeachSaveRepository with per-chapter best stars and paid reward totals. BeachRewardService commits the reward ledger and wallet together; BeachRunController supplies the chapter result; existing result UI displays stars and the actual payout.

**Tech Stack:** Unity 2022.3.62f3c1, C#, existing JSON checksums and backup storage, MCP Edit Mode validation.

**Spec:** User request in this chat, 2026-10-30. Business rules below remain pending user input.

## Current flow

- BeachEnemyReward calls BeachAdventure.RecordDefeat; BeachAdventureModel originally returned 2 coins per ordinary enemy, 15 per boss, plus character bonuses. These flowed into BeachRunModel.EarnedCoins.
- BeachRunModel.ClearWave originally accumulated 8/12/20 fixed stage coins. The controller also uses its return value as a stage-completion signal; removing the monetary reward must preserve stage transitions.
- BeachRewardService.SettleVictory saves the accumulated coins and first-clear crystal support before completion records are committed.
- BeachRunController.SettleChapterVictory separately awards a crystal at each five-chapter milestone and saves mission completion and profile unlocks.
- BeachSaveRepository v10 stores the permanent wallet, equipment and chapter completion mask, with checksums and a backup. It has no star history or chapter reward ledger.
- Extra coin paths: a result video grants +50%; contracts convert already-owned equipment into 100 coins. Camp videos grant crystals and are separate from chapter completion.
- Result text exists in BeachRunUI and BeachCampaignPresentation. Both old chapter crystal messages need to disappear.

## Pending business rules

The following are proposals, not confirmed choices:

1. Rating: clear = 1 star; no revives during the chapter = 2; no revives and final health >=80% = 3. Alternatively, the user supplies rating criteria.
2. BaseGold: retain the old fixed total of 40 per chapter, yielding 40/60/92 for 1/2/3 stars. Alternatively, use the user's amounts.
3. Additional coins: disable result video and contract duplicate-equipment conversion to honor chapter-only coins, while preserving camp crystal videos. Alternatively, retain exceptions the user specifies.
4. Legacy migration proposal: preserve balances, unlocks and settings; treat known cleared chapters as 1-star rewards already paid, with no retroactive currency. Old saves contain no evidence of 2/3-star performance. Never claw back old coins or crystals.

## Constraints and review focus

- No Play Mode, new packages, scene/prefab YAML edits, difficulty changes or encounter content changes.
- Keep existing rewards for experience, reserve ammo and combat effects.
- A failed save must consume neither a star improvement nor its payout; retrying must pay at most once.
- Lower/equal stars never reduce records or grant coins; completed 3-star chapters never pay again.
- Completing two stages, losing, quitting, shop trials and tactical prototypes cannot award chapter coins.
- A restart must preserve highest stars and paid totals. New fields must participate in the checksum and strict decode validation.
- Keep old save versions and backup recovery readable; retain all existing player balances.
- Final result text must distinguish actual awarded coins from a failed/pending save and a replay with zero payout.

## Tasks

- [x] Locate all currency, chapter-completion, UI and save entry points.
- [x] Run existing isolated baseline checks: economy/migration 81, chapter support 55, controller settlement 16 (152 total).
- [x] Observe four expected failures for kill coins, pending kill coins, chapter crystals and milestone crystals before removing these grants.
- [x] Disable ordinary/boss/character kill coins and both chapter crystal grants. Keep compatibility entry points inert; retain experience and ammo behavior.
- [x] Compile and verify four focused Edit Mode scenarios, including all 25 chapter crystal entry points and preservation of existing crystals. Console errors: 0.
- [ ] Resolve rating, BaseGold and extra-coin questions with the user.
- [ ] Add acceptance regressions for first clear, improvement payouts, equal/lower-star replays, 3-star replays, per-chapter isolation, reload and failed-save retry.
- [ ] Add versioned per-chapter star/reward persistence and legacy migration; verify independent old-format fixtures and corrupt/backup handling.
- [ ] Move all remaining chapter payout authority into the star settlement transaction; remove stage coin accumulation without altering completion transitions.
- [ ] Integrate rating and actual payouts into both result presentations; remove obsolete crystal reward text and any disabled extra-coin offers.
- [ ] Update obsolete reward assertions in existing validators, run relevant Edit Mode regressions, inspect Console and review final diff.

## Validation notes

Unity MCP successfully ran baseline and focused checks. A CLI eval request timed out waiting for its main-thread dispatcher; MCP provided the working validation fallback. No Play Mode or build was run. The complete updated regression suite is pending the remaining implementation; the old suite still contains assertions for the removed grants and must be updated.
