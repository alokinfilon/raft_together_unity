# Residency notes

`Tools\validate-content.ps1` writes `Logs/residency.txt`: what the boot scene keeps loaded by folder, then for each level the assets only it uses (unique) and those another level or the boot scene also uses (shared), and the texture total against its budget (100 MB, starting value, to be set from the phone).

The development panel button **residency** lists what is loaded now (textures, meshes, clips, estimated memory). Take it at the cold menu on a development build and compare it with the report. Differences, once measured, are written here.

| Date | Build | Report total | Probe total | Explanation |
|---|---|---|---|---|
| (not measured yet: needs a development build on the reference phone) | | | | |
