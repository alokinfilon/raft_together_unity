# Content update (new level, cosmetic, tuning)

Content is data in the catalogue (decision 0014). A content release is a normal release: new version code, full gate.
- Released ids never vanish or change type: `ReleasedIdValidator` checks the catalogue against `docs/operations/released-ids.txt`. A removed id must be listed as retired.
- Add new ids; write the released snapshot at release time (the release archive step appends `version | id | type`).
- Saves keep records for ids no longer in the catalogue (tolerated, proven by `ReleasedUpgradeTests`).
- Remote configuration: none (decision 0022). Anything that changes behaviour ships in a build.
