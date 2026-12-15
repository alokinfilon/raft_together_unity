# 0016 — Fixes from the check of phases 16 to 20

Status: accepted. Date: 2026-12-15.

## What changed
- Settings: added vibration, calmer screen (reduce shake), steering sensitivity (0.5–1.5), music / effects / interface volumes (0–1). All six are on the settings screen, saved, and tested for default, range and round-trip.
- Haptics: Android adapter uses `performHapticFeedback` (no permission, so the manifest test still holds). A gate drops pulses when vibration is off or closer than 0.1 s. A run binder buzzes light (pickup, checkpoint), medium (hit), heavy (win, lose) and lets go when the run ends.
- Calmer screen: no camera shake, particle scale at most 0.5. Gameplay result is unchanged.
- Audio: per-bus volumes as linear gain (dB = 20·log10, floor −80 dB); there is no mixer. Win and lose cues duck the music for the length of the clip; the deepest duck wins and each ends on its own.
- Tests: two-step erase and "newer save is never offered for erasing" (UiTests); `FeelTests` for settings, sensitivity, gate, binder, volumes, ducking.

## Deviations (deliberate)
- Control-size range stays 0.75–1.5 (phase text says 0.8–1.4).
- The mirror setting keeps its earlier name `swapped`.
- No audio mixer asset: gain is set on the sources directly.

## Still open (needs a phone or a person)
- Feel sessions, haptic strength on the reference phone, cold start timing, lifecycle checks.
- Privacy text: draft only, **not reviewed** by the owner or a lawyer; no text is shipped to a store.
- Menu/result tests still not written: read-only win writes nothing, double-tap Retry/Next, Next hidden on last level, save-failure notice on the second failure.
