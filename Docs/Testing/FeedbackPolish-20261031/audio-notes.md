# Star landing and boss audibility follow-up — 2026-10-31

Scope: preserve the existing uncommitted rating/recoil work at HEAD `abfe9c34`.
Only `Assets/Scripts/Audio/BeachAudio.cs`, three existing star WAVs, and focused
evidence under this directory were edited for this audio follow-up. No scene,
prefab, importer, mixer, package, boss balance, attack, or Editor-script changes.
The root agent owns star impact timing and Unity verification.

## Evidence and mechanism

- All seven BossTell–BossGuard cues have non-null authored clip GUIDs in
  `SampleScene.unity`, gains .22 (tell), .38 (roar), .42 (other skills), and
  cooldowns .15s (tell/skills) / 1s (roar). The original files contain real PCM.
  BossGuard is quieter than other boss assets (RMS -28.56dBFS versus roar
  -15.54dBFS), but no missing binding or missing skill hook was found.
- `BeachBossFeedback.BossFeedback` calls the mapped audio for dragon skills,
  ordinary boss pulse/air strikes, and chapter variants. The dragon and variant
  windup paths also call BossTell. Those hooks remain unchanged.
- The twelve authored sources reserve indices 0–1 for important UI/player
  cues. All boss audio previously shared 2–11 with shots, hits, ordinary enemies
  and movement, and any ordinary cue could steal a playing roar. The actual
  BeachAudio source reproduces that failure in the deterministic harness.
- Every general source has full positional playback, linear rolloff, minimum
  4m and maximum 28m. At 25m only 12.5% remains (-18.06dB); at/after 28m the
  cue is silent. The listener is on the following camera behind the player, so
  audible distance can exceed player-to-boss distance. Existing attacks can
  begin up to 25–30m away. This supports attenuation and voice stealing as
  concrete audibility mechanisms; it is not a claim of live listening proof.
- A second close-range audit separates distance losses from the original mix.
  At effects=.8 and before rolloff, measured PCM RMS times authored gain is
  Tell -31.35dBFS, Roar -25.88, Claw -29.35, Slam -29.47, Wind -25.72,
  Fire -25.30 and Guard -38.03. Tell and Guard are especially quiet even up
  close, with Claw/Slam about 3.5dB below the stronger boss effects. Those
  measurements justify narrow per-cue gain correction separately from the
  distant attenuation/stealing fixes.
- Previous star files were .38/.38/.58s, peak -8.93/-8.94/-8.41dBFS, RMS
  -20.59/-20.59/-22.22dBFS. The .48 cue gain and default .8 effects slider
  reduced first-star peak to -17.25dBFS. This left little impact weight and a
  third-star tail longer than the requested .38s landing spacing.

## Changes

- Keep twelve sources total: important/UI/player 0–1, boss 2–3, ordinary 4–11.
  Pools with fewer than five sources retain the legacy shared gameplay range.
  General effects cannot steal a playing boss; boss cues cannot steal the two
  important voices. Boss source priority is 48, behind authored important
  priority 32 and ahead of ordinary priority 80.
- Boss cues retain their authored cooldowns and full directionality.
  Only their distance curve uses linear 12–55m. At 25m 69.8% remains
  (-3.13dB), a +14.93dB distance improvement; at 45m 23.3% remains. They still
  fade completely at 55m. Original per-source rolloff, distances and priority
  are cached/restored when a small shared pool reuses a boss source for an
  ordinary cue. No ordinary gameplay or music gain was raised.
- Close-range cue floors address only the four measured quiet cues: Tell .50,
  Claw/Slam .62, Guard .95; larger authored values remain respected.
  Roar/Wind/Fire keep their authored levels. All four adjustments flow through
  `voiceGain` and the shared effects slider, so active volume changes/mute
  work identically to other cues. These are runtime mix corrections; serialized
  scene gains, clips and import settings are preserved. WAV measurements above
  precede Unity import; the mono importer normalization flag may change decoded
  PCM levels, which `audio-unity.cs` reports separately for the root's probe.
- Three original procedural mono 44.1kHz/16bit landing WAVs combine a fast low
  drum thunk, short noise crack and ascending inharmonic metal-seal partials.
  `audio-assets.py --generate` reproduces their bytes without external assets.
  Durations .34/.34/.36s finish before the next .38s impact.
- Star fallback gain .48 → .82, still multiplied by the shared effects slider.
  New peak is -1.31dBFS and RMS -12.86/-12.93/-13.01dBFS before cue gain.
  Default output peak is about -4.98dBFS, +12.27dB over the old first star.
  At effects=1 each star peaks about .86*.82 = .705 amplitude (-3.03dBFS).
  Clips have zero endpoints, no PCM clipping, and no overlapping star tails.
  Overall mixer headroom with other concurrent cues still needs listening.

## Verification

- `pwsh -NoProfile -File Docs/Testing/FeedbackPolish-20261031/audio-regression.ps1`
  compiles the actual `BeachAudio.cs` with a minimal deterministic engine
  surface. Initial RED: 10 passed / 5 expected failures, saved in
  `audio-red.txt`. Close-range floor RED: 17 passed / 4 expected failures in
  `audio-close-range-red.txt`. Final GREEN: 25 passed / 0 failures,
  `audio-green.txt`.
  Covers boss survival during shot/hit saturation, distance settings, protected
  important voices, legacy profile restoration, unchanged cooldown, star gain,
  active effects slider/mute, focus/app pause ordering, cancellation and phase
  cleanup, and each adjusted boss cue's live effects slider/mute behavior.
  This is a source-logic test, not a Unity playback claim.
- `python Docs/Testing/FeedbackPolish-20261031/audio-assets.py` initially failed
  10/15 expected waveform criteria; regenerated files pass all 15. Evidence:
  `audio-assets-red.txt`, `audio-assets-green.txt`. Measures actual PCM peak,
  RMS, low-frequency body, duration and clean endpoints.
- No Unity tools, refresh, compilation, scene load or PlayMode were invoked by
  the audio subtask. `audio-unity.cs` is an isolated read-only EditMode probe
  for the root agent's coordinated import/binding validation; it does not
  attempt playback.

## Remaining listening probe

1. With effects=.8 and normal music, trigger a three-star result. Each star
   should hit after its .24s fall at .38s spacing, with a low slam and brief
   metal tone exactly at contact. No star sound should occur during the fall.
2. At player-to-boss distances 8m, 20m and 30m, rotate the following camera and
   sustain firing while the boss tells, roars, claws, slams, gusts, guards and
   breathes. Boss direction should remain audible and its playing cue should
   survive ordinary hit/shot saturation. Guard is still the quietest authored
   asset; assess its relative loudness before any further cue-specific change.
3. Set effects=0 during an active boss/star cue, then restore it; music remains
   controlled separately. Background/foreground and pause/resume must not start
   a new cue or resume a cancelled boss. Exit the encounter/kill the boss and
   verify immediate boss cue cleanup. Check the final mix on target speakers.
