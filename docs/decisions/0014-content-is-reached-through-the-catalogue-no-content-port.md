# 0014: content is reached through the catalogue, with no content port or lease

- Date: 2026-12-15
- Status: done (a deviation from Development Phase 009 and documents 15 and 24)

## Context
Phase 009 asks for `IContentProvider`, `ContentLease` and `DirectContentProvider` so a level's assets can be leased, loaded under a deadline, and released, with G-10 proving that a failing or hanging provider ends at the menu.

## Decision
The game does not have them. Every level, raft and definition is referenced by the catalogue asset, which is loaded with the always-resident boot scene (decision 0002). A level prefab is instantiated from that reference by `RunComposer`; nothing is loaded by name, nothing is downloaded, and no asset load can fail or hang separately from the scene load.

## Consequences
- The only load that can fail or hang is the play scene. It already has a deadline, one result, and a late result is discarded and unloaded (tests listed in `test-ids.md`).
- Resident memory holds every level prefab; `docs/performance-records` and the residency report keep that visible.
- G-10 as written does not apply.

## Revisit when
Levels become too many or too large to keep resident, or levels are downloaded. Then add the port with a lease, a deadline and G-10, and move the prefab references out of the catalogue.
