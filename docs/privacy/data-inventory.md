# Data inventory (draft, not reviewed)

Phase 29. A draft for the privacy owner. **No one has reviewed or approved this.** It is not legal advice.
It lists each piece of information the app could handle. Today nothing leaves the device: the only
analytics adapter is `NullAnalytics` and there is no crash vendor.

## What the app keeps on the device

| Data | Purpose | Retention | Leaves the device? | Deletion |
|---|---|---|---|---|
| Profile (levels done, stars, coins, cosmetics owned and worn, milestones, remembered run ids) | progress | until reset or uninstall | no | Settings, reset progress (two confirmations), or uninstall |
| Settings (audio, controls, quality, vibration, volumes) | comfort | until reset or uninstall | no | uninstall |
| Consent answers (analytics, crash reporting; default denied) | the gate | until uninstall | no | uninstall |
| Log ring (recent lines) | fixing faults | memory only; a small file in development builds | no | uninstall |
| Performance records (development builds only) | measuring | until deleted | no | delete the folder |

## What could leave the device if a vendor is approved (not built)

The typed event list has four fields only: kind, content id, a number, a duration in milliseconds. Kinds:
app ready (boot time in five steps), run started (attempt number), run finished (win or loss code, time),
checkpoint reached, load failed (status code), save recovered (code), setting changed (name and 0 or 1).
No position, name, email, device id, advertising id, location, time of day or free text.

| Field | Purpose | Retention | Processor | Region | Deletion route |
|---|---|---|---|---|---|
| the typed events above | learn where players get stuck | _to decide_ | _none chosen_ | _to decide_ | _to decide with the vendor_ |
| crash report (type, stack, the allowed keys only) | fix crashes | _to decide_ | _none chosen_ | _to decide_ | _to decide with the vendor_ |

## What the engine and the platform do by themselves (to verify on the pinned version)

- The engine's analytics, ads, purchasing, performance-reporting and cloud-diagnostics services are off in
  the project settings (a test checks it). The connect settings still hold default engine URLs; with the
  services off the app should not call them. **To verify** with the first network observation (D-12).
- The store (Google Play) shows its own install and crash statistics to the developer account; that is
  the store's, not the app's. **To verify** what the console collects and the retention.
- Android may back up app data to the user's account if backup is allowed. **To verify** the manifest
  setting for backup and whether the save should be included.

## Open for the privacy owner and the legal adviser

1. Is a privacy screen needed now (nothing is collected) or only when a vendor exists? Draft in `docs/privacy/privacy-decision.md`.
2. Age rating and the families-policy answer.
3. Which regions the first release covers.
4. D-12 first pass: capture a full session on a fresh install (consent denied, then granted if choices exist) and compare hosts and fields with this table. Not done; needs a phone and a person.
