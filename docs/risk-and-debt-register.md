# Risk and debt register

One line each. Status is open unless stated. Review it at every milestone.

| Id | Kind | What | Why it is open | Who / when |
|----|------|------|----------------|------------|
| R-01 | risk | Nothing has been measured on a phone (frame time, memory, heat, battery) | No reference phone yet; numbers in `performance-budgets.md` are editor-only | owner picks the phone |
| R-02 | risk | The real `.aab` has never gone through `ReleaseGate.Artifact` | No signing key and no first real build; first run may add engine permissions or components that need a deliberate allow-list decision | first release build |
| R-03 | risk | Android backup and restore, and the IL2CPP round trip, untested on a device | needs a device | before first store upload |
| R-04 | risk | Target API level is "auto highest"; application id is the placeholder `com.example.raft` | store account and final id not chosen | owner |
| R-05 | risk | Signing key not created; builds are debug-signed and must not be handed out | see `docs/signing-key-handling.md` | owner |
| R-06 | risk | No CI run has ever happened; the workflow file is a draft | no runner machine | owner |
| D-01 | debt | `AppRoot` (about 550 lines) and `DevPanel` (about 425 lines) are long | split judged later than the rules; see `docs/exceptions.md` | next milestone |
| D-02 | debt | Folder names differ a little from document 38 | listed in `docs/folder-structure-deviations.md` | accepted |
| D-03 | debt | Online play deferred (no network port, no server) | by decision | later |
