# Difficulty curve

Targets live on each `LevelDefinition` (band, shortest and longest clean run, expected hits). The steady bot is the reference: `TheLevelIsMeasuredAgainstItsTargets` runs it and a careless bot (5 ticks late, aiming error up to 0.1 rad, pushing 4 times in 5) three times each and appends rows to `Logs/difficulty-record.csv`. The steady bot must win inside the targets. A level it cannot win, or a run outside the ranges, turns the test red.

| Order | Level | Band | Idea | Target seconds | Expected hits | Steady bot | Careless bot (3 seeds) | Hand play |
|---|---|---|---|---|---|---|---|---|
| 1 | level.greybox.01 | 1 | steer, thrust, energy, coin (carries the tutorial) | 60 - 180 | 6 | 124.5 s, 0 hits | never finished in 500 s | not yet |
| 2 | level.greybox.02 | 2 | | 60 - 180 | 5 | 129.2 s, 0 hits | 144.4 s, 0 hits | not yet |
| 3 | level.greybox.03 | 3 | | 60 - 190 | 4 | 135.2 s, 0 hits | 151.5 s, 0 hits | not yet |
| 6 | level.env.01 | 1 | the course of level 1 in the new surroundings; open from the start, no tutorial | 60 - 180 | 6 | 124.5 s, 0 hits | never finished in 500 s | not yet |
| - | level.demo.wheel | 1 | demo | 10 - 60 | 3 | 31.4 s, 0 hits | 35.0 s, 0 hits | not yet |
| - | level.demo.swing | 1 | demo | 10 - 60 | 3 | 31.4 s, 0 hits | never finished in 500 s | not yet |

Measured by the bot on 2026-12-15 in the editor. These are bot numbers only. The bot never takes a hit, so "expected hits" is a written intent, not a measured value, until people play. Sign-off (both developers' initials) and the observation of new players are not done.

## Levers (all data)
Energy maximum and start, drain, regeneration and its delay, minimum to thrust, recovery seconds, attempt limit, countdown, pickup energy deltas, spawner schedules and raft values. Each is a field on `TuningProfile`, `PickupDefinition`, `HazardDefinition`, `Spawner` or `RaftDefinition`. `EveryTuningFieldReachesTheRules` proves the tuning fields reach the rules.

## Fairness rules and how they are checked
| Rule | Checked by |
|---|---|
| F3 respawn not in or in front of a hazard | `DifficultyChecks.Respawns` (start and checkpoints within 1.5 m of a hazard) |
| F4 empty energy never stalls for good | `DifficultyChecks.EmptyEnergy` |
| F6 finite attempt limit only with checkpoints | `DifficultyChecks.Attempts` |
| F1, F2, F5, F7 | playthrough and review; no tool yet |

## Trial tuning
In a development build, `AppRoot.Dev.RulesAdjust` changes the rules of every run before it starts. It does not exist in a release build.

## If energy, countdown or control tuning changes
Re-run the tutorial on a clean profile and write down whether its prompts and timeouts still fit.
