# S02-g1 control composition and texture uploads

## Existing compositor

`PaintChildren` gives each child a mutable, device-sized raster bitmap. It can reuse local pixels on a cache hit. The enclosing control paints those bitmaps into its own raster bitmap before `ControlAdapter` draws the outer composition to the native target. The remaining CPU costs include traversal, source cropping or copying, blending, and writing ancestor pixels. A child cache hit can leave that ancestor work intact.

`DrawClippedBackBuffer` extracts a subset when the destination clip is smaller. A subset shares writable source storage. The subsequent SkiaSharp `DrawBitmap` creates an image with immutable contents, and Skia copies the mutable bitmap's pixel payload. The untransformed full-extent path and transform paths can copy the full source. Ganesh's texture proxy cache uses pixel generation/identity and subset bounds, so a fresh immutable copy may require a new upload when identical logical content is drawn again. Holding a privately owned image by content revision preserves that identity. [SkiaSharp canvas](https://github.com/mono/SkiaSharp/blob/v4.158.1/binding/SkiaSharp/SKCanvas.cs) · [Skia raster factory](https://github.com/mono/skia/blob/d7c42e1fa90e1c586172ca1c3d674b3515d1a5a1/src/image/SkImage_RasterFactories.cpp) · [Ganesh image cache](https://skia.googlesource.com/skia/+/38e02077b216bcd02806bedbef1676ac519f1935/src/gpu/ganesh/image/GrImageUtils.cpp)

On the #645 collection workload at 96 DPI, the window adapter has two managed root children. `FormClientArea` is 960 × 640 pixels and the managed `FormTitleBar` is 960 × 34. Their full RGBA payloads are **2,457,600 B** and **130,560 B** per frame. The sum over 120 frames exactly accounts for **310,579,200 B** and the two draws per frame match the observed **240** calls. The client-area bitmap accounts for 95.0% of those bytes. This attribution follows the root layout and total matching. A simultaneous named-draw and native-command trace provides an independent check.

Both WGL and ANGLE present full backing surfaces on that path. Changing a small child region can still replace the large client-area upload. The framework's clipped bitmap path helps when the receiving canvas actually has a small local clip. CPU copy payload estimates, GL API payloads, GPU residency and physical transfers represent different measurements. GL interception did not measure physical PCIe traffic.

## Isolated prototypes

| Variant | Ownership and update |
| --- | --- |
| Baseline | Compose two raster ancestors and draw their mutable bitmaps on each frame. |
| A · Snapshot | Keep one privately owned immutable image per ancestor and content revision. |
| B · Texture | Promote each revised immutable image into this Ganesh context under a 4 MiB image ownership budget. Use the raster snapshot when a layer exceeds its share. |
| C · Damage | Keep one persistent target per ancestor and redraw immutable patches produced from changed raster regions. |
| D · Layers | Compose selected opaque layers directly from the same shapes and immutable tile, in the same order and viewport clips. |

Each process owned its context and completed one synchronous submission per frame. This bounds in-flight lifetimes in the probe. Context abandonment terminates that trial. B's budget counts pinned bitmap-equivalent bytes. The separately recorded Skia resource-cache usage and WDDM process samples include allocations outside that policy.

## Matched trials

The Windows series ran 270 fresh processes across Software, WGL and ANGLE on the RTX 5090. Each backend/strategy/workload cell has three runs, six warmup frames and 60 measured frames per run. Workloads were static, moving, scrolling, dense controls, small damage and a 1.5× high-DPI extent. After the first 87 completed trials, the matrix paused during unrelated load and resumed when CPU settled. The maximum immediately before an accepted trial was 30.0%. The six workload digests each matched across every tested strategy and backend. Each digest includes a separate readback of four frames.

The following native 2D command payloads were identical on WGL and ANGLE.

| Workload | Baseline bytes | Snapshot bytes | Texture bytes | Damage bytes | Layers bytes |
| --- | ---: | ---: | ---: | ---: | ---: |
| static | 155,750,400 | 2,595,840 | 2,595,840 | 2,595,840 | 0 |
| small | 155,750,400 | 79,173,120 | 79,173,120 | 2,901,696 | 0 |
| scroll | 155,750,400 | 155,750,400 | 155,750,400 | 155,750,400 | 0 |
| motion | 155,750,400 | 79,173,120 | 79,173,120 | 2,736,024 | 0 |
| dense | 155,750,400 | 2,595,840 | 2,595,840 | 2,595,840 | 0 |
| dpi | 350,438,400 | 178,139,520 | 178,139,520 | 6,528,816 | 0 |

D recorded zero measured uploads because the single tile was already warm and the remaining work drew primitives. It says nothing about first-use uploads or independently changing textures in framework controls. In full scrolling, A through C paid for all revised pixels. B did not reduce upload payload relative to A in these trials.

### Small-damage comparisons

Managed and memory columns use MiB. The WGL query brackets the GL workload; the ANGLE timing provider was unavailable. WDDM reports the sampled per-process dedicated accounting peak over the short process lifetime.

| Backend | Variant | Wall ms | CPU ms | GL elapsed ms | Managed MiB | Working set MiB | Private MiB | WDDM dedicated MiB | Upload calls |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| WGL | baseline | 75.35 | 109.38 | 81.59 | 0.01 | 94.72 | 103.73 | 29.77 | 120 |
| WGL | snapshot | 41.14 | 46.88 | 47.30 | 0.01 | 97.17 | 110.82 | 32.65 | 61 |
| WGL | texture | 45.73 | 46.88 | 51.67 | 0.01 | 94.57 | 103.84 | 32.66 | 61 |
| WGL | damage | 8.61 | 31.25 | 14.76 | 0.03 | 90.89 | 110.95 | 37.54 | 61 |
| WGL | layers | 14.39 | 31.25 | 22.20 | 0.00 | 81.88 | 89.50 | 28.86 | 0 |
| ANGLE | baseline | 70.94 | 78.12 | Unavailable | 0.01 | 82.70 | 96.93 | 22.13 | 120 |
| ANGLE | snapshot | 38.19 | 46.88 | Unavailable | 0.01 | 84.95 | 102.42 | 26.46 | 61 |
| ANGLE | texture | 33.30 | 46.88 | Unavailable | 0.01 | 82.70 | 98.09 | 25.02 | 61 |
| ANGLE | damage | 8.05 | 15.62 | Unavailable | 0.03 | 81.43 | 101.27 | 16.26 | 61 |
| ANGLE | layers | 14.61 | 31.25 | Unavailable | 0.00 | 76.14 | 85.71 | 19.30 | 0 |

## Graphite Vulkan correctness smoke

The same scene strategies were replayed on an offscreen Graphite Vulkan recorder
from stable SkiaSharp 4.158.1, with the existing image-provider cache and Vulkan
validation enabled. The RTX 5090 completed all five strategies for both small
damage and scrolling. All ten four-frame digests matched the raster reference.
The texture variant explicitly pinned 2,595,840 bytes. Observed Graphite budgeted
usage ranged from 4,765,100 to 5,813,676 bytes across this run. This smoke used
synchronous Graphite submission and provides no Vulkan transfer-command count.

The scratch qualification sources and receipts are in
`2.0.0/S02-g1-upload-prototypes-570/graphite-smoke-20261210`.
The manifest SHA-256 is `5c14d7f0648b7b905ae8bdddaeb147bc9a058e33ee88d413bb4394b820b4e745`.

## Recycling CPU attribution

The prior #645 WGL recycling series increased the process CPU median from 1,109.38 to 1,531.25 ms. The sums of per-frame instrumented render intervals had medians of 330.18 and 332.88 ms, respectively. Flush, submit and present call intervals were also close. These elapsed-time scopes leave CPU consumed by other process threads unattributed. Bitmap clearing, runtime activity and native driver workers need a paired process-thread measurement before assigning a cause or enabling recycling.

## Integration decision

Start with A for already separated, infrequently changing layers. Use a generation-owned cache that keys content revision, dimensions, DPI, backend identity, color format and sampling. Keep the existing Software composition as the reference and recovery path. C is the stronger next candidate for measured small damage. Preserve clipping, old and new damage, z-order, opacity, transforms and native-view airspace before adapting it to real controls.

Keep B and D experimental. Prototype D on a few verified layers before considering broader composition. Dense static scenes favored snapshot reuse over replaying all primitives here. Broad direct composition needs a bounded layout/interaction and native-overlay parity proof.

Ganesh and Graphite need engine-specific resource retirement under the existing frame contracts. Graphite's Vulkan transfer commands and asynchronous submission handoff require separate qualification. Generation change, context loss and eviction must retire references after confirmed completion and route to Software under the existing fallback policy. The experiments qualify neither async lifetime, presentation, nor real Android or Graphite transfer behavior.

## Evidence

Owner archive `2.0.0/S02-g1-upload-prototypes-570/20261210` has 546 verified files. Manifest SHA-256 `77aabc79e5211bc9dc12af62b3ce20ea5d23142a1fecbe781f1a54e91ac981b0`. The machine-readable summary contains every cell, medians, WDDM sample availability and pixel hashes. The fixture source revision is `c643760`. [Shared cache issue](https://github.com/ProGraMajster/ModernFormsNext/issues/570).
