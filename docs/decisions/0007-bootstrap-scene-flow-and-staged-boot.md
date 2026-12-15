# 0007: persistent bootstrap, scene flow and staged boot

- Date: 2026-12-15
- Status: built and tested (EditMode 156, PlayMode 64, all passing; commit `0c681d0`). Not yet
  seen in a running game with graphics: check the menu camera, the sky in the play scene and the
  feel of a load by eye.

Closes the largest gaps found when documents 05 to 09 were checked against the code. The
project owner asked for them to be fixed so online play can be added later on a sound base.

## Scenes (document 09)
- `Bootstrap.unity` (build index 0) is always loaded. It holds `AppRoot`, which builds the
  screens, the event system and the audio voices, plus a menu camera that carries the only
  audio listener.
- `Play.unity` holds a camera with `FollowCamera`, the sky, an empty `LevelSlot` and one
  `PlaySceneAnchor`. It is loaded additively when a run starts and unloaded at home. A retry or
  "next" keeps it. Nothing else may be in it (`PlaySceneRules`, checked on every load and by a
  test).
- Level and raft are made in the play scene, which is the active scene while it is there; the
  menu camera is off while it is.
- `BootLoader` is removed. The editor hook `PlayAnyScene` loads Bootstrap beside the play scene
  when that scene is opened alone.

## Scene flow (documents 06, 09)
- `ISceneFlow`/`SceneFlow` (Boot) are the only callers of the scene manager (`ArchitectureTests`).
  Scenes are loaded by name; nothing routes by build index.
- One request at a time: while one runs, another is answered `OpStatus.Unavailable`.
- `RunHost` gives each load a ticket. A load that is given up on (deadline, cancel, home) and
  answers later is discarded. Going home waits for a late load to end before unloading.
- `IRunHost.Unload` now takes a completion callback; `AppFlow` stays in `Unloading` (with the
  `Loading` pause hold) until the scene is gone, then moves to `Menu`. A failed load also passes
  through `Unloading`, so it cannot be cancelled twice.
- The load deadline is 10 seconds, as the document says (it was 20). It now includes the scene
  load, so it may be tight on a slow phone: raise `RunHost.loadDeadlineSeconds` if so.

## Staged boot (document 05)
- `BootSequence` runs `IBootStage`s in order, each with a real-time deadline. An optional stage
  that fails or hangs is replaced by its fallback; a required one ends the start. Every stage's
  outcome and duration are logged.
- Eight stages: diagnostics, shell (required), settings, platform, profile (required), consent,
  services, lifecycle. `AppRoot.Compose` only wires objects; reading and writing happen in stages.
  The document lists ten; the missing two (content and audio) have nothing that can fail yet.
- A failed required stage shows the error panel; "Try again" runs the sequence again.
- `AppScope` holds the cancellation token and the things the application owns; it is cancelled
  on quit and disposes in reverse order.
- Consent is read before the services. Analytics sits behind `ConsentGatedAnalytics`; with no
  consent, or no real adapter, nothing leaves the device. `NullAnalytics`, `NullCrashReporter`
  and `DefaultRemoteConfig` stand in until real adapters exist.
- `DevAccess.Wrap<TPort>` wraps any port; registering after the root has composed throws.

## Not done
| Item | Why |
|---|---|
| `IContentProvider` and `ContentLease` | Content is referenced directly from the catalogue (0002); every level prefab stays in memory. Add when levels are too many for that |
| `async`/`Task` through `AppFlow` | `AppFlow` keeps callbacks (`IRunHost`); `SceneFlow` and `RunHost` use `Task` inside |
| `RunComposer.ComposeAsync` | Composition is still one synchronous step after a frame |
| Log flush on suspend; save on `Interrupted` | Not built; Background still saves |
| Shell and error panel baked into the scene | They are built at run time by `AppRoot` |
| `PlayerPrefs` settings; `IPauseService`, `IProfileRepository`, `IWallet`; immutable `RunRules` | See 0004 |
| Post step of the tick as a `WaitForFixedUpdate` coroutine (07) | The referee still judges tick N at the start of tick N+1 (same result, other mechanism) |
| Per-object `Update` in `Spinner` and a few view scripts (07, D22-2) | Looks only; move to one driver or a shader |
| Tests: ordering probe, 30 against 60 fps, zero allocation, ten-retry stability | Not written |
