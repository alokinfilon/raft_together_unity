# Exceptions to the rules

An exception is allowed only if written here with a reason, an owner and a date to look again.

| Rule | Exception | Reason | Look again |
|------|-----------|--------|------------|
| File length guideline (about 400 lines) | `AppRoot` 547, `DevPanel` 425 | `AppRoot` is the one composition root; splitting it now would move wiring around without removing any dependency. `DevPanel` is dev-only and not shipped. | next milestone |
| No statics | `Core/Common/Diagnostics.cs` | the one place a log sink can be reached from code with no owner (Core has no engine) | permanent, enforced by `ArchitectureTests` |
| `UnityEngine.Random` banned in rules code | `VfxDirector` | cosmetic only; never touches a rule or a replay | permanent |
| Folder names of document 38 | see `docs/folder-structure-deviations.md` | | accepted |
