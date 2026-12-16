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
| G-10 | content provider fails or hangs | `BootAndScenesTests` (see below); not applicable as a provider: there is none (decision 0014). The load that hangs or fails is held by `ALoadThatNeverAnswersEndsAtTheMenuAndALateAnswerIsDiscarded` and `ALoadThatFailsEndsAtTheMenuWithAMessage`. |
| G-11 | held input is let go on leaving | `InputLifecycleTests.HeldThrustIsLetGoWhenTheAppLeavesAndStaysSoUntilANewPress` |
| G-12 | trigger in tick N is judged in the post-step of tick N | `LevelTests.ATriggerEnteredInOneTickIsJudgedAtTheStartOfTheNext`, `TheOrderingHoldsWhateverTheFrameRhythm` |
| G-13 | a one-frame tap is applied on the next tick | `InputTests.OnePressIsOneActionAtAnyFrameRate` (to the intent); the motor side is `RaftPhysicsTests.ThrustDrivesForwardAndTheRaftGlidesWhenReleased` |
| G-14 | a hanging or throwing optional stage falls back | `BootTests.AnOptionalStageThatHangsIsReplacedByItsFallbackAndTheStartGoesOn`, `...ThatThrows...` |
| G-15 | consent denied: nothing optional starts or is forwarded | `DiagnosticsTests.DeniedConsentFlushesNothingAndGrantingLaterReplaysNothing`, `CrashReportingIsItsOwnConsentAndNothingElseOpensIt` |
| G-16 | finish while recovering wins one tick after the return | `RunRulesTests.AFinishWhileRecoveringWinsOneTickAfterTheReturn` |
| G-08 | ten retries leave one level instance and equal counts | `AppSceneTests.TenRetriesLeaveTheAppEventsAsTheyWere`, `LevelTests.TenRetriesLeaveTheSameNumberOfObjects` |
| U-01 | every legal run transition is accepted and published once | `RunRulesTests.EveryLegalMoveSucceedsAndIsPublished` |
| U-02 | every other pair is refused and logged | `RunRulesTests.EveryOtherPairIsRefusedAndLogged` |
| U-03 | quitting from every early phase reaches Leaving | `RunRulesTests.EveryLegalMoveSucceedsAndIsPublished` (the table includes each Leaving move), `RunRulesTests.QuittingWhileAFinishIsLatchedProducesNoResult` |
| U-04 | energy never below zero; thrust refused or weakened | `RunRulesTests.EnergyNeverGoesBelowZeroAndThrustIsRefused`, `RunRulesTests.AfterEmptyThrustWaitsForTheMinimum` |
| U-05 | refill clamps with one event | `RunRulesTests.RefillWaitsThenClampsWithOneEventPerVisibleChange` |
| U-06 | finish and fatal hit in one tick follow the rule | `RunRulesTests.AFinishAndALosingHitInOneTickFollowTheRule` |
| U-07 | two finish reports give one result | `RunRulesTests.OneResultWhateverFollows`, `RunRulesTests.RunFinishedIsPublishedOnceUnderDuplicateContacts` |
| U-08 | attempt limit and unlimited | `RunRulesTests.TheThirdHitOfThreeLosesAndZeroMeansUnlimited` |
| U-09 | checkpoints only move forward | `RunRulesTests.OnlyForwardCheckpointsCount` |
| U-10 | two holds, either order, double dispose | `AppTests.ThePauseLastsWhileAnyoneHoldsIt`, `LifecycleTests.TwoHoldsGoInEitherOrderAndTheEngineIsToldOnce` |
| U-11 | signals and bags: dispose, then publish; unsubscribe while publishing | `RunRulesTests.ADisposedBagCallsNothingAndDisposesLateItems`, `RunRulesTests.UnsubscribeAndSubscribeDuringPublish` |
| U-12 | the profile round trips | `SavingTests.UnknownFieldsSurviveBeingWrittenAgain`, `ProgressionTests` |
| U-13 | a flipped byte loads the backup | `SavingTests.ADamagedPrimaryFallsBackToTheBackup` |
| U-14 | both files bad: fresh start, files kept | `SavingTests.BothDamagedStartsFreshAndKeepsTheFiles` |
| U-15 | a failure at each write step leaves the old or the new | `SavingTests.AKillAtAnyStepLeavesTheOldOrTheNew`, `SavingTests.FailedWritesKeepTheChangesAndAreAnnounced` |
| U-16 | newer schema read-only; unreadable is not damage | `SavingTests.ANewerSchemaIsNeverTouched`, `SavingTests.UnreadableStorageIsNotDamage` |
| U-17 | fixtures migrate, running twice is stable | `SavingTests.TheStoredSaveFromTheGodotVersionStillLoads`, `SavingTests.MigrationStepsRunInOrderAndBeforeDefaults` |
| U-18 | a result applies once; best time kept | `SavingTests.AResultCountsOnceAndBestTimeOnlyImproves` |

Ids with no test are listed as open in `risk-register.md`. A test named `Regression_<issueId>_<behaviour>` is added for every fixed rule bug.

## Phases 26 to 30 (added with decision 0018)

| Rule | Test |
|---|---|
| Only level 1 is open at first; a win opens the next; a loss opens nothing; a finished level stays open; reset closes all but the first; no Next after the last level | `UnlockTests` |
| The flow refuses a locked or unknown level with a warning | `UnlockTests.TheFlowRefusesA...`, `...AnUnknownId...` |
| Quality tiers: data checked, missing or bad data falls back with one warning, no gameplay field | `QualityTierTests` |
| No billing, ad, analytics package, plugin, type, engine service or text key | `MonetizationAbsenceTests` |
| A win sends exactly start and finish, nothing without consent; a hanging adapter does not delay | `LevelTests.AWinProducesExactly...`, `DiagnosticsTests.TrackingThroughAHangingAdapter...` |

## Phases 31 to 35 (added with decision 0021)

| Rule | Test |
|---|---|
| Every lifecycle sequence of up to five signals ends free; leaving during a load; repeated notices | `MobileTests` |
| Backup rules complete and consistent; consent and temp files stay out | `MobileTests.TheBackupRulesAreCompleteAndAgree`, `TheValidatorFindsRulesThatLeak...` |
| Device tier exceptions decide the tier, incomplete ones are ignored and reported | `MobileTests` |
| No development or test script in a release scene or prefab | `DebugToolsTests` |
| Armed start-up faults are shown and cleared; the report has every field and keeps ten | `DevToolsTests.AReportHasEveryListedField...`, `AnArmedStartUpFault...` |
| Every U and G id is listed and each named test exists | `TestIdCoverageTests` |
| No literal player text; pseudo language; unused-key report | `TextKeyTests` |
| The gate fails on seeded violations; build numbers, exceptions, thresholds | `InspectionRuleTests` |
| Variant ids; a placeholder release cannot be uploaded | `ReleaseIdentityTests` |
| Fixtures load at the current schema, unknown ids kept, released ids never vanish | `ReleasedUpgradeTests` |
