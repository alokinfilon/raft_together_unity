# How performance is measured

Phase 30. Everything here is read from the build on the reference phone (vivo 1902, Android 9, about
3.8 GB of memory, Standard tier by the phone's numbers, frame cap 30). A number from the editor is not a
record.

## Counters and what reads them

| What | Where it comes from | Kept in the record |
|---|---|---|
| Cold start | `PERF cold_start` line (time from process start to the menu) | `perf-lines.txt` beside the record |
| Boot stage times | `BootReport` | `bootStagesMs` |
| Level load, retry | `PERF level_load`, `PERF retry` lines; the scripted run times each | `loadSeconds`, `retrySeconds` |
| Frame time p50 / p95 / worst, hitches | `FrameMeter` during the scripted run (a bot plays each level) | per level |
| Allocation per frame | `Profiler.GetTotalAllocatedMemoryLong` over the run | `bytesPerFrame` |
| Memory | `Profiler.GetTotal*MemoryLong` at the start and end | `memoryMb` |
| Run ended how | the run result, or `failed: never became active, state S, phase P` when a level got stuck | `outcome` |
| Draw calls, triangles, thermal decay, memory snapshots | Unity profiler and Frame Debugger attached to the phone, and the 20 minute soak | **not in the file**; needs a person at the phone |

## Fixed conditions

Same phone, same build variant (`dev` for now; a QA build once there is a signing key), phone
unplugged from the charger if possible, brightness fixed, no other app open, cooled for ten minutes
after the last run, battery saver off, quality choice automatic. Write the exceptions to these in the
note next to the record.

## Making a record

```
.\Tools\build.ps1 -SkipTests                  # a dev build; the Unity editor must be closed
adb install -r Builds\raft-dev.apk
.\Tools\perf-run.ps1                          # starts the run on the phone, waits, pulls the record
.\Tools\perf-compare.ps1 -Baseline <old.json> -Candidate <new.json>
```

`perf-run.ps1` pushes a request file, starts the app, and waits for a new `run-*.json`. If none
arrives in time (cable pulled, crash, stuck level) it exits 1: a run that was cut short fails.
`perf-compare.ps1` compares per-level load seconds and p95, the average retry time and the memory
reserved at the end; anything more than 10 percent worse, or a level that did not finish, exits 1.
`Tools/fixtures/perf-baseline.json` and `perf-slowed.json` are a pair for checking the comparer:
comparing the first with the second must exit 1.

## Quality tiers

The numbers of each tier are authored data (`Data/Quality/tier_low.asset`, `tier_standard.asset`,
listed in the catalogue). Render scale, shadow distance, frame cap, particle share and the share of
instanced scenery drawn. No gameplay value may be in a tier (a test lists the allowed fields). A missing
or out-of-range definition is logged once and the built-in numbers are used; the start is never
blocked. Battery saver stays a frame cap of 30 whatever the tier.
