# Interruption sheet (phase 31)

One copy per build and device. Fill in the build number, the phone, the OS version and the date. Mark each
cell pass, fail or n/a; every failure becomes an issue, and a regression test where it is a rule, save or
state bug (R-42). Nothing here has been run by a person yet.

Places: **Menu · Countdown · Active · Recovering · Result · Loading**

| Interruption | Menu | Countdown | Active | Recovering | Result | Loading | What must be true |
|---|---|---|---|---|---|---|---|
| Phone call | | | | | | | the run is paused; no time passes; thrust is released |
| Alarm or notification shade | | | | | | | paused or soft-interrupted; back to Pause, not mid-run |
| Home, then back | | | | | | | save committed on leaving; Pause shows on return |
| Recents, then back | | | | | | | the same |
| System dialog (volume, permissions) | | | | | | | soft interrupt only; no double commit |
| Screen lock, then unlock | | | | | | | the countdown does not advance while locked |
| Headphones or Bluetooth connected or removed | | | | | | | sound continues or resumes at the right volume |
| Swipe-away kill, then start | | | | | | | the profile loads; no run is restored |
| Airplane mode on and off | | | | | | | nothing changes (offline game) |
| "Don't keep activities" on | | | | | | | the app restarts cleanly from the menu |
| Split screen and rotate | | | | | | | the layout refits; nothing is stuck paused |

## Helpers
- `Tools\lifecycle-kill.ps1 -Mode background|kill|trim|rotate -Repeat 20` runs the repeatable ones on a connected phone.
- Memory trim: `adb shell am send-trim-memory <pid> RUNNING_CRITICAL`. In a dev build the app writes
  `PERF low_memory` to `performance/perf-lines.txt` when it arrives. If the line is missing the signal did not
  reach `Application.lowMemory` on that phone; record that as "not reproducible".
- Suspend time: `PERF suspend ms=` lines in the same file; the target is under 100 ms (budget in `AppRoot.SuspendBudgetMs`).
- Backup: `Tools\backup-restore.ps1` (D-10).

## Results so far (scripted rows only)
See `docs/qa/interruptions/results.md`.
