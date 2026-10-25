# Lobby Loadout Implementation Plan

**Goal:** Improve collection actions and display every equipped weapon in lobby, then commit/push with a devlog start tag.
**Architecture:** Extend existing roster layout/MainMenu rendering and reuse serialized shop textures; no package, economy or scene migration.
**Spec:** Docs/Design/LobbyLoadout-20261025.md

- [x] Reposition dossier below cards; use distinct gold return and paper dossier actions.
- [x] Add lobby weapon picture/title display from the authoritative selected weapon; clear any unavailable artwork.
- [x] Validate four aspect ratios, real pointer actions, every weapon and relevant character restrictions with isolated saves; inspect captures.
- [x] Compile and review final diff; preserve known unrelated legacy migration failures.

Git handoff: commit all authorized presentation work, push current branch, create/push annotated devlog-start-2026-10-25 tag, verify remote refs, and report actual commit/tag identifiers in chat.
