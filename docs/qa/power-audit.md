# Power and heat audit (phase 31.6), read from the code on 2026-12-16

| Question | Finding | Where |
|---|---|---|
| Wake locks, sensors, location, gyro, battery polling | none in our code (searched for sleepTimeout, Handheld, gyro, location, battery level, InvokeRepeating) | whole `Scripts/` tree |
| Who sets screen sleep | only `PlatformPolicy`: the screen stays on only while a run is being played and not paused; otherwise the system setting | `PlatformPolicy.Sleep` |
| Who sets the frame cap and vsync | only `PlatformPolicy`; the default cap is 30 everywhere (menus included); 60 only if the player turns on high frame rate and the tier allows it; battery saver forces 30 | `PlatformPolicy.Apply` |
| Who sets the time scale | only `EnginePause` | `EnginePause.cs` |
| Per-frame work outside a run | the UI nodes that update every frame are the safe-area fitter (a rect compare), the HUD and the tutorial prompt (only while shown), and the dev panel (dev builds) | `Update` users listed by search |
| Effects off screen | scenery draws only inside its range from the camera; the effects director spawns only while a run exists | `SceneryPiece.Near`, `VfxDirector` |
| OS power-save | read through `AndroidPowerProbe` with a null fallback; the player's toggle works regardless | `AndroidPowerProbe`, `PlatformPolicy.BatterySaving` |

Not done (needs the phone): an idle-menu profile, the 20 minute soak with the scripted run looping (P-07),
the battery drain over a fixed session. No limit is invented; the owner and Dev A set one after a baseline.
