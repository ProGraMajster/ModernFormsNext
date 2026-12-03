# ModernFormsNext 2.0.0 — GPU diagnostics follow-up

## Real control bitmap compatibility

The Windows offscreen fixture exercised the actual `Control.PaintChildren` pipeline on a real `Button` and `Label`. A detached test root supplied visibility. It rendered the same controls into Raster and through a Graphite implementation of the existing internal `IRenderFrame` lease. It completed four cases with bit-for-bit equal RGBA captures. Changing text changed the output while reusing the CPU bitmap. Resizing replaced that bitmap.

| Case | CPU bitmap reused | Image-provider calls | Previously seen inputs | Maximum channel delta |
| --- | --- | ---: | ---: | ---: |
| Initial | No | 2 | 0 | 0 |
| Same content | Yes | 2 | 0 | 0 |
| Text change | Yes | 2 | 0 | 0 |
| Control resize | No | 2 | 0 | 0 |

The public `SKGraphiteImageCache` keys by the source image's unique ID and mipmap choice. The mutable CPU back-buffer path calls `DrawBitmap`, which takes an immutable image snapshot. The instrumentation observed new input IDs even when the CPU bitmap object was reused. That isolates a cache reuse risk. The counts measure provider inputs. Actual GPU transfer bytes, upload time and a current Ganesh comparison remain unmeasured.

The context budget was 32 MiB. Context budgeted bytes were 586,252 at the reported snapshots and 6,572 after recorder and cache disposal and deferred cleanup. Control sizes use the existing scaled back-buffer contract. DPI-driven replacement, cache eviction under pressure and device-loss invalidation remain open qualification cases. Keep a single neutral content-revision, scaled ownership and generation model for shared caches. GPU textures remain owned by their engine/context. An encoded image can retain its image ID across frames when its source object persists. A reused mutable `SKBitmap` requires a new content revision after paint. Tie any later texture reuse to content revision, DPI, backend/context generation and budget. [Fixture](../../../scripts/tests/fixtures/GpuQualification/Vulkan/Experimental/README.md) · [Graphite scope #574](https://github.com/ProGraMajster/ModernFormsNext/issues/574)

## The 512 card pixels

The published 4.159.0 captures give 16 above-threshold pixels at identical relative positions in each of 32 cards. With a diagnostic overlay path omitted, 288 pixels remained, including 32 new pixels where the path previously covered the underlying scene. Replacing rounded card rectangles by square rectangles left 256. Every original above-threshold pixel disappeared in at least one of those two targeted variants. This localizes the observed differences to rounded-card and overlay-path coverage and blending. The threshold and original stored workload remain intact. This is diagnostic evidence about the tested shapes, with wider text, clipping, DPI and application regressions still subject to the normal validation process. [Original captures and metric definition](MODERNFORMSNEXT-2.0.0-GRAPHITE-RESEARCH.md)

## Existing backend follow-up

The Windows WGL/ANGLE resize review found an invalidation correctness problem in #572. The original 192 to 96 paint result remains historical evidence and ANGLE CPU and native memory attribution remain in #566. The limited existing-backend investigation under #570 starts after #572 integration. Its first comparison should separate CPU bitmap creation and repaint, GPU image transfer, cache reuse, complete surface redraw and retained resources with matched workloads. The Android EGL lifecycle and retention work remains independent in #571. [Integration review](MODERNFORMSNEXT-2.0.0-INTEROP-INTEGRATION.md) · [#566](https://github.com/ProGraMajster/ModernFormsNext/issues/566) · [#570](https://github.com/ProGraMajster/ModernFormsNext/issues/570) · [#571](https://github.com/ProGraMajster/ModernFormsNext/issues/571)

The targeted core rendering selection check used `scripts/Invoke-SelectiveTests.ps1 -Component Core -Filter FullyQualifiedName~RenderingBackendTests -Configuration Debug -Restore` on the merged development base. All 29 tests passed. The Windows, Android and control fixture projects built locally from the pinned pair. No production renderer policy change is part of this fixture PR.
