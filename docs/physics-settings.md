# Physics settings and conventions

Every value below is checked by `PhysicsSettingsTests`. Changing one is a decision: write a record in `docs/decisions/` and rerun the upgrade checklist.

| Setting | Value | Why |
|---|---|---|
| Fixed timestep | 0.02 s (50 Hz) | one tick is one physics step; run time is tick × delta |
| Maximum allowed timestep | 0.1 s | at most 5 ticks of catch-up in one frame; a frame that reaches it is warned about once per run (`RunTicker.CountTickIn`) |
| Gravity | (0, −9.81, 0) | engine default; the raft has height frozen so it does not matter on the water |
| Solver iterations | 6 | engine default |
| Default contact offset | 0.01 | engine default |
| Auto sync transforms | off | the motor and movers move bodies, not transforms, during a run |
| Query hits triggers | on | the zones are triggers |

## Support model
The raft is a dynamic body moved by forces only. Height and rotation are frozen (`FreezePositionY | FreezeRotation`), collision mode is continuous dynamic, interpolation is on. The water is visual only and reports nothing. Planar speed is clamped to the raft definition's maximum after forces are applied.

## Layers
Written once, in code, by `GameLayers.Configure`; `EveryPairOfLayersTouchesOnlyIfTheTableSaysSo` holds the committed table.

| Layer | Id | Touches |
|---|---|---|
| Default (banks, walls) | 0 | the raft |
| Raft | 6 | Default, Raft, Hazard, Pickup, Checkpoint, Finish |
| Hazard | 7 | the raft |
| Pickup | 8 | the raft |
| Checkpoint | 9 | the raft |
| Finish | 10 | the raft |

Differs from the first plan (`RunTrigger`, `Environment`, `Visual`): the zones have a layer each so a contact names its kind without a lookup. Visuals sit under a child of the same layer as their zone and carry no collider. Recorded in `folder-structure-deviations.md` spirit; accepted.

## Collider conventions
- A trigger or hazard collider is at least 2 × maximum speed × fixed delta deep along the course (checked in `ContentChecks`).
- The collider matches what is seen; a visual child never moves a collider.
- A moving hazard is a kinematic body posed from run time, not from frame time.

## Tick order
Pre-step (tick index, sample, gate, apply, pose movers, spawners) → physics step → contact callbacks record → post-step (flush contacts, referee step). The post-step runs only if the same tick's pre-step ran. A trigger entered in tick N is judged at the start of tick N+1 (`ATriggerEnteredInOneTickIsJudgedAtTheStartOfTheNext`, `TheOrderingHoldsWhateverTheFrameRhythm`).

## Unity upgrade checklist
Before moving the editor to a new patch, on a branch:
1. Run the full EditMode and PlayMode suites. The ordering tests (G-12 above) and the thin-finish test (G-06, `TheFastestRaftDoesNotTunnelThroughTheFinish`) must pass unchanged.
2. Reread this page against the project settings; `PhysicsSettingsTests` must pass without edits to the table.
3. On the reference phone (when there is one): G-12 and G-06 by hand, and the 30 versus 60 fps comparison of one scripted run.
4. Update `Tools/allowlists/build.txt` (editor version) and `docs/environment.md` in the same change.
