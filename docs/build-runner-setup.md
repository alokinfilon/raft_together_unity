# Build runner setup

Needed on the one machine that builds: Windows, Unity 6000.3.30f1 with the Android module (SDK, NDK, OpenJDK), Git with LFS, PowerShell 5.1, the project cloned clean.
Steps: install the editor version in `Tools/allowlists/build.txt`; run `Tools/test.ps1` once by hand; run `Tools/build.ps1 -Variant qa`; check `Builds/archive/<n>-qa/`.
The workflow draft `.github/workflows/build.yml` expects a self-hosted runner labelled `self-hosted, windows, unity`. It has never been run; nothing here proves it works.
Open: the machine, the runner registration and the secret store.
