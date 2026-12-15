# 0008: fixes from the check of documents 10 to 14, and the choices kept on purpose

- Date: 2026-12-15
- Status: coded and covered by tests (see "Tests"). Not committed when written. The Android backup
  rules are not yet seen in a real Android build; check that the merged manifest carries them.

## What changed

| Document | Change |
|---|---|
| 11.4 | Every moving hazard has a kinematic `Rigidbody` on the moved transform (`RunMover.Moving`): no gravity, discrete detection. Made by `MoverBodies.Ensure`, which `LevelImporter` calls, so a re-import keeps it. Test: `EveryMovingHazardIsOnAKinematicBody`. |
| 14.2, 10.1 | `RunRules`, `StarTargets` and `LevelRecord` are immutable records (`init` only). A test that wants a variant writes `Rules() with { ... }`. `IsExternalInit` is a private stub in Core so records work there. |
| 12.1 | Scene components keep fields `[SerializeField] private _camelCase` and expose read-only properties. `[FormerlySerializedAs]` kept the old values; editor code sets fields through `Serialized.Set`. Test: `GameplayComponentsKeepTheirFieldsPrivate`. |
| 11.9 | `RunScope.Begin` throws and names what is missing if the ticker, intent, motor, level, energy or referee is not built yet. |
| 13.4 | `RunHost` logs how long each load or retry took (category Perf). |
| 14.3 | `GameCatalogue.retiredIds` lists ids that were taken out; `ContentChecks` fails if one is used again, so an old save never meets a new thing under an old id. |
| 14.9 | Android backup: `Assets/Plugins/Android/RaftBackup.androidlib` turns backup on for `profile.sav`, `profile.bak` and `settings.json` only. `consent.json` is not backed up, so a new phone asks again. Test: `TheBackupKeepsTheProfileAndLeavesConsentOut`. |
| 12.6 | `AppRoot` builds and wires; `AppPresenter` owns the reactions (screens, HUD, cover, sound, result). `AppRoot` went from about 590 to about 450 lines. |

## Tests added
`EntityIdsAreTheSameInEveryBuildOfALevel`, `TenRetriesLeaveTheSameNumberOfObjects`,
`APooledActorComesBackAsNew`, `APausedEngineFreezesTheRunClock`, `ARunThatIsNotWholeCannotBegin`.
Unknown level ids surviving a save and load were already covered by
`UnknownFieldsSurviveBeingWrittenAgain`.

## Choices kept on purpose
These differ from the master documents or look odd; they are decided, not forgotten.

- **Hazards are inline.** A hazard is a prefab child with a `HazardZone` and its definition, not
  a separate scene or pooled entity. Levels are small and authored by hand, and the importer
  checks them.
- **One `ContactZone` base class.** Hazard, pickup, checkpoint and finish share it for the id and
  the layer. Splitting it into interfaces would add files and no behaviour.
- **The raft receives the trigger callback.** Unity sends trigger events to the body that moves,
  and the raft is the only moving body that cares; the zones stay passive and are looked up by
  entity id.
- **Settings are JSON, not a Unity `PlayerPrefs`.** One file, versioned, easy to back up and to
  test without the engine.
- **ScriptableObject definitions keep public fields.** They are data assets edited in the
  inspector, not scene components. Revisit with document 15.
- **Run-time UI keeps its own fields.** Components made in code are not serialized.
- **Timers count ticks, not seconds.** A pause stops the engine, so no timer needs a pause flag.

## Not done
- Online play. Nothing here depends on it, and nothing blocks it.
- A look at the game with graphics, on a phone.
