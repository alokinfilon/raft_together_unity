# Technical limits for level art

These are the numbers the level validator warns about. They are starting values, to be set from the reference phone.

| Limit | Value | Where checked |
|---|---|---|
| Triangles in one level prefab | 120 000 | `LevelValidator.MaxTriangles` |
| Distinct materials in one level | 30 | `LevelValidator.MaxMaterials` |
| Renderers in one level | 400 | `LevelValidator.MaxRenderers` |
| Particle systems in one level | 20 | `LevelValidator.MaxParticleSystems` |
| Texture memory of the whole catalogue | 100 MB | `ResidencyReport.TextureBudgetMegabytes` |

Not done: the art direction sheet (style, palette, shape language, readability rules), the environment 1 kit, the shared atlas and the water variant. Those are Dev B's art work.
