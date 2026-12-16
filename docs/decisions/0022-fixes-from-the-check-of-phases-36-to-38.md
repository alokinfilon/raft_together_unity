# 0022 Fixes from the check of phases 36 to 38

Status: accepted. Phases 039 and 040 do not exist.

- Store text, declaration, rating answers, privacy page, support: drafted in `docs/store/`; every answer needing the owner, a lawyer or the console is marked pending.
- In-app links (privacy, support): text only until the privacy page address and a support address exist; nothing invented.
- Rollout rule reconciled: one halt number (99.5%), stages at least 2 days, fix forward.
- Release criteria written before a candidate exists.
- Remote configuration: none by default.
- Released ids and upgrade fixtures are checked by tests (`ReleasedIdValidator`, `ReleasedUpgradeTests`).
- `Tools/hotfix-branch.ps1` branches only from a release tag.
- Not done and cannot be by code: developer account, rating answers, legal review, hosting, support mailbox, closed test, any rollout.
