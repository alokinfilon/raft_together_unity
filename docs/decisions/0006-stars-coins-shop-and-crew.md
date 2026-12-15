# 0006: stars, coins, the shop and the AI crew

- Date: 2026-12-15
- Status: built and tested (EditMode 141, PlayMode 54, all passing). The look of the hats, the
  tints and the four riders on the tube has not been seen on a screen: check it by eye, and
  adjust `ProgressionContent` and `RaftDresser` if something sits wrong.

All content is original: colours and hats are made in code from a tint and a shape.

## Stars
- One star for winning; one for finishing with no more hits than the level allows
  (`starMaxHits`); one for finishing within `starParSeconds`. Set per level in
  `ProgressionContent`; the par is about 1.4 times what the test bot needs on a clean line.
- The referee rates the run (`StarRating`, pure) and the profile keeps the best per level.

## Coins
- A run pays 1 per pickup (won or lost), 5 for a win, and 10 for each star better than the best
  so far. A run is paid once (its id is remembered). `Economy` holds the numbers.
- Saved under `wallet` in the profile. Old saves have none and start at 0; the schema version is
  unchanged because a missing field already reads as its default.

## Shop and cosmetics
- Three slots (`CosmeticSlots`): raft tube colour, rider colour, hat. Each slot has exactly one
  free item (checked by `ContentChecks`). 16 items, 40 to 300 coins.
- `ShopService` (Core) holds the rules; purchases and choices are written at once. A profile
  this version may not write sells nothing. Buying an item also wears it.
- Looks go in a `MaterialPropertyBlock`, so shared materials are never changed, and nothing in
  a look can change how the raft moves.

## Crew
- With "Crew mates" on (default), three crew ride with the player: four riders on the raft.
  Off, the player rides alone.
- A crew mate takes a seat beside the player's rider and rows only when the player rows, in
  strokes, a little late, and not every time. It never sets a course, so the player stays the
  one who steers. Choices come from a seed, so a level plays the same each time.
- Each crew mate gives 0.2 of the player's push (`RaftDefinition.crewShare`). Crew rowing costs
  no energy; only the player's does. When the raft is out of energy, everyone stops.
- Existing level tests run alone, with no crew, so their timings are unchanged.

## Not done
- Online play, by agreement. Nothing here depends on it: a remote player would be one more
  `IIntentSource`, in place of a crew mate.
