# 0005: how the review's fixes were made, and what was chosen

- Date: 2026-12-15
- Status: done. EditMode 122 of 122 and PlayMode 48 of 48 passed on 2026-12-15 (`Tools/test.ps1`).

Closes rows 1 to 8, 10 and parts of 15, 16, 19 and 21 of 0004. Choices that were not forced:

1. **Load deadline.** `Deadline` (Core, no clock of its own) is advanced by `RunHost` with unscaled
   time, because the game is stopped while loading. 20 s by default (`RunHost.loadDeadlineSeconds`).
   On expiry the half-made run is dropped and `AppFlow` gets `TimedOut`, which shows the same
   "could not load" message as a failure. Loading is still one frame, so this guards the online
   and asset-loading work that comes later rather than anything slow today.
2. **No static hooks.** The root now composes in `Start`, not `Awake`. Between the two, the tools
   and the tests reach it through `AppRoot.Dev` (data folder, store wrapper, "composed" callback).
   `Dev` exists only under `UNITY_EDITOR || GAME_DEV`. Tests set the folder on `SceneManager.sceneLoaded`,
   which fires after wake-up and before `Start`.
3. **Names.** The assembly and namespace are `Game.DevTools`. The panel class is `DevPanel`,
   because a class `DevTools` inside `Game.DevTools` cannot be named from `Game.Tests.*` without
   qualifying it.
4. **`GAME_DEV`.** `BuildScript` adds it for the dev and qa variants and not for release. A test
   compiles the player scripts four ways (with and without the development flag, with and without
   the define) and requires the assembly only where the define is given.
5. **Layers and the collision matrix.** Layers 6 to 10 are named in `TagManager`. The matrix is
   written at start by `GameLayers.Configure()` through `PlatformPolicy`, not saved in
   `DynamicsManager.asset`, because that file's hex encoding could not be checked without the
   editor. A test pins the rule in code; moving it into the asset is a later, optional step.
   The raft meets the level and every zone layer; nothing else meets anything.
6. **Boot scene.** `Bootstrap` holds only `BootLoader`, which loads the next scene in the build.
   It is now first in the build and in `BuildScript`'s scene list. It sets nothing of the
   platform, so `PlatformPolicy` is the only writer of frame rate and sleep.
7. **Pause.** `EnginePause` is the one place that writes `Time.timeScale` and `AudioListener.pause`.
8. **Packages.** Eight built-in modules kept (`androidjni`, `audio`, `imageconversion`, `imgui`,
   `jsonserialize`, `particlesystem`, `physics`, `ui`). `packages-lock.json` will change when Unity
   next opens the project and should be committed with the manifest. If a build later fails for a
   missing module, add that module back and record why in the register.
9. **Statics.** `Ui.Font` is no longer cached in a static field. `Art` and `RunStateMachine` hold
   tables filled once; the test lists them by name so a new one has to be argued for.
