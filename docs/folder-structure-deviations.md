# Folder structure: where the repository differs from documents 38 and 40

| Document says | Repository has | Why |
|---------------|----------------|-----|
| `Camera/` | `Cameras/` | plural kept from the first port |
| `Effects/` | `Vfx/` | shorter, same meaning |
| (nothing) | `Core/App/` | app-flow rules that need no engine live next to the other Core rules |
| bot source under `Bot/` | `Gameplay/Run/` (`BotIntentSource`) | it is an intent source stepped by the run ticker |
| `UI/`, `Boot/`, `DevTools/` with sub-folders | flat | small enough that sub-folders only hide files |
| null services under their own folder | `Systems/Platform/NullServices.cs` | they stand in for platform ports |
| validators under `Validation/` | `Editor/Build/` | they run only in the build |
| everything under `_Project` | `Assets/Plugins/Android/RaftBackup.androidlib` | Unity only merges Android libraries from `Assets/Plugins` (see third-party register) |

The folder tests (`EveryAssemblyIsCutAsDeclared` and the architecture tests) are the real rule;
names above are accepted differences, not open work.
