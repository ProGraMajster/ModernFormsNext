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

Repeated measurements indicated a higher cost for the first use of glyphs in the title path on Windows. An empty title equalized the first paint time without changing decorations. ETW identified UI and tiered JIT thread as two main CPU sources during scrolling. The CPU increase was smaller and variable in new pairs, and the previous measurement was preserved. Isolating scenarios and traces have a separate position `targetedSoftware4xInvestigation` in the registry. We preserve raw trials, their sums, and ETW excerpts covering only the application. Raw ETL files remain in local artifacts because they include system-wide data. [Report S02-c](MODERNFORMSNEXT-2.0.0-S02-C-REPORT.md#ukierunkowana-diagnostyka-windows) · [Diagnostic archive](https://github.com/ProGraMajster/ModernFormsNext/blob/e2f3040d7c626e6afb6988624fd255c6a80b467e/docs/development/2.0.0/evidence/performance-s02-c-targeted.zip).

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

### S02-g1 Windows startup and process attribution

On 9 December 2026 the same PerformanceLab binary ran Software, WGL and ANGLE serially on an Intel Core i9-14900K and RTX 5090 with driver 621.47, Windows build 26300, .NET 10.0.15, SkiaSharp 4.158.1, 96 DPI, a 144 Hz mode and the Balanced power profile. The controlled series uses fresh processes with the operating system file cache intact. Backend order rotates by workload and round. Validation layers were disabled for cost comparisons. All 60 raw attempts are retained. The third round contains host CPU excursions above 28% immediately before some trials and is kept as competing-load evidence. The matched comparison uses rounds 1, 2 and the complete replacement round 4, with three independent trials per backend and workload.

| Metric, median of three trials | Software | WGL | ANGLE |
| --- | ---: | ---: | ---: |
| Main to first complete native paint (ms) | 303.26 | 422.96 | 503.34 |
| First GPU initialization on the startup path (ms) | — | 120.87 | 171.77 |
| Second-window GPU initialization (ms) | — | 14.48 | 2.04 |
| Second-window Private Bytes increase (MiB) | 5.11 | 16.21 | 9.95 |
| Private Bytes reduction after closing the second window (MiB) | 0.73 | 5.18 | −0.01 |
| Idle CPU (% of one logical core) | 2.22 | 4.42 | 1.10 |
| Idle working set (MiB) | 63.80 | 115.41 | 110.63 |
| Animation native paint p50 (ms) | 1.80 | 2.38 | 1.68 |
| Resize native paint p99 (ms) | 3.69 | 7.73 | 6.10 |
| Resize presentation call p50 on the CPU (ms) | 0.17 | 0.03 | 1.30 |
| Resize managed allocations (MiB) | 2.16 | 2.08 | 2.06 |
| Resize Private Bytes at the final measured sample (MiB) | 26.90 | 199.40 | 338.16 |

The startup initialization interval is the largest directly attributed added GPU cost. The shorter second-context timings distinguish one-time backend initialization from opening a later window. All measured resize runs delivered 96 native paints. ANGLE's resize presentation call contributes a distinct CPU-side cost. Its Private Bytes increase is much larger than the corresponding cumulative managed allocations. The existing counters cannot assign that difference to driver allocations, backings, Skia cache, managed heap retention or GPU residency. Idle and animation process-CPU ranges overlap across configurations. The comparisons do not support a stable process-CPU ranking.

The close sample is short and cannot classify retention as a leak. Per-process VRAM, native allocation attribution, disk-cold startup, a physical High DPI comparison and a longer post-close soak require separate capture. Next, inspect the first-context and resize call stacks and collect memory snapshots by phase. Delay changes to backing and cache policy until those tests identify the responsible allocations. Event timing in these runs ends at a software/native submission boundary.

For #570, measured animation frames recorded the same medians for all three backends, with 190 control repaints, 95 clean control-cache reuses and zero backing allocations. Resize medians had 288 backing allocations and 288 releases for Software and WGL, and 285 of each for ANGLE. These are framework-owned CPU backing and composition counters. Instrument actual native upload count and bytes, cache eviction and GPU residency at their owning boundaries. Version workload content and dimensions, DPI, renderer and context/generation. Use the existing control and resource diagnostics as the shared point for CPU-side identities, and place evidence for native ownership and completion in the backend that can prove it. Compare content replacement, repeated draws, small damage, scrolling and idle retirement for pixel parity before proposing any budget change.

For #571, measure the Android EGL host with matched Software runs on the same device. Keep resize, rotation, Activity recreation and background/foreground independent. Correlate Activity, EGL context and SurfaceTexture generations with native PSS, cache counts and destruction intervals. Two APK profiles or instruments may run in separate processes, with the same workload and environment.

The registry retains medians, ranges, and the archive checksum for the serial #566 comparison. [Performance registry](performance-benchmarks.json) · [#566](https://github.com/ProGraMajster/ModernFormsNext/issues/566) · [#570](https://github.com/ProGraMajster/ModernFormsNext/issues/570) · [#571](https://github.com/ProGraMajster/ModernFormsNext/issues/571)

### Windows teardown, synthetic DPI and process GPU accounting (#566)

The `0981658c4d7e518144f8cd9f1a750af8a8894c58` fixture repeated the two-window workload in nine fresh Windows x64 processes at 96 physical DPI and 144 Hz on RTX 5090, driver 621.47. The renderer order rotated across three rounds. Pretrial system CPU was at most 11%. Each trial confirmed a completed native paint at 144 synthetic DPI on its secondary window, then sampled the live process through 15 seconds after both closes. The experiment ran without GPU validation layers and retained the original matched timing series separately.

| Median across three trials | Software | WGL | ANGLE/D3D11 |
| --- | ---: | ---: | ---: |
| First graphics initialization, CPU-side elapsed ms | — | 151.90 | 203.02 |
| Second graphics initialization, CPU-side elapsed ms | — | 12.43 | 1.73 |
| Main Form close, elapsed ms | 7.42 | 7.45 | 34.57 |
| Private Bytes after 144 DPI paint, MiB | 31.84 | 106.34 | 104.58 |
| Private Bytes immediately after both closes, MiB | 31.82 | 101.84 | 67.78 |
| Private Bytes 15 s after both closes, MiB | 31.76 | 85.46 | 41.43 |
| Peak observed WDDM dedicated usage, MiB | No PID row | 24.04 | 27.30 |
| WDDM dedicated usage 15 s after both closes, MiB | No PID row | 9.71 | 0.00 |

WDDM samples use the charted process ID and retain adapter instance, dedicated, shared and committed counters. The two hardware paths reported one common adapter instance. The 15-second values use the last per-PID sample within one second before the recorded phase. WDDM can account for resources shared with the compositor. The values describe process-attributed usage on this adapter, without proving exclusive texture residency. Elapsed close includes window and renderer work. [Microsoft WDDM accounting](https://devblogs.microsoft.com/directx/gpus-in-the-task-manager/)

ANGLE shares its EGL display and terminates it when the last window releases its reference. WGL disposes each context and device context separately. The source and timing narrow the ANGLE startup and final-close work to different ownership scopes. The WGL post-close account warrants an instrumented native teardown and allocation trace before classifying it or changing policy. The synthetic change establishes the lab DPI path and leaves physical cross-display High DPI qualification open.

The owner store contains 31 verified files in `2.0.0/S02-g1-windows-566-retention/0981658c4d7e518144f8cd9f1a750af8a8894c58/20261209T190504`. Its `SHA256SUMS` digest is `f1a7a05137f04f204192ebe404d5d4d256b1c53c5de5e0ddc7b0f2dbaca72886`.
