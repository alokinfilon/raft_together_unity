# 0009: fixes from the check of documents 15 to 19, and what is deliberately not built

- Date: 2026-12-15
- Status: coded and tested (see the last run recorded in the commit). Not seen on a phone.

## What changed

### Checks that now fail the build (step 1)
`ArchitectureTests`: every subscription has an owner (no bare `x.Subscribe(...)`); each signal is
published only by the type that owns it, and a new signal has to be added to the table; no
`Find*`, `FindWithTag`, `Camera.main` or `.Instance`; no constructor takes more than seven
arguments; no `ScriptableObject` or `MonoBehaviour` of Game.Gameplay has a public field.
New tests: `RunFinishedIsPublishedOnceUnderDuplicateContacts`, `ARunWithNoListenersJudgesTheSame`,
`WithNoObserverPublishingAllocatesNothing`, `TenRunsDisposedLeaveNothingBehind`,
`TenRetriesLeaveTheAppEventsAsTheyWere`, and the observer, token and analytics tests.

### `RunScope` (step 2, documents 18 and 19)
Built whole: its constructor takes the run id, events, machine and log, and the ticker, intent,
motor, level, energy and referee are handed over once by `Assemble` and never replaced. It has a
`RunId`, a cancellation `Token` that ends with the run, `Leave()`, and `Own<T>(IDisposable)`. A
compose that throws now disposes what it built. `SceneryPiece` is given its camera instead of
asking for `Camera.main`. A run ending with handlers still on its events is logged.

### Definitions (step 3, document 15)
Every definition derives from `ContentDefinition` (private `_id`, get-only `Id`) and keeps private
fields with get-only properties; the catalogue exposes `IReadOnlyList`s and also lists rafts,
hazards, pickups and tunings. Editor tools write through `Serialized`. Assets were re-saved under
the new field names (`FormerlySerializedAs` kept the old values). `RaftBasic.asset` moved to
`Data/Rafts/`. The content check now fails for a definition that is not in the catalogue, and for
a hazard or pickup zone without a definition.

### Ports (step 4, documents 16 and 18)
`IProfileRepository`, `IPauseService`, `ITextSource`, `IHaptics` (with `NullHaptics`) and
`IAudioCues` (was `IAudio`) exist, and consumers depend on them. `RunAnalyticsMapper` and
`AppAnalyticsMapper` turn run and app facts into the typed analytics list (behind the consent
gate). Cosmetic choices are debounced: written after two seconds, or with the next commit, suspend
or quit (`CommitReason.ProfileChoice` and `Debounce`).

### Debugging (step 5, document 17)
`IEventObserver` on every signal: development builds log each publication (signal, payload,
audience) under `Events`; `energy_changed` is muted. A release build pays one null check. The dev
panel lists subscribers per signal. A failing handler is logged with its owning type.

## Not built, on purpose
Each is a document item that costs more than it protects at this size. Revisit on the trigger.

| Item | Reason | Revisit when |
|---|---|---|
| Async save API (`LoadAsync`, `CommitAsync`, tokens) | The record is small and a synchronous write cannot be lost at suspend, which is the point of `CommitNow`. An async path would add a second way to write. | Saves get large, or cloud save arrives. |
| `ProfileData` tree type | The `Dictionary<string, object>` tree is engine free and tested with fixtures; a wrapper adds code and no safety. | A second serializer is needed. |
| `AudioCueDefinition`, `QualityTierDefinition`, `BuildConfig` | Cues are string constants checked by the content validator; there is one quality setting and one build. Assets with no content in them would be dead weight. | Designers need to tune cues, or a second quality tier exists. |
| `IContentProvider` and `ContentLease` | Content is reached from serialized references (decision 0002), and nothing is loaded or unloaded at run time. | Addressables are adopted. |
| `IWallet` | Coins are one number inside the profile, changed only by the repository (`0006`). A wallet type would hold the same number. | A second currency or a server balance. |
| `ComposeAsync` / `ComposeResult` | Compose is synchronous and cheap; the slow part, loading the scene, is already asynchronous in `SceneFlow` with a deadline. | A level needs asynchronous setup. |
| `IRemoteConfig.Get<T>(RemoteKey<T>)` | Only `GetInt` and `GetBool` are used, and the default config returns the fallback. | A real remote config is chosen. |
| Names: `EventSignal` for `Signal`, `ReadOnly` for `ReadOnlyNewerSchema`, `consent.json` for `consent.dat`, `JsonSettingsStore` for the PlayerPrefs store, `OpStatus` starting with `Failed` | The meaning is the same; `Failed` first makes the default value a failure rather than a success. | Never; the documents should follow the code. |
| Static diagnostics sink | Everything takes an injected `ILog`; the one allowed static would be the only mutable static in the project. | Logging is needed before composition. |
| Fakes for every port with fail, hang, late and cancel modes | Boot stages and the scene flow have those modes tested; the rest have none to fail. | A port gains a network or disk dependency. |

## Still to do on a phone
Android backup and restore of the profile, the release-build round trip of the JSON library under
IL2CPP, a kill-while-backgrounded test, and the suspend commit time.
