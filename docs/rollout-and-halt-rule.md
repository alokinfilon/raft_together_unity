# Rollout and halt rule

Reconciled with phase 37. The numbers below are working assumptions until the owner confirms them against the store's current rules (**verify the console**).

Stages: internal test, closed test, 1%, 5%, 20%, 50%, 100%.
- Every stage lasts at least 2 calendar days and until the stage has enough sessions to read (the figure is set in `docs/release/release-criteria.md`). The earlier "24 hours" is replaced.
- A stage moves on only if crash-free sessions stay at or above 99.5%, no new top crash appears, and no halt condition is open.
- Halt: crash-free sessions below 99.5% at any stage, any save-loss report, any consent or privacy report, any store policy warning. (The earlier 99% line is removed: one number only.)
- Halt means: stop the rollout, do not roll back the store build, ship a fixed build with a higher version code (fix forward). Procedure: `docs/release/halt-procedure.md`.
- Owner of the call: the product owner. Open: nobody is named, no store account, nothing has been rolled out.
