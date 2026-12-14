# Raft game (Unity)

Unity 6000.3.30f1, URP, Android. A port of the Godot version (tag `godot-final` in `raft_together`),
offline first; multiplayer and ads come later.

- Open this folder in Unity Hub.
- Tests: close the editor, then run `.\Tools\test.ps1`.
- Build: close the editor, then run `.\Tools\build.ps1`.
- Install: `adb install -r Builds\raft-dev.apk`
- Play: open `Assets/_Project/Scenes/Play.unity`, press Play and pick a level. A/D or arrows move the
  rider, W or Space pushes; on a phone use the on-screen buttons. The level list and readout are
  temporary, until the real screens are ported.

## Levels

Five levels (Practice River 1 to 3, Wheel Demo, Swing Demo). Their prefabs and definitions are made
from the Godot project, not by hand, so changes made to them here are lost on the next import.

1. Export from Godot (only reads that project):
   `godot --headless --path ..\raft_together --script <this folder>\Tools\export_levels.gd -- <this folder>\Tools\godot-export`
2. In Unity: `Raft > Import levels from the Godot export`.

`Raft > Build raft, levels and play scene` does the import and also remakes the raft and the scene.

The river scenery is not ported yet.
