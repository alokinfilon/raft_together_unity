# Interruption results

No sheet has been filled by a person yet. Automated results:

- `MobileTests` (EditMode): every sequence of up to five lifecycle signals ends with no hold and the engine
  running, in and out of a run; leaving during a load keeps the ready run paused and shows Pause on return.
- `LifecycleTests`, `InputLifecycleTests`: ordering, duplicates, held thrust released.
- Device runs with `Tools\lifecycle-kill.ps1` are listed below when they are made.

## Device runs with `Tools\lifecycle-kill.ps1` (2026-12-16, vivo 1902, Android 9, dev build, USB powered)
- **trim** (`am send-trim-memory RUNNING_CRITICAL`, 2 rounds): the app stayed alive (same process) and wrote `PERF low_memory`: the signal does reach `Application.lowMemory` on this phone.
- **background** (home, 3 s, return, 2 rounds): the app stayed alive; suspend took 86.5 ms the first time and 2 to 5 ms after, under the 100 ms target (first suspend includes the first save).
- **kill** (`am kill` from the background, restart, 2 rounds): the app restarted to the menu each time (cold start 2.9 s); the profile loaded.
These cover only the scripted rows; the sheet in `README.md` has not been filled by a person.
