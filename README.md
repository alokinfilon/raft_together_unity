# Raft game (Unity)

Unity 6000.3.30f1, URP, Android. A port of the Godot version (tag `godot-final` in `raft_together`),
offline first; multiplayer and ads come later.

- Open this folder in Unity Hub.
- Tests: close the editor, then run `.\Tools\test.ps1`.
- Build: close the editor, then run `.\Tools\build.ps1`.
- Install: `adb install -r Builds\raft-dev.apk`
- Drive the raft: open `Assets/_Project/Scenes/Play.unity` and press Play. A/D or arrows move the
  rider, W or Space pushes; on a phone use the on-screen buttons.
- `Raft > Build raft and test course` in the editor remakes the raft prefab and that scene.
