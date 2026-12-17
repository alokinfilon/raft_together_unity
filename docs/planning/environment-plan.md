# Environment plan: new surroundings from four Asset Store packs

Status: **draft for the owner's review. Nothing is imported and no level is changed.**
Written from a read of the four `.unitypackage` file lists (not opened in Unity) and of the project's asset rules.

## 1. Rule for this work

The levels that exist today (`level.greybox.01..03`, `level.demo.swing`, `level.demo.wheel`) are **not edited, moved, renamed or removed**. The new environment is built as separate copies, kept out of the catalogue, so the two can be compared later. Old levels are changed only after the owner picks a winner (step 8).

## 2. What was downloaded

| # | Package | Download | Prefabs | Notes |
|---|---|---|---|---|
| 1 | 3D Nature Assets Pack Lite (Altongames) | 314 MB | 14 | trees, bushes, logs, grass, mushroom, apple, dandelion; 34 textures |
| 2 | Ultimate Nature Starter (Innerverse Interactive) | 172 MB | 27 | firs, forest rocks, river rocks, cliffs, mountain, logs, flowers, grass, **water**, terrain; ships its own URP settings and a `manifest.json` |
| 3 | Stylized Low Poly Village Nature (Ninfea LM) | 83 MB | 267 | 24 trees (pink, violet, dry, pine, billboards), bushes, grass, flowers, rocks, leaf effects, campfire, water and fire shader graphs, boundary fog, **a village kit** (architecture 69, props 66, seashore 21, structures 19) |
| 4 | Low Poly Environment Nature Free (Polytope Studio) | 54 MB | 36 | 15 trees (pine, fruit tree with dead, cut, stump and log variants), rocks, shrubs, mushroom, poppy, **fences, gate, wooden bridge**; 7 custom shaders, 3 scripts, 4 nested URP packages |

Not yet known (needs Unity open on a scratch project): triangle counts per prefab, texture sizes, whether each material works in URP 17.3, licence wording.

## 3. What the project already forces on us

| Rule (where it lives) | Effect on the import |
|---|---|
| `Assets/ThirdParty` must not exist (`MonetizationAbsenceTests`) | do not import under that name |
| Every top-level folder of `Assets` other than `_Project` and `Plugins` must be named in `docs/third-party-register.md` (`AssetChecks.UnregisteredFolders`) | a default import creates `Assets/AltonGames`, `Assets/Polytope Studio`, and so on, which fail the check |
| Every picture and model under `Assets/_Project/Art` needs a row in `docs/asset-licence-register.md` (`AssetChecks.Unlicensed`) | import under `Assets/_Project/Art/Environment/<pack>/` and add one row per pack |
| No component with a missing script under `_Project` (`MissingScripts`) | the demo scripts and any prefab that uses them must not come in |
| No `Resources` folder anywhere | check each pack for one |
| Packages in `manifest.json` must match the register and no vendor or network package (`ReleaseGate`) | package 2's `manifest.json` must **not** be imported (it asks for URP 17.5.0, Input System 1.19.0, UGUI 2.5.0; we have 17.3.0, 1.20.1, 2.0.0) |
| Scripts only in the game assemblies | leave out `PT_Welcome_Screen`, `PT_MouseLook`, `PT_PlayerMovement` |
| Budgets (`docs/performance-budgets.md`): 150 draw calls, 120,000 visible triangles with shadows on the low tier (200,000 standard), 100 MB textures, 500 MB process memory, 150 MB download | every kept asset is measured against these; the reference phone is low-end (about 3.8 GB RAM) |
| Scenery is drawn by `SceneryPiece`: one mesh plus one material at many places, thinned by `DecorationDensity` (0.5 on the low tier) | scenery should become instanced pieces, not hundreds of separate objects |
| The always-loaded scene may not name level content (`ShellReferences`) | environment assets stay inside level prefabs, never in the Bootstrap scene |

## 4. Plan

### Step 0. Baseline before anything changes
- Resolve the open package problem first: the Unity MCP package and `com.unity.services.authentication` make five tests fail. It needs a decision (keep local only, or remove) before any commit.
- Create a git branch for this work.
- Record the old levels as they are: fixed-camera screenshots of each level, and a performance record on the reference phone (`Tools/perf-run.ps1`). These are what the new look is compared with.
- Tag the commit so the old state can be returned to.

### Step 1. Decide the look (owner)
Answers needed before importing: the theme (river through forest, seashore, village, a mix), one main style, and whether the new look replaces the old or sits beside it. The four packs are different styles. Mixing all four will clash, so choose one or two as the base. First guesses to test, not decisions:
- rocks and cliffs: package 2 (river rocks and cliffs fit a river)
- trees and foliage: package 3 (the most variety, with billboard versions that are cheap)
- bridge, fences, gate: package 4
- water: compare package 3's water shader graph, package 2's water prefabs, and our own `water.mat`

### Step 2. Licence and intake
- Read each package's licence terms and record them in `docs/asset-licence-register.md`: source, publisher, licence name, purchase or free, date. Never guess the licence.
- Decide which packages to keep. Anything not kept is not imported.

### Step 3. Try the packs in a scratch Unity project, not in this one
- Make a new empty URP project on Unity 6000.3.30f1, outside this repository.
- Import each package fully there. Measure each prefab: triangles, materials, texture sizes, whether the shaders render in URP.
- Build a **curated list**: only the prefabs we will use, with their meshes, materials and textures. Export that as one small `.unitypackage`.
- This keeps demo scenes, scripts, nested packages and the URP settings assets out of the game project, and it keeps the project history clean.

### Step 4. Bring the curated set in
- Import under `Assets/_Project/Art/Environment/<pack>/`.
- Add the licence rows. Run `Raft/Check assets` and the EditMode tests.
- Texture settings for Android: maximum size 512 or 1024, ASTC compression, mipmaps, no read/write. Mesh compression on.
- Check nothing came in with a `Resources` folder or a missing script.

### Step 5. Make the pieces fit our scenery system
- Convert the chosen props to `SceneryPiece` form: one mesh and one material with GPU instancing, placed at many positions. Use our existing `Scenery.shader` or a URP Lit material with instancing on.
- Billboards or LOD for far trees. No real-time shadows on small props. Colliders off on scenery; scenery is looks only.
- Wind or sway only if it fits the budget.
- Leaf and fire effects count against the live particle budget (600 particles, 20 systems).

### Step 6. Show them in a dev-only scene
- A showcase scene in the dev-only area, never shipped, that lays the pieces out so the owner can see them and check each on the phone. The release gate already scans shipped scenes for dev scripts.

### Step 7. Build the new environment as copies
- Duplicate the level prefabs (for example `level_greybox_01` to `level_env_01`) and replace only the scenery children. The course, hazards, colliders, start and finish stay identical, so the gameplay is the same.
- New level prefabs are **not** added to the catalogue, so the player flow, saves and stars are untouched.
- Dev panel "play any level" or a dev-only list lets us play the copies on the phone.
- Run `LevelValidator`, then `LevelTests`, to confirm the copies still pass.
- Add a test that fails when a prefab in the environment folder goes over the triangle, texture or script limits.

### Step 8. Compare, then decide
- Same fixed camera shots, old versus new.
- Performance record on the reference phone, old versus new, low and standard tiers. Anything over 10 percent worse than the baseline is looked at.
- Check download size against the 150 MB limit, and load time against 3 s.
- The owner chooses: keep old, replace, or keep both as separate levels. Write a decision record (`docs/decisions/`).

### Step 9. Adopt (only after the decision)
- Add or replace catalogue entries, ids and the register rows, text keys and thumbnails.
- Delete every imported asset that ended up unused, to keep the download small.
- Run the full tests, the release gate and a device check, then commit.

## 5. Risks

| Risk | What we do |
|---|---|
| Import overwrites render settings or package versions (package 2) | scratch project first; never import its settings assets or manifest |
| Too heavy for the low-end phone | measure in step 3; thin with `DecorationDensity`; billboards; texture caps |
| Four styles look inconsistent | choose one or two bases; unify with a shared palette or material |
| Shader graphs and custom shaders fail in our URP or in a Linux or Android build | test an Android development build early, not at the end |
| Licence unclear | no import until the licence row is filled in |
| Hidden scripts or missing references in prefabs | the existing asset checks catch them; run them after every import |
| The old levels get changed by accident | work only on copies; the old prefabs are never opened for editing; a baseline tag exists |

## 6. Open decisions for the owner
1. The theme and base style (step 1).
2. Replace the old levels, or keep both (step 8).
3. Whether the village kit is needed at all (it is the largest part of package 3 and is not for a river).
4. Which tier is the target for the new look (low, standard, or both).

## 7. Not done and not checked
- No package was opened in Unity. Poly counts, texture sizes and URP compatibility are unknown.
- Licence terms were not read.
- No performance measurement exists for any of these assets.

## 8. Chosen set and cleanup rules (2026-12-16)

The owner chose 115 prefabs with the asset picker. After measuring them in a scratch Unity project, **7 were removed** as far too heavy for the phone (no detail levels, 112,714 to 324,378 triangles each, against a 120,000 triangle budget for the whole screen): Altongames "lucious tree", "maple", "maple1", "apple", "Bush(Large)", "Bush(Small)" and "Conifer". **108 remain.** The files are untouched; they are only out of the selection.

More assets will be added by the owner; they go through the same steps (add to the picker, measure, choose).

Rules applied when the chosen assets are brought into the game project:

| Finding | Rule |
|---|---|
| 64 prefabs carry colliders (23 Innerverse, 40 Ninfea, 1 Polytope) | remove every collider; scenery is looks only |
| 10 Ninfea trees carry a leaf particle effect (100 particles each) | remove it, or turn it off on the low tier; budget is 600 live particles and 20 systems |
| 41 textures take about 246 MB as imported (budget 100 MB) | cap size at 512 or 1024, ASTC compression, drop unused normal maps; re-measure |
| 30 materials use Polytope custom shaders | test on an Android build, or switch to URP Lit |
| Altongames "mushroom" is 8,974 triangles | keep for now; check against the budget when placed |
| Ninfea "Raft_SquareSail" and "Raft_TriangularSail" could be confused with the player's raft | owner to decide |
| No water surface chosen | owner to decide; our own `water.mat` stays until then |

Where it lives: the picker and the scratch project are on the owner's Desktop (`raft_asset_picker`), outside the repository, because the pictures and packages are licensed assets.


## 9. Built (2026-12-17)
`level_env_01` (`level.env.01`, "Meadow River") is made by `Raft/Build environment level` (`EnvironmentLevelBuilder`): a copy of `level_greybox_01` with its ground and shore kept and its scenery replaced by the chosen models. It is the sixth catalogue entry, open from the start, with the first river's tuning and stars. `LevelImporter.Apply` rewrites the catalogue from its own list of five and would drop it; run the builder again afterwards.

## 10. Cost of the scenery, measured in the editor (2026-12-17)
Made by `RaftSceneSetup.MeasureEnvironment` (batch, real GPU not used for timing): at every fifth waypoint the camera follows the raft; the models the pieces would draw there are counted (triangles, instanced draw calls of 500). The scene around them (water, banks, hazards, raft, interface) is not in these numbers. These are counts, not frame times; frame time still needs the reference phone (none was connected).

| Level | Density | Scenery triangles avg / max | Scenery draw calls avg / max |
|---|---|---|---|
| level_greybox_01 (old) | 1.0 | 104,783 / 126,356 | 67 / 77 |
| level_greybox_01 (old) | 0.5 (low tier) | 47,993 / 57,808 | 58 / 69 |
| level_env_01 (new) | 1.0 | 41,395 / 59,957 | 45 / 66 |
| level_env_01 (new) | 0.5 (low tier) | 20,714 / 34,123 | 39 / 60 |

How it got there: the first version drew up to 128 scenery calls (54 models, 60 m pieces) and thinned to almost nothing at half density, because small groups of one or two models round down to zero. Now each kind keeps a few models (6 trees, 4 bushes, 6 rocks, 6 flowers, 2 props, 2 cliffs), pieces are 150 m long, and a piece has a thinning phase so small groups lose about half. `Tree_04_Pink` is left out: its pale peach leaves read as white under the flat light and haze.
