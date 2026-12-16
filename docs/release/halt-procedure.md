# Halt procedure (fix forward)

1. Anyone may raise a halt condition (`docs/rollout-and-halt-rule.md`). The product owner decides within the day.
2. Pause the staged rollout in the console. Record time, stage and reason in the rollout log.
3. Do not roll back the store build. Reproduce on a debug twin, branch with `Tools/hotfix-branch.ps1 <issue> <released-tag>`.
4. Fix with the smallest change. Add a regression test with a test id. Run the full tests, the release gate, the lifecycle and upgrade checks (`ReleasedUpgradeTests`).
5. New version code (strictly higher; the build number gate enforces it), a new candidate, a fresh archive, a new verification-log row.
6. Resume at the stage where the halt happened, with a stage length restarted.
7. Write a short note: cause, detection, time to fix, what check would have caught it. Update the risk register.
8. Support reply for affected users: `docs/store/support.md`.

Open (device D-08): the procedure has not been rehearsed against a real console.
