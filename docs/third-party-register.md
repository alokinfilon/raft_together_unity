# Third-party register

Everything the project depends on that it did not write. `Packages/manifest.json` and this
table are kept in step by `ReleaseGate` (run by a test and before a release build): a package in one and not the other fails it, and so does any ad, billing, analytics or network package.

| Package | Version | Source | Licence | Used for |
|---|---|---|---|---|
| com.unity.inputsystem | 1.20.1 | Unity registry | Unity Companion | touch, keyboard and the back gesture |
| com.unity.render-pipelines.universal | 17.3.0 | Unity registry | Unity Companion | rendering (URP) |
| com.unity.ugui | 2.0.0 | Unity registry | Unity Companion | the screens |
| com.unity.nuget.newtonsoft-json | 3.2.2 | Unity registry | MIT | reading and writing saves |
| com.unity.test-framework | 1.6.0 | Unity registry | Unity Companion | tests (editor only) |
| com.unity.ide.visualstudio | 2.0.26 | Unity registry | Unity Companion | editor integration (editor only) |

Built-in engine modules kept: androidjni, animation (the swimming shark's Animator), audio, imageconversion,
imgui, jsonserialize, particlesystem, physics, ui. The others were taken out; Unity adds back any a package above
needs, and those appear in `Packages/packages-lock.json`.

No third-party assets, fonts, sounds, analytics, advertising, billing or network add-ons.

## Local plugin (ours, not third-party)

`Assets/Plugins/Android/RaftBackup.androidlib` is a manifest-only Android library we wrote. It
sets the backup and data-extraction rules (what is kept on a restore, see decision 0005). It sits
outside `Assets/_Project` because Unity only merges Android libraries from `Assets/Plugins`.
It has no code, no licence obligation and no permission. The release gate still lists the merged
manifest, so a change here shows up as a permission or component difference.
