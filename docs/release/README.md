# Android release (phase 35)

Status: **blocked on owner decisions.** Nothing here may be marked done until the owner has chosen the title and the application id and made the upload key.

| Item | State |
|---|---|
| Title and trademark search | not done (owner, legal advice); the working title is not cleared |
| Application id | placeholder `com.example.raft`; a release build is marked "not uploadable" and `-raftUpload` refuses it (`ReleaseIdentityTests`) |
| Upload key | none exists; every build is debug-signed; procedure in `signing-key.md` |
| App Bundle | produced by the script; arm64 only (`Tools\allowlists\abis.txt`) |
| Manifest review | first pass from the dev build in `manifest.md`; the real one needs a release bundle |
| Target and minimum API | min 25 decided; the store's current target-API requirement and deadline are **not yet read** |
| Icons, splash, app name | placeholders; no final art |
| In-app privacy entry | text-only privacy screen exists (018) |
| Release candidate, upgrade baseline, D-10 on the final id | not possible before the id and the key |
| Crash reporter status | none; **a blocker for external distribution** |

Files: `identity.md` (decision record to sign), `signing-key.md` (procedure), `manifest.md` (permission and component review), `verification-log.md` (what was checked, against what, when).
