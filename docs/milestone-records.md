# Milestone records for the Addressables triggers

MasterArchitecture 25 keeps Addressables out until one of three triggers fires. This file is where
the numbers are written at every milestone, even when nothing fires. A trigger that fires opens a
decision record in `docs/decisions/`.

| Trigger | Fires when | Measured by |
|---|---|---|
| T1 | download over 150 MB after compression | `Builds/size-log.csv`, written by every build |
| T2 | process memory over 500 MB, or textures over 100 MB, mostly from content not in use | Memory Profiler on the reference phone, in the menu and in a run; `docs/performance-records/` |
| T3 | content must change without an app release | a product decision |

What the boot scene keeps loaded is listed by the menu command **Raft / Report what the boot scene
keeps loaded**. Today the catalogue refers to every level, so all of them are resident for the whole
session. That is the cost of having no content provider, and T2 is where it would show.

| Milestone | Date | Download (T1) | Memory (T2) | Product need (T3) | Decision |
|---|---|---|---|---|---|
| Port complete, no device build yet | 2026-12-15 | not measured | not measured | none | keep direct references |

Update-after-launch cadence, live operations, a hosting provider and store delivery stay undecided
and are not needed: content ships in app updates.
