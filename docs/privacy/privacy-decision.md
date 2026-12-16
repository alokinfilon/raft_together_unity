# Privacy decision (draft, not reviewed)

Status: **not reviewed, not decided.** Owner and legal adviser have not seen it.

## Current state
- Nothing is collected or sent. The consent screen is text only; its choices have no effect because there is no adapter behind them.
- Consent is a default-denied, per-category answer (analytics, crash reporting) kept on the device. The gate drops denied events and never replays them after a later grant (tests).
- A vendor that throws, or a flush that never ends, cannot stop the menu (tests).

## Proposal for the owner
- Keep the privacy screen text-only until a vendor is chosen. Add the choices (and withdrawal that closes the gate and asks the vendor to delete, if it can) in the same change that adds the adapter.
- No vendor is added before the vendor intake sheet is filled and reviewed.

## Decision
_Pending: owner initials and date._
