# Windows GPU resize correctness

This revision replaces the region validation from the original #572 trial. A parent paint prepares the graphics child before calling `BeginPaint`. If the child's dimensions change, the ordinary child `WM_PAINT` forwards its pending damage to the parent before the parent's update region is captured. This permits one full paint of the new backing, including independent child damage that was already queued. Independent damage from a user paint remains pending and can request a successor frame with the same backing generation. The existing target keeps its stale size/DPI and failed-presentation recovery. The target no longer clears the whole child update region after a swap. [Frame and update-region semantics](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-redrawwindow)

## Hardware correctness

WGL and ANGLE both passed the native fixture on RTX 5090. The fixture verifies child exposure, finds the exact resized paint, queues fresh damage in it, and requires a successor paint without injecting another invalidation. It then verifies synthetic 225% DPI, composed marker pixels, repeated lifecycle operations, destruction of the drawable during an active paint, recreation and eventual GDI fallback on a second loss. The historical whole-region validation and `SWP_NOREDRAW` trials failed a previous independent-damage test. Those results are retained. [Original measurements](MODERNFORMSNEXT-2.0.0-S02-G1-A-REPORT.md) · [Historical correctness review](MODERNFORMSNEXT-2.0.0-INTEROP-INTEGRATION.md)

## Controlled comparison

The unchanged PerformanceLab workload `s02d-ui-thread-pacing-resize-v1` ran 96 resizes in three fresh processes per backend and revision, alternating order. The baseline was `b3c51202191ec6439ce59de8f892c0cf8976ac29`. Its production and workload sources match the integrated development base for these paths. The tested implementation was `3caf35d7ca5953ed3ccc2bacf01edc4baae455bc`. The two background CPU samples immediately before each trial were at or below 12%. The unchanged host was Windows 26300, i9-14900K, RTX 5090 with NVIDIA 621.47, 96 window DPI, 144 Hz, Balanced power, .NET 10.0.15 and SkiaSharp 4.158.0. Hardware fallback was disabled.

| Backend | Native paints in each trial | Median process CPU, range (ms) | Median native paint p95 (ms) | Median native paint p99 (ms) |
| --- | ---: | ---: | ---: | ---: |
| WGL baseline | 192 | 1500.00, 1093.75–2406.25 | 6.71 | 7.29 |
| WGL candidate | 96 | 1062.50, 609.38–1859.38 | 4.96 | 6.76 |
| ANGLE baseline | 192 | 1171.88, 875.00–1531.25 | 7.12 | 7.88 |
| ANGLE candidate | 96 | 843.75, 750.00–1312.50 | 4.82 | 9.30 |

The paint callback count was consistent over all 12 trials. The observed process CPU ranges overlap on each backend. ANGLE's median p99 callback wall time rose while its median p95 and process CPU fell. This small sample does not isolate a tail-cost cause. Callback duration is measured separately from display presentation and GPU execution. #566 remains open for further CPU and memory attribution. [Windows GPU issue](https://github.com/ProGraMajster/ModernFormsNext/issues/566) · [Results registry](performance-benchmarks.json)

The owner evidence store `2.0.0/S02-g1-a-correctness/3caf35d7ca5953ed3ccc2bacf01edc4baae455bc` contains 44 files. `SHA256SUMS` SHA-256 is `a643636057d1ca21df96106fff33d02b7ca79367cff503069046ffd3c1f49803`.

## CI observation

On `3815853dd72c90d9b40c27f9c353d0c987238a2f`, the first hosted attempt measured 4520 B in `SharedShadowTests.WarmShadowDrawingDoesNotAllocateAndExplicitDisposalReleasesCache` against a 0 B expectation. Three local runs passed all 17 SharedShadow tests on each of the base and candidate revisions. A second hosted attempt passed on the same head with the original threshold. The cause of the initial observation remains unconfirmed. [First attempt](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/47537536111/attempts/1) · [Successful repeat](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/47537536111/job/145733322132)
