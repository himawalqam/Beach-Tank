# Chapter rating and reward audit

Date: 2026-10-31. Baseline: `abfe9c3498dbe045ca243de13558ebb930c07244`.

## Decision

No confirmed rating or reward correctness defect was found within this focused audit. Keep the existing 60/85 star boundaries and 26/39/60 total chapter awards. The rules are intentionally forgiving and support successful objective play without requiring every enemy to die. Changing thresholds from source inspection alone would be tuning without player evidence.

The 25 chapter targets are in `rating-audit-targets.csv`. They were queried from the project's compiled catalogs in Edit Mode, before the root task's changes were compiled. `time_target_seconds` is the point at which the 30 time points begin to decline, not a mission failure deadline. The last column assumes every other component is perfect.

## Verified behavior

- Kill/health/time/revive contribute 25/25/30/20 points. Time retains all 30 points through T, then declines linearly to zero at 2T. Scores are floored before applying 60/85 boundaries (`Assets/Scripts/Gameplay/BeachChapterRating.cs:64`).
- With full kills and time points, no revive needs 40% final HP for three stars. One revive needs 80% HP; two revives cap the score at 80. With full HP/time and no revive, 40% of the kill target is sufficient before integer rounding. A perfect run otherwise can take 1.5T and still earn three stars. All 25 chapters passed six explicit boundary/cap checks, 150 checks total.
- Kill targets match authored initial operation squad lengths, or threat squad plus at most two water enemies. Boss waves count the boss rather than requiring its support enemies. Chapter 25 uses one required kill, consistent with its continuous final boss fight (`BeachChapterRating.cs:25`, `Enemy/EnemyDirector.cs:435`). Objective completion can cancel surviving/unspawned enemies; the rating does not require a full quota for three stars. Nothing inspected establishes an impossible three-star chapter.
- Time targets include three per-stage minimums (90 seconds, 150 for escorts), authored deadlines where larger, and 180 extra seconds for boss chapters. Mandatory holds are bounded in the stage table (ordinary defend at most 60 seconds, survive at most 65). Escort targets leave room beyond basic route travel and dock work, but actual combat and navigation pacing were not timed in Play Mode (`BeachChapterRating.cs:50`, `BeachStageCatalog.cs:99`, `BeachEscortMission.cs:225`).
- Controller action time excludes paused menus, supplies, builds, revive decisions, onboarding arrival blocks, ads/confirmation overlays, and field rest. Rest returns before ticking the clock and permits one medical or ammo choice per rest. The medical option gives 25% HP and is limited to the first two stages; it cannot be repeatedly collected in the same rest (`BeachRunController.cs:361`, `:410`, `:875`, `BeachFieldRest.cs:68`, `:85`).
- Health is final remaining HP, not damage avoided. Medical skill, finite water recovery, purchased/advertised healing, builds and field support can improve health points. This rewards resource management and makes healing characters more forgiving; it is a tuning choice, not a demonstrated exploit. Extra health and kills are capped at their respective maximum points.
- Both successful crystal and ad revives call `run.Revive()` once; unsuccessful/repeated UI requests do not add a count (`BeachRunController.cs:1046`, `:1083`; `BeachRunModel.cs:281`).
- A repeated or worse rating pays zero. Improvements pay only the difference to the stored total; first 1-star then 2-star then 3-star pays 26+13+21=60. An existing 1-star legacy receipt can earn only the remaining 34. Ad result bonus is separate and is based on this run's actual improvement payout. A zero payout has no bonus offer (`BeachProgressStore.cs:92`, `BeachRewardService.cs:64`).
- Rating is sealed once at victory. A failed wallet save does not mutate the live wallet or consume improvement eligibility. Controller completion/profile updates follow the successful reward write; temporary failure can retry without duplicate coins (`BeachRunModel.cs:103`, `BeachRewardService.cs:70`, `BeachRunController.cs:1815`).
- v11 validates 25 star/gold pairs against the exact reward schedule and checksum. Older clears migrate to paid one-star receipts using chapter unlocks, loadout clear bits and legacy milestone evidence, without adding new currency (`BeachSaveRepository.cs:298`, `BeachProgressStore.cs:105`).
- Current chapter resume is retired: `StartRun` always begins with `checkpoint = null`, `SaveCheckpoint` is a no-op and profile checkpoints are nonserialized. Existing checkpoint model tests are compatibility coverage, not evidence of a live resume feature. Consequently, a speculative checkpoint time-reset/kill-farming exploit does not apply to the active flow (`BeachRunController.cs:520`, `:1798`, `BeachProfileStore.cs:51`).

## Priorities and limits

1. **No code correction recommended from this audit.** Existing thresholds, rewards, mission deadlines and encounter tuning should stay unchanged.
2. **Tuning observation, not a defect:** a large kill quota can encourage waiting for enemies on objectives whose intended solution is fast movement or disabling reinforcement. In particular, Chapters 2/3 and the escort chapters have larger quotas than the authored operation chapters. The generous 85-point threshold mitigates this. Assess first-clear kill ratio and action-time distributions per chapter before changing quotas.
3. **Tuning observation, not a defect:** final HP measures how well the player arrives at settlement after using recovery, rather than the total damage sustained. Explain the metric as remaining health. Do not change it to damage taken without an explicit design decision.
4. **Runtime uncertainty:** source compatibility and pure scoring were checked, but this audit did not play complete chapters, measure real navigation/combat duration, validate every gate's spawn reachability or establish first-clear difficulty by character/weapon. Those require gameplay samples; static target numbers alone cannot establish cross-chapter difficulty parity.

## Evidence and safety

On the correct Unity project, Editor was not playing or compiling. Executed through MCP with isolated in-memory storage:

- `BeachChapterSupportValidation.Run()`: 101 passed.
- `BeachEconomyValidation.Run()`: 81 passed.
- `BeachVictorySettlementValidation.Run()`: 19 passed.
- Additional per-chapter formula boundaries/caps: 150 passed.

Total: 351 checks. Existing validation storage scopes restore static repository references. No scenes were loaded, Play Mode entered, refresh/asset compilation requested or real player saves written. No production files were edited by this audit. These report/CSV files are the only intentional outputs.

An attempted read-only `git status --short` invoked the repository's LFS clean filter, which failed with access denied for `.git/lfs/tmp`; no successful LFS write was reported. Subsequent inspection avoided working-tree Git commands.
