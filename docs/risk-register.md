# Risk register (risks and debt)

One line each. Status is open unless stated. Review it at every milestone.

| Id | Kind | What | Why it is open | Who / when |
|----|------|------|----------------|------------|
| R-01 | risk | Nothing has been measured on the reference phone yet (vivo 1902, Android 9, 3.8 GB) (frame time, memory, heat, battery); numbers in `performance-budgets.md` are editor-only | phone is connected; needs a build and a run | next |
| R-02 | risk | The real `.aab` has never gone through `ReleaseGate.Artifact` | No signing key and no first real build; first run may add engine permissions or components that need a deliberate allow-list decision | first release build |
| R-03 | risk | Android backup and restore, and the IL2CPP round trip, untested on a device | needs a device | before first store upload |
| R-04 | risk | Target API level is "auto highest"; application id is the placeholder `com.example.raft` | store account and final id not chosen | owner |
| R-05 | risk | Signing key not created; builds are debug-signed and must not be handed out | see `docs/signing-key-handling.md` | owner |
| R-06 | risk | No CI run has ever happened; the workflow file is a draft | no runner machine | owner |
| D-01 | debt | `AppRoot` (about 550 lines) and `DevPanel` (about 425 lines) are long | split judged later than the rules; see `docs/exceptions.md` | next milestone |
| D-02 | debt | Folder names differ a little from document 38 | listed in `docs/folder-structure-deviations.md` | accepted |
| D-03 | debt | Online play deferred (no network port, no server) | by decision | later |
| R-07 | risk | A signal published from a background thread is not caught | needs an observer thread assert | next milestone |
| R-08 | risk | Tutorial, camera and difficulty values were set so the bot passes; no new player or phone has tried them | run the five-player session and the comfort check; change the asset values, not the code | next |
| R-09 | risk | `Raft > Import levels from the Godot export` puts level 1 back on `tuning.testing` and drops the tutorial tuning | do not run it, or move the overlay into the importer | before any re-import |
| R-10 | risk | cosmetics are bought with earned coins (decision 0006), not granted by level records as phase 26 describes, so there is no reconcile-on-menu step for cosmetics | keep; revisit if cosmetics ever become level rewards | owner decision on rewards |
| R-11 | risk | the performance run holds a Standard-tier phone to a 30 fps cap, so the 60 fps row of the Standard budget is not measured; the first record (load 0.2 s, retry 0.2 s, cold start 3.8 s to the menu, p95 33.2 ms, memory 281 MB) is inside the other budgets | decide whether Standard should run at 60 on this phone, then measure unplugged | before a release |
