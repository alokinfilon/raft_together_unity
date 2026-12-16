# Verification log

Each row: item, value used, source, date, who. A threshold older than the release candidate is cleared here.

| Item | Value used | Source | Date checked | Who |
|---|---|---|---|---|
| Unity editor | 6000.3.30f1 | pinned in `Tools/allowlists/build.txt` and project settings | 2026-12-16 | assistant (from files) |
| Minimum API | 25 | decision in `build.txt` | 2026-12-16 | assistant (from files) |
| Target API in the dev build | 36 | `dumpsys package` on the reference phone | 2026-12-16 | assistant |
| Store target-API requirement and deadline | **not checked** | needs the current store policy page | | |
| 16 KB page-size requirement for native libraries | **not checked** | needs the current store and Android documentation and a zipalign run | | |
| Graphics API list | not reviewed | | | |
| Splash screen licence terms for the pinned version | **not checked** | | | |
