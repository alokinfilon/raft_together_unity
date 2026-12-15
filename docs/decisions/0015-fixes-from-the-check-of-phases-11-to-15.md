# 0015: fixes from the check of development phases 011 to 015

- Date: 2026-12-15
- Status: written, **not yet compiled or run** (the editor was open on the project)

## Done
- `docs/events.md` (publishers, dispatch rules, order, audit); `ArchitectureTests.NoUnityEventAndPlainEventsOnlyWhereDevicesAreRead`; `RunEvents.DescribeSubscribers()` named in the leak test's failure message.
- `docs/test-procedures/D-04.md`, `D-08.md` (never run) and a draft `Tools/kill-during-commit.ps1` (never run).
- `docs/asset-id-register.md`, `docs/tuning-log.md`, `RegisterTests` (register equals catalogue, ids well formed, retired ids unused).
- `RemoteKeys` (load deadline, default 10, range 3–30) used by `AppRoot`, with `RemoteConfigTests`.
- `TextKeyTests` (every fixed key the code asks for is in the table; table keys well formed and unique).
- Prompt tests: two rapid requests show one popup then the other; the same question twice answers once.
- A profile with an id the catalogue no longer knows already round-trips (`SavingTests.UnknownFieldsSurviveBeingWrittenAgain` uses `level.gone`).

## Deliberately not built
- `StatePanel` and a UI prefab kit: no screen waits or comes up empty today; add with the first screen that does.
- `PseudoTextSource`: all text goes through one table and a key test; a pseudo-localisation decorator waits for a second language.
- `CommitStressDriver` inside the app: the kill test is a script plus a person (see D-04).
- Import presets as assets: `ImportRules` applies the same rules in code (see `folder-structure-deviations.md`).
- A pool census comparing scopes, leases and the live object count per signal beyond what `TenRunsDisposedLeaveNothingBehind` and `TenRetriesLeaveTheSameNumberOfObjects` check; there are no leases in this design (decision 0014).

## Open (phone, person or account)
Ten retries and memory growth on a phone; D-02 to D-09; the 20-of-20 kill run; viewing import results for banding; commit time on the reference phone; a signal published off the main thread is not caught (risk R-07).
