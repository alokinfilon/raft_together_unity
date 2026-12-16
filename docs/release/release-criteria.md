# Release criteria (signed before the first stage, per release)

Written before the candidate is seen, so the numbers are not bent to fit it. Values marked * are assumptions to confirm.

| Criterion | Threshold | Source |
|---|---|---|
| Automated tests | all pass on the candidate commit | `Tools/test.ps1` |
| Release gate (artifact inspection, allow-lists, identity) | pass | `Tools/inspect.ps1`, `Tools/archive.ps1` |
| Device checks D-01..D-12 on the candidate | all done or listed as accepted risk with a name | `docs/qa/` |
| Performance record against budgets | within `docs/performance-budgets.md` | `Tools/perf-compare.ps1` |
| Crash-free sessions per stage | >= 99.5%* | store console |
| Minimum sessions to read a stage | pending (decide after the first stage shows the volume) | |
| Stage length | >= 2 days* | |
| Save loss | zero reports | support mailbox |
| Closed test | the store's tester and duration requirement, figures **verified** by the owner | `docs/store/console-and-account.md` |
| Crash vendor decided | yes, or a written decision to ship with console data only | decision record |
| Store, privacy, rating | `docs/store/*` signed | owner and legal |

Result: not evaluated (no candidate exists). Sign-off per release: `docs/release/<version>/sign-off.md`, with name and date.
