# Performance budgets and records

The numbers of MasterArchitecture 28, 27 and 29, kept where the build can point at them. Every row
is an **initial target that needs checking on the reference phone**; nothing here has been measured
on a phone yet (see Records below for the first run). Edit a number here only with a note in `docs/decisions/`.

## Budgets

| Metric | Low tier | Standard tier |
|---|---|---|
| Frame rate | 30 fps | 60 fps |
| Frame time p95 | 33.3 ms | 16.7 ms |
| Hitches over 50 ms in a run | 0 | 0 |
| Draw calls in play | 150 | 150 |
| Visible triangles with shadows | 120,000 | 200,000 |
| Live particles / systems | 600 / 20 | 600 / 20 |
| Process memory | 500 MB | 500 MB |
| Textures / audio | 100 MB / 15 MB | 100 MB / 15 MB |
| Transition peak / growth over ten restarts | 1.2x steady / 20 MB | same |
| Managed allocation per steady frame | 0 B | 0 B |
| Cold start to interactive | 6 s | 6 s |
| Level load / retry | 3 s / 3 s | 3 s / 3 s |
| Download | 150 MB | 150 MB |
| Save commit | 4 ms | 4 ms |

## How a record is made
1. Follow `docs/performance/README.md`: install a build on the reference phone (unplugged, fixed brightness, cooled first) and run `Tools/perf-run.ps1`.
2. Compare with the table above and with the last record. A change over 10 percent is looked at even
   inside the budget. Hitches over 50 ms and steady allocation block a release unless excepted below.

A record has the boot stage times, and per level: load seconds, frame count, p50, p95 and worst
frame, hitches, bytes allocated a frame and how the run ended. Then ten retry times and memory. Draw
calls, triangles and thermal decay are read from the profiler and the 20 minute soak, not from this
file.



## Records
| Record | Build | Phone | Tier / cap | Notes |
|---|---|---|---|---|
| `docs/performance-records/run-20261216-064124.json` (+ `.lines.txt`) | dev build of 2026-12-16 (uncommitted tree) | vivo 1902 | Standard / 30 | Phone on USB power, not unplugged. See the findings below. |

### Findings against the budgets (from that record)
- Frame time p95 is 33.2 ms on all five levels: it holds the 30 fps cap. Standard tier is chosen by the
  phone's numbers but runs capped at 30, so the Standard 60 fps / 16.7 ms row is **not met and not
  measured** (the cap, not the tier, limits it).
- Level load is 0.18 to 0.30 s and retry 0.17 to 0.22 s against a 3 s budget: **inside**. (A first record
  counted the three second countdown as load and wrongly showed 3.1 to 3.4 s; the run now stops the clock
  when the run is ready, before the countdown.)
- Cold start to the menu: 3.8 s (`PERF cold_start`) against 6 s: **inside**. This is the time to the menu;
  "interactive" with the consent answer given is not separated, so it is read as a lower bound.
- Two levels ended as "Recovering" in the scripted run (the bot did not finish them); the frame numbers
  are still valid but the outcome column is not a win or a loss.
- Memory reserved 281 MB, allocated 146 MB: inside 500 MB.
- Bytes per frame read 0 because the run does not sample it on the player; **not measured**.

No budget miss is known except the 60 fps row, which is not measured. No exception is needed yet.

## Milestone numbers for the Addressables triggers
See `docs/milestone-records.md`.

## Signed exceptions
None. An exception names the budget, the reason, an owner and an expiry date.
