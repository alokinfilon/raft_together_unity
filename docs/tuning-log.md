# Tuning log

How a value changes without code: edit the field in the tuning, raft or hazard asset (`Assets/_Project/Data/`), play the level, write one line here. The assets are read-only at run time; `APlayLeavesTheDefinitionsAsItFoundThem` proves a run never writes them. Out-of-range values are refused when the run is composed, with a message.

| Date | Asset | Field | From | To | Why / what was seen |
|---|---|---|---|---|---|
| 2026-12-15 | (first entry: procedure followed once) | | | | Not yet done by a second person; to be done at the first feel session on the reference phone. |

Remote values: `RemoteKeys` (code) names each key with its shipped answer and range. Only `run.load_deadline_seconds` (10, range 3–30) exists. `DefaultRemoteConfig` has no network.
