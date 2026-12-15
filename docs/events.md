# Events: who publishes, who listens, and the audit

An event states a past fact. A command asks for something and has one handler. Rule outcomes, grants, saves, phase changes and loads are calls; events only tell the others.

## Signals and their one publisher
Held by `ArchitectureTests.OnlyTheNamedPublisherPublishes` (a new signal fails until it is given an owner).

| Signal | Publisher | Listeners |
|---|---|---|
| `RunEvents.PhaseChanged` | `RunStateMachine` | run composition (input reset), HUD, feedback |
| `RunEvents.EnergyChanged` | `RunReferee`, only on a visible change | HUD |
| `RunEvents.HazardHit` / `CheckpointReached` / `PickupCollected` / `ActionUsed` | `RunReferee` | HUD, sound, haptics, camera, analytics |
| `RunEvents.RunFinished` | `RunReferee`, once per run | the app's result handler first, then the result screen, analytics |
| `AppEvents.AppStateChanged`, `LoadFailed` | `AppFlow` | router driver, platform policy, analytics |
| `AppEvents.LifecycleChanged`, `LowMemory` | `LifecycleRelay` | audio, memory responder |
| `AppEvents.PauseChanged` | `PauseService` | HUD, input reset |
| `AppEvents.ProfileSaved` | `ProfileRepository` | notices |
| `AppEvents.SettingsChanged`, consent `Changed` | `Stores.cs` | audio, platform policy, analytics gate |

## Dispatch rules
Synchronous on the main thread; order of subscription is never relied on; subscribing during a publish takes effect next time; a disposed handler is not called; a throwing handler is logged with the signal and the others run; nesting stops at depth 8; publishing on a disposed hub is ignored; with no observer a publish allocates nothing. All held by `EventTests`.

## Order inside a tick
The referee asks the machine for at most one transition (the machine publishes `PhaseChanged` inside that call), then publishes the domain facts. `RunComposer` subscribes the result handler before anything else. Suspend work is a direct ordered call from the app, then `LifecycleChanged` is published.

## Rules held by tests
- Every `Subscribe` result is kept (`EverySubscriptionHasAnOwner`).
- No `UnityEvent`; a plain C# `event` only in `DeviceControls` (`NoUnityEventAndPlainEventsOnlyWhereDevicesAreRead`).
- A leaked listener is named per signal: `RunEvents.DescribeSubscribers()` and `AppEvents.DescribeSubscribers()` are in the failure message of the ten-runs and ten-retries tests.

## Audit (answers as of 2026-12-15)
| Question | Answer |
|---|---|
| Does a rule outcome, grant, save, phase change or load happen only if someone listens? | No. The referee judges the same with nobody watching (`TheResultIsTheSameWithNobodyWatching`). |
| Is any signal named as an order ("Play", "Save")? | No: all names are past facts. |
| Is a continuous value published that should be polled? | No: energy is published only on a visible change; speed and pose are read. |
| Is any C# `event` used outside input? | No (test above). |
| Does anything besides the app's result handler change saved data on `RunFinished`? | Not found by reading the subscribers; the result handler applies the result and commits. A reference search is repeated at each phase check. |
| Is a publish from another thread caught? | Not yet: open, needs an observer assert (see `risk-register.md`). |
