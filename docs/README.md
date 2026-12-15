# Setup on a clean machine

1. Install Git and Git LFS (`git lfs install`), Unity Hub, and Unity 6000.3.30f1 with Android Build Support, Android SDK and NDK Tools and OpenJDK.
2. Clone the repository, then `git lfs pull`.
3. Run `.\Tools\setup-merge.ps1` (sets the Unity merge tool).
4. Close the editor, then `.\Tools\test.ps1` (EditMode then PlayMode; results in `Logs\`).
5. Build: `.\Tools\build.ps1` (dev), or `-Variant qa` / `-Variant release` with `-Version x.y.z -BuildNumber n` on a committed tree. Qa and release builds are inspected and archived in `Builds\archive\`.
6. Install: `adb install -r Builds\raft-dev.apk`.

See `environment.md` for versions, `roles.md`, `risk-register.md`, `long-lead.md`, `build-runner-setup.md`.
Gaps in these steps are bugs in this file: fix them here.
