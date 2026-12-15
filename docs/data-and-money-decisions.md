# Data, advertising and money: what is decided and what is open

Records the state asked for by MasterArchitecture documents 30 to 33. Nothing here is legal advice.
Where a statement depends on law or store policy it is marked **to verify**.

## Decided now

| Question | Answer | Where it shows |
|---|---|---|
| Analytics vendor | none. `NullAnalytics` is the only adapter; nothing is sent | `Systems/Platform/NullServices.cs` |
| Advertising | not built: no SDK, port, placement, text key, profile field or run phase | `ReleaseGate`, `third-party-register.md` |
| Real-money purchases | not built: no billing library, permission, product id or price text | `ReleaseGate` |
| Crash reporting vendor | none. `NullCrashReporter` until one is approved; **blocks a public release** | `Core/Ports/Services.cs` |
| Networking, accounts, device ids | none; `Game.Net` is a reserved name only | `ReleaseGate` |
| Consent | default denied; analytics and crash reporting are separate categories | `ConsentService`, both gates |

## The coin wallet is not the currency document 32 means

Document 32 reserves an `IWallet` for a currency "if one is approved" and says none is. The project
has earned coins and a cosmetic shop (decision 0006). They are kept in the profile (`wallet.coins`),
written only by the profile repository, earned only by finishing levels, and **cannot be bought with
money**. No random item is sold for them. That is the "progression, not purchase" case of document 32,
so the rules for paid items do not apply. If real money is ever allowed to buy coins, everything under
"Entry criteria for a purchase" below applies first, and balances move to a server-checked record.

## Rules a result follows (documents 32 and 33)

- Every result carries a random 128-bit `RunId` and the level's stable id. The id is never sent.
- A result is counted once: `PlayerProfile.ApplyRun` refuses an id it remembers, and the list of
  remembered ids is kept in the save, so a result applied again after a restart is refused too.
- The list is bounded at 32 ids (`AppliedKept`), oldest dropped first. A result is applied once, at the
  end of its run, so an id older than 32 runs is not offered again; a later cloud save must not replay
  old results without a server check.
- **Merge rule for a later cloud save**: per level, the best time and best stars win; "completed"
  stays true; attempts add up; unlocked cosmetics are the union of both sides; coins are not merged
  from two devices without a server (they are not safe to add).
- The local checksum finds damage. It is not protection against editing and is not described as such.

## Entry criteria

None of these is met. Each needs a named owner and a date.

**Analytics vendor** (document 30): a named privacy owner; legal review for users under 13 in every
target market (**to verify**); a written inventory of every field, purpose, retention, processor and
deletion route; an SDK that can start late, never, and without identifiers; a network capture showing
nothing before consent; store data declarations and the privacy screen updated; size, memory and start
cost measured against `performance-budgets.md`; an entry in the third-party register and a removal procedure.

**Advertising** (document 31): an owner decision with placements and rewards; legal review of advertising
to this audience (**to verify**, with current family-programme rules); a parental gate; an SDK that waits
for consent; budgets measured again; a removal plan; store listing and rating updated. An ad never
appears during a run. If any item cannot be met, the answer is no ads.

**Purchases** (document 32): an owner decision with product list and prices; legal review for sales to
children (**to verify**); a parental gate; server verification staffed, or the single non-consumable
exception written as an accepted risk with an owner and a review date; a refund and lost-purchase
route; a save migration written and tested.

**Crash reporter** (document 34): vendor chosen with legal review; its own consent category (exists);
symbols archived for every build that leaves a developer machine and checked with a test crash. Whether
it may run before consent is resolved is **open, pending legal review**; until then it is not started.

## Open, and blocking

| Item | Blocks |
|---|---|
| Named privacy owner and legal adviser | every vendor |
| Target countries | consent design |
| Crash vendor | a public release |
| Monetization model (none, premium price, single unlock) | decided before external testing ends |

## Checks that run every time

`ReleaseGate` (menu **Raft > Check release gate**, and before every release build) stops on: a vendor or
network package, a package not in `third-party-register.md`, a plugin not in the register, a scene or
prefab that uses a development tool, a manifest permission, and forced internet access. After a release
build it opens the finished file and looks for the same things, for development tool names, and for
permissions. A network capture of a full session remains a manual step for each release.
