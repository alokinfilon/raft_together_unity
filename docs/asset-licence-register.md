# Asset licence register

Every picture, model and sound under `Assets/_Project/Art` is accounted for here by folder. A test
fails when a file sits under a folder that is not listed, so a new asset cannot arrive with no
source and no licence. The package register is `docs/third-party-register.md`.

The "Licence" column says **owner to confirm** where the origin is known but the licence terms
are not recorded anywhere in the repository. Those rows must be settled before a public release.

| Folder | Source | Licence | Notes |
|---|---|---|---|
| `Assets/_Project/Art/Characters` | taken from the Godot version of this game (tag `godot-final`) | owner to confirm | bear and raft models and their textures |
| `Assets/_Project/Art/Levels` | exported from the Godot version of this game by `Tools/export_levels.gd` and `Tools/convert_glb.py` | owner to confirm | level meshes, materials and textures |
| `Assets/_Project/Art/UI` | taken from, or drawn for, this project; origin not recorded | owner to confirm | backdrop, marks, level thumbnails |
| `Assets/_Project/Art/Sky` | origin not recorded | owner to confirm | sky picture |
| `Assets/_Project/Art/Vfx` | origin not recorded | owner to confirm | particle and ripple pictures |
| `Assets/_Project/Art/Water` | origin not recorded | owner to confirm | water pictures |

Sounds are made in code at start (`Systems/Audio/SoundBank.cs`); there are no sound files.
Materials and shaders under `Art/Materials` and `Art/Shaders` are written for this project.
