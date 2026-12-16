# External test readiness gate (phase 33.6)

Status: **not passed, not reviewed.** Passing means the product is technically ready to be prepared for outside testers;
no build goes to anyone outside the team before the artifact gate (034), final id and signing (035), listing and legal review (036).

| Item | State on 2026-12-16 |
|---|---|
| Consent behaviour as decided | default denied, tested; privacy decision pending (`docs/privacy/`) |
| Crash reporter status | none (a null reporter); blocks external distribution |
| Symbols for the crash reporter | n/a (no vendor) |
| Two tiers | defined, validated, applied; measured on one phone only |
| Suites green | EditMode and PlayMode green at the last run |
| Accessibility and pseudo passes | not run |
| Open blockers | none recorded; the manual D-cases have not been run |
| Three green nightly runs and one proven alert | no runner exists |
| Owner review and date | pending |
