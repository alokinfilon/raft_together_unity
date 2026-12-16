# Test ids from the architecture documents, and the tests that hold them

| Id | What | Test |
|---|---|---|
| G-01 | boot with fakes reaches the menu, no errors | `BootAndScenesTests.EveryStageOfTheStartIsReportedAndTheAppIsAtTheMenu` |
| G-02 | one coin is taken once | `LevelTests.ACoinIsTakenOnce` |
| G-03 | a hazard costs a try and starts a recovery | `LevelTests.AHazardCostsATryAndStartsARecovery` |
| G-04 | leaving the world respawns at the last checkpoint | `LevelTests.LeavingTheWorldPutsTheRaftBackAtTheLastCheckpoint` |
| G-05 | contacts are kept once per tick, hazards never crowded out | `LevelTests.ContactsAreKeptOncePerTickAndHazardsNeverCrowdedOut` |
| G-06 | a fast raft meets a thin finish | `LevelTests.TheFastestRaftDoesNotTunnelThroughTheFinish` |
| G-07 | pause freezes the run clock exactly | `LevelTests.APausedEngineFreezesTheRunClock` |
| G-09 | quit during preparing or load ends at the menu | `BootAndScenesTests.QuittingWhileALoadIsUnderWayEndsAtTheMenuWithNothingLeft`, `QuittingTheRealLoadAtOnceLeavesNoPlaySceneAndNoHold` |
| G-10 | content provider fails or hangs | not applicable: there is no content provider (decision 0014). The load that hangs or fails is held by `ALoadThatNeverAnswersEndsAtTheMenuAndALateAnswerIsDiscarded` and `ALoadThatFailsEndsAtTheMenuWithAMessage`. |
| G-11 | held input is let go on leaving | `InputLifecycleTests.HeldThrustIsLetGoWhenTheAppLeavesAndStaysSoUntilANewPress` |
| G-12 | trigger in tick N is judged in the post-step of tick N | `LevelTests.ATriggerEnteredInOneTickIsJudgedAtTheStartOfTheNext`, `TheOrderingHoldsWhateverTheFrameRhythm` |
| G-13 | a one-frame tap is applied on the next tick | `InputTests.OnePressIsOneActionAtAnyFrameRate` (to the intent); the motor side is `RaftPhysicsTests.ThrustDrivesForwardAndTheRaftGlidesWhenReleased` |
| G-14 | a hanging or throwing optional stage falls back | `BootTests.AnOptionalStageThatHangsIsReplacedByItsFallbackAndTheStartGoesOn`, `...ThatThrows...` |
| G-15 | consent denied: nothing optional starts or is forwarded | `DiagnosticsTests.DeniedConsentFlushesNothingAndGrantingLaterReplaysNothing`, `CrashReportingIsItsOwnConsentAndNothingElseOpensIt` |
| G-16 | finish while recovering wins one tick after the return | `RunRefereeTests.AFinishWhileRecoveringWinsOneTickAfterTheReturn` |
| U-04…U-09 | energy and referee rules | `RunRefereeTests` |

Ids with no test are listed as open in `risk-register.md`. A test named `Regression_<issueId>_<behaviour>` is added for every fixed rule bug.

## Phases 26 to 30 (added with decision 0018)

| Rule | Test |
|---|---|
| Only level 1 is open at first; a win opens the next; a loss opens nothing; a finished level stays open; reset closes all but the first; no Next after the last level | `UnlockTests` |
| The flow refuses a locked or unknown level with a warning | `UnlockTests.TheFlowRefusesA...`, `...AnUnknownId...` |
| Quality tiers: data checked, missing or bad data falls back with one warning, no gameplay field | `QualityTierTests` |
| No billing, ad, analytics package, plugin, type, engine service or text key | `MonetizationAbsenceTests` |
| A win sends exactly start and finish, nothing without consent; a hanging adapter does not delay | `LevelTests.AWinProducesExactly...`, `DiagnosticsTests.TrackingThroughAHangingAdapter...` |
