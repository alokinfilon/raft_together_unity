# Rollout and halt rule

Stages: internal test, closed test, 1%, 5%, 20%, 50%, 100%. Each stage waits at least 24 hours and moves on only if the earlier stage shows no crash-free-session drop below 99.5% and no new top crash.
Halt: stop the rollout, do not roll back the store build; ship a fixed build with a higher build number. Halt triggers: crash-free sessions under 99%, a save-loss report, a consent or privacy report, a store policy warning.
Owner of the call: the product owner. Open: nobody is named, no store account, and nothing has been rolled out.
