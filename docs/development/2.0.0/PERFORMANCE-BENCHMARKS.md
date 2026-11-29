# Performance measurement program ModernFormsNext 2.0.0

Release comparisons 2.0.0 will use an exact reference point [`v1.12.1`](https://github.com/ProGraMajster/ModernFormsNext/tree/v1.12.1). The release code has commit `7c8e25c4955b3a1cfedae5c7355e076735f7bd9d`. The lab does not appear in this tag. An isolated consumer compiles the same harness sources against published packages from NuGet.org. The registry checks the commit from each correct nuspec, SHA-256 of the packages, and the versions of the loaded framework and Skia. We preserve a separate historical result S02 from branch 2.0. [JSON Registry](performance-benchmarks.json) · [Historical report S02-a](MODERNFORMSNEXT-2.0.0-S02-A-REPORT.md)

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

## Punkty kontrolne

| Comparison | Loads and metrics |
| --- | --- |
| Precise 1.12.1 | Startup, first full paint, layout, render, memory, CPU, allocations, GC, 100 000 positions and recycling. Reference point for final 2.0.0. |
| S02-c, SkiaSharp 3.x i 4.x | The same software renderer and CLR. Windows PerformanceLab, headless text/images and DPI, separate Android data for the same device and ABI. |
| Frame pacing/VSync | Interval distribution, number of updates, callbacks, reliable presentation trace and latency. |
| Software/GPU | The same framework revision and runtime. Separately CPU and GPU time, RAM/VRAM, fallback, context loss and presentation with confirmed source. |
| Layout i rendering | Versioned control trees, redraw, clipping, images, typography, animations, High DPI and resource persistence. |
| Smooth Scrolling i wirtualizacja | Input, viewport traversal, frames, allocations, GC, memory, number of executions and reuses, large sets and long traversal. |
| .NET 10 i 11 | The same framework, workload, OS and backend. Persist the actually loaded runtime and ABI. |
| 2.0.0 qualification | Pair of precise artifacts 1.12.1/2.0.0. Separate CPU and GPU slices, Windows and Android. Android energy only with qualified measurement. |

Run only workloads related to the given change. Conclusions for README, changelog, GitHub Release and promotional materials will be created before publication, after comparing real data and disclosing regressions and limitations. Every percentage must indicate a unit, control series, tested revision, hardware and conditions. [Strategia testowania](TESTING-STRATEGY.md) · [Master Plan](MASTER-PLAN.md)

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

## Retaining benchmark evidence

Store working captures in the ignored artifacts directory and keep a verified durable copy of any results needed for release comparisons. Historical archive links in the registry point to the immutable revisions that originally retained those bytes. The archive fields remain string locators, and their SHA-256 fields continue to identify the original bytes. [Evidence catalog and checksums](evidence/README.md)
