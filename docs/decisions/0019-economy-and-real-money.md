# 0019 — Economy and real money (phase 27)

Status: **not decided. Default: none.** Date of this record: 2026-12-16. Owner initials: _pending_ (the owner has not answered). Revisit: before any public release, or when the owner asks.

## Context
The project has earned coins and a cosmetic shop that spends them (decision 0006, `docs/data-and-money-decisions.md`). Coins come only from finishing levels and cannot be bought with money. Document 32 reserves a currency "if one is approved"; none is.

## Options
1. Nothing: coins stay earned-only; no store, no price, no purchase. **(the default today)**
2. An earned-only currency as it is now, written only by the profile repository.
3. One non-consumable unlock (for example removing a limit), with the entry criteria below.
4. Wider sales (bundles, timed offers).
5. A premium price for the app.

## Decision
No answer from the owner yet, so the record is **default: none**: no billing library, no `IWallet`, no store type, no price or purchase text, no permission, no product id. `MonetizationAbsenceTests` fails if any appears.

## Consequences
- A later "yes" needs a new record that supersedes this one, with every entry criterion of phase 27 recorded first (server verification or the accepted single-unlock exception with owner and review date, store account, tax and refund route, privacy and legal review) and a new plan and estimate.
- The absence test is changed in the same commit as that record, not before.

## Needs a person
Owner answer: currency or sales? Initials and date to be added by the owner.
