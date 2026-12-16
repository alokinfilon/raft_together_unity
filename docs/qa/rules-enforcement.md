# What enforces each rule (phase 33.1)

A rule marked C (code), V (validator) or T (test) has a check, or is listed as debt. Checks run by `Tools\test.ps1`
unless noted. This is the table as of 2026-12-16; rows marked "debt" have no check yet.

| Rule | Check |
|---|---|
| R-01, R-02, R-04 assembly references | `ArchitectureTests` (asmdef expectations) |
| R-06 no static mutable state | `ArchitectureTests` (statics scan) |
| R-07 one wiring lookup, no scene searches | `ArchitectureTests` (banned calls) |
| R-13, R-14, R-15 time and holds | `LifecycleTests`, `MobileTests`, G-07, banned time-scale writes scan |
| R-16 frame cap, sleep, render scale only in `PlatformPolicy` | `ArchitectureTests`; `docs/qa/power-audit.md` |
| R-21, R-22 commit atomic, kill leaves a loadable profile | `SavingTests.AKillAtAnyStepLeavesTheOldOrTheNew`, D-03, D-04 (manual) |
| R-23 fixtures never edited | debt: no CI check that existing fixture files are unchanged |
| R-26, R-39 no test or dev content in release | `ReleaseGate` (artifact), `ReleaseSceneScan` (`DebugToolsTests`) |
| R-29 deadlines on queries and waits | `DiagnosticsTests`, `BootTests` |
| R-31 works offline and muted | D-01 (manual) |
| R-32, R-34 no auto-start entries, optional services only with consent | `ReleaseGate`, `DiagnosticsTests`, `MonetizationAbsenceTests` |
| R-33 no ad, billing or unapproved analytics library | `ReleaseGate`, `MonetizationAbsenceTests` |
| R-35 no identifiers in logs or reports | `DevToolsTests.AReportNamesNoFolder`, `AnalyticsEvent` field test |
| R-37 all player text is a key | `TextKeyTests` (keys, no literals, pseudo pass) |
| R-40 builds from script, clean tree | `BuildChecks`, `build.ps1` refusals |
| R-41 permissions and libraries registered | `ReleaseGate`, `AndroidConfigValidator` (`MobileTests`) |
| R-42 `Regression_<issueId>_<behaviour>` per fixed bug | review only; one example exists in `ReleaseGateTests` |
| Content ids, tiers, levels | `ContentChecks`, `RegisterTests`, `QualityTierTests`, `LevelPipelineTests` |
