# 0010: fixes from the check of documents 20 to 24, and what is deliberately not built

- Date: 2026-12-15
- Status: coded and tested (see the last run recorded in the commit). Not seen or heard on a
  phone: the keys, the back gesture, the sounds and the render scale have been run in the editor
  only.

## What changed

### Input (document 20)
- `Settings/Input/InputActions.inputactions` was Unity's template. It now has a **Run** map
  (`Steer` axis, `Thrust`, `Action`) and a **UI** map (`Cancel`: Escape, the Android back gesture,
  a pad's east button). `DeviceControls` is the only reader of devices; it makes a private copy of
  the asset, latches thrust from the `started` callback (so a tap shorter than a tick still
  counts), reads steering each frame and publishes `Cancelled`, which `AppRoot` turns into back.
  `AppRoot` no longer reads `Keyboard`.
- A popup turns the Run map off (`SetRunEnabled(false)`); a reset (`ReleaseAll`) ignores keys that
  are still down until they are let go and pressed again.
- Dead zone and curve come from settings (`SteerDeadZone`, `SteerCurve`); handedness already did
  (`ControlsSwapped`). The defaults are unchanged.
- `ActionTrigger` (Core) turns the action serial into one-shot presses with a baseline, and the
  referee uses it. It rebases through the countdown, so a late consumer fires nothing old.
- Tests: the actions asset has the maps the code asks for; one press is one action at 20, 30, 60
  and 120 fps; baseline and wrap 255 to 0; tuning from settings; sampling allocates 0 bytes; no code
  reads the old `Input` class; only the input layer touches `UnityEngine.InputSystem`.

### UI (document 21)
- `IScreenPresenter`, `PausePresenter` and `ResultPresenter` (Core, no engine) hold what the pause
  and result screens do; the screens are views over them. Tests drive them with a fake view and
  the real `PauseService` (hold from enter to exit, the count, a stall not swallowing the count,
  back, result back goes home).
- `ScreenRouter` publishes `ScreenChanged` and `ModalChanged` as `EventSignal`s (they were plain
  delegates) and tells whether an id has a screen (`IsRegistered`).
- `ITextSource.Text(key, args)` fills `{0}` and `{1}`; a text that does not fit its arguments is
  logged and comes back unfilled.
- Tests: every `ScreenId` can be pushed and every one has a screen in the real scene; no screen
  writes a literal string into a label or button; no UI writes the engine's time or sound.

### Audio (document 22)
- `AudioService` has fixed pools: 16 sound voices, 3 interface voices and 2 music voices, and 2
  loop voices. Each cue has a `CueSpec` (bus, priority, gap, length) in `CueSpecs`. A new sound
  takes a free voice, or steals the weakest and oldest if it matters at least as much, or is dropped.
  A cue may not repeat inside its gap, so 100 hits a second are not 100 sounds.
- Loops are handles (`IAudioLoop`): they must be held now and then and end by themselves after a
  quarter second without it. The push loop uses this, so a forgotten stop cannot leave it sounding.
  `SetThrusting` is gone from `IAudioCues`; `StartLoop` and `Tick` replace it.
- Tests: every cue has rules, stealing and dropping, voices freeing, 100 hits a second, the loop
  expiring, and only `AudioService` makes or plays an `AudioSource`.

### Render (document 23)
- `QualityTier` (Low, Standard) sets render scale, shadow distance and the frame cap, and is applied
  only by `PlatformPolicy`, which puts the pipeline asset back when it ends. A computer is always
  Standard; a phone with under 3 GB of memory or 4 or fewer cores is Low.
- The effects have a budget: 8 systems and 500 particles at most (limit 20 and 600), through
  `VfxDirector.Caps` (it was 8 systems of 128 each, so 1024).
- Tests: the tier choice, the particle budget, no `renderer.material` at run time, one camera in
  the play scene and the boot scene, no camera or light in a level, at most one directional light,
  meshes under 30,000 triangles, textures at most 2048 and not readable, every material using a
  shader of the project.

### Assets (document 24)
- `AssetChecks` (menu **Raft/Check assets**, and a test): no missing scripts, no `Resources`
  folder, no folder of someone else outside the third-party register, nothing shipped refers to
  `DevOnly`, the boot scene names no level content directly, and every picture, model and sound is
  under a folder of `docs/asset-licence-register.md`.
- `ImportRules` (an `AssetPostprocessor`) sets maximum size, not readable, ASTC on Android, mono
  and Vorbis for sounds, and no cameras or lights on models, **when a file is first imported**.
- `ResidencyReport` (menu **Raft/Report what the boot scene keeps loaded**) lists what the boot
  scene keeps in memory by folder.
- `BuildSizes` appends a line per build to `Builds/size-log.csv`; the build job keeps the file.
- `docs/asset-licence-register.md` is new. Its licence column says **owner to confirm** for every
  imported folder: nothing in the repository records the terms, and this record does not guess.

## Not built, on purpose

| Document asks for | Why not |
|---|---|
| TextMeshPro | A new package, a font asset and a rewrite of every label for no change the player sees, while no text needs it yet. The screens use the built-in font. Do it when a language needs it. |
| `IAppCommands` in `Game.UI.Navigation` | `AppFlow` (Core) implements it and Core may not depend on UI. It stays where the dependency points the right way. |
| `AudioCueDefinition` assets, `AudioMixer` groups, dB ducking | The cue rules are in code (`CueSpecs`) and checked by tests. Mixer groups matter once there are real sound files and a volume setting; today sounds are made in code and there is one mute. |
| `Play`, `PlayAt`, `SetMusic` names | `PlaySfx` and `PlayMusic` say the same thing; renaming touches every caller for nothing. `PlayAt` waits for sounds in the world. |
| `TouchIntentSource`, pointer-id claiming | Fingers reach the collector through `HoldPad` and `SteerPad`; Unity's event system already gives each control its own pointer. |
| 0 B HUD allocation test | The HUD updates only on change; there is no reliable way to measure its allocation in a test here. Sampling input is measured (0 B). |
| Asset prefixes (`M_`, `T_`, `SM_`) | The importer writes these paths again on every run and the code names several; renaming would break the regeneration. New assets may follow the prefixes. |
| `IContentProvider`, `ContentLease` | Same as 0009: one catalogue, loaded as a whole. The residency report shows the cost, and the catalogue still pulls every level into the boot scene. |
| Import presets as `Preset` assets | The postprocessor holds the same rules in code, where a test can read them. |
| `reserved_ids` name | The field is `RetiredIds`; the rule is the same. |

## Known limits
- The play scene has no light at all (the shaders are unlit), so the one-light rule holds as
  "at most one".
- `ImportRules` does not change files already imported; the tests report one that is out of bounds.
- The residency report is read by a person; no budget is enforced, because there is no number
  yet that the game must meet.
