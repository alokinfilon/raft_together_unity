# 0013 Fixes from the check of documents 35 to 40

## Done
- QA build is now a release-style build (not a Development build); it still carries the developer tools.
- Every build runs pre-build checks (`BuildChecks.Before`): editor version, `GAME_DEV` not saved in player settings, minimum API level, and for qa/release also Git LFS pointers and the project part of the release gate.
- Facts the gate compares against live in plain text under `Tools/allowlists/` (permissions, component prefixes, ABIs, editor version, API level, size limit). A missing file fails the build.
- `ReleaseGate.Artifact` / `Archive` now also check size, ABI, secrets and private paths, permissions against the allow list, unknown components, and a debuggable flag. Dev-tool markers and the debuggable flag are tolerated only in qa.
- Symbols are produced for qa/release; `BuildArchive.Collect` keeps artifact, symbols, size log, package lock, manifest, test results and inspection under `Builds/archive/<n>-<variant>/` and fails the build naming anything missing.
- `RecordingLog` can fail a test on an unexpected Error (`AssertNoErrors`).
- Records added: `docs/risk-and-debt-register.md`, `docs/exceptions.md`, `docs/folder-structure-deviations.md`, `docs/signing-key-handling.md`, `docs/build-runner-setup.md`, `docs/rollout-and-halt-rule.md`; `Assets/Plugins` noted in the third-party register.
- Draft CI file `.github/workflows/build.yml` (manual trigger only, self-hosted runner). Never run.

## Not done here, and why
- Tests G-06, G-09, G-11, G-12, a `Regression_` example, shared fakes (`ScriptedIntentSource`, fake consent service): not written in this round.
- `AppRoot` private `_`-fields (needs `FormerlySerializedAs` and test access changes), `Async` suffixes, a banned-API scan for unseeded random: not done; the scene would need to be re-checked.
- Needs hardware, keys or accounts: phone measurements, device smoke run, signing key, CI runner, real `.aab` inspection, staged rollout, legal and store owners.
- The release gate has never seen a real `.aab`; its first run may need allow-list decisions.
