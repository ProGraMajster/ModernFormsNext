# S02-g1 standalone ANGLE resize qualification

The standalone scope recreates the stale EGL drawable before rebuilding the Skia backing.
The exact tested source was `154d283f69490d2b12acf1b67a76e61f82be1fcd`. The real Form probe ran
three fresh processes per backend on RTX 5090 using Windows WGL and ANGLE/D3D11. It checked the
first resized frame and a late child update, the visible markers in two windows, hide/show,
minimize/restore, a synthetic 225% DPI transition, recoverable drawable loss, renderer
replacement, and the GDI fallback. The independent ANGLE failure probes rejected missing
drawables and mismatched extents and kept the EGL context through successful recreations.
All six processes passed their existing correctness assertions.

| Scope | Samples | Median (ms) | Range (ms) |
| --- | ---: | ---: | ---: |
| ANGLE full resize and paint | 96 | 4.4001 | 2.7691–14.5709 |
| WGL full resize and paint | 96 | 4.1528 | 2.6296–13.8766 |
| ANGLE EGL recreation path | 48 | 0.4088 | 0.3603–0.7911 |

These are diagnostic single-station observations. Full resize includes the application paint,
and the isolated EGL interval measures the recreation operation. Physical DPI changes,
presentation timestamps and comparisons with a supported old ANGLE implementation need their
own evidence. The test did not change monitor settings.

The owner archive `S02-g1-angle-surface-resize` contains all six logs and exact binary hashes.

| Run | SHA-256 of run manifest |
| --- | --- |
| `20261215-190637` | `969da5422c6c1be6ac4ef2fa6f42c705001f552bfe76913fd562a1037323942b` |
| `20261215-191025` | `3ee88ec02e50b0143308d1aeeb23b6d744dce19872e1b5c600da34eea8ce8413` |
| `20261215-191028` | `3a66a0bfd4308fff0f2f9b07bdd41341fd8c6ea0bffdcb301c539159b4a4a314` |

[#662](https://github.com/ProGraMajster/ModernFormsNext/pull/662)
