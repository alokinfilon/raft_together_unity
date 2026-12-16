# Save compatibility

- Every released save format has a fixture in `Assets/_Project/Tests/EditMode/Fixtures/` and its hash in `fixtures.sha256`; fixtures are never edited, only added.
- `ReleasedUpgradeTests`: each fixture loads at the current schema, writes back, and keeps unknown level and cosmetic ids.
- A schema change needs a migration, a new fixture of the previous format kept, and a test id.
- Backup rules: `docs/decisions/0008-*`. Restore across versions follows the same loader.
