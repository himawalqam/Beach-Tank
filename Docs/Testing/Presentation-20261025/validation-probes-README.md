# Presentation probes · 2026-10-25

`presentation-validation.cs` is a temporary external Unity CLI probe, outside `Assets`. It does not install an Editor script, save a scene, enter Play Mode, or change the user's save. The owning agent serializes all live Editor calls. This file documents preparation; results exist only after the commands actually run.

```powershell
unity command run_script --caller plugin --skill unity-feature-implementation --project-path 'D:/unityProject/Beach-Tank' --file 'Docs/Testing/Presentation-20261025/presentation-validation.cs' --entry 'PresentationValidation20261025.Run' --format json
```

Individual entries `PresentationValidation20261025.Shop`, `.Collection`, and `.Chapters` are available for targeted reruns. They write `shop-validation.txt`, `collection-validation.txt`, or `chapters-validation.txt`; `.Run` writes `all-validation.txt`. A failing run retains its report and any completed screenshots, then throws. CLI host access on this machine needs the existing approved escalation used by the owning agent.

## Coverage

All four sizes: 1600×900, 960×540, 2400×1080, 1440×1080. Every fixture uses an asymmetric safe rectangle inset by 24 pixels horizontally and 12 vertically. Captures come from the existing real `BeachPhoneUIValidation.Fixture`: a cloned authored menu Canvas, camera render texture, real TMP text meshes, and real GraphicRaycaster.

- Shop: every product in all three tabs, text overflow and glyph bounds, pointer dispatch through the actual raycast target, safe action bounds, description/action overlap, catalog coin purchase, crystal confirmation/cancel, close/reopen. Twelve images.
- Collection: every character, reachable card center, actual pointer selection, owned selection persisted in the isolated profile, locked preview preserves equipped avatar, wallet unchanged by preview, catalog portrait, text fit, return. Four images.
- Chapters: catalog/card count, every page, visible card raycast targets, safe action bounds, text fit, previous/next endpoints and single page advancement, first/last page images, locked selection rejected, unlocked callback closes, cancel, wallet unchanged. Eight images.

Decorative backgrounds may overlap content intentionally. Assertions target text glyph rectangles, actionable controls, safe bounds, masks and description/actions; they do not assert historical styling colors or decorative node names. A 36-pixel minimum here is an Editor capture measurement, not a claim about Android dp or a physical device.

## Isolation and restoration

All execution is inside `BeachValidationStorageScope`; then `BeachPlatformStorage.EditorValidationStorage` is replaced before cloning the menu with a seeded memory store (5000 coins, 20 crystals, three starter characters and the catalog default, profile chapter 3). Editor development mode is temporarily false so locked rules are real. Scope teardown restores the prior wallet/profile repositories, storage override, and trial weapon; the existing fixture restores source Canvas enabled states, active scene, cursor, touch simulation and time scale. The probe additionally restores development mode and touch-hit-area refresh state.

Before execution and after teardown, all four real PlayerPrefs strings **and their presence** are compared. No reset or deletion of PlayerPrefs is used. Only the new evidence folder is written. Dynamic font cache assets may be marked dirty by TMP during real rendering; inspect Git after the run and retain only intended source changes, using the owning agent's pre-run cache baseline.

## Existing validation and stale assumptions

- `BeachShopLedgerValidation.Run()` is useful prior evidence (2557 checks), but overwrites `Docs/Testing/Feedback-20261024`. Its geometry/style assertions are tied to the previous ledger layout: hidden `CoastalFrame`/`Backdrop`/`LoadoutPaper`, `ArtSlot` separate from the caption, and entry centers always onscreen. The new probe avoids writing that historical folder and permits scrollable product lists.
- `BeachPhoneUIValidation.Capture()` is safe storage-scoped, but defaults to a copy of the user's current wallet and has fewer behavior assertions; use the fixed seed for comparable captures.
- `BeachPhoneUIValidation.CharacterDossiers()` / `.RestoredRoster()` / `.CharacterTypographyReport()` provide useful behavior/typography regression coverage. Some assume named `Portrait` children and existing `BeachRosterStrip` structure; review before treating any layout-specific failure as a production regression.
- `BeachCurrentCombatRepairValidation.Effects()` is **stale before this change**: three assertions hardcode a 36-object prewarm although current `BeachVfx.PoolLimit` is 73 with 18 cues. Do not weaken the production budget to satisfy it.
- `BeachCurrentCombatRepairValidation.FeedbackAndButtons()` assumes the old five procedural renderers/mesh fallback; expected to require a revised presentation fixture if that fallback is redesigned.
- `BeachEnemyWaterValidation.Run()` hardcodes a 22-particle water splash and 12 splash instances; `BeachSkyVfxValidation.Run()` expects three warning layers, one layer named `Beam`, and a 0.5-second strike; these preserve old visual composition, whereas their separate damage/geometry/pool checks are relevant regressions.
- `BeachBossFeedbackValidation.Run()` follows the current shared pool constant and is the stronger existing pool-budget validator. It also checks specific boss presentation shapes and particle budgets; classify any visual-only change precisely.
- `CoastFinalProbe.Run()` saves SampleScene and binds gun models. It is a setup/finalization action, not a read-only presentation test; do not run it for this work.

Keep the pre-existing `BeachAnimationOwnershipValidation.ValidateImmediateFire()` failure documented in the prior 2026-10-24 report separate from this UI/VFX work.

## Relevant gameplay regressions

Existing public Editor entries suitable for the root's serialized validation queue: `HitscanValidation.Run()`, `BeachWeaponGameplayValidation.Run()`, `BeachShopValidation.Run()`, `BeachEconomyValidation.Run()`, `BeachChapterRetryValidation.Run()`, `BeachBossFeedbackValidation.Run()`. Wrap save-touching entries with `BeachValidationStorageScope.Run` and record exact output rather than assuming prior results still apply.
