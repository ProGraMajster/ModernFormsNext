# Performance measurement program ModernFormsNext 2.0.0

Release comparisons for 2.0.0 use the exact reference [`v1.12.1`](https://github.com/ProGraMajster/ModernFormsNext/tree/v1.12.1), commit `7c8e25c4955b3a1cfedae5c7355e076735f7bd9d`. The isolated consumer compiles the original S02-c1 harness at `34d7030b7f08d557266ad91867ff24845965ede8` against published packages from NuGet.org. This fixed harness avoids dependencies on development-only APIs. The registry checks the source commit in each package's nuspec, package SHA-256 hashes, and the versions of the loaded framework and Skia. The S02-a measurements remain a separate historical development baseline. [JSON registry](performance-benchmarks.json) · [S02-a report](MODERNFORMSNEXT-2.0.0-S02-A-REPORT.md)

## Collecting comparable series

```powershell
./scripts/Invoke-PerformanceLabSeries.ps1 -PublishedBaseline -OutputDirectory ./artifacts/perf/stable
./scripts/Invoke-PerformanceLabSeries.ps1 -LabAssembly ./samples/ModernFormsNext.PerformanceLab/bin/Release/net10.0-windows/ModernFormsNext.PerformanceLab.dll -OutputDirectory ./artifacts/perf/candidate
```

Use the same harness release and load identifiers and Release with the same CLR and SDK version. Record monitor state, DPI, drivers, and power supply. The script verifies display and power status at the start and end of the series. Preserve independent trials, dates, full distributions, raw responses, and their sums. List all trials and causes of incomparability. Subsequent startup results come from new processes with potentially warmed cache. The first process result is recorded separately. Measurement with a cold OS cache requires an explicit, separate protocol and trial series. `Main` does not include time preceding the execution of managed code.

Separate viewport updates, callbacks, buffer swap, compositor, and physical scanout. CPU metrics, allocations, and callback intervals have independent units. Without a trace of reliable presentation, we do not calculate displayed FPS or input-to-image latency. Emulators and physical hardware have separate rows. Differences in monitor, DPI, driver, load, or power mode require repetition or limitation of the conclusion. For qualification measurement, ensure time without competing games, builds, and emulators on the same host. Data with detected background load is preserved, providing interval and source information.

## S02-c session result

A clean swap compared two dependency stacks in the same workload and runtime. It did not confirm an increase in p99 from previous trials that included a game in Borderless Fullscreen mode. It repeated the decrease in UI allocations and showed longer time to first full paint and higher CPU process on Windows. A separate ARM64 series on NX769J confirmed decreased managed allocations and increased PSS. These are results of specific versions and conditions, without attributing them solely to SkiaSharp. [Report](MODERNFORMSNEXT-2.0.0-S02-C-REPORT.md) · [Raw trials and metadata](https://github.com/ProGraMajster/ModernFormsNext/blob/e2f3040d7c626e6afb6988624fd255c6a80b467e/docs/development/2.0.0/evidence/performance-s02-c-final.zip)

### Windows diagnostics after S02-c qualification

Repeated measurements indicated a higher cost for the first use of glyphs in the title path on Windows. An empty title equalized the first paint time without changing decorations. ETW identified UI and tiered JIT thread as two main CPU sources during scrolling. The CPU increase was smaller and variable in new pairs, and the previous measurement was preserved. Isolating scenarios and traces have a separate position `targetedSoftware4xInvestigation` in the registry. We preserve raw trials, their sums, and ETW excerpts covering only the application. Raw ETL files remain in local artifacts because they include system-wide data. [Report S02-c](MODERNFORMSNEXT-2.0.0-S02-C-REPORT.md#targeted-windows-diagnostics) · [Diagnostic archive](https://github.com/ProGraMajster/ModernFormsNext/blob/e2f3040d7c626e6afb6988624fd255c6a80b467e/docs/development/2.0.0/evidence/performance-s02-c-targeted.zip).

## S02-d — UI scheduling and presentation

Comparison uses integrated software 4.x. Modes PerformanceLab `reference` and `refresh` have the same request counters and identical workloads. Three swapped pairs were collected for each variant, including a separate scroll after JIT stabilization. Coalescing reduced the number of native invalidations. With scroll, it increased the number of native paints for the same number of updates. Each stage preserves its own provenance. Windows presentation for GDI is unavailable. Physical Android has a separate measurement of SurfaceFlinger tokens. [Report S02-d](MODERNFORMSNEXT-2.0.0-S02-D-REPORT.md) · [Data and sums](https://github.com/ProGraMajster/ModernFormsNext/blob/e2f3040d7c626e6afb6988624fd255c6a80b467e/docs/development/2.0.0/evidence/performance-s02-d-frame-pacing.zip).

## Measurement checkpoints

| Comparison | Loads and metrics |
| --- | --- |
| Precise 1.12.1 | Startup, first full paint, layout, render, memory, CPU, allocations, GC, 100 000 positions and recycling. Reference point for final 2.0.0. |
| S02-c, SkiaSharp 3.x and 4.x | The same software renderer and CLR. Windows PerformanceLab, headless text/images and DPI, separate Android data for the same device and ABI. |
| Frame pacing/VSync | Interval distribution, number of updates, callbacks, reliable presentation trace and latency. |
| Software/GPU | The same framework revision and runtime. Separately CPU and GPU time, RAM/VRAM, fallback, context loss and presentation with confirmed source. |
| Layout and rendering | Versioned control trees, redraw, clipping, images, typography, animations, High DPI and resource persistence. |
| Smooth scrolling and virtualization | Input, viewport traversal, frames, allocations, GC, memory, number of executions and reuses, large sets and long traversal. |
| .NET 10 and 11 | The same framework, workload, OS and backend. Persist the actually loaded runtime and ABI. |
| 2.0.0 qualification | Pair of precise artifacts 1.12.1/2.0.0. Separate CPU and GPU slices, Windows and Android. Android energy only with qualified measurement. |

Run only workloads related to the given change. Conclusions for README, changelog, GitHub Release and promotional materials will be created before publication, after comparing real data and disclosing regressions and limitations. Every percentage must indicate a unit, control series, tested revision, hardware and conditions. [Testing strategy](TESTING-STRATEGY.md) · [Master Plan](MASTER-PLAN.md)

## S02-e — Isolated GPU prototypes on SkiaSharp 4.158.0

The RTX 5090 (raster, WGL, and ANGLE/D3D11) and NX769J (raster and EGL/GLES)
each ran three trials per mode with a shared versioned workload. Each
platform has its own comparison. The data distinguishes initialization,
draw, Skia submission, native present calls, WGL GPU queries, and Android
callback cadence. Display intervals, energy, and VRAM remain unmeasured.
After approval of the contract, compare real windows, CollectionView, DPI,
and lifecycle in qualified environments and correlate compositor events.
[S02-e report](MODERNFORMSNEXT-2.0.0-S02-E-REPORT.md) ·
[Raw data and SHA-256](https://github.com/ProGraMajster/ModernFormsNext/blob/97afee1a7fbc99da59c5ad523e3834db4e539c95/docs/development/2.0.0/evidence/performance-s02-e-gpu-prototypes.zip)

## S02-f1 — Production Windows WGL and software

The same SkiaSharp 4.158.0 Windows build ran 14 matched pairs on a physical RTX 5090.
Software and WGL used the same versioned workloads and alternated fresh process
order. WGL increased the estimated first paint, process CPU time, and working
set across the measured workloads. Native paint p99 increased in all four
active workloads. Resize had a faster median framework draw with twice the
native paints. The comparison covers Windows CPU-side timings and process
memory. GPU time, VRAM, and observed presentation remain unmeasured.
[S02-f1 report and evidence receipt](MODERNFORMSNEXT-2.0.0-S02-F1-REPORT.md#evidence-and-next-decision) ·
[Benchmark registry](performance-benchmarks.json)

## S02-f2 — Production Android EGL/OpenGL ES

Seven alternating software/GLES pairs ran on the physical NX769J with Adreno
750. The same APK was used within every pair. Mixed control and idle workloads
retained their original workload IDs. Resize v2 confirms actual native popup
backing sizes. The four fixed-size resize v1 trials remain diagnostic. The
mixed GLES native paint p99 decreased while its callback interval p99, first
paint, and total PSS increased. Resize v2 increased total PSS and native paint
count in the sampled trials. SurfaceFlinger layer timestamps are retained
without per-trial correlation. The 16 KiB emulator validated fallback from
SwiftShader independently of the physical GPU measurements.
[S02-f2 report](MODERNFORMSNEXT-2.0.0-S02-F2-REPORT.md) · [Registry](performance-benchmarks.json)

## S02-f3 — Production Windows ANGLE/D3D11

Thirty-six fresh processes compared Software, WGL, and hardware ANGLE/D3D11
on Windows x64 with RTX 5090. Two rotating triplets used the same executable,
SkiaSharp 4.158.0, runtime, and workload version. The startup first paint was
275.90 / 428.21 / 450.03 ms. In resize, end private memory was 28.91 /
199.57 / 343.93 MiB in the same order. Both hardware modes ran 192 resize
paint callbacks versus 96 for software. Lab measurements cover CPU-side time
and process memory. GPU utilization, GPU execution, VRAM, and display
presentation require additional instrumentation.
[S02-f3 report and receipt](MODERNFORMSNEXT-2.0.0-S02-F3-REPORT.md#evidence-and-next-decision) ·
[Registry](performance-benchmarks.json)

## S02-f4 — Vulkan feasibility diagnostics

Windows RTX 5090 and Android Adreno 750 completed the same versioned offscreen
cards workload and a borrowed-image probe. Initialization and verified readback
are diagnostic observations. Swapchain presentation is blocked by the public
SkiaSharp interop boundary. Reserve the matched prototype and production
performance comparisons for work that passes the complete synchronization gate.
Keep the S02-f3 measurements as the recorded production Windows baseline.
[Feasibility evidence](MODERNFORMSNEXT-2.0.0-S02-F4-REPORT.md) · [Registry](performance-benchmarks.json)

## S02-g1-a — Windows resize investigation

The unchanged 96-operation resize workload ran in three matched trials per backend and revision. WGL and ANGLE each fell from 192 native paint callbacks to 96. Software remained at 96. ANGLE process CPU increased in the sampled trials. The registry preserves every matched trial and the evidence receipt covers the separate Ganesh cache and process-memory probes.
[Resize report](MODERNFORMSNEXT-2.0.0-S02-G1-A-REPORT.md) · [Registry](performance-benchmarks.json)

## S02 experimental Graphite presentation and Windows resize review

The experimental Graphite registry entry records the paired build, native
presentation and retirements, control image-provider counts and the card-scene
diagnostic. These are correctness observations. Use matched production workloads
for any later claim about frame time, CPU, GPU or memory improvement. The first
Android acquisition-fence replay completed one generation. A subsequent controlled run completed three generations, including surface recreation. Two Windows runs rendered the actual framework window. [Android follow-up](https://github.com/ProGraMajster/ModernFormsNext/pull/576) · [Framework evidence](MODERNFORMSNEXT-2.0.0-GRAPHITE-FRAMEWORK.md)
[Graphite presentation](MODERNFORMSNEXT-2.0.0-GRAPHITE-PRESENTATION.md) · [Control cache](MODERNFORMSNEXT-2.0.0-GPU-DIAGNOSTICS-FOLLOWUP.md)

The original WGL and ANGLE resize runs remain historical samples. The resize
review found a correctness blocker while preserving the original native paint,
CPU and Private Bytes values in the registry.
[Resize review](MODERNFORMSNEXT-2.0.0-INTEROP-INTEGRATION.md) · [Registry](performance-benchmarks.json)

The repaired Windows resize candidate passed a focused native correctness test. Its new matched comparison held 96 paints per 96 changes for WGL and ANGLE, with separate CPU and paint-tail results. [Resize requalification](MODERNFORMSNEXT-2.0.0-WINDOWS-RESIZE-CORRECTNESS.md) · [Registry](performance-benchmarks.json)

### Native Direct3D 12 feasibility

The first RTX 5090 Ganesh fixture verified a private GPU-backed render target and readback on .NET 10 and 11. The post-sync Android Graphite replay reproduced all three diagnostic generations. These are correctness records. Use matched full application workloads for the production backend comparison after safe Direct3D presentation and recovery have been qualified. [Native D3D12 report](MODERNFORMSNEXT-2.0.0-DIRECT3D12-FEASIBILITY.md) · [Results registry](performance-benchmarks.json)

The isolated patched Ganesh m159 Windows x64 pair also passed the real HWND DXGI fixture. This is a correctness checkpoint at two window sizes with Debug Layer and GPU-based validation. Use the supported release pair and matched framework workloads for performance claims. [Presentation proof](MODERNFORMSNEXT-2.0.0-DIRECT3D12-PRESENTATION.md)

## S02-g1 shared GPU cache diagnostics

The initial #570 inspection used one run per WGL/ANGLE workload on the same
RTX 5090, driver 621.47, Windows build 26300, 96 window DPI and 144 Hz mode.
The lab code was `bc26e258e48d4c95fd0db03fff00e798adea3b72`, which includes the resize correction
and stable SkiaSharp 4.158.1. The counters below sum only the recorded measured
frame sequences. WGL and ANGLE reported the same counts for each workload.

| Workload | Frames per backend | Compositions | Repaints | Cache hits | Surface allocation/release counts |
| --- | ---: | ---: | ---: | ---: | ---: |
| `s02d-ui-thread-pacing-resize-v1` | 96 | 576 | 576 | 0 | 288 / 288 |
| `collection-100k-fixed-56px-v1` | 120 | 3360 | 3240 | 120 | 238 / 0 |

These are framework counters inside each measurement interval. Texture upload
counts and bytes, GPU cache residency, post-idle retirement, and an Android replay
remain outstanding. A zero release count inside the scroll interval cannot
establish lifetime after window close. Use native transfer and residency capture
alongside the framework counters for the next #570 measurement. The sample
count supports instrumentation validation only. [Registry](performance-benchmarks.json)

### Next #570 controlled cache comparison

Reuse the stable 4.158.1 WGL and ANGLE runners and then apply the same cases to
Android EGL and any qualified Vulkan backend. Keep the image dimensions,
materials, content and frame schedule versioned. Compare pixel parity and
redraw bounds before interpreting costs.

| Workload case | Control and comparison |
| --- | --- |
| Unchanged content | Repeat paint with the same control and image pixels. Compare stable snapshot identity and actual cache reuse against a cold first paint. |
| Changing content | Mutate identical-size pixels on each scheduled revision and contrast capture and transfer with the unchanged case. |
| Move without pixel edit | Change only position, recover the old and new damage, and track whether the cache retains the same content revision. |
| DPI transition | Run two known scales and observe new pixel dimensions, old resource retirement and returns after idle. |
| CollectionView recycling | Reuse a bounded item view with fixed content changes and realized range, and observe revision churn and both live and retired resources. |
| Animation and partial damage | Alternate content edits and translation with an identical frame schedule. Record actual damage and include a full redraw control. |

Time CPU-backed bitmap rebuild and `SKImage` creation separately from draw,
flush, submit and present. Record identity, revision and byte size for CPU
allocations and cache reuse. For native transfer evidence, capture the
backend's actual image allocation/update and copy commands and their extents or
resource sizes. Use one scope per engine/context generation. Attribute
released resources after fence retirement and idle. An ETW or driver allocation
counter measures allocation or residency when that is all its provider reports.
Use explicit unavailable fields if no native command or byte observation is
available. Neither framework repaint counts nor estimates establish physical
transfer counts. Compare several controlled trials before changing the cache
contract. [Shared cache issue](https://github.com/ProGraMajster/ModernFormsNext/issues/570)

### S02-g1 texture upload strategies

The isolated Software/WGL/ANGLE fixture compares privately owned immutable
snapshots, a Ganesh texture budget, damage patches and direct composition.
Its 270 offscreen trials retained equivalent pixels across all strategies.
The findings apply to these workload and synchronous submission boundaries.
[Texture upload report](MODERNFORMSNEXT-2.0.0-S02-G1-TEXTURE-UPLOADS.md).

### S02-f8 framework correctness

The pinned Windows x64 Direct3D 12 Form showed nine successful presents per
normal mode on RTX 5090 and composed Software pixels after injected failure.
These results establish control and lifecycle correctness for the experiment.
A matched comparative workload and supported distribution remain prerequisites
for a performance claim. [Form qualification](MODERNFORMSNEXT-2.0.0-DIRECT3D12-FRAMEWORK.md) · [Registry](performance-benchmarks.json)

### S02-f4b unified renderer smoke

The same experimental source pins passed the Windows and Android renderer
smoke matrix. Ganesh Vulkan presented eight checked frames on Windows and
18 on Android, with composed pixels and no synchronization validation errors.
These are correctness and startup diagnostics. Record comparative workload
data separately after the supported integration. [Vulkan WSI qualification](MODERNFORMSNEXT-2.0.0-GANESH-VULKAN-PRESENTATION.md)

### Rendering composition qualification

Keep the exact `v1.12.1` published consumer as the official release reference. Compare the integrated develop baseline and each candidate using an equivalent versioned workload and exact renderer/engine and runtime. Use like-for-like release comparisons only where the stable consumer can exercise the same behavior. The S02-a baseline remains historical.

The [#644](https://github.com/ProGraMajster/ModernFormsNext/pull/644) diagnostic measures glyph first use and real CollectionView paint behavior. The [#645](https://github.com/ProGraMajster/ModernFormsNext/pull/645) paired experiment records geometry and opt-in recycling, including its initial WGL CPU result. The [#646](https://github.com/ProGraMajster/ModernFormsNext/pull/646) geometry receipt establishes scoped correctness. The [#649](https://github.com/ProGraMajster/ModernFormsNext/pull/649) probes distinguish offscreen pixel parity, native transfer commands, WDDM accounting, and paired WGL recycling CPU results. Upload byte counts describe observed command payloads. Complete real Form, hardware and release comparisons separately.

Use PerformanceLab and TestHost for matched real Form workloads including 100,000-item CollectionView, DataGridView, TreeView, mixed controls, text/images, static and animated UI, scrolling, sparse and full invalidation, high DPI, native peers and popups, multiple windows and long runs. Schedule matched trials serially on available RTX 5090, Intel UHD 770 and physical Android devices for their approved renderer paths.

Record repaint, composition, cache hits, allocations/releases, native texture upload counts and payloads, CPU/GPU time, RAM, attributable VRAM, managed allocations and collection, frame pacing, measured presentation and input latency where available. Preserve pixel checks, medians and distributions, raw receipts, environment metadata and explicit unavailable values. Retain regressions and report evidence boundaries per renderer.

[Architecture and migration plan](MODERNFORMSNEXT-2.0.0-RENDERING-ENGINE-2.md) · [Evidence registry](performance-benchmarks.json)

### Planned GPU comparison

After the approved platform integrations and shared optimization, S02-g2
compares Software, WGL, ANGLE/D3D11, and Vulkan on Windows, and Software,
GLES, and Vulkan on Android. Use matched real application workloads on each
platform for startup, High DPI, animation, scrolling, pacing, CPU, GPU,
memory, allocation, and reliable presentation evidence where available.
[GPU delivery plan](MASTER-PLAN.md#gpu-delivery-in-s02)

## Retaining benchmark evidence

Store working captures in the ignored artifacts directory and keep a verified durable copy of any results needed for release comparisons. Historical archive links in the registry point to the immutable revisions that originally retained those bytes. The archive fields remain string locators, and their SHA-256 fields continue to identify the original bytes. [Evidence catalog and checksums](evidence/README.md)

### S02-f5 Windows Ganesh Vulkan Form correctness

The unified m159 Windows x64 pair passed 15 composed Form presents with eight
retired swapchain generations on RTX 5090. The fault matrix covered Software
on/off and two recovered WSI status scenarios. This entry is a correctness
checkpoint. Compare a future bounded slot count against the same implementation,
workload and m159 pair. Use distinct comparison groups for official SkiaSharp
4.158.1 and the experimental line. [Form qualification and measurement scope](MODERNFORMSNEXT-2.0.0-GANESH-VULKAN-FRAMEWORK.md)

### S02-f6 Android Ganesh Vulkan framework correctness

The earlier paired m159 APK presented 26 real Form frames and retired all ten
swapchains on NX769J. Fourteen separate Software policy and fault processes
passed. The final APK replay repeated 26 real Form frames and fourteen fault cases, and the tested host configurations closed during paint.
This is correctness evidence with an exact historical APK hash. Compare official
SkiaSharp 4.158.1 and experimental m159 within distinct comparison groups.
[Android framework evidence](MODERNFORMSNEXT-2.0.0-GANESH-VULKAN-ANDROID-FRAMEWORK.md)


### S02-f10 Windows Vulkan slot limit

Four native lifecycle cases passed before the slot comparison on the same RTX 5090, validation mode, build, and pinned experimental SkiaSharp pair. Across three short trials per configuration, the median accepted queue rate was 143.2 and 144.8 frames/s for Ganesh and 127.9 and 144.6 frames/s for Graphite at one and two slots respectively. The diagnostic registry includes every trial and the CPU Canvas timings. Physical presentation timing and the 1.12.1 release baseline require separate measurements. [Workload and evidence](MODERNFORMSNEXT-2.0.0-VULKAN-SHARED-LIFECYCLE.md#slot-comparison) · [Registry](performance-benchmarks.json)

The two-window diagnostic records separate native paint sources and open and close process samples for #566 on Software, WGL and ANGLE. Three runs verified the instrumentation. Controlled paired comparisons, GPU residency and attribution remain open. Separately, the multiwindow timeout cases verified bounded ownership. [Two-window diagnostic](https://github.com/ProGraMajster/ModernFormsNext/pull/634) · [Multiwindow timeout results](https://github.com/ProGraMajster/ModernFormsNext/pull/633)

The first same-build Form snapshot diagnostic is in [#656](https://github.com/ProGraMajster/ModernFormsNext/pull/656). [#657](https://github.com/ProGraMajster/ModernFormsNext/pull/657) includes the original ANGLE resize failure and the successful retained and direct follow-up. [#662](https://github.com/ProGraMajster/ModernFormsNext/pull/662) isolates the production correction. [#655](https://github.com/ProGraMajster/ModernFormsNext/pull/655) preserves the historical native glyph discrepancy and the exact native mixed-form result with raster text. Compare published v1.12.1 separately for release claims.

### Adaptive, retained, and mixed composition qualification

The [adaptive CPU image policy](https://github.com/ProGraMajster/ModernFormsNext/blob/2f1f54558a13f228f0d0a59cacefa87a30799df1/docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-S02-G1-ADAPTIVE-SNAPSHOTS.md) repeated the changing CollectionView form without admitting its frequently revised client layer. The ten real-window runs are functional counters captured under competing load. Actual texture transfers and controlled CPU intervals require a separate acquisition. [#657](https://github.com/ProGraMajster/ModernFormsNext/pull/657) adds actual Windows retained paint and resize correctness, and [#655](https://github.com/ProGraMajster/ModernFormsNext/pull/655) adds a mixed native pixel parity result while preserving the original glyph discrepancy. The [resource proof](https://github.com/ProGraMajster/ModernFormsNext/blob/17147dc6b972123a64118f7cd48cb443b85b029b/docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-S02-G1-GL-RESOURCE-RETIREMENT.md) measures the completion witness for allocated textures and the logical budget. It provides no physical VRAM measurement. Published v1.12.1 remains the official comparison source.

The local combined proof passed 105 focused tests and built PerformanceLab with all three probe families. Owner receipt 2.0.0/S02-g1-combined-proof/e3ecc36668fb3164980d80ee71c893779622fbf8, six verified files, SHA256SUMS digest 744b5728e71f3bc4b0ae4fc446379436ce046ce0424fa83a9c588a787b776aa1. This is integration correctness evidence.

On December 11, [#663](https://github.com/ProGraMajster/ModernFormsNext/pull/663) validated two real 100,000-item CollectionView workloads headlessly. Each comparison kept exact pixels across six pairs and reduced bitmap repaints from 42 to 30 and compositions from 78 to 72. [#664](https://github.com/ProGraMajster/ModernFormsNext/pull/664) separately reported 131,072 pending estimated GPU bytes for two explicit textures on WGL and ANGLE, with full credit returning after observation. These are correctness and ownership diagnostics. They do not measure upload totals or memory residency.

The independent [binding baseline](https://github.com/ProGraMajster/ModernFormsNext/pull/648) completed four eligible isolated .NET 10.0.15 processes and 28 workload checks. One additional process was declined by the CPU gate. Keep the unbound comparison open before attributing activation costs to DataBinding.

The standalone ANGLE [hidden-window qualification](https://github.com/ProGraMajster/ModernFormsNext/pull/662#issuecomment-7629272113) passed 16 valid recreations with a median native method duration of 0.802 ms, preserved the EGL context, recovered from an extent mismatch, and rejected a missing HWND before EGL. Treat the values as method diagnostics. Visible resize cost, frame intervals and presentation remain separate acquisition gates.

The refreshed GL [ownership candidate](https://github.com/ProGraMajster/ModernFormsNext/pull/664) also matched every pixel in a 128 × 128 benchmark image with translucent overlap and antialiased clipping on WGL and ANGLE. Real GPU residency and end-to-end transfer totals remain unavailable for this comparison.

The [separate two-window ANGLE proof](https://github.com/ProGraMajster/ModernFormsNext/pull/662#issuecomment-7630050278) exercised 64 alternating native recreations. Each hidden HWND kept its EGL context, and nested use restored the first context and draw surface. This receipt is functional evidence without a visible or timed comparison.

## December 15 composition qualification

| Candidate | Exact source | Offscreen evidence | Visible gates at the checkpoint |
| --- | --- | --- | --- |
| [#656](https://github.com/ProGraMajster/ModernFormsNext/pull/656) | `47ed1a8` | 11 focused tests passed. Earlier loaded-host logical snapshot-copy counters stay diagnostic. | Interleaved static and changing-collection timing and separate GL transfer diagnostics. |
| [#662](https://github.com/ProGraMajster/ModernFormsNext/pull/662) | `154d283` | Three fresh hidden processes each completed 64 alternating EGL recreations. Both context identities survived and the outer context and draw surface were restored. | Visible rapid resize and multiwindow lifecycle, minimize and restore, DPI, and controlled resize cost. |
| [#663](https://github.com/ProGraMajster/ModernFormsNext/pull/663) | `722f215` | 12 headless checks passed. Both 100,000-item workloads retained exact images for six paired frames. Each reduced bitmap repaint counts from 42 to 30 and compositions from 78 to 72. | Visible lifetime and rendering comparison with the eligible backend and DPI matrix. |
| [#664](https://github.com/ProGraMajster/ModernFormsNext/pull/664) | `6742d39` | 72 focused and 13 headless checks passed. On WGL and ANGLE, each native offscreen probe matched 16,384 pixels and held 131,072 owned GPU bytes until the completion witness and deletion. | Visible A–D comparison, device and context loss, idle retirement across windows, native transfers, and measured residency. |

The focused and offscreen results are in owner archive `S02-g1-composition-qualification/20261215-offscreen`. Its manifest SHA-256 is `ccf239811dfa7066cb6cc2f782d75b099134ea3b49149524a74a207618c40ef1`. The offscreen receipts cover focused correctness and resource ownership. The focused tests and hidden resize replays ran outside the timed harness. Published v1.12.1 remains the official comparison source.

The standalone ANGLE correction [#662](https://github.com/ProGraMajster/ModernFormsNext/pull/662) is integrated. Compare the #656 and #663 opt-in paths independently on their refreshed development bases. The combined #664 candidate needs both scoped correctness and its own visible lifetime and timing evidence. Keep the existing renderer and fallback policies in effect through qualification.

### Follow-up on the available Windows station

| Workload and renderer | Legacy CPU (ms) | Eager CPU (ms) | Adaptive CPU (ms) |
| --- | ---: | ---: | ---: |
| Static Form, WGL | 812.50 | 312.50 | 218.75 |
| Static Form, ANGLE | 343.75 | 218.75 | 203.13 |
| Changing CollectionView, WGL | 1,265.63 | 1,343.75 | 1,140.63 |
| Changing CollectionView, ANGLE | 1,875.00 | 1,312.50 | 1,156.25 |

[#656](https://github.com/ProGraMajster/ModernFormsNext/pull/656) ran 36 fresh visible processes on RTX 5090, each with its existing workload and pretrial CPU gate. The table shows median total process CPU from three runs per cell. The largest accepted pretrial sample was 16.9%. Changing rows on both backends recorded 326,991,360 B of eager logical snapshot copies versus 130,560 B with adaptive admission. Those bytes describe the snapshot counter. Native transfer and VRAM need separate measurements. The exact measured binary came from `2f1f545`. Manifest SHA-256 `42bda984f661314933f98d4c233b3cb9349f1f0bbe51041c7acb4507b9949fcc`.

[#662](https://github.com/ProGraMajster/ModernFormsNext/pull/662) passed the standalone visible resize, two-window, hide/show, minimize/restore, synthetic DPI and recovery checks in three processes per renderer. The ANGLE EGL interval covered 48 samples at a median of 0.4088 ms. Full resize and paint medians across 96 samples per renderer were 4.4001 ms on ANGLE and 4.1528 ms on WGL. [Standalone qualification](https://github.com/ProGraMajster/ModernFormsNext/blob/658e1435bb8ddb9dde6de8121b3db5653f1dba1e/docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-S02-G1-ANGLE-RESIZE-QUALIFICATION.md)

[#664](https://github.com/ProGraMajster/ModernFormsNext/pull/664) also passed eleven pixel checks per backend in the visible retained Form. The 100,000-item changing CollectionView ran 18 fresh processes, with 120 completed frames in each and three runs per backend and mode. On WGL, the medians for legacy, mixed and combined process CPU were 1,359.38, 1,109.38 and 1,265.63 ms. On ANGLE they were 812.50, 1,140.63 and 1,078.13 ms. The combined route lowered the median per-run framework render P95 from 3.1561 to 1.8960 ms on WGL and from 2.9041 to 1.5833 ms on ANGLE. Its higher process CPU on ANGLE remains a follow-up. Presentation timestamps and measured VRAM were unavailable. Manifest SHA-256 `066da62c43027dfecad7f6d9080b936b0e6dd9ea7d037c6af20c471d07d079b5`.

The matched DataBinding fixture from [#668](https://github.com/ProGraMajster/ModernFormsNext/pull/668) ran six interleaved pairs with 10,000 Labels per arm. The median paired incremental activation cost was 479.47 ms and 33,565,356 managed bytes for this workload. The time deltas ranged from 350.88 to 1,686.33 ms. The benchmark estimates binding setup over the same source and control creation workload. It does not characterize steady-state updates or a 2.0 release improvement. Manifest SHA-256 `2d16c031bce589d6d840c58f7c676acd3ec2a7e4d81a9ad4eb5952d9e0efe1e7`.

### ANGLE phase attribution and offscreen transfers

The archived [#664](https://github.com/ProGraMajster/ModernFormsNext/pull/664) ANGLE results use three fresh processes per arm with 120 completed frames each. Process CPU covers all threads during the measured interval after scenario setup. Paint, render, flush, submit and present call scopes measure elapsed time. The scopes can overlap. Use them to locate changes in the pipeline and keep CPU and elapsed time as separate measurements.

| Median across runs, ms | Legacy | Mixed | Combined |
| --- | ---: | ---: | ---: |
| Measured interval process CPU | 812.50 | 1,140.63 | 1,078.13 |
| Sum of native paint elapsed time | 294.32 | 147.29 | 167.44 |
| Sum of framework render elapsed time | 269.23 | 117.53 | 128.28 |
| Sum of GL flush call elapsed time | 9.34 | 13.90 | 19.59 |
| Sum of GL submit call elapsed time | 0.225 | 0.275 | 0.183 |
| Sum of present call elapsed time | 8.20 | 8.30 | 8.29 |

Both opt-in arms reduced repaints from 598 to 358 and compositions from 3,360 to 3,240. The managed allocation medians were 5,491,384, 5,788,176 and 5,969,016 B, respectively. All three arms recorded 238 surface allocations and 2,762 cache hits. The mixed arm reproduced the CPU increase without the adaptive snapshot cache. The existing scopes do not identify which threads or native stacks account for the difference.

An offscreen control on the same candidate source executed 30 fresh ANGLE and WGL processes on .NET 10.0.16, three per renderer and strategy, with 60 scrolling frames and exact final pixels in every process. On ANGLE the baseline, snapshot, reusable texture and damage strategies each recorded 120 `glTexSubImage2D` calls covering 155,750,400 B of payload. The GPU layer control recorded zero calls at the hooked entry points. Median process and UI-thread CPU moved from 125.00 and 78.125 ms with the baseline to 78.125 and 46.875 ms with the layer control. The synthetic workload measures calls through the probe resolver and synchronous submit time. The real CollectionView transfer path still needs its own capture.

PerfView converted three EventPipe traces into managed stack profiles. Within the fixture markers, the ANGLE baseline recorded 60 UI-thread samples, including 21 at the managed `SKImage.FromBitmap` boundary and 14 at `gr_direct_context_submit`. The GPU layer control recorded 20 samples, including 16 at `SKCanvas.DrawImage`. These are phase-aligned samples from one profiled process per strategy, with different measured durations.

A separate extended ANGLE control collected WDDM counters for the test process in two 3,600-frame runs per arm. The baseline reached 19% on the reported 3D engine in both runs. The shorter layer intervals supplied no in-phase engine samples. The maximum reported dedicated-memory usage was 23,199,744 B in both baseline runs and 20,234,240 B from one in-phase memory sample per layer run. These counters describe the hidden process. Native driver stacks, DXGI presentation timestamps, process GPU utilization and resident VRAM remain unmeasured for the real-window candidate. Windows rejected WPR and PresentMon collection with the current token. The next controlled comparison separates the mixed, retained and snapshot switches and aligns native CPU stacks with UI-thread CPU and presentation events.

Owner evidence `S02-g1-composition-qualification/20261215-stage-attribution`. Manifest SHA-256 `85810caa12d469680cda82628e87642fb29e122301819113ec05f4393ae1f40a`.

### ANGLE factorial on the updated development base

[#664](https://github.com/ProGraMajster/ModernFormsNext/pull/664) measured all eight assignments of mixed composition, adaptive snapshots and retained damage on ANGLE. Three fresh processes per assignment ran the stock Form at 962 × 676, 100% DPI and an OS-reported 144 Hz on the RTX 5090. Each ran the same 100,000-item changing CollectionView workload with 12 warmup steps and exactly 120 completed measurement callbacks. Every arm passed the same host CPU preflight. The frozen binary source was `869bbc9`. Other-thread CPU is process CPU minus UI-thread CPU within each trial. The table shows separate medians, which can differ from sums of column medians.

| Mixed / Snapshots / Retained | Process CPU ms | UI CPU ms | Other CPU ms | Render P95 ms | Redraw | Snapshots created |
| --- | ---: | ---: | ---: | ---: | --- | ---: |
| 000 | 1,078.13 | 421.88 | 687.50 | 3.017 | Full | — |
| 001 | 1,046.88 | 296.88 | 703.13 | 2.493 | Partial | — |
| 010 | 1,015.63 | 328.13 | 687.50 | 2.468 | Full | 1 |
| 011 | 1,015.63 | 312.50 | 703.13 | 2.635 | Partial | 0 |
| 100 | 937.50 | 187.50 | 734.38 | 1.442 | Full | — |
| 101 | 875.00 | 171.88 | 734.38 | 1.393 | Partial | — |
| 110 | 1,062.50 | 312.50 | 703.13 | 1.280 | Full | 242 |
| 111 | 1,281.25 | 421.88 | 859.38 | 1.752 | Partial | 242 |

The increase in process CPU reproduced in arm 111 on this base. Arm 100 had lower total CPU than 000 and higher other-thread CPU. The mixed arm from the older archive had higher total CPU, and a separate one-process #663 pair also showed that outcome on ANGLE. The time series identifies an interaction among the switches and leaves native thread attribution open.

A separate instrumented series on `f871a3b` captured each arm once. The first three arms and the five resumed arms ran the same instrumented executable. Every enabled mixed arm used the direct client path on 120 frames and rejected a second adapter child once per frame at the stock client ownership check. No candidate client hit a DPI, canvas, template or layer rejection. All retained arms used their retained backing for 120 frames. Arm 100 visited 3,720 children across qualification, spent 2.81 ms in layer selection, and allocated 3,840 B for layer lists, 23,440 B for sets and 17,280 B for direct paint arguments. Raster paint arguments fell from 598 to 358 and row bitmap draws stayed at 2,880. Ganesh's hooked GL upload calls increased from 240 to 3,120 while observed payload moved from 310,579,200 to 312,393,600 B. Arm 111 made 2,876 Ganesh upload calls and 220 explicit texture uploads, with 220 timed snapshot image creations and 4.09 ms of measured retained-resource maintenance. The snapshot time includes the copy performed inside `SKImage.FromBitmap`. The WDDM process samples reported peak dedicated usage of 32,788,480 B for 000, 33,415,168 B for 100 and 37,625,856 B for 111. Presentation rows and driver CPU stacks still require the elevated trace. The #664 trace collector keeps the raw ETL and CSV and exports the PresentMon rows whose CPU start falls inside the PerformanceLab phase. Its offline selection passed a boundary fixture. The elevated capture remains pending.

The snapshot receipt for 011 reports 136 stability deferrals, zero budget denials and zero new snapshots. For 111, the full-run snapshot receipt reports 534 stability deferrals and 2,278 budget denials. Within its measured interval, explicit texture lookup took 11.36 ms across 244 calls. The receipt exposes the availability decisions separately from requested configuration.

Owner evidence `S02-g1-angle-factorial/20261216-controlled`, manifest `7ead8711305ef25c0c29cfc6470c65973f57a7227d8d3a166cd0fb8f78a57c39`. Instrumented evidence `S02-g1-angle-factorial/20261216-attribution`, manifest `fa47060684d52d994cebe5f6bf33b81e8cd3be9374dead61471f4d16581f1b28`. The resumed arms are in `S02-g1-angle-factorial/20261216-attribution-follow-up`, manifest `e7a759ca98453861f0026cf8a09e164910577358e4f9d362204973cce2a9f2fb`.

The standalone [#656](https://github.com/ProGraMajster/ModernFormsNext/pull/656) and [#663](https://github.com/ProGraMajster/ModernFormsNext/pull/663) branches each ran a fresh baseline and opt-in process on ANGLE and WGL. Each process reported 120 callbacks. #656 created one 130,560 B snapshot on each opt-in backend. #663 lowered render P95 from 3.029 to 1.264 ms on ANGLE and from 2.696 to 2.058 ms on WGL. Its ANGLE process CPU was 1,093.75 ms baseline and 1,375.00 ms opt-in. The single pairs provide independent diagnostics. Owner evidence `S02-g1-independent/20261216`, manifest `b6c8352fcd2ee10edac6dcf2bc647f7355b24b0adf679ede506cc76b381e19c0`.

### Independent ANGLE mechanisms and frame pacing

The [#664 comparison](https://github.com/ProGraMajster/ModernFormsNext/pull/664#independent-angle-mechanisms-on-december-16) used three fresh untraced processes per arm with the same stock Form and 120 paint callbacks. D+C reached a median process CPU of 937.50 ms and render P95 of 1.714 ms. A+D measured 1031.25 ms and 1.601 ms, A+C+D measured 1171.88 ms and 1.839 ms, and A+B+C+D measured 984.38 ms and 1.829 ms. Variation across processes remains visible.

The eight-entry cache recorded 2278 entry-count refusals and zero size or reservation refusals. It had 4.18 observation entries on average at a refusal. Limits 4, 8, 16 and 32 recorded 2797, 2278, 1207 and zero refusals, respectively. Their separate detailed runs recorded 24, 24, 942 and 1876 texture hits. An isolated test verified that a stability observation can consume the last slot while owning no image. Byte budgets stayed fixed. The 32-entry arm had lower render P95 and higher median process CPU than the eight-entry arm in this series.

The native trace repeated the eight earlier arms and added `111-no-b` under WPR. Each arm yielded 118 displayed samples from the same PID and measured QPC interval. The paired A+C+D and A+B+C+D runs each submitted 3096 observed texture uploads for 295,568,640 payload bytes. Enabling B moved 220 uploads out of Ganesh's recorded path into the explicit cache. The WPR CPU leaf profile remained dominated by CLR runtime and JIT modules. The paired trace is native attribution evidence from one profiled process per arm.

The earlier 944 PresentMon rows gave an arm-level median displayed duration of about 27.77 ms at a reported 144 Hz. In the 16 ms scheduled workload, 871 rows fell in nearest three-to-five refresh intervals, and framework callback medians ranged from 24.86 to 30.42 ms. Measure scheduling, synchronous native paints, and display timing as separate boundaries. Keep all earlier measurements under their original clock and JIT conditions.

### Windows dispatcher and frame-clock controls

[#691](https://github.com/ProGraMajster/ModernFormsNext/pull/691) reproduced the absolute deadline error on a hidden Win32 message window. The first native wake for a 350 ms deadline moved from 18 ms to 350 ms. A deadline overdue by 1500 ms woke within 14 ms after the fix and did not wake within the original 1100 ms observation. The idle control went from 28 early native messages to zero in 450 ms. The timer correction passed 13 focused tests.

A matched ANGLE D+C comparison compiled the same stock Form and CollectionView workload with only the Windows dispatcher file patched. Each arm ran three fresh processes with 120 completed paints. The median of process-level callback P50s was 30.08 ms before and 30.52 ms after with the short warmup. With a 5-second minimum warmup it was 28.31 ms before and 30.67 ms after, with median render P95 of 1.314 and 1.263 ms. The 16 ms scheduled workload still clustered near 30 ms. Six long-warmup runs reached the quiet-window gate, with 12.19–18.74 ms of JIT compilation continuing during the measured interval. Fresh-process first-complete-paint timestamps are recorded separately. A same-process warm start and a new before-and-after PresentMon comparison remain open.

The throughput and DXGI vblank controls each completed 120 ANGLE paints in about 848 ms. Their median callback intervals were 6.917 and 6.953 ms. Vblank wake intervals had a median of 6.944 ms and the median from that wake to UI update was 0.050 ms. These are window-runner observations at the native paint and scheduler boundaries. The renderer retained its normal presentation path. [#664 pacing methodology and results](https://github.com/ProGraMajster/ModernFormsNext/pull/664#matched-dispatcher-and-frame-clock-controls)

### December 17 ANGLE frame-clock and paint matrix

[Issue #338](https://github.com/ProGraMajster/ModernFormsNext/issues/338) compares the clock and paint route independently. The [#664](https://github.com/ProGraMajster/ModernFormsNext/pull/664) fixture runs one acknowledged update at a time through the same stock Form and D+C renderer on RTX 5090, ANGLE/D3D11, 96 DPI, 144 Hz and .NET 10.0.16. Fixed speed uses 1,120 logical pixels/s and the same 2,688-pixel path. End-to-end observed speed was 1102–1115 logical pixels/s. Fixed step uses 120 updates of 56 logical pixels as the throughput control. Both orders used fresh processes and 3 seconds of minimum warmup. All 24 processes reached the JIT quiet-window criterion. Startup values in each report describe the first complete window paint in a fresh process. Warm-window startup is a separate open measurement.

| Clock | Paint | Fixed-speed paint interval P50, ms | Fixed-speed update to WM_PAINT P50, ms | Fixed-speed process CPU, ms | Fixed-step paint interval P50, ms |
| --- | --- | ---: | ---: | ---: | ---: |
| DispatcherTimer | Invalidation | 30.69–30.95 | 1.23–1.23 | 203.13–265.63 | 30.52–30.86 |
| DispatcherTimer | UpdateWindow | 25.91–30.64 | 0.50–0.72 | 125.00–375.00 | 30.29–31.11 |
| DXGI vblank | Invalidation | 6.95–6.96 | 0.95–1.01 | 484.38–562.50 | 6.93–6.94 |
| DXGI vblank | UpdateWindow | 6.94–6.95 | 0.39–0.40 | 578.13–718.75 | 6.94–6.96 |
| Throughput | Invalidation | 6.93–6.94 | 1.03–1.10 | 953.13–968.75 | 6.93–6.94 |
| Throughput | UpdateWindow | 6.94–6.94 | 0.50–0.67 | 906.25–921.88 | 6.92–6.93 |

Ranges contain the two per-process estimates for each arm. The update-to-paint interval starts before the scroll setter and includes its synchronous work. Frame-profiler layout, render, Flush, Submit and CPU submission are available separately. The raw per-request samples contain QPC, requested due, native wake and UI start boundaries. The DispatcherTimer fixed-speed cases saw a median from nominal due to UI of 7.05–12.15 ms and from the last observed Win32 wake to UI of 0.13–0.15 ms. The throughput fixed-speed loop attempted extra updates before the next integer offset and skipped them. Its process CPU ranged from 906.25 to 968.75 ms versus 484.38 to 718.75 ms for DXGI vblank. Application callbacks and compositor display events have separate evidence boundaries. No extra native paint messages occurred within the matched measurements.

Source `2337ab8450b41bea963d3102079499da76203df6`. The branch at this source retains its original dispatcher backend. Owner receipt `S02-g1-angle-factorial/clock-matrix-20261217-timing`, manifest `ad10a0fa1eb96f8b4e8d1465cebe7bdf350eafc441dcbff5c54f4c3ca774836a`.

#### Matched WPR and PresentMon captures

The traced series reran each clock and paint pair once per workload with the same executable and 3-second minimum warmup. The capture kept 2,246 PresentMon rows inside the process and measured QPC intervals. All recorded arms used `Composed: Copy with GPU GDI`. PresentMon reported zero non-displayed rows. The estimated hold count uses displayed duration rounded to the nominal 144 Hz refresh period. It identifies frames held across more than one such period. The method is a compositor estimate.

| Clock and paint | Display duration P50, ms | Display latency P95, ms | GPU Busy P50, ms | Held frames / in-phase rows |
| --- | ---: | ---: | ---: | ---: |
| DispatcherTimer, invalidation | 27.79 / 27.80 | 49.08 / 48.41 | 1.12 / 0.72 | 78/78 + 118/118 |
| DispatcherTimer, UpdateWindow | 27.78 / 27.81 | 45.99 / 47.45 | 1.11 / 0.67 | 82/82 + 118/118 |
| DXGI vblank, invalidation | 6.94 / 6.94 | 17.96 / 17.80 | 0.66 / 0.66 | 1/345 + 1/118 |
| DXGI vblank, UpdateWindow | 6.95 / 6.94 | 19.40 / 19.11 | 0.63 / 0.37 | 0/345 + 0/118 |
| Throughput, invalidation | 6.95 / 6.94 | 19.59 / 19.71 | 0.65 / 0.36 | 0/345 + 0/118 |
| Throughput, UpdateWindow | 6.95 / 6.94 | 19.74 / 19.39 | 0.65 / 0.39 | 2/343 + 1/118 |

Timing pairs are fixed speed / fixed step. All 396 DispatcherTimer rows were held over more than one nominal refresh, compared with five of 1,850 vblank and throughput rows. At fixed speed, throughput had a synchronous submission P95 of 3.83–4.04 ms, versus 0.15–0.16 ms for vblank, while the two clocks were close in display timing. Submission is a CPU-side boundary. PresentMon GPU Busy is per frame and should be interpreted alongside the number of frames. The untraced CPU runs and the traced display record remain separate comparisons. Use a matched run on the integrated dispatcher correction for any before-and-after claim.

The WPR CPU stack pass recorded 8,458 in-phase samples across the twelve processes, 7,175 on their UI threads, and zero lost ETW events. Of 1,283 other-thread samples, 16 had a CLR/JIT leaf and 365 an NVIDIA user-mode leaf. The warmup, sample boundaries and trace receipt are recorded with every arm. Module membership is attribution evidence.

Owner receipt `S02-g1-angle-factorial/clock-matrix-20261217-native`, manifest `0019b9493f84e4b1226089c99ec12a788aa92f5faa39b92dda483f65b9d7f70f`. [PresentMon metric definitions](https://github.com/GameTechDev/PresentMon/blob/main/README-ConsoleApplication.md)

### Post-dispatcher ANGLE matrix

The [#691](https://github.com/ProGraMajster/ModernFormsNext/pull/691) deadline fix is present in benchmark source `1c73de6562b57d665deb455c9969928a34519eae`. The rendering and lab sources used by the prior 144 Hz clock matrix are unchanged. The only production-file difference in the measured scope is the Win32 dispatcher. The fixed-speed and fixed-step plans each ran all six clock and paint pairs in two fresh processes per pair. The planned warmup and the stock D+C ANGLE workload match the prior series.

At fixed speed, DispatcherTimer callback P50 was 30.60–31.25 ms. The nominal due-to-UI medians were 12.02–12.72 ms. DXGI vblank and throughput remained between 6.92 and 6.97 ms across both paint routes. This preserves the distinction between the corrected wait conversion and the cadence of the timer-driven workload. One untraced fixed-speed DispatcherTimer process returned a zero CPU clock delta for the process and UI thread while recording 76 paints. Its timestamps remain usable and its CPU values are unavailable for comparisons.

Untraced owner receipt `S02-frame-pacing/20261217-follow-up/clock-matrix-untraced`, manifest `bce92bea11be18e0dfb92f5dedeca86550b711482a8574f3ed3851fb23d1affb`.

Across the fixed-speed DispatcherTimer requests, the original 337 samples had a median 11.56 ms from nominal due to the last observed Win32 wake and 0.14 ms from that wake to UI update. The 324 post-correction samples measured 12.22 and 0.14 ms. Two native timer messages were observed in 275 original requests and 216 corrected requests. The dominant delay in these runs precedes the UI update. The comparison does not isolate timer quantization, queue priority or refresh phase.

The post-correction WPR and PresentMon series completed all twelve arms in fresh processes. Timing pairs are fixed speed / fixed step. Every arm used one identified ANGLE swap chain and `Composed: Copy with GPU GDI`.

| Clock | Paint | Display duration P50, ms | Display latency P95, ms | GPU Busy P95, ms | Non-displayed rows / identified |
| --- | --- | ---: | ---: | ---: | ---: |
| DispatcherTimer | Invalidation | 34.67 / 34.68 | 52.76 / 58.68 | 1.88 / 1.32 | 0/75 + 0/118 |
| DispatcherTimer | UpdateWindow | 34.67 / 27.79 | 59.61 / 55.54 | 1.36 / 1.20 | 51/73 + 0/118 |
| DXGI vblank | Invalidation | 6.94 / 6.95 | 18.13 / 19.33 | 0.76 / 0.45 | 1/344 + 0/118 |
| DXGI vblank | UpdateWindow | 6.94 / 6.94 | 19.46 / 19.37 | 0.47 / 0.73 | 0/341 + 0/118 |
| Throughput | Invalidation | 6.95 / 6.95 | 26.51 / 19.54 | 0.91 / 0.51 | 0/317 + 0/118 |
| Throughput | UpdateWindow | 6.94 / 6.94 | 19.82 / 19.93 | 1.07 / 0.48 | 0/344 + 0/118 |

The capture contained 2,202 in-phase PresentMon rows. All 333 displayed DispatcherTimer rows spanned multiple nominal refresh periods, compared with 12 of 920 displayed vblank rows and 22 of 897 displayed throughput rows. The fixed-speed DispatcherTimer/UpdateWindow run accounted for 51 of the 52 non-displayed rows. Fifty consecutive rows at the start of this arm lacked both display duration and display latency. The first displayed row started 1.64 s into the 2.44 s phase. Repeat this arm with window visibility and foreground sampling before attributing the result to the clock or paint route. The fixed-speed DispatcherTimer median display duration was 34.67 ms after the fix, compared with 27.78–27.79 ms in the prior traced processes. The untraced control still places most of the timer delay before the UI callback. The matching vblank and throughput medians stayed near one nominal refresh.

WPR recorded 8,342 in-phase CPU samples, 6,991 on the UI thread, with zero lost ETW events. Of 1,351 other-thread samples, 347 ended in the NVIDIA user-mode module, 22 in `clrjit`, and five in `coreclr`. These are sampled leaf modules. PresentMon DisplayLatency is relative to its inferred CPU frame start. It does not establish a matched input event or physical scanout.

Traced owner receipt `S02-frame-pacing/20261217-follow-up/clock-matrix-native`, manifest `1567b2469b911bcfeb3e58fe05286a561bfddd32f969e333306ec73095577faf`. [PresentMon metric definitions](https://github.com/GameTechDev/PresentMon/blob/main/README-ConsoleApplication.md)

### Native animation and warm-window startup

An opt-in validation build `feec3a75d7fe0cdffec5c325e3b1eae03d6359d2` combines the [#664](https://github.com/ProGraMajster/ModernFormsNext/pull/664) fixture and the [#693](https://github.com/ProGraMajster/ModernFormsNext/pull/693) source. On the RTX 5090 at 144 Hz and 96 DPI, ten untraced ANGLE processes ran the production scheduler with the default and native sources, plus laboratory vblank, DispatcherTimer, and paint-driven throughput. The matched case animates properties, opacity, transforms, visual states, layout, programmatic scroll offsets and realized collection rows. Two-window runs use the same physical output. Warmup requested at least 1,000 ms and every process reached the JIT quiet-window criterion.

| Clock | Callback P50 / P95 / P99, one window, ms | Callback P50 / P95 / P99, two windows, ms |
| --- | ---: | ---: |
| Production ThreadPool | 15.54 / 17.02 / 31.74 | 15.60 / 17.98 / 32.17 |
| Production scheduler with native DXGI | 6.95 / 7.41 / 7.80 | 6.95 / 7.61 / 8.60 |
| Lab vblank | 6.94 / 7.58 / 8.20 | 6.98 / 7.82 / 13.71 |
| DispatcherTimer | 28.19 / 32.23 / 35.91 | 26.65 / 33.91 / 41.36 |
| Throughput | 6.92 / 7.57 / 7.91 | 6.89 / 7.53 / 8.38 |

The interval table uses each primary window's consecutive native paint callbacks. Jitter is the absolute deviation from that window's median interval. In the two-window trials, native DXGI P95 jitter was 0.95 and 0.80 ms across the two windows. The stock ThreadPool figures were 4.47 and 4.43 ms. The record includes separate paint interval and jitter distributions for each observed window.

The native source delivered 290 and 297 signals without watchdog fallback. In the two-window trials the native source recorded 297 paints per window and allocated 19,164,432 managed bytes. The ThreadPool trial recorded 129 paints per window and allocated 9,235,552 bytes. Each cell has one fresh process. CPU and memory values are diagnostic. Native callbacks and paints can be counted directly. Compositor coalescing, GPU Busy, actual presentation and matching input to presented frames remain open for the animation workload.

Three fresh processes opened a second stock ANGLE window after the first complete paint in the same process. Time from preparing the second window to its first complete native paint was 54.92, 56.37 and 56.70 ms. The same processes reached the first window's paint 485.73, 469.20 and 491.27 ms after `Main`. These are distinct startup boundaries. The native backend was ANGLE in both windows.

Owner receipts `S02-frame-pacing/20261217-follow-up/animation-clock-untraced` and `S02-frame-pacing/20261217-follow-up/warm-window`. Manifest SHA-256 values are `3c089639629b78ef5e4f4d75c5dee4c395afc61ba1559d2a5a71de8b7c55eb26` and `1f8ecd681601d671b3e132c5c39888f2bfe32589329e8a60f568638daff58813`.

### Fenced row texture storage reuse

The [#664](https://github.com/ProGraMajster/ModernFormsNext/pull/664) offscreen WGL proof at `fd31bd36eaac4ba6146611bdc58dcfa08a4a9c62` compared twenty changing rows, including one width change. It checked 134,400 exact pixels per arm. Native storage allocations and deletes fell from 20 to 3, with 17 reuses after the previous GL fence had completed. Both arms issued 20 GL uploads totaling 503,552 bytes, peaked at 26,880 charged GPU bytes, and left zero charged bytes at shutdown. These byte totals describe issued uploads and the internal budget. An initial ANGLE invocation did not have its required native library path. Native ANGLE and representative visible-frame measurements precede in-place and regional update experiments.

Owner receipt `S02-frame-pacing/20261217-follow-up/row-reuse-offscreen`, `SHA256SUMS-wgl` digest `458a6fd9162b26d1074ea74584c4bb232e06e990b5fa60a10d57cc492c5d980b`.

### Binding notification delegate reuse

In [#688](https://github.com/ProGraMajster/ModernFormsNext/pull/688), four fresh .NET 10.0.16 processes per arm compared the same classic-context case with independent own and nested phase counters. The control was `c6ad405658ca920884182521e8d7734199029a9f` and the candidate was `f4c07cfb36a3c2828349e52d28e6eec1768be3e1`. Managed recycling allocation fell from 3,840 to 3,608 B per operation in every process. Source replacement fell from about 3,286.12 to 3,054.12 B per operation. The steady notification path measured 656.027 B per operation in both arms. The measurement follows the binding's existing subscription identity and teardown. Each cached delegate targets its own binding instance, without capturing the current source.

Owner receipt `S02-frame-pacing/20261217-follow-up/binding-delegates`, manifest `e943934d9c4938f4438d2c068915248d020e505c13a0bd72b1a903b65c6f7bf4`.

### Follow-up on the 6,600-byte allocation result

A package-free Windows x64 probe repeated the [#661](https://github.com/ProGraMajster/ModernFormsNext/issues/661) accounting control on .NET 10.0.16. An anchor was allocated before each measured spin interval. Four fresh default-GC processes recorded 47 positive values in 1,024 empty intervals. Twenty-six read 568 B with a 7,632 B anchor, and twenty-one read 6,600 B with a 1,600 B anchor. In every 6,600 B interval the collection counts were unchanged, and the sum of the aligned anchor and reported delta was 8,200 B. Four process-local nonconcurrent diagnostic controls recorded zero positive intervals out of 1,024. All eight processes passed their 24 idle 0 B and 24 explicit 64 B controls.

The probe independently reproduces the numeric result seen in the earlier [#693](https://github.com/ProGraMajster/ModernFormsNext/pull/693) CI failure. The original framework interval still lacks object-level attribution. The tests retain the 0 B requirement and their runtime defaults.

Owner receipt `S02-frame-pacing/20261217-follow-up/allocation-remainder-6600`, manifest `3150d459c6f2bc091b59d0f7677617e07c41caef6efdc0d3c05b53f761660cd7`.

### December 17 split snapshot entry budget

In [#664](https://github.com/ProGraMajster/ModernFormsNext/pull/664), eight ANGLE A+B+C+D processes compared the shared eight-entry limit with eight active images plus observation limits of 8, 16 or 32. The GPU and CPU byte caps and retirement paths were identical across arms. Each process reached 120 measured paints. Snapshot activity is cumulative across window construction, warmup and measurement. The timing window excludes preparation.

| Observer limit | Observer or shared-entry refusals | Stable-image cap refusals | Snapshot reuses | Process CPU, ms |
| --- | ---: | ---: | ---: | ---: |
| Shared eight | 4,329–4,377 | 0 | 18–33 | 578.13–656.25 |
| Eight separate observers | 2,310–2,407 | 984–989 | 1,002–1,024 | 218.75–687.50 |
| Sixteen separate observers | 282–305 | 2,962–3,207 | 994–1,080 | 140.63–546.88 |
| Thirty-two separate observers | 0 | 3,190–3,233 | 1,064–1,080 | 328.13–750.00 |

The split policy increased reuse and moved refusals to the active-image limit. Every process recorded zero memory-reservation refusals. The wide CPU spread leaves the performance ranking open. End-of-window charged snapshot bytes were 211,680 for the shared cap and 635,040 for each split arm. No native transfer payload was collected in this series. The 19 targeted cache and budget tests covered pixel fallback, revision and pressure retirement. Keep the shared cap as the default. Use compatible size, format and completion checks before a separate row texture reuse trial.

Source `ca65952bd80d2433ac37de38c6cd699592d2d3c8`. Owner receipt `S02-g1-angle-factorial/snapshot-budget-20261217-timing`, manifest `ae159c1cf2088af7272a53bd858765b8c2e7ef4642ee125059055d70ad271d10`.

### First Compiled Binding comparison

[#688](https://github.com/ProGraMajster/ModernFormsNext/pull/688) extends the #668 fixture with direct assignments, classic Binding and a reusable typed source getter through the existing Binding lifecycle. Three fresh processes per arm measured 10,000 controls for activation, source notifications and replacement, and 1,024 recycling operations. The fixture checks the resulting values and verifies that the retired source can no longer update its old targets.

| Median, ms | Direct | Classic | Compiled source getter |
| --- | ---: | ---: | ---: |
| Activation | 1,799.31 | 2,338.50 | 2,344.62 |
| Notifications | 19.47 | 36.23 | 36.78 |
| Source replacement | 19.57 | 650.23 | 645.58 |
| Recycling | 3.30 | 88.42 | 81.24 |

The classic and compiled recycling ranges overlap. Both measured 6,560,272 managed bytes for notifications and 3,932,160 bytes for recycling. This experiment provides an estimate for the typed getter alone. The fixture can now isolate descriptor discovery, subscriptions and retirement without changing source ownership or notification semantics. Owner evidence `S03-compiled-binding/20261215-first-comparison`. Manifest SHA-256 `73baba7ecfb8f764f83e2663ef0199333a6d17c6140037f468df715b405d69d2`.

### Binding lifecycle attribution

The [#688](https://github.com/ProGraMajster/ModernFormsNext/pull/688) phase run sampled direct, classic and typed getter paths in three fresh processes per arm. The instrumented classic source replacement median was 1,317.39 ms, including 1,094.89 ms in context lookup and 1,083.90 ms in its weak manager sweep. Recycling spent 130.46 ms in the sweep within a 154.33 ms workload median. In the typed getter arm those medians were 1,018.23 ms of sweep within 1,256.28 ms of replacement and 123.29 ms within 145.18 ms of recycling. The getter itself used 0.27 ms during replacement in the typed arm. The receipt includes separate manager, descriptor, subscription, removal, conversion and destination setter scopes. These timings are inclusive and come from the instrumented build.

Owner evidence `S03-compiled-binding/20261216-phase-attribution-retry`, manifest `7061e5483caf76a6c851cb2717ffe5927ed16d96aaf7238f2e431457a857a937`.

The follow-up typed context prototype coalesces weak-manager sweeps on eligible direct bindings. With the detailed scopes disabled, three fresh processes per arm on source `4681809` measured replacement at **651.69 ms** for the getter arm and **125.65 ms** for the getter plus context arm. Recycling was **87.97 ms** and **8.34 ms**, respectively. Recycling allocation remained 3,932,160 B in both arms. Every run validated live and retired-source notifications. These are results for the same fixture and source. NativeAOT and trimmed consumer qualification remain separate. Owner evidence `S03-compiled-binding/20261216-context-comparison`, manifest `1a01e80f2a35234bc9605af1f9f61093b65246535e93aa8678e245094164ecb8`.

A separate classic Binding comparison on source `ab9341916ccbf87d70ff8ae6d9f9825ed9a5fd49` used three fresh processes per arm. Eligible weak-context coalescing changed the median replacement time from 1394.15 to 244.31 ms and recycling from 165.29 to 18.76 ms. Recycling still allocated 3,932,160 B per run. Median activation increased from 3110.52 to 3448.77 ms. See [#688](https://github.com/ProGraMajster/ModernFormsNext/pull/688) for the opt-in conditions and memory-retention coverage.

The December 17 lifecycle probe ran two classic and two classic-context processes on the same benchmark source. It repeated 3,932,160 B per 1,024 recycling operations in each arm. The instrumented optimized arm attributed 2,105,344 B inclusively to manager registration, 622,592 B to target writes, 475,136 B to source subscriptions and 327,680 B to source unsubscriptions. The source getter itself recorded 0 B. These scopes can nest. Classic-context activation was lower in this limited instrumented series than the earlier uninstrumented finding, so the activation regression remains unconfirmed. Keep the two series independent. Owner receipt `S03-compiled-binding/20261217-classic-attribution`, manifest `8bbfc0282282a74cadb31510a3a02a7a4e35698e2bb5af1d6293c69f7dab39fd`. [#688](https://github.com/ProGraMajster/ModernFormsNext/pull/688)

A small JIT consumer exercised the typed context through notification, source replacement and detachment. Its trimmed build succeeded and failed at runtime when descriptor discovery reported the target `Text` as read-only. A hand-authored control using statically referenced getter, setter and notification endpoints passed under trimming. This control demonstrates the endpoint shape a generator can emit. The framework integration must still preserve the binding lifecycle, validation and fallback contracts. NativeAOT stopped before producing an executable because this station lacks the C++ platform linker. Owner evidence `S03-compiled-binding/20261216-trim-aot-smoke`, manifest `f127e4f378fc8e12b3fc86bf3a63eeb3ef0e496b267d1f306431eef382e7d6b4`.

### CSS selector compilation probe

[#689](https://github.com/ProGraMajster/ModernFormsNext/pull/689) compiled a 320-rule color stylesheet directly into the shared selector model. Five fresh processes measured a median of 0.239 ms per sheet and 128,056 managed bytes. Times ranged from 0.235 to 0.244 ms. The interval covers parsing and rule construction. Selector attachment and repaint cost remain separate measurements. Owner manifest SHA-256 `34ed13e70771869b9679aefedd0caa0e120d37eb33cddb478cfd0087876e1068`.

### Direct text quality corpus

On the Windows RTX 5090 station, the Software, WGL and ANGLE corpus covers 76 cases per backend in three fresh processes, with two renders per case in the same phase. Glyph, face, shaping, layout and computed caret hashes matched throughout. All cases repeated byte-identically within each path and had zero changes outside the clip. Software yielded 4 exact, 38 edge-only and 34 hard-difference cases. WGL and ANGLE each yielded 38 edge-only and 38 hard-difference cases. The report proposes channel-difference checks per font, paint and DPI profile. Fractional phase reached a difference of 70 levels in one channel. Visible text, interactive caret behavior and accessibility need independent qualification. The existing exact tests and raster path remain in use. [Corpus and thresholds](https://github.com/ProGraMajster/ModernFormsNext/blob/c1273add30db79f4aa57417379a1947929ed6c7a/docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-S02-G1-TEXT-QUALITY-CORPUS.md)

### Allocation counter diagnostic

On the exact unchanged #661 test assemblies, four ordinary runs reported 568 B. Four interleaved runs with process-local concurrent GC disabled passed the existing 0 B assertion. A separate .NET 10.0.16 Windows x64 probe recorded 568 B and 3,688 B in measured intervals containing only the counter reads and a spin wait. Each reported value plus its preceding allocation anchor equaled the same allocation-context size. The explicit 64 B controls passed in both GC modes. These results explain a mechanism for the observed deltas. The original failing intervals still lack an independent object-level allocation record. [Framework diagnosis](https://github.com/ProGraMajster/ModernFormsNext/issues/661#issuecomment-7742841031) · [Runtime tracking](https://github.com/dotnet/runtime/issues/134724) · [Proposed accounting fix](https://github.com/dotnet/runtime/pull/134855)
