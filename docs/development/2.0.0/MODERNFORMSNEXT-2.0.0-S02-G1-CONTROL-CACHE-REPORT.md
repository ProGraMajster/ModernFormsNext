# S02-g1 control composition and recycling cache

[Issue #570](https://github.com/ProGraMajster/ModernFormsNext/issues/570) has high priority. [PR #644](https://github.com/ProGraMajster/ModernFormsNext/pull/644) supplies the changing-content workload and identifies bounds invalidation and bitmap release during detachment as separate costs.

## Candidates

The shared control compositor keeps the existing parent redraw and native geometry notifications when a child moves. The local raster stays valid for position-only changes to exact framework `Control` and `Label` instances and the default item row using the stock Label renderer. Changes in device pixel dimensions still recreate the bitmap. Custom painters, replaced renderers, and interaction effects keep the existing repaint path. Clip, shadow, composition transforms and z-order use the existing draw path.

The independent recycling experiment parks only the default item row's CPU bitmap during one realization pass. The host can park at most eight buffers and 2 MiB. The same row can reclaim its buffer at matching DPI and pixel dimensions, with cleared pixels and fresh paint required. Unclaimed storage is released at the end of the pass. Bindings, focus, clipping and container ownership follow the standard lifecycle. The PerformanceLab opts in through `MFN_LAB_RECYCLED_BUFFERS=1`. Production collection controls retain their existing policy.

## Matched Windows trials

The `virtualized-cache-changing-100k-fixed-56px-v1` workload uses 100,000 changing strings, 12 warmup steps and 120 measured steps over the same viewport. The series alternated three fresh processes per backend and variant. The initial framework binary was the one archived for #644 (source `ffb0267f7dcaeb4532d7759e45de877aa090040f`). Both candidate modes used the same binary built from `fa4048c392db314160e99a9a6a2853e4724ad8e0`. The geometry variant kept recycling retention off. The retention variant enabled it.

Windows 11 x64 build 26300, Core i9-14900K, RTX 5090 driver 621.47, SkiaSharp 4.158.1, native m158 and .NET 10.0.15 x64. The display reported 144 Hz and the window used 96 DPI. The power scheme was Balanced and the highest CPU reading just before a measured launch was 20.6%.

| Mode | Compositions | Repaints | Cache hits | Allocations in paint | Releases between paints |
| --- | ---: | ---: | ---: | ---: | ---: |
| Baseline | 3,360 | 3,240 | 120 | 238 | 238 |
| Geometry only | 3,360 | 598 | 2,762 | 238 | 238 |
| Geometry and recycling | 3,360 | 598 | 2,762 | 2 | 0 |

All 27 trials reproduced the corresponding counts exactly. Releases in the paint scope were zero in all variants. The recycling result describes these 120 measured frames. The retained buffer still belongs to the row after reacquisition and follows normal disposal.

| Backend | Variant | Process CPU (ms) | Working set at end (MiB) | Private bytes at end (MiB) | Managed allocation (MiB) | WDDM peak dedicated (MiB) | WDDM peak shared (MiB) |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Software | Baseline | 1,234.38 | 105.74 | 63.42 | 25.15 | Unavailable | Unavailable |
| Software | Geometry | 1,218.75 | 96.57 | 54.46 | 5.52 | Unavailable | Unavailable |
| Software | Geometry and recycling | 1,218.75 | 96.78 | 54.60 | 5.49 | Unavailable | Unavailable |
| WGL | Baseline | 1,281.25 | 169.15 | 155.07 | 24.85 | 28.52 | 22.67 |
| WGL | Geometry | 1,109.38 | 158.92 | 144.78 | 5.27 | 28.52 | 22.67 |
| WGL | Geometry and recycling | 1,531.25 | 159.03 | 145.45 | 5.21 | 28.52 | 22.67 |
| ANGLE/D3D11 | Baseline | 1,203.12 | 153.06 | 143.73 | 24.77 | 31.27 | 6.76 |
| ANGLE/D3D11 | Geometry | 1,281.25 | 143.15 | 133.22 | 5.25 | 31.27 | 6.76 |
| ANGLE/D3D11 | Geometry and recycling | 1,062.50 | 143.32 | 134.32 | 5.22 | 31.27 | 6.76 |

Each table entry is the median of three trials. WDDM values are per-process peaks sampled during measured work. Software had no corresponding process row. WGL geometry reduced process CPU in this series, while ANGLE geometry increased it. WGL recycling increased the median CPU by 38.0% relative to geometry alone. Its three trials used 1,468.75, 1,625.00 and 1,531.25 ms of process CPU. The mixed CPU results and this increase keep recycling opt-in. End-of-work process memory and WDDM accounting do not establish post-close ownership or cache residency.

## Native upload trace

A separate instrumented build wrapped the real Ganesh GL functions returned by the WGL and ANGLE resolvers. The same timed work window was used once for each backend and each variant, with the original framework DLL substituted for the baseline. Both hardware backends issued 240 `glTexSubImage2D` data calls in every measured trial. Their uncompressed texture payload was 310,579,200 bytes per trial. `glTexImage2D` with data, unpack-buffer uploads, and unknown formats were each zero in these six traces. These are native API commands and payload sizes. Driver copies and physical bus traffic remain unmeasured.

The control compositor flattens child images into ancestor bitmaps. These changes avoid repeated CPU raster work and bitmap lifetime churn. The six traces show identical native upload count and payload for this workload.

## Correctness and qualification

A separate software probe hashed every pixel of 120 consecutive frames per variant through the shared `SkiaControlSurface` compositor. All three series produced SHA-256 `9c00c1b8dd3a9493ea05ef09bc29c62633b8825856f185e436a772567bcc0180`. Local focused suites passed 229 framework and six Android backend tests, including bounds, damage, layout transition, focus, clipping, rendering backend contracts and interaction effects. The normal Windows lab completed on Software, WGL and ANGLE. Physical DPI changes, native-view overlap, Android EGL, Ganesh Direct3D 12 and Vulkan/Graphite coverage remain required for the corresponding qualification claims. Post-idle GPU cache retirement and attribution of any driver-internal transfers remain open.

## Evidence

The owner archive `2.0.0/S02-g1-control-composition-cache-570/fa4048c392db314160e99a9a6a2853e4724ad8e0/20261209` contains 124 verified files. Its `SHA256SUMS` SHA-256 is `61ef2ec72720978945efec4ffe66c1df378851efa01b64b652ffdd8b0b312e36`. It preserves the binary fingerprints, host settings, order, all results and trace sources. [Benchmark registry](performance-benchmarks.json).
