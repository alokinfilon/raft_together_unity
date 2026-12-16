# QA: how testing is done here (phase 33)

## Release owner
Who signs manual results: Dev A (assumed until the owner names someone else).

## Short release pass
D-01, D-02, D-03, D-06, D-08 (scripts in `docs/qa/scripts/`; D-08 in `docs/test-procedures/D-08.md`).

## Result sheet (one per build)
`docs/qa/results/<build>.md` with a table: build number, commit, device, OS, case id, pass / fail / blocked, issue link, tester, date.

## Triage
- **Blocker:** data loss, crash, privacy or child safety, cannot progress. No open blocker at a gate.
- **Major:** a rule or screen is wrong but the game can be finished.
- **Minor:** cosmetic or rare.

## Flaky tests
A test that fails and passes on the same code is fixed or removed within two working days, with an issue and an owner. It is never left red or retried silently. Record it in the issue and in `docs/qa/results/`.

## Automated suites
`Tools\test.ps1` runs EditMode then PlayMode (about 7 minutes at the last count). `TestIdCoverageTests` fails if a unit or game id in `docs/test-ids.md` loses its test. Duration is recorded in the test summary.

## Nightly device smoke
`Tools\smoke-device.ps1` (see its header). It has not run on a schedule yet; there is no runner.

## Other pages
`interruptions/`, `fault-cases.md`, `bug-template.md`, `power-audit.md`, `rules-enforcement.md`, `accessibility.md`, `gate-record.md`.
