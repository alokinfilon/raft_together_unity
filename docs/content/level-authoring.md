# Authoring a level

A level is assets only. No script changes to add one.

## Make it
1. Menu **Raft > Levels > New level from the template** (or `LevelAuthoringTool.Create(id, name)`). It copies `Prefabs/Levels/_Template/level_template.prefab`, makes a `LevelDefinition` with the next free id `level.new.NN`, lists it last in the catalogue, and adds its name to `Data/Text/text.csv`.
2. Rename the id before the first release; **after a release an id never changes** and a removed id goes on the retired list (`LevelAuthoringTool.Remove(id, reserve: true)`).
3. The new level passes the validator as it stands (straight course, start, one checkpoint, one coin, finish, three waypoints). Move things, add hazards, then validate again.

## Rules while you build
- One unit is one metre. Keep the start, the finish and every checkpoint inside the play bounds.
- Zones are triggers with their own colliders; decoration (`SceneryPiece`) has **no** colliders.
- No camera, canvas, event system, audio source, service or `AppRoot` in a level prefab.
- Checkpoint indices go 0, 1, 2 in course order, each used once.
- A level with a finite attempt limit needs at least one checkpoint. A tutorial level has no attempt limit.
- **Camera corridor:** nothing tall along the waypoints. Keep scenery higher than 2.5 m at least 6 m away from the course; use low banks in narrow sections. The scene view draws the corridor (`CameraPreview`), and the validator warns about anything inside it.
- Write the difficulty targets on the definition (band 1 to 5, shortest and longest clean run in seconds, expected hits). The validator fails a level without them.
- One person edits one level prefab at a time; split big levels into nested pieces.

## Check it
- In the editor: `ContentChecks.All()` (the `TheContentIsSound` test) and `LevelValidator.Check`.
- From the command line: `Tools\validate-content.ps1` (every level, each problem led by the level id; exit 1 on an error) and it writes `Logs/residency.txt` (unique and shared assets per level, texture total against its budget).
- `Raft > Levels > Render thumbnails for levels without one` draws the picture for the level list. It needs a graphics device, so it does not run in a headless batch.

## Do not
- Do not re-run **Raft > Import levels from the Godot export**: it puts level 1 back on the testing tuning (3 attempts) and drops the tutorial tuning from the catalogue.
