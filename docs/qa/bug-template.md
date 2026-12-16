# Bug report template

Copy this into the issue. Attach the report file the developer panel writes ("write report").

- **Build number and variant** (Settings screen, or the first lines of the report):
- **Phone and Android version:**
- **Level id:**
- **What I did** (numbered steps):
- **What I expected:**
- **What happened:**
- **How often** (always, sometimes, once):
- **Report file** (`reports/report-*.txt` in the app's data folder; `adb pull /sdcard/Android/data/<package>/files/reports`):
- **Is it a rule, save or state bug?** If yes, a test named `Regression_<issueId>_<behaviour>` is added with the fix (R-42).
- **Severity:** blocker (data loss, crash, privacy, child safety, cannot progress) · major · minor

The report holds no device identifier, no profile contents and no typed text. Do not add any.
