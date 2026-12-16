# Merged manifest review

**First pass, from the installed dev build** (`dumpsys package com.example.raft.dev`, 2026-12-16). The release bundle's manifest has not been reviewed line by line.

| Line | Value | Reason or action |
|---|---|---|
| permissions | `INTERNET` and a dynamic-receiver permission | **Development builds only**: Unity adds network access to a development build for the profiler. A release build must ask for none (`forceInternetPermission` is off; `Tools/allowlists/permissions.txt` is empty and the inspection fails any permission). Confirm on the first release bundle. |
| debuggable | true | development build; the release inspection fails a debuggable flag |
| allow backup | true | on purpose: the save and settings travel (decision 0008); rules checked by `AndroidConfigValidator` |
| cleartext traffic | false | set by the local library; the project check fails `true` |
| target / min API | 36 / 25 | min decided; target to be checked against the store requirement |
| entry activity | `com.unity3d.player.UnityPlayerGameActivity` | listed by prefix in `components.txt` |
| orientation, resize, configuration handling, exported flags, back behaviour | not yet reviewed | needs the release bundle's manifest |
| permissions never allowed | location, contacts, camera, microphone, advertising id | the inspection fails each |
