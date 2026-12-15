# Raft game (Unity)

Unity 6000.3.30f1, URP, Android. A port of the Godot version (tag `godot-final` in `raft_together`),
offline first; multiplayer and ads come later.

- Open this folder in Unity Hub.
- Tests: close the editor, then run `.\Tools\test.ps1`.
- Build: close the editor, then run `.\Tools\build.ps1`. It runs the tests first and makes the
  development build. `-Variant qa` or `-Variant release` (with `-Version 0.2.0 -BuildNumber 2`)
  need a committed tree. None may be published yet: all are signed with the debug key.
- Install: `adb install -r Builds\raft-dev.apk`
- Play: open `Assets/_Project/Scenes/Play.unity` and press Play. The game starts at the home screen.
  A/D or arrows move the rider, W or Space pushes, E boosts, Esc is back or pause (the Android back
  gesture does the same). On a phone use the on-screen buttons.
- Progress and settings are kept in Unity's persistent data folder for this game. Settings > Erase
  progress starts again.

## Levels

Five levels (Practice River 1 to 3, Wheel Demo, Swing Demo). Their prefabs and definitions are made
from the Godot project, not by hand, so changes made to them here are lost on the next import.

1. Export from Godot (only reads that project; run it with a window, or the scenery is lost):
   `godot --path ..\raft_together --script <this folder>\Tools\export_levels.gd -- <this folder>\Tools\godot-export`
2. In Unity: `Raft > Import levels from the Godot export`.

`Raft > Build raft, levels and play scene` does the import and also remakes the raft and the scene.

The river scenery comes across with the levels. All sounds are made in code
(`Scripts/Systems/Audio/SoundBank.cs`), so there are no sound files.

## Developer tools and checks

In the editor and in dev and qa builds, the `dev` button at the top (F10 on a computer) pauses the
game and offers cheats (win, lose, hit, pickup and so on), a jump to any level, a text report
(written to `reports` in the data folder) and, on the menu, the save tools. A readout at the top
right shows frame rate, slowest frame and raft speed. A release build has none of this
(`Scripts/DevTools`, built only with the `GAME_DEV` define).

Stars, coins and the shop: a win earns up to three stars and coins; coins buy colours and hats
in the Shop on the home screen. Three crew mates ride with the player unless turned off in
Settings (decision 0006).

`Raft > Check content` looks for broken levels, definitions and shop items. The tests run the same checks, and
also check the phone settings and which assemblies may use which.
