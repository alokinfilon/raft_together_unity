# Racing bots: a production plan

Status: **plan only, nothing built.** Written 2026-12-17 on branch `env/new-environment`. Wording is plain on purpose; terms are explained where they first appear.

**Goal.** In a race level the player starts on a grid with **4 computer-driven rafts** (bots), **5 rafts in all**, and races them down the river. The player's place (1st to 5th) is shown while racing and on the result screen. The bots play by the same rules as the player. They are fair, varied, never stop or teleport, and the player can always win by driving well.

**Not in scope now:** online play, bot items or weapons, ghosts from other players' runs, bots in the five existing levels. The design keeps the door open for all three (section 9).

---

## 1. What the research found

### 1.1 The three reference apps (study notes, 57 documents each)
| App | Racing bots? | What it gives us |
|---|---|---|
| **Application 1** (Fart All Together: Online) | **Yes.** Offline "VS ROBOTS" mode with 3 rival rafts; online, bots only fill empty crew seats on one shared raft. | The only real example. Concepts below. |
| **Application 2** (Fart Friends Crazy Craft World) | **No.** One friendly co-pilot on the player's own raft; no opponents, no ranking, no path-finding. | A warning: its co-pilot ignores every obstacle because of a self-hit filter bug. Exclude your own colliders by explicit list, and test with a one-obstacle scene. |
| **Application 3** (Fart Together Fun Game) | **No.** No AI, no race, no multiplayer. | Only a recommendation: put a command struct between input and vehicle so bots, replays and tests can drive it. We already have that. |

**Concepts worth keeping from Application 1** (concepts only; we write our own code, names, numbers and art):
- A bot drives through the **same input interface** as the player and uses the **same physics**. Its power is a multiplier below the player's, not a cheat.
- Path following: find where you are on the course line, aim at a point a **look-ahead** distance further on (longer when the bot is more skilled), and steer by the angle error.
- Avoidance: consider only the nearest obstacle ahead, keep a clearance from its edge, pick the side that fits, fall back to the edge of the corridor.
- Skill set per bot with a small random spread; seeded randomness.
- Ranking = 1 + the number of rivals with strictly greater progress along the course.
- Online lobby fill: wait 20 s (+5 s per join, capped at 30 s), then fill the remaining seats with bots.

**Defects in Application 1 to avoid on purpose** (all from the notes): a same-frame finish tie goes to the rival; close rivals are moved to one spot behind the player and can stack there; rivals keep driving after the result; no stuck recovery; ignores other rafts; no catch-up logic, so the race is decided by fixed skill and tends to be lonely or hopeless; bots are never ranked online.

### 1.2 Our own code (audit, with the checks I did myself marked)
- The game is built for **one raft per run**. Crew are riders on that one raft, not separate rafts. There is no rank or position anywhere (no HUD field, no result field, no star input).
- **Good seam:** `IIntentSource` ([RaftIntent.cs](Assets/_Project/Scripts/Core/Intent/RaftIntent.cs)) already says "a bot or later a remote player". `BotIntentSource` (the test bot) is seeded and has a `BotStyle` (reaction ticks, look-ahead points, steer error, thrust share), so a skill dial already exists in miniature. *(per audit)*
- **Checked by me:** `GameLayers.MayTouch` ([line 42](Assets/_Project/Scripts/Gameplay/Contacts/GameLayers.cs#L42)) lets Raft touch Raft, so two rafts would already bump. `RaftMotor` is a force-driven rigidbody with frozen Y position and rotation. `RunTicker.Construct` takes **one** motor, one referee, one contact resolver.
- **Must change** *(per audit, to confirm in Phase 0)*: `RunComposer`, `RunTicker`, `RunScope`, `ContactResolver` assume one motor; `RunRequest` has one intent and a crew size; `LevelRoot` has **one** start point; pickups are shared level objects consumed on touch; zones report without saying which raft touched them; `RunReferee`, `RunResult` and `StarRating` have no place; `Hud` and `ResultScreen` have no rank display; hard-coded `if (source is BotIntentSource)` in the composer.
- **Rules that constrain new code:** `ArchitectureTests` (no mutable statics, no `Find*`, no `Camera.main`, no `.Instance`, Core has no engine references, UI does not reference Systems, private fields in Gameplay components, no constructor with more than 7 arguments); a layer-table test (`PhysicsSettingsTests`) and a "5 layer names" test if a layer is added; 0 B managed allocation per steady frame; 150 draw calls; 120,000 visible triangles with shadows on the low tier.

### 1.3 Web research (what the field says)
| Finding | Source |
|---|---|
| Speed-only rubber banding is the most visible failure: players see bots going superhumanly fast or dead slow. A better scheme keeps the field close by adjusting **skills**, not raw speed. | [Black Rock "The Pure Advantage"](https://gamedeveloper.com/design/the-pure-advantage-advanced-racing-game-ai); [rubber banding as a design requirement](https://gamedeveloper.com/design/rubber-banding-as-a-design-requirement) |
| Pure's scheme ("dynamic competition balancing"): each bot has fixed initial skills 0 to 1 plus a race-state offset; designers script a target gap to the player over the race for each group of bots; the shift is proportional to the gap and capped; bots run at top skill for the first 10 to 20 s then settle; the mechanism **fades out for the last 20 to 25 %** so the finish is not rigged; bounds depend on difficulty. | same |
| Problems they hit: fixed skill ranges were too hard or too easy; "lonely racing"; finishing order of the packs was random; start boosts work worse at high difficulty. | same |
| Players dislike teleporting bots, bots that stop dead in last place, and respawn-instantly-from-wrecks; some want a switch to turn catch-up off. | [rubber banding as a design requirement](https://gamedeveloper.com/design/rubber-banding-as-a-design-requirement), [Galactic Racer thread](https://steamcommunity.com/app/4078430/discussions/1/594069606514154693/) |
| Driver profiles: a skill value (how close to the limit), overtaking willingness, throttle application rate, and a number of unforced errors. Too-clean AI is also disliked. | [GameAIPro ch. 38, racing AI architecture](https://www.gameaipro.com/GameAIPro/GameAIPro_Chapter38_An_Architecture_Overview_for_AI_in_Racing_Games.pdf), [Top Gear on Milestone's AI](https://www.topgear.com/car-news/gaming/artificial-intelligence-might-doom-us-its-making-racing-games-better) |
| Path following: a "guide" point a distance ahead on the course line, steer at it; don't require touching waypoints; keep a search window around the last known segment. | [Unity forum: racing AI](https://discussions.unity.com/t/the-quest-for-a-better-racing-ai-system/492635), [EA/Waterloo path-following paper](https://arxiv.org/pdf/2307.03379) |
| Overtaking without pile-ups: score candidate side offsets by clearance to nearby rafts, slow down if none is free, hold station behind the car ahead; stop bots swapping places with one car forever. | [bugnet overtaking write-up](https://bugnet.io/blog/how-to-fix-ai-overtaking-causing-pileups-into-the-player) (a blog, practical not authoritative), Top Gear above |
| Reaction time: a human-like controller acts about 10 times a second. | [MIT Technology Review on GT Sophy](https://www.technologyreview.com/2022/07/19/1056176/sonys-racing-ai-destroyed-its-human-competitors-by-being-nice-and-fast/amp/) |
| Race position = progress along the course (checkpoint count plus distance inside the segment), ranked by counting rivals with more progress; clamp progress so shortcuts never gain places; tie-break on finish time. Raw straight-line distance misleads on bends. | [Unity forum: race positions](https://discussions.unity.com/t/logic-of-calculating-player-positions-in-a-race/389359), [Roblox dev forum](https://devforum.roblox.com/t/racing-game-whos-in-front/217212) |
| Bots that all behave the same are a weakness; vary skill and behaviour. Many games fill empty seats with bots after a wait. | [itch.io devlog on bots](https://itch.io/devlog/964352/bots-have-joined-the-party-and-theyre-ruthless.amp), [Destruction AllStars bots](https://pushsquare.com/news/2021/05/ps5s_destruction_allstars_adding_bots_to_online_multiplayer) |
| Deterministic simulation: same inputs plus same start state gives the same result; fixed timestep and a separate seeded random generator; only inputs need to be shared. | [coherence docs](https://docs.coherence.io/manual/advanced-topics/competitive-games/determinism-prediction-rollback), [lockstep paper](https://hdms.bsz-bw.de/files/7106/Deterministic_Lockstep_in_Networked_Games.pdf) |
| Physics cost: profile `Physics.FixedUpdate`; simple colliders; move bodies with forces; raise the fixed step on weak phones; no per-agent figure exists, so **measure**. | [Unity physics CPU docs](https://docs.unity.com/en-us/engine/6000.3/manual/physics-section/physics-overview/physics-optimization/cpu) |

**Gaps in the research (say so, don't guess):** no published per-bot CPU cost for mobile; no authoritative numbers for bot mistake rates; Mario Kart's real tuning is unpublished. All such numbers in this plan are **starting values to be tuned by measurement and play-testing**.

---

## 2. Design decisions (with a recommendation for each)

The owner decides; each row has the recommended choice and why. Decisions D1 to D4 block Part 2.

| # | Question | Recommendation | Why |
|---|---|---|---|
| D1 | How many bots? | **4 bots, 5 rafts in all (owner's choice, 2026-12-17)**, on both tiers if the light rival look (2b) fits the budget, otherwise 2 to 3 bots on the low tier; set by data (`RaceDefinition`). | The low tier is 30 fps at 150 draw calls; each raft costs draws, physics and particles. Measure first (Phase 0). |
| D2 | Do rafts bump each other? | **Yes, softly**: keep Raft-Raft contact, with a small bounce and a speed loss cap, and **no bot-to-bot** damage that can pin someone. | Contact is what makes it feel like a race. Application 1 did the same. Needs a stuck-recovery rule. |
| D3 | Do bots take coins and hit hazards? | **Hazards: yes (same penalties as the player). Coins: no** (coins stay for the player). | Fairness on hazards; the economy (coins) must not be drained by bots. |
| D4 | What does the player's place change? | **Keep stars as they are** (win = reaching the finish; hits and time give the other two). Place adds a **coin bonus** (data table, e.g. 1st +50 %, 2nd +30 %, 3rd +15 %, otherwise 0, to be tuned) and shows on the result screen. A late finish still counts as a finish. | No change to existing progression or saves. Bots do not make a level "lost". |
| D5 | Where do bots appear? | New optional **`RaceDefinition`** on a `LevelDefinition` (empty = no bots). First user: Meadow River (level 6). A "Race" on/off choice later. | Existing five levels, saves and tests stay untouched. |
| D6 | Catch-up method? | **Skill-based, bounded, fading out in the last 20 %**, never speed-only, never teleport or stop (Pure's scheme, simplified). Optional setting "Fair play (no catch-up)" for players who dislike it. | The research is consistent: this is what keeps races close without feeling cheated. |
| D7 | Bot looks and names | **Original** names (a text list) and looks from our own cosmetics (tube, fur, hat) chosen by seed. | Do not copy another game's names or art. Reuses `RaftDresser`. |
| D8 | Energy for bots | Each bot has its **own `EnergyModel`** with the player's rules; skill sets how it rests and resumes. | Same rules for everyone; no free thrust. |
| D9 | Power difference | Bot power between **0.92 and 1.00 of the player's** (never above). | A good player can always beat the best bot. |
| D10 | Does the race end for the player when someone else finishes first? | **No.** The player finishes their run; bots that finish stop and coast. The race ends when the player finishes, or at a time cap (2 x par). | No "TOO SLOW" loss screens; no rival driving on after the result. |

---

## 2b. Part 0 results (measured 2026-12-17, this PC, editor, `Raft/RaceSpike`)
| Measure | Result | Meaning |
|---|---|---|
| One raft prefab | 5 renderers, 2 materials (raft, bear; Unlit, **instancing off**), about 5 draw calls, 1 collider, 6 scripts, no particles, no audio | 4 bots add about 20 draw calls; turning instancing on for the two shared materials may merge them |
| Raft triangles | tube **12,854**; each bear **14,755**; the prefab holds **four bears** (the player and three crew seats), 71,874 in all | one raft in play is about 27,600 (tube plus one bear); **five with the full model would be about 138,000**, over the low tier's 120,000 and most of the standard 200,000 |
| Physics, 3,000 steps with rafts steering and bumping banks and each other | 1 raft 0.05 ms per step, 3 rafts 0.07, 6 rafts 0.10 (both levels); 5 rafts was not run, expect about 0.09 | cheap; a phone is several times slower, so expect well under 1 ms per step |
| Allocation | 0.0 B per step with up to 6 rafts | the zero-allocation rule can hold |

**Consequence:** the problem is not physics or draw calls, it is **triangles**. Bots need a light look: a decimated tube and bear of about 2,500 to 3,500 triangles each (about 6,000 per bot, about 24,000 for four; with the player's 27,600 the five rafts are about 52,000), made from the same art (for example with the Blender bridge, then checked by eye) and swapped in by `RivalRaft`; plus a `LODGroup` or distance swap if needed. This adds a step to Part 5 (and a check in Part 0's spike: render the field and count). The player's raft and the crew keep the full model. The low tier keeps all 4 bots only if the light look and the phone record fit; otherwise 2 to 3.

## 3. Architecture

### 3.1 New pieces (by assembly, following the project rules)

**Core (engine-free, plain C#, unit-testable)**
- `RaceConfig` (field size, bot skill band, group targets, taper start) and `RaceProgress` (a course line of plain float points; projection with a search window; progress = checkpoint index + distance inside the segment; clamped so it never jumps ahead).
- `RankTable`: places by progress, tie-break by finish tick then stable bot index; allocation-free (fixed arrays, in-place sort of 6 entries).
- `SkillModel`: turns (base skill, personality, race state) into the controller's dials (look-ahead, reaction ticks, steer noise, thrust share, mistake chance, power). Pure function, so it is testable without Unity.
- `RacerDecision`: pure steering logic (given position, velocity, path ahead, obstacles ahead, neighbours) returns a `RaftIntent`. The Unity-facing wrapper only gathers inputs.

**Gameplay**
- `RivalRaft` (a `RaftMotor` plus its `RacerIntentSource`, `EnergyModel`, look and a per-raft contact sink) and `RaceField` (all rivals, the grid, the rank table, a per-tick `Step`).
- `RacerIntentSource : IIntentSource` (the wrapper above). Replaces the special case `if (source is BotIntentSource)` with a small `IPathBound` interface.
- `StartGrid`: slots computed from `LevelRoot.StartPoint` and the course direction (2 columns, up to 3 rows, 5 slots used, about 3 m side spacing and 3.5 m back spacing) with an optional explicit `StartSlots` list on `LevelRoot` for hand-placed grids; the level validator checks every slot is on water, inside `PlayBounds` and clear of hazards.
- `RivalContacts` (a contact sink per rival): finish and checkpoint touches count for that rival; hazard touches apply a hit (short stun, as the player's recovery); pickups are ignored. This is why **no new physics layer is needed**: contacts already arrive per motor, so identity is implicit.

**Boot / Systems**
- `RunRequest` gains an optional `RaceDefinition` and a race seed. `RunComposer` builds the field after the player's raft. `RunTicker` still steps everything from the single `FixedUpdate`, in a fixed order (player first, then rivals by index), so the run stays deterministic.
- `RunReferee` records the player's place at the finish; `RunResult` gains `Place` and `FieldSize` (default 0 / 1 = not a race, so old results and saves read as before); `StarRating` is unchanged.

**UI**
- `Hud`: a place badge ("3 / 5") and an optional slim leaderboard; `ResultScreen`: place, bot times, coin bonus; a short "overtake" cue. No place shown in non-race levels.

### 3.2 Per-tick order (deterministic)
1. Judge last tick's contacts for the player, then each rival in index order.
2. Tick++.
3. Sample intents: player, then rivals by index (each rival draws from its own seeded generator).
4. Gate by run phase (countdown, active, recovering, finished).
5. `motor.Apply` for the player, then rivals.
6. Movers, spawners, then `RaceField.UpdateRanks`.

No wall-clock time, no `Random` without a seed, no per-frame allocation.

### 3.3 The bot driving algorithm (original design)
1. **Where am I:** project the raft position onto the course line, searching a small window of segments around the last known one (cheap, and robust to being knocked sideways).
2. **Where do I aim:** the point `lookAhead` metres further along the line, plus a personal lane offset (each bot prefers a lane, so they do not all take the same line). `lookAhead = base + k * skill * speed`.
3. **Steer:** the angle error to the aim point, divided by a skill-scaled divisor and clamped to -1..1, with a small seeded steering noise and a reaction delay of a few ticks (about 4 to 8 ticks at 50 Hz, close to human reaction), updated at 10 to 25 Hz, not every tick, to save CPU and to look human.
4. **Thrust:** keep thrusting unless the energy model says rest. Resume at a skill-based cool limit. A "short burst" habit varies by personality.
5. **Obstacles:** look a window ahead for hazards and moving hazards (their predicted position from the mover's period, which is deterministic); keep a clearance from the hazard's edge; pick the side with room; fall back to the corridor edge; slow down if nothing fits.
6. **Other rafts:** from the same short list of neighbours within about 8 m: score three candidate side offsets by clearance, take the best, never push past a raft that is directly alongside; hold station when boxed in. Avoid the "swap places forever" loop with a short overtake commitment (about 2 s).
7. **Mistakes:** per skill, a seeded chance of a late reaction or a small over-steer, never a dramatic one (the game should read as human, not clumsy).
8. **Recovery:** if speed is under a threshold for about 1.5 s and the raft is not at the start, steer toward the course line and thrust ("unstick"); if that fails for about 4 s, respawn **at the raft's last safe point along the course line, never ahead of where it was** (the same `Respawn` the player uses, with the same penalty time).
9. **After the finish:** the bot slows to a stop in the finish area and its collider stays, so it does not drive on into the water.

### 3.4 Pacing and difficulty (bounded, fading, fair)
- Each bot has `baseSkill` from the race tier (a band such as 0.45 to 0.85) plus a personality (aggressive, steady, risky, cautious; these change behaviour without changing speed) and a small seeded spread.
- **Groups with script targets** (from Pure's idea, simplified for a race of about 90 to 180 s): one **close** bot targets 0 m behind or ahead of the player; one **lead** bot targets +60 m at the start shrinking to 0 at 80 % of the course; the rest form a **pack** targeting -40 m to -120 m. The skill shift is proportional to the gap, capped at +/-0.15, and **the whole shift scales to 0 over the last 20 %**.
- For the first 10 s bots run a little better than their base so the field spreads and overtakes happen; then they settle (so the start is exciting but fair).
- Nothing changes power by more than the D9 band. No teleporting, no stopping, no catch-up that shows in the replay of a bot's speed.
- A **difficulty setting** (easy / normal / hard) moves the base-skill band and the cap; "Fair play" turns the shift off.
- Balance targets (tuned by the harness in Part 4): a steady test bot finishes 1st to 2nd about 60 to 70 % of races on normal; a careless bot finishes 3rd to 5th; a perfect line never loses to any bot; the gap between 1st and 2nd bot is under 8 s on average (no lonely races); no bot finishes more than 20 s behind the last human-like finisher.

### 3.5 Performance plan
- Budget unchanged: 30 fps low / 60 standard, p95 33.3 / 16.7 ms, 0 hitches over 50 ms, 150 draw calls, 120,000 visible triangles (low), 600 particles / 20 systems, 500 MB, **0 B per steady frame**, level load 3 s.
- **Unknown, to measure in Phase 0 and again at the end:** the draw calls and triangles of one raft with a rider and cosmetics; `Physics.FixedUpdate` cost with 6 rigidbodies and mutual contacts; controller cost at 10 to 25 Hz.
- Levers if over budget: bots share raft materials (SRP batcher, instancing); distant bots draw a simplified look; low tier gets fewer bots (2 to 3); ripples and wake particles only on the nearest rafts; bot controllers update at 10 Hz beyond 40 m; discrete collision instead of continuous for bots; contact only with the nearest rafts (a small proximity list, not all pairs).
- Scenery stays inside what we measured for Meadow River (about 45 draws average, 66 at most), so the raft budget is what is left of the 150 after water, banks, hazards, interface and rafts. Phase 0 puts a number on it.

### 3.6 Online readiness
Bots are `IIntentSource` implementations driven by a seed and the tick, so a remote player is "one more source", and a recorded run is a list of intents (a ghost). A shared `RaceSeed` is kept in the run record. Nothing here adds networking, accounts or services; online stays deferred (risk D-03).

---

## 4. Production plan in parts

Each part ends with something that works, with tests, and is safe to stop at. Effort is a rough guess for one developer who knows the codebase; the real figure comes from Phase 0. **The riskiest part is Part 2 (many rafts in a run built for one).**

| Part | What | Output you can check | Effort |
|---|---|---|---|
| **0. Decisions and spikes** | Settle D1 to D10 (owner). Spike: spawn up to 6 rafts in the editor, measure draw calls, triangles, physics and allocation; try the contact feel; prove the per-motor contact sink works for finish, hazards and ignoring pickups. Write ADR 0023 (racing bots) and update the risk register. | Measured numbers, a decision record, go/no-go on 5 bots | 2 to 3 days |
| **1. Race model in Core** | `RaceConfig`, `RaceProgress`, `RankTable`, `SkillModel`, `RacerDecision`, with unit tests (ranking ties, clamping, shortcut, skill curve, taper to 0, determinism by seed) and no engine references. | A green test suite proving the maths | 3 to 4 days |
| **2. Many rafts in one run** | `RivalRaft`, `RaceField`, `StartGrid`, `RivalContacts`; change `RunRequest`, `RunComposer`, `RunTicker` order, `RunScope` ownership and disposal (clean teardown and retry), `LevelRoot.StartSlots` plus validator checks, remove the `is BotIntentSource` special case; `RunResult.Place`. Rivals drive straight (a stub driver) to test the plumbing. Dev-only debug view of the grid and ranks. | Five rafts start from a grid, finish, a place is computed, retry leaves nothing behind | 6 to 8 days |
| **3. Bot driver v1** | `RacerIntentSource` with look-ahead path following, lane offsets, hazard avoidance, raft avoidance, reaction delay, noise, energy rests, stuck recovery, post-finish stop. A headless race simulator (PlayMode, many seeds, fast) that logs finish times, stuck events, collisions. | 100 seeds: every bot finishes, none stuck, none wrong-way | 6 to 8 days |
| **4. Pacing and balance** | Skill bands, personalities, group targets, start spread, taper; difficulty setting; "Fair play"; a balance report from the simulator against the targets in 3.4; tune. | Table of finish places by test-bot style and difficulty within target | 4 to 5 days |
| **5. Presentation** | **Light rival look** (decimated tube and bear, about 6,000 triangles per bot, same textures, original colours from cosmetics); HUD place badge and slim leaderboard; start-grid countdown view; finish banner; result screen with place, bot times, bonus; cue sounds; bot looks and original names (text keys); camera stays on the player; accessibility (place also shown as a number, not colour only; reduced-motion respected); text keys and tests for unused keys. | Screens match a short UX spec; strings in `text.csv` | 4 to 6 days |
| **6. Content and flow** | `RaceDefinition` assets; attach to Meadow River; coin bonus table in data; save and profile fields for best place (version-safe); a "Race / Practice" choice; flow tests (menu to race, retry, quit mid-race, background and resume); updated registers, curve and economy docs. | A full race playable from the menu with a result | 3 to 4 days |
| **7. Hardening** | Phone measurement (vivo 1902 reference), soak (20 minutes of repeated races), ten-retry growth, allocation per frame, hitch count, memory; low-tier bot count and fallbacks; analytics event for place (consent-gated, no personal data); release gate and asset checks; full tests green; owner play-test with notes; fix list. | A performance record in `docs/performance-records`, tests green, notes | 4 to 6 days |
| **8. Later (not planned yet)** | Ghosts (a recorded intent list), more levels with bots, bot items, online fill after a wait. | | |

**Rough total: 32 to 44 working days** for 0 to 7, plus review and fix time. Part 2 and Part 7's phone work are the two places the estimate can slip.

### Order and gates
`0 -> 1 -> 2 -> 3 -> 4 -> 5 -> 6 -> 7`. Parts 1 and the UI spec in 5 can start in parallel with 0. **Gate after 0:** performance numbers fit, or the field size and look are reduced. **Gate after 3:** the simulator is clean before any tuning. **Gate before 7 ends:** tests green and a phone record.

---

## 5. Testing plan

| Kind | Cases |
|---|---|
| Unit (EditMode, Core) | Rank ties and stable order; progress clamp (no shortcut gains a place); skill model monotonic and bounded; taper reaches exactly 0 at the end; the same seed gives the same decisions; energy rest and resume limits |
| Plumbing (PlayMode) | Five rafts start on valid slots; each rival's finish, checkpoint and hazard counts only for itself; pickups are never taken by a bot; retry ten times leaves subscribers and memory as they were; quit mid-race disposes everything; pause and resume keep the order |
| Behaviour (PlayMode, many seeds) | 100 seeds per level: all bots finish; none stuck over 4 s; none leaves the play bounds; no bot passes through a hazard without penalty; no teleport (position change per tick under a limit); after finishing a bot is stationary within N s |
| Fairness and balance | Max bot speed never above the player's maximum; the perfect-line test bot beats every bot at every difficulty; place distribution of steady and careless bots within the targets in 3.4; gap between first two bots under 8 s on average |
| Determinism | Same seed and same player intents give identical finish ticks and places twice |
| Performance | 0 B per steady frame with 5 rafts; `Physics.FixedUpdate` and frame p95 on the reference phone inside budget; draw calls under 150 in the worst place on the course; level load under 3 s; ten-retry memory growth under 20 MB |
| Architecture | Existing `ArchitectureTests` pass unchanged (no statics, no `Find`, Core engine-free); the layer table test still passes (no new layer in the recommended design) |
| Manual | Owner and two outside players: 5 races each, notes on "does it feel fair", "did the bots feel alive", "was any race lonely or hopeless", "anything weird at the start" |

Existing levels and tests (454 EditMode, 106 PlayMode at the time of writing) must stay green at the end of every part.

---

## 6. Risks

| Risk | Impact | Mitigation |
|---|---|---|
| Five rafts exceed the triangle budget (measured: about 138,000 with the full model) or the draw-call and physics budget on the reference phone | High | Light rival look (2b); the levers in 3.5; fewer bots on the low tier; Part 7 phone record |
| Single-raft assumptions are deeper than the audit saw (`ContactResolver`, `RunScope`, referee) | High | Part 0 reads each; Part 2 has its own plumbing tests before any AI |
| Bots pile up or pin the player at the start grid or around a hazard | Medium | Wide grid, soft contact, stuck recovery, grid-position tests, the lane offsets |
| Catch-up feels cheated or invisible so the race feels random | Medium | Skill-based and bounded, fades out, "Fair play" switch, play-test early |
| Race is too easy or too hard | Medium | Balance harness plus owner play-tests; all numbers are data |
| Determinism breaks (physics float differences between devices) | Low now, high if online | Bots are seeded and tick-based; record intents; do not promise cross-device identical races until online is decided |
| Result and save formats change | Medium | New fields default to "not a race"; save version and upgrade-fixture tests |
| Bots take coins or distort the economy | Medium | Rival contact sink ignores pickups; coin bonus is a data table reviewed by the owner |
| Licence of the environment packs is unconfirmed | Unrelated to bots but blocks the Meadow River release | Owner to confirm (register rows are "owner to confirm") |
| Copying another game | Legal | Only concepts from Application 1 are used; names, numbers, code and art are ours; the notes are study material |

---

## 7. Acceptance criteria (definition of done)
- 4 bots start with the player from a grid in Meadow River and all finish; places 1 to 5 are shown during the race and on the result screen.
- The five existing levels, their saves, stars and tests are unchanged and green.
- Bots obey the same physics and energy rules; their top power never exceeds the player's.
- Perfect-line play wins at every difficulty; a steady bot wins or places 2nd most of the time; a careless bot rarely wins; no lonely or hopeless races in the balance report.
- 100 simulated races: no stuck bot, no bot out of bounds, no teleport, no stalled finish.
- On the reference phone: p95 frame time and hitches inside the budget table with the standard tier's bot count and the low tier's reduced count; 0 B per steady frame; level load under 3 s; ten-retry growth under 20 MB.
- A "Fair play" option and an easy / normal / hard choice exist and persist.
- Place is readable without colour; all text is in `text.csv`; analytics (if any) respect consent and contain no personal data.
- Decision record, risk register, difficulty curve, economy and performance docs updated; the full tests pass.

---

## 8. Questions for the owner (answers change the plan)
1. **D1 to D4 above** (field size, bumping, coins and hazards, what place changes).
2. Should the **first race be Meadow River only**, with the five older levels left without bots until you have compared them?
3. Do you want a **"Race" on/off choice** for the player, or is a race level always a race?
4. Bot **names and looks**: original list written by us (recommended), or do you have names in mind?
5. Is the **coin bonus by place** (a data table) acceptable, or should place be only for bragging?
6. Is a **phone** available to the work during Parts 0 and 7 (none was connected at the last attempt)?

---

## 9. What this keeps open for later
- **Ghosts:** a recorded intent list replayed by an `IIntentSource`.
- **Online fill:** after a wait, fill empty seats with these same bots (Application 1 waited 20 to 30 s).
- **More levels with bots:** a `RaceDefinition` on each, by data only.
- **Adaptive difficulty:** the skill band moves with the player's recent places (offered only with a visible switch).
- **Bot items:** a later design question; not needed for a good race.
