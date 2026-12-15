# Performance budgets and records

The numbers of MasterArchitecture 28, 27 and 29, kept where the build can point at them. Every row
is an **initial target that needs checking on the reference phone**; nothing here has been measured
on a phone yet. Edit a number here only with a note in `docs/decisions/`.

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
1. Install a QA build on the reference phone: unplugged, fixed brightness, cooled first.
2. Open the dev panel (the "dev" button) on the menu and press **performance run**.
3. Take the file from `performance/run-*.json` in the app's data folder and commit it under
   `docs/performance-records/` named with the build number.
4. Compare with the table above and with the last record. A change over 10 percent is looked at even
   inside the budget. Hitches over 50 ms and steady allocation block a release unless excepted below.

A record has the boot stage times, and per level: load seconds, frame count, p50, p95 and worst
frame, hitches, bytes allocated a frame and how the run ended. Then ten retry times and memory. Draw
calls, triangles and thermal decay are read from the profiler and the 20 minute soak, not from this
file.

## Records
None yet. The first one is due with the first device build.

## Milestone numbers for the Addressables triggers
See `docs/milestone-records.md`.

## Signed exceptions
None. An exception names the budget, the reason, an owner and an expiry date.
