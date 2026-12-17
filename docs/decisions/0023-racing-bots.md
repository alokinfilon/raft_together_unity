# 0023 — Racing bots (proposed)

Status: **proposed; the owner has not confirmed the choices below.** Date: 2026-12-17. Plan: `docs/planning/racing-bots-plan.md`. Nothing is built.

## Context
The owner asked for 4 to 5 computer-driven rafts that race the player, then settled on **5 boats in total: the player and 4 bots** (2026-12-17). The reference apps were studied: only Application 1 has racing bots (3 rival rafts driven through the player's input interface); Applications 2 and 3 have none. Our game is built for one raft per run; the input interface (`IIntentSource`) already names "a bot or later a remote player".

## Proposed decisions (defaults used for Part 0; change any before Part 2)
1. **4 bots (5 rafts in all)**, set by a `RaceDefinition` (data); fewer on the low tier only if the phone record needs it.
2. Rafts keep Raft-Raft contact (soft); no new physics layer; contacts are per motor, so finish and checkpoint touches count for the raft that touched.
3. Bots take hazard penalties like the player; they never take coins.
4. Stars are unchanged; the place adds a coin bonus from a data table and shows on the result screen. A late finish is still a finish.
5. Catch-up is skill-based, bounded, scaled to 0 over the last 20 percent, never speed-only, no teleporting or stopping; a "Fair play" setting turns it off.
6. Bot power is 0.92 to 1.00 of the player's; each bot has its own energy model.
7. Names and looks are original (text keys, our cosmetics); a light, decimated model is used for bots.
8. First user is Meadow River (`level.env.01`); the five older levels have no bots.

## Part 0 measurements (this PC, editor)
Physics with 6 rafts 0.10 ms per step, 0 B allocated; one raft about 5 draw calls; one raft in play about 27,600 triangles (tube 12,854 plus one bear 14,755; the prefab holds four bears), so five rafts with the full model would be about 138,000; with a light bot look (about 6,000 each) about 52,000. See section 2b of the plan.

## Not decided or not done
Phone measurements; the light model; owner confirmation of 1 to 8; coin bonus values; bot names.
