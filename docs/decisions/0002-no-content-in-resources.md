# 0002: no game content in Resources

- Date: 2026-12-15
- Status: done. Master Architecture 03 (asset organisation), 24, 15 and 38.4.

## Context
The game loaded its catalogue, text table, level prefabs, screen pictures and effect materials by
name from `Resources` folders (12 call sites). The architecture forbids this: content must be
reachable from references, so that nothing is included or loaded by accident.

## Decision
- The `Resources` folder is gone. Content moved with its `.meta` files, so nothing lost its id:
  `Data/Catalogue`, `Data/Levels`, `Data/Hazards`, `Data/Pickups`, `Data/Tuning`, `Data/Text`,
  `Prefabs/Levels`, `Art/UI`, `Art/Vfx`.
- `AppRoot` holds the references: `catalogue`, `texts`, the four screen pictures, the two effect
  materials and `buildStamp`. Screens get their pictures through `UiContext`; the effects get their
  materials through `RunRequest`.
- `LevelDefinition.prefab` replaces `prefabPath`. `GameCatalogue.Path` is removed.
- The build stamp (the commit a build was made from) is a tracked file, `Data/Build/stamp.txt`,
  holding `none`. `BuildScript` writes the commit there for the build and puts `none` back, so the
  file keeps its id and the scene reference stays valid.
- Editor tools and tests name paths through `Game.Editor.Build.ContentPaths`; the game never does.
- `ProjectTests.NoContentIsLoadedByName` fails on any `Resources` folder or any by-name load in
  runtime code. `AppSceneTests.EverythingTheGameReadsIsReachableFromTheRoot` fails on an empty
  reference.

## Still allowed
`Resources.UnloadUnusedAssets()` (releases assets after a level) and the engine's built-in font
(`Resources.GetBuiltinResource`) are not game content.

## Consequence to watch
Unity loads everything a direct reference points at together with its holder, so all five level
prefabs and their art are resident from the start, not only the level being played. Architecture
24 accepts this under a per-level budget and a residency report. **Neither exists yet and memory has
not been measured on the phone.** Trigger: if a measurement shows the budget exceeded, use one
carrier scene per level, then Addressables (architecture 25). Only the provider, the catalogue and
`LevelDefinition` change.

## Not done
`IContentProvider` and `ContentLease` (architecture 24) are not built. With direct references they
would only wrap a field read. Add them with the first on-demand mechanism.
