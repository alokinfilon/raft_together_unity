# Hotfix procedure

1. `Tools/hotfix-branch.ps1 <issue> <released-tag>` creates `fix/<issue>` from the tag of the released build.
2. Smallest change, a regression test, full tests, release gate, upgrade tests.
3. Higher version code, new archive, verification-log row, rollout from the stage the issue was found in (or internal if the fix touches saves).
4. Merge back to main; a merge conflict with newer work is resolved on main, not in the release branch.
5. Ledger entry and a risk register update.
