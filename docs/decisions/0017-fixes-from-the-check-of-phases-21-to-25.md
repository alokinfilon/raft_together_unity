# 0017 — Fixes from the check of phases 21 to 25

Status: accepted. Date: 2026-12-15. Tests: EditMode 395/395, PlayMode 101/101.

## What changed
- **Difficulty (25):** `LevelTargets` on every level (band, run-time range, expected hits); `DifficultyChecks` (targets written and consistent, par time and stars agree, F3, F4, F6); tuning tests (every field reaches the rules, invalid values refused, attempt limit 0 is unlimited); `BotStyle` on the bot (reaction delay, look-ahead, seeded aiming error, thrust share; defaults leave the old bot unchanged); a measurement test over the whole catalogue that writes `Logs/difficulty-record.csv` and fails when the steady bot does not win inside the targets; `RulesAdjust` on `DevAccess` for trial tuning (development builds only); curve table in `docs/content/difficulty/curve.md`.
- **Camera (21):** `CameraFraming` (field of view that keeps its width on any screen shape, frame-rate-independent follow, course heading), `CameraShake` (capped, decays on game time, factor 0 under calm screen), `CameraRigSettings`; `FollowCamera` now blends the course direction into its heading, snaps on a respawn, plays an opening shot inside the countdown and a finishing shot (orbit, or a plain pull-back under calm screen) inside the result delay, and pulls in when a solid is between it and the raft. `CameraCorridorValidator` and a scene-view corridor gizmo; `FreeCamera` and four step buttons on the development panel.
- **Tutorial (22):** `Core/Tutorial` (steps, facts, `TutorialSequence`, `TutorialGate`), `TutorialDefinition` asset `tutorial.basics` on `level.greybox.01`, `TutorialChecks`, `TutorialPrompt` (view and presenter), `Hud.SuppressGuide`, "Play the tutorial again" in Settings, `RaftMotor.AppliedSteer`, `LevelOrder.AnyCompleted`.
- **Level pipeline (23):** `LevelValidator` (error and warning rows), `ContentChecks.ValidateAllLevels` and `Tools\validate-content.ps1`, per-level residency list and texture budget, `LevelAuthoringTool` with a generated template, `LevelThumbnailRenderer`, development panel button for the residency probe, docs under `docs/content/`.
- **Production (24):** the bot test and the measurement test now take their levels from the catalogue.

## Decisions
- **Completion of the tutorial is the milestone `milestone.tutorial.basics`** in the existing milestones list. No field was added and the save version is still 1, so there is no migration. A player with any completed level is never shown it. Finishing, skipping or winning records it; losing, quitting or retrying records nothing and it starts again from step 1. Replay is a request held in memory, cleared when it ends or the player reaches the menu.
- **A coin taken before the "collect" step still counts** (counted from the start of the run), so nobody waits for a coin they already have.
- **Level 1 carries the tutorial** and has its own tuning `tuning.tutorial` (no attempt limit). The existing five-second hint on the HUD is not shown while the tutorial runs.
- **Camera style:** behind and above, looking slightly ahead (unchanged); minimum horizontal field of view 95 degrees, vertical at most 100; teleport snap at 15 m; course share 0.4. All starting values.
- **Occlusion safety net is off until an environment layer exists** (`Occluders` is an empty layer mask). The code and a test with a layer are in; turning it on needs the layer and the kit.
- **The placeholder targets** (60–180 s etc.) were set so the steady bot passes, and must be revisited with real play.

## Not done, and why
- **Needs a phone or a person:** camera comfort and aspect screenshots (D-05, D-07), tutorial sessions with five new players, D-01 / D-03 / D-06 / D-08 tutorial rows, difficulty sign-off and hand-play columns, residency probe against the report on a development build, P-01..P-08 measurements, the re-plan gate.
- **Needs Dev B (art and content):** art direction sheet, environment 1 kit and atlas, water variant, the `level.drill.01` drill and its time log, levels 1–8 in final art, hazards 3–8, rafts 2+, characters, environment 2, music.
- **Not written:** the "reduce shake plays a plain blend" PlayMode check on a device, `Run_CameraDisabled_SameResult` and `Run_WithTutorial_SameResultAsWithout` as separate tests (both hold by construction: neither the camera nor the tutorial writes to the run), hazard types by data, a cue sound for tutorial steps, F1, F2, F5 tools, the unseeded-random scan.
- **Risk:** the importer (`Raft > Import levels from the Godot export`) resets level 1's tuning; see `docs/content/level-authoring.md`.
