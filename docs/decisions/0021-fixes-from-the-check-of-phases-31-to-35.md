# 0021 — Fixes from the check of phases 31 to 35

Status: accepted. Date: 2026-12-16. Tests: EditMode 449/449, PlayMode 104/104. On the phone: smoke script, trim, background and kill runs passed (docs/qa/interruptions/results.md).

## What changed
- **Mobile (31):** a test of every lifecycle signal sequence (up to five long), in and out of a run; leaving while a level loads; suspend time measured and logged (budget 100 ms, `PERF suspend` line in dev builds); `PERF low_memory` line when the system trims memory; device tier exceptions as catalogue data with a validator (empty: no phone has been measured wrongly tiered); `AndroidConfigValidator` for the backup rules; `Tools/lifecycle-kill.ps1` and `Tools/backup-restore.ps1`; interruption sheet, power audit, low-memory method under `docs/qa/`.
- **Debug tools (32):** overlay lines for p95, hitches, bytes per frame and tier; the report gains p95, tier reason, armed faults and keeps ten files; more save faults (writes fail, unreadable, truncated now really half a file); "FAULTS ARMED" line and "clear armed faults"; "pseudo text" switch; `ReleaseSceneScan` in the release gate; fault-case procedure and bug template.
- **Testing (33):** `TestIdCoverageTests` and a complete U-01..U-18 and G-01..G-16 list; no literal player text test; `PseudoLocale`; unused-key report; `Tools/smoke-device.ps1`; manual scripts D-01..D-12, device matrix, triage, flaky policy, rule-enforcement table, accessibility checklist and gate record under `docs/qa/`.
- **Build (34):** build number must exceed the last (archive index); signed expiring exceptions file; dated thresholds; `BuildIdentity`; version and commit shown on the settings screen; `InspectionRuleTests` (seeded violations); `Tools/inspect.ps1`, `selftest.ps1`, `archive.ps1`, `bundle-to-apks.ps1`, `symbolicate.ps1`; `docs/build/`.
- **Release (35):** `ReleaseIdentityTests`, `-raftUpload` refusal, `docs/release/` (identity record, key procedure, verification log, first manifest review).

## Deviations
- **No separate `DebugMenu`, `PerfOverlay`, `EventInspector`, `LogConsole` classes:** `DevPanel` already provides the menu (button or three-finger hold), the live readout, the event list and the log console. Splitting it would move code without adding a capability. A file-length exception for `DevPanel` is already in `docs/exceptions.md`.
- **No content-provider fault:** there is no content port (decision 0014).
- **No `BuildConfig` asset per variant:** the commit stamp asset and the player settings carry version, code and commit; the variant table is `BuildIdentity`.
- **Device exceptions live in the catalogue**, not in a separate asset, so no scene edit is needed.
- **Upload signing is not wired in code:** how to give Unity the key without writing a password into project settings is unverified, and no key exists.

## Not done, and why
- Everything that needs a person, a phone matrix, a runner or an owner decision: the interruption sheet, the D-cases, the 20 minute soak and battery baseline, accessibility pass, playtest, gate signature, CI runs, symbolicated crash, clean-build comparison, title, id, upload key, store requirement checks, final icons, release candidate.
- The ten fault cases on the phone by Dev B.
