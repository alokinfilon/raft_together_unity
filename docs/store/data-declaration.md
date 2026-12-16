# Store data declaration (draft, not reviewed, not legal advice)

Each answer cites its evidence. Rows marked "checked" are backed by existing tests (permissions allow-list, `MonetizationAbsenceTests`, register tests); a dedicated declaration test is not written.
Answers are for the current code. Anything that changes the build changes this page in the same commit. The store's own form and its wording: **verify the current console**, then copy these answers across.

| Key | Answer | Evidence | Checked |
|---|---|---|---|
| permissions | none | `Tools/allowlists/permissions.txt` is empty; the artifact inspection fails any permission | yes |
| network | the game does not use the network; no internet permission in a release build | `forceInternetPermission` is off; no network library | yes |
| advertising | none | no ad package; `MonetizationAbsenceTests` | yes |
| purchases | none; coins are earned in play and cannot be bought | decision 0019; `MonetizationAbsenceTests` | yes |
| analytics | none sent; the adapter is a null one | `NullAnalytics`; decision 0020 and `docs/privacy/data-inventory.md` | yes |
| crash reporting | none sent; the reporter is a null one (a vendor is not chosen) | `NullCrashReporter`; blocks external distribution until decided | yes |
| accounts and sign-in | none | no account code | no |
| data kept on the device | progress, settings, a consent answer | `docs/privacy/data-inventory.md` | no |
| backup | profile and settings travel with the platform backup; the consent answer, temporary files and quarantine do not | `AndroidConfigValidator`, decision 0008 | yes |
| third-party code | engine packages only (listed) | `docs/third-party-register.md` | yes |
| children | the audience answer is the owner's, with legal advice | `docs/store/audience-and-rating.md` | no |

Reviewer: _pending_. Date: _pending_.
