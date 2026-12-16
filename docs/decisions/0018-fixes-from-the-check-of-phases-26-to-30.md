# 0018 — Fixes from the check of phases 26 to 30

Status: accepted. Date: 2026-12-16. Tests: EditMode 417/417, PlayMode 102/102.

## What changed
- **Performance (30):** `PerfSupport` (development builds) writes `PERF cold_start / level_load / retry` lines to the log and to `performance/perf-lines.txt` (this phone hides the app's own log lines in logcat), and starts the scripted run when a request file is pushed; a level that never becomes active now writes a failed record naming the state and phase; `Tools/perf-run.ps1` (push, start, wait, pull; exits 1 when no record arrives) and `Tools/perf-compare.ps1` (per-level load and p95, retry average, memory; 10 percent; exit 1), with a baseline/slowed pair in `Tools/fixtures/`; `docs/performance/README.md`; first record from the reference phone in `docs/performance-records/` with findings in `docs/performance-budgets.md`.
- **Quality tiers (30):** `QualityTierDefinition` assets `tier.low` and `tier.standard` in `Data/Quality`, listed in the catalogue (`_tiers`); `QualityTier` can be built from data and has `DecorationDensity`; `TierSource` hands the policy the data and falls back to the built-in numbers with one warning per level; `QualityTierValidator` runs inside the content checks; scenery pieces draw only the density share of their instanced models.
- **Progression (26):** a level with a finished record stays open; `AppFlow.PlayLevel` refuses a locked or unknown id with a logged warning (`CanPlay`); development builds may start a locked level through `DevAccess.PlayAnyLevel` (the dev panel and the performance run set it), never an unknown id; `ProfileCheats` writes wins through `ApplyRunResult` with new run ids; dev panel button "reset progress".
- **Analytics (29):** tests for an exact win, denied consent, and a hanging adapter; draft data inventory, privacy decision and vendor intake sheet under `docs/privacy/`, all marked not reviewed.
- **Economy and ads (27, 28):** decision records 0019 and 0020 (default: none, owner answer pending); `MonetizationAbsenceTests` (packages, lock file, register, plugins, engine services, types, text keys, with a temporary-key check).

## Decisions and deviations
- **Quality tier definitions live in `Game.Gameplay/Content`, not `Game.Systems`**, because the catalogue is in Gameplay and Gameplay only references Core. The policy that applies them is in Boot.
- **Decoration density thins only instanced scenery**, by keeping an even spread; solid pieces and gameplay objects are never thinned.
- **Cosmetics are not granted by level records** (they are bought with earned coins, decision 0006), so the reconcile-on-menu step of phase 26 is not built. Risk R-10.
- **The performance run holds a Standard-tier phone to 30 fps**, so the 60 fps row is not measured (risk R-11). A first record had counted the countdown as load time and showed a false miss; the run now stops the clock at the ready run, and the first record kept is the corrected one.

## Not done, and why
- Memory snapshots, Frame Debugger views, draw call and triangle counts, the 20 minute soak, Addressables T1/T2 numbers and a size report need a person at the profiler.
- A record from an unplugged phone, and a QA build (needs the signing key).
- Owner answers on currency, sales and ads; privacy owner and legal adviser; crash vendor; the network observation (D-12); the screen walks.
