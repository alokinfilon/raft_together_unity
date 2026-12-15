# 0004: open deviations from Master Architecture 00 to 04

- Date: 2026-12-15
- Status: recorded from a review of the code against documents 00 to 04; the fixed rows were
  written but not yet run. The project owner confirms or reverses each open row; "kept for now" is
  the proposal, not an approval.

The documents say a change that contradicts them needs the document updated, or a record. These
rows are the contradictions found that are not fixed by 0002 and 0003.

## Fixed (see 0005)

Run and passing (see 0005).

| # | Deviation | Fixed by |
|---|---|---|
| 1 | No deadline on level loading | `Deadline` in Core, `RunHost` watchdog, `OpStatus.TimedOut` reaches `AppFlow` |
| 2 | `AppRoot.DataFolder` and `WrapStore` static | `AppRoot.Dev` (`DevAccess`) on the instance; the root composes in `Start` |
| 3 | Maximum timestep 0.333 s | `TimeManager.asset` reads 0.1; `ArchitectureTests` checks it |
| 4 | Layers unnamed, matrix all on | layers 6 to 10 named; `GameLayers` sets them and the matrix |
| 5 | `VersionLabel` set the frame rate | replaced by `BootLoader`, which sets nothing; since removed (see 0007) |
| 6 | Build scenes `Play`, `Bootstrap` | `Bootstrap`, then `Play`, in settings, setup tools and `BuildScript`; `Bootstrap` now holds the app (0007) |
| 7 | `Game.Dev` gated by `UNITY_EDITOR \|\| DEVELOPMENT_BUILD`, referencing Systems | `Game.DevTools`, gated by `GAME_DEV`, no Systems; set only by the dev and qa variants |
| 8 | PlayMode tests and constraint | reference `Game.DevTools`; constraint `UNITY_EDITOR \|\| GAME_DEV` added |
| 10 | 33 built-in modules | 8 kept; the rest removed from the manifest |
| 15 (part) | Register did not list packages and was not compared with the manifest | per-package table; `EveryPackageIsInTheThirdPartyRegister` |
| 16 | No scan for banned calls or statics; asmdef test checked references only | `ArchitectureTests`: banned calls, statics, namespaces, full asmdef table, settings |
| 19 (part) | `Gameplay.Cameras` in folder `Camera` | folder renamed to `Cameras` |
| 21 (part) | No test that definitions are unchanged after a run | `APlayLeavesTheDefinitionsAsItFoundThem` |

## Contradicts the documents, still open

| # | Deviation | Document | Proposed trigger or fix |
|---|---|---|---|
| 9 | UI uses legacy `Text`, not TextMeshPro | 00, 03 | decide: adopt TextMeshPro, or change the documents |
| 11 | No `BuildConfig` asset; the variant is applied by editing Player settings | 02, 03 | add when a second setting needs it |
| 12 | No import presets and no validator for them | 03, 24 | add `Settings/Presets` |
| 13 | The two demo levels (`level_demo_wheel`, `level_demo_swing`) are in the catalogue | 03 | remove from release content, or keep them dev-only |
| 14 | `.obj` models and about 610 generated level mesh assets (139 MB) are not in Git LFS; the Unity YAML merge driver is not configured on this machine | 03 | add to `.gitattributes`; configure the driver; move history only with the owner's agreement |
| 15 | The built artifact is not inspected for permissions or Dev types | 03, 04 | add a release check script |
| 17 | `PlatformPolicy`, `LifecycleRelay` and `AudioDirector` are in Boot; `AppFlow`, `PauseService`, `ScreenRouter`, `ScreenPrompts`, `IAppCommands`, `IAudio` and `AudioCues` are in `Core.App` | 02 | move when each is next changed |
| 18 | Ports not built: `IPauseService`, `IProfileRepository`, `IContentProvider`, `ITextSource`, `IHaptics`. (`ISceneFlow`, `ICrashReporter`, `IRemoteConfig`, `NullAnalytics` and the consent wiring are built, 0007.) A real crash reporter is still needed before public release | 00, 02 | add each with its null implementation when its first caller appears |
| 19 | No folder-per-feature below the assembly root in UI and DevTools; several files hold unrelated types | 02, 38 | split when next touched |
| 20 | All types are `public`; there is no `InternalsVisibleTo` | 02, 04 | narrow once the layers are stable |
| 21 | No debt or risk register in `docs/` | 01 | add one |

## Different from the documents, kept for now

| Deviation | Why it is acceptable |
|---|---|
| Settings are stored in a JSON file (`JsonSettingsStore`), not PlayerPrefs | Works and is tested; the reason for choosing it over PlayerPrefs was not written down, so the owner may prefer to revert |
| Graphics API is OpenGL ES 3 only | The test phone's GPU is safer on it than Vulkan; checked by a test |
| Types named differently (`EventSignal<T>` for `Signal<T>`, `IntentCollector` for `TouchIntentSource`, `EngineLogSink` for `UnityLogSink`) | Names only; the roles match. The log sink is now called `UnityLogSink` as the document says (0012) |

## Where the documents live
The architecture documents are in `all the games/`, which `.gitignore` excludes. They are not
versioned with the code, so a change to a document cannot happen in the same commit as the code
(architecture 00, last rule). Decision for the owner: keep them out, or move the Master
Architecture into `docs/`.

## Added after the check of documents 05 to 09
Most of these were closed by 0007. Still open: `IContentProvider`/`ContentLease`, `Task` through
`AppFlow`, `ComposeAsync`, log flush on suspend, a baked error panel, `PlayerPrefs` settings,
`IPauseService`/`IProfileRepository`, immutable `RunRules`, the post step as a coroutine, per-object
`Update` in `Spinner`, and the missing verification tests (ordering probe, 30 against 60 fps,
allocation, ten-retry stability). The wallet, stars and shop go beyond document 08's default
("currency: none") and are recorded in 0006. The load deadline is 10 s as documented.
