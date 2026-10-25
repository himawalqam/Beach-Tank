# Presentation Implementation Plan

> **For agentic workers:** Use executing-plans for coordinated implementation; root serializes Unity session operations.

**Goal:** Improve shop, collection, chapters and combat VFX while preserving gameplay rules.
**Architecture:** Extend current uGUI presentation and pooled VFX. Independent source ownership; Unity operations run serially.
**Tech Stack:** Unity 2022.3, URP14, uGUI, TMP, installed MCP and CLI.
**Spec:** Docs/Design/Presentation-20261025.md

## Global Constraints

- Preserve economy, unlocks, save formats, settings/HUD and player inputs.
- Preserve combat damage, radii, cooldowns and warning windows.
- No new packages, new Assets Editor scripts or device-readiness claims.

## Review Focus

- Small/ultrawide screens and asymmetric safe areas.
- Locked/owned/equipped items and crystal confirmation.
- Chapter scrolling, unlocked progress and character selection.
- Simultaneous VFX, fading children and unchanged danger footprint.
- Real saves and original scene/editor state preserved by tests.

## Tasks

- [x] Capture current shop/collection/chapter screens and inspect active scene.
- [x] Root: restyle BeachShopUI and BeachShopPresentation using existing assets; keep transactions unchanged.
- [x] UI worker: restyle collection/chapter owned scripts; provide integration and validation.
- [x] VFX worker: improve pooled effects/warnings/skill/beam visual ownership and provide invariant probes.
- [x] Compile integrated sources; run actual UI matrix, economy and combat invariant checks; retain unrelated old migration failures.
- [x] Inspect captures, fix observed touch/glyph/legacy-decoration defects, confirm, independent review and document evidence.
