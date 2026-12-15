# 0011: fixes from the check of documents 25 to 29, and what is deliberately not built

- Date: 2026-12-15
- Status: coded and tested in the editor (EditMode 254, PlayMode 78 on the last run). **Nothing was
  measured on a phone**: every budget in `docs/performance-budgets.md` is still an unchecked target,
  and the scripted performance run has only been proved to work, not used for a real record.

## What changed

### Memory (document 27)
- `MemoryResponder` answers `LowMemory`: hidden rebuildable screens are destroyed (`ScreenRouter.TrimHidden`,
  `Register(..., rebuildable)`; Home, Settings, Privacy and Shop are rebuildable), effect bursts drop to
  half for the rest of the run, unused assets are unloaded **only in the menu or while loading**, and
  a breadcrumb with the app state and level is logged.
- `RunHost` logs each step of a level change with its time and, in development builds, the memory the
  engine holds; a second run being made while one exists is logged as an error in development builds.
- The development report lists pool counters, the quality tier, memory and listeners.
- Tests: the responder in every app state, screens dropped and made again in the real scene, a run still
  Active after the warning, 0.0 B per frame in a steady run in the editor.

### Pooling (document 26)
- `SlotPool` (Core) keeps the books of a pool: handles with a generation, overflow rules
  (recycle oldest, refuse and log, grow and log), counters (most out at once, refusals, recycles,
  growths), double and stale returns refused and logged. `Spawner` now uses it, resets what a returned
  object holds (velocity, particles, trails, pose, `IPooledActor`) and exposes its counters.
- `ContentChecks.SpawnerRoom`: a spawner whose room does not cover lifetime ÷ interval fails the content
  check unless it is declared to recycle the oldest.
- Tests: the pool rules, a returned actor is as good as new, a full pool refuses.

### Instrumentation and budgets (document 28)
- Profiler markers: run tick, referee and contacts, spawners, pool prewarm, save commit. A save over 4 ms
  is logged. The dev readout shows CPU and GPU frame time from `FrameTimingManager` where the phone reports it.
- `FrameStats` (percentiles, hitches over 50 ms, worst frame, no allocation) and `PerformanceRun`
  (dev panel, menu: **performance run**): the bot plays each level, ten retries, home, and one JSON record
  is written with boot stage times, per-level load time, p50, p95, worst frame, hitches, bytes a frame,
  retry times and memory.
- `docs/performance-budgets.md` holds the budget table, how a record is made and where records and
  signed exceptions go (`docs/performance-records/`).

### Mobile (document 29)
- `QualityTier.Choose`: the player's choice (setting `QualityOverride`), then a device exception list,
  then memory (3500 MB or less), cores (4 or fewer) and old graphics chips, and Low whenever the phone
  does not say. The reason is logged. Low is now render scale 0.8, no real-time shadows, 30 fps and 60
  percent of each effect burst.
- Battery saver: a player switch in Settings and the phone's own power-saving mode (`IPowerProbe`,
  asked of Android) both hold the game at 30 fps. `PlatformPolicy` applies the tier and the cap again
  when the app comes back, and the mute setting is put on again.
- Tests: the full leaving and returning matrix (every order, in and out of a run), two holds in either
  order, the relay reducing duplicates and either order, no permission in any manifest, no plain-text
  traffic (now set explicitly), landscape both ways, aspect 4:3 to 21:9, arm64 and IL2CPP. The release
  variant builds an App Bundle.

### Addressables (document 25)
- A test fails if any code names Addressables or the package is added. `docs/milestone-records.md`
  holds the T1 to T3 table with the first row ("not measured").

## Not built, on purpose

| Document asks for | Why not |
|---|---|
| `IContentProvider`, `ContentLease`, fake provider test | Same as 0009 and 0010. One catalogue is loaded whole; the cost shows in the residency report and in T2. |
| `ActorPool` over `UnityEngine.Pool`, pooled pickups, composite effects and floating text | Spawned hazards are the only repeated spawns. Effects are eight shared emitters (document 23 allows that). There is no floating text. `SlotPool` and `Spawner` do the work the document asks of the pool. |
| Pool trimming on low memory | Spawned objects are gameplay hazards, which are never trimmed. There are no cosmetic pooled objects. |
| Audio clip release on low memory | Sounds are made in code and are small; none are loaded on demand. |
| `ProfilerMarker` per boot stage | Stages run across frames, where a marker span is wrong. `BootReport` already holds each stage's time and goes into the performance record. |
| Post-processing, decoration and water quality in the Low tier | None of these exist yet. Add them to `QualityTier` when they do. |
| An automatic step-down for heat | The document says not at the start; the 20 minute soak decides. |
| 16 KB page size, target SDK and manifest of the built bundle | Checked from the built file at pinning time, not from project settings. The build is not made in tests. |
| Draw call and triangle totals per frame in a record | Read from the profiler on the phone; the file records what the game can see for itself. |
| Kill-during-save, "don't keep activities", backup and restore, soak, battery | Manual or device runs. They are the release checklist, not tests. |
| Reference phone and device farm | A decision for the owner before the vertical slice; none made here. |

## Known limits
- `AndroidPowerProbe` has never run on a phone.
- The weak-chip list and the memory limit are guesses from the document until a device says otherwise.
- The performance record from the editor measures the editor.
