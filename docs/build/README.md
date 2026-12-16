# Build pipeline (phase 34)

All distributed builds come from `Tools\build.ps1`, never from the editor menu. Close the Unity editor first.

| Variant | Command | Result | Id | Signing | Dev tools |
|---|---|---|---|---|---|
| dev | `.\Tools\build.ps1 -SkipTests` | `Builds\raft-dev.apk`, development build | `.dev` | debug key | yes |
| qa | `.\Tools\build.ps1 -Variant qa -Version 0.2.0 -BuildNumber 3` | `Builds\raft-qa.apk` | `.qa` | debug key (team test key not made yet) | yes (`GAME_DEV`) |
| release | `.\Tools\build.ps1 -Variant release -Version 0.2.0 -BuildNumber 4` | `Builds\raft-release.aab` (App Bundle), **not uploadable** | placeholder `com.example.raft` | debug key | no |

Refusals: a dirty tree for qa and release; the wrong editor version; `GAME_DEV` saved in the player settings; the wrong minimum
API; an unfilled Git LFS file; a build number not higher than the last (index in `Builds\archive\index.txt`, written after
a successful archive); an unsigned or expired exception in `Tools\allowlists\exceptions.txt`; failing tests (unless `-SkipTests`, dev only in practice).
Settings the script changes (id, name, version, version code, stamp, symbols, bundle flag) are put back after success, failure and cancellation.
`-raftUpload` (passed to the Unity method) refuses a placeholder id or a missing `RAFT_KEYSTORE`.

After a qa or release build the artifact is inspected (`Game.Editor.Build.ReleaseGate.Archive`): permissions, components, vendors,
development code, debuggable flag, processors, size limit, key material and private paths, against `Tools\allowlists`.
`Tools\inspect.ps1 -Artifact <file>` runs it on any file and checks 16 KB page alignment when zipalign is installed.
Thresholds (`build.txt`) carry a `verified` date; an old or missing date is a warning that phase 35 must clear.

The archive entry (`Builds\archive\<n>-<variant>`) holds the artifact, symbols, size log, test results, inspection report and package lock.
`Tools\archive.ps1 -Number n -Variant v -To <second place>` makes the second copy and checks it. Keep every externally distributed build as long as it may be installed.

| Tool | Purpose | State |
|---|---|---|
| `Tools\selftest.ps1` | seeded violations must fail the gate (`InspectionRuleTests`, `ReleaseGateTests`) | runs here |
| `Tools\inspect.ps1` | inspect any built file | runs here |
| `Tools\archive.ps1` | second copy | written, not run |
| `Tools\bundle-to-apks.ps1` | device APKs from the bundle | needs Java and bundletool, not run |
| `Tools\symbolicate.ps1` | readable native stack from an archived build | needs a real crash and ndk-stack, not run |
| `Tools\smoke-device.ps1` | nightly device smoke | runs on a connected phone |

## Triggers (draft, `.github/workflows`, never run)
Branch commit: compile, validators, EditMode. Merge: plus PlayMode and a compile without `GAME_DEV`. Nightly: clean checkout, release build,
inspection, device smoke, QA build. Tag: full gate and archive. Weekly: clean build without a cached `Library`, duration recorded.
No runner exists, so none of these has run. Secrets are runner environment values only; logs are scanned for key material by the inspection.

## Not done
No obfuscation by decision. Stripping level and the preservation rules for the serializer are as the project has them; the save round trip passes on the QA build only
once someone runs it. A symbolicated stack from an archived build has not been made. Two clean builds of one tag have not been compared. A fresh machine has not been set up from this page.
