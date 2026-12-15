# 0012: fixes from the check of documents 30 to 34, and what is deliberately not built

- Date: 2026-12-15
- Status: coded and tested in the editor (EditMode 292, PlayMode 90 on the last run). **No release
  build was made**, so the artifact gate has only been run on made-up files, never on a real `.aab`.
  No vendor exists, so nothing was sent anywhere and no network capture was possible or needed.

## What changed

### Analytics (document 30)
- `IAnalytics` is now `Track(in AnalyticsEvent)` plus `FlushAsync(CancellationToken)`.
  `ConsentGatedAnalytics` catches whatever an adapter throws (logged as a warning), and gives a flush
  that never ends a deadline (2 s). Denied events are still dropped, not queued, and not replayed.
- `NullAnalytics` and `NullCrashReporter` moved from Core to Systems (`Systems/Platform/NullServices.cs`).
- A level that fails to load is now an app event (`AppEvents.LoadFailed`, published by `AppFlow` only) and
  is mapped to the `LoadFailed` kind with the failure code.
- Values now follow the catalogue: `AppReady` carries a five-step boot bucket and the time; `RunStarted`
  the attempt number for that level in this session; `RunFinished` an outcome code (1 won, 2 lost) and the
  time; `SaveRecovered` 1 for the backup, 2 for a fresh start; `SettingsChanged` a switch's 0 or 1, or for
  a slider whether it was moved off its default. Never an exact value.
- Tests: throwing adapter, hanging flush, denied then granted (nothing replayed), only the approved fields
  and the seven kinds (reflection), the app mapper's codes, settings coarseness, save recovery codes.

### Logging and crash reporting (document 34)
- `ILog.Exception(category, exception, context)` exists (a default method that writes an error line).
- `EngineLogSink` is now `UnityLogSink`, with a fixed ring (no longer a queue), the breadcrumb and
  non-fatal hand-off to the reporter, and `Recent()`. A test makes sure nothing else calls the engine's logging.
- `Diagnostics` (Core) is the one permitted static: it only logs, `AppRoot` assigns its sink, and lines
  written before that are kept as one short text and handed over. A test fixes its public members.
- `ICrashReporter` has the document's shape (`StartAsync`, `SetEnabled`, `RecordException`, `Breadcrumb`,
  `SetKey`). `ConsentGatedCrashReporter` forwards only for its own consent category, allows only the keys
  build, level, app state and tier, never throws into the game, and cannot loop when its own failure is
  logged. `AppRoot` has a **crash reporter** boot stage with a deadline. Level and state keys are updated as the app moves.
- A load that fails or times out is logged as a warning (`Load of … ended as …`).

### Development tools (document 34)
- New in the panel: **state** (app state, phase, energy, hits, holds, intent, pools), **events** (the
  last 24 publications and current listeners), **log** (the last 30 lines of the ring), **energy half /
  full**, **unlock all levels** (a recorded win for each level, through the profile's own rule),
  **low memory** (through the relay that owns the signal), and the three-finger hold for a second on a
  phone. The report now ends with the log ring.
- New faults: load fails, load times out, load hangs (back leaves it), analytics throws, analytics hangs,
  crash reporter throws, a half-written temp file at the next start, and the consent stage never
  answering at the next start (it ends at its deadline with nothing allowed). All are decorators or
  hooks reached through `DevAccess`; none exists in a release.
- Tests (PlayMode): each fault ends at a usable menu with its warning; the state, events and log pages;
  energy set through the owner's normal event; a win forced in the countdown is refused and logged.
  (EditMode): force in the countdown and after a loss is refused and logged.

### Release and results (documents 31, 32, 33, 34)
- `ReleaseGate` (editor): stops on an ad, billing, analytics, network or crash package; a package that is not in
  `docs/third-party-register.md` (and the reverse); a plugin not in the register; a scene or prefab that uses
  a development tool; a manifest permission; forced internet access. It runs from **Raft > Check release gate**,
  as a test, and before a release build. After a release build it opens the `.aab` or `.apk` and looks inside
  for the same vendors, for development tool names and for permissions, and fails the build on any.
- `SaveInspector` (editor, **Raft > Save inspector**): reads `profile.sav`, `profile.bak` and `profile.tmp`
  without writing and says whether each would be accepted (schema, time, checksum, counts).
- Tests: 10,000 `RunId` values are unique; the same result applied twice changes the profile once, also
  across a restart; a later worse result never takes away what was earned. The bot already finishes
  every level through `IIntentSource` (`TheBotFinishesTheLevel`), which is the scripted-source check.
- `docs/data-and-money-decisions.md` records the decisions, the entry criteria, what is open and the merge rule.

## Not built, on purpose

| Document asks for | Why not |
|---|---|
| An analytics, ads or billing adapter, port or button | Documents 31 and 32 say do not build them. The gate keeps them out. |
| `IWallet` | Coins are a number in the profile with one writer (0006, 0009). See `data-and-money-decisions.md`. |
| A privacy owner, legal review, a crash vendor, symbol upload | People and accounts, not code. Listed as open and blocking. |
| A merge function for two profiles | The merge rule is written down and shown by a test; code for it would be speculative until a cloud save exists. |
| An `.aab` run of the gate | No release build was made here. The first one will show what the engine itself asks for; add a permission to the allowed list only after reading why. |
| Network capture of a session | Manual, each release. |
| Draw-call and triangle counters, main/GPU time on a phone | `FrameTimingManager` is shown where reported; availability in a non-development player is still to verify on the device. |
| Disabled Verbose logging "allocates nothing", measured on a device | The call sites check `IsEnabled` first; the figure on a phone has not been taken. |
| A consent adapter that can time out | There is no adapter: consent is a local file. The consent stage's deadline is shown by the hang fault instead. |

## Known limits
- `ReleaseGate` was tested with made-up archives; real bundles store the manifest in a binary form and the
  text search handles plain and UTF-16 text, which may miss a permission stored differently.
- Pruning the remembered run ids at 32 means an id older than 32 results could be counted again if it were
  ever offered again. Results are offered once, at the end of a run.
- The crash reporter is started and fed breadcrumbs, but there is no vendor, so nothing is reported and a
  public release is still blocked on the choice.
