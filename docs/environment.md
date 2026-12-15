# Environment

| Item | Value |
|------|-------|
| Editor | Unity 6000.3.30f1 (also in `Tools/allowlists/build.txt`) |
| Modules | Android Build Support, Android SDK and NDK Tools, OpenJDK |
| Scripting backend, architecture | IL2CPP, arm64-v8a only |
| Minimum API level | 25 (`Tools/allowlists/build.txt`) |
| Target API level | automatic (highest installed); to be fixed before the first store upload |
| Application id | placeholder `com.example.raft` (`.dev` and `.qa` suffixes for those variants) |
| Colour space, input | see `ProjectSettings`; Input System only |
| Build machine | the one development computer; no runner yet |
| Reference phone | vivo 1902 (MediaTek MT6765), Android 9 (API 28), about 3.8 GB RAM, arm64-v8a, 720×1544 at 320 dpi. Connected 2026-12-15; nothing measured on it yet. Cold start: not recorded. |
| Download size budget | 150 MB (`Tools/allowlists/build.txt`) |
