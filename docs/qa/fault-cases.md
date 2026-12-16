# Fault cases on the phone (phase 32)

Dev and QA builds only. Open the developer panel (the dev button, or three fingers held on the screen).
Start-up faults are used once and then deleted, so a fault can never loop. To clear them without the panel:
delete `dev_save_fault.txt` and `dev_stage_hang.txt` from `/sdcard/Android/data/<package>/files/` with adb, or press
**clear armed faults**. A banner "FAULTS ARMED" shows on the panel when any is waiting.

| # | Case | Do | Expect |
|---|---|---|---|
| 1 | Level fails to load | **load fails**, then play a level | back at the menu with a message; nothing stays loaded |
| 2 | Level times out | **load times out**, play | the same, with the timeout message |
| 3 | Level never answers | **load hangs**, play, then back | the load is cancelled; the menu is usable |
| 4 | Analytics adapter throws | **analytics throws**, play and finish a level | the result is unchanged; one warning in the log |
| 5 | Analytics hangs | **analytics hangs**, go to the menu | the menu is not delayed |
| 6 | Crash reporter throws | **crash reporter throws**, cause a log warning | game unaffected; logged once, no loop |
| 7 | Consent never answers | **next start: consent hangs**, restart | the menu is reached after the stage deadline; consent is denied |
| 8 | Save recovered from backup | **next start: recovered**, restart | the "save recovered" notice |
| 9 | Save damaged, no backup | **next start: fresh** and **truncated**, restart | the "started fresh" notice |
| 10 | Save from a newer version | **next start: newer**, restart | read-only mode with a message; nothing is overwritten |
| 11 | Writes fail | **next start: writefail**, restart, finish a level | the game goes on; the profile stays dirty; no crash |
| 12 | Files unreadable | **next start: ioerror**, restart | a message; the game starts without losing the real files |

**Content faults** (content port): there is no content port (decision 0014, content is reached through the catalogue),
so "content fails" is covered by cases 1 to 3.
**Low memory:** there is no panel seam for the signal by decision (only the lifecycle relay publishes it in
shipping code); the panel's **low memory** button calls the relay's own method, and a real signal is sent with
`Tools\lifecycle-kill.ps1 -Mode trim`.

After each case press **write report** and pull the report: `adb pull /sdcard/Android/data/<package>/files/reports`.
Dev B runs the ten cases from this page alone and fixes any gap in the page.
