# ModernFormsNext 2.0.0 — S02-a report

**Integrated with `develop/2.0.0`.** PerformanceLab executes two versioned Windows scenarios on SkiaSharp 3.x. PR #557 was merged as `6dc3b14b69d853e798ee01daefbe683efe79a56a` after required `build` for `feeee7b2913fbee0e3c1f7f4a6cd9406d4672434`. The stage is part of #114 and uses the profiler #58. [PR implementacyjny](https://github.com/ProGraMajster/ModernFormsNext/pull/557) · [Required CI](https://github.com/ProGraMajster/ModernFormsNext/pull/557/checks)

## Master Plan

PR #556 merged into develop/2.0.0 as `994d0959f0cabfef641bb1dc398478cd6b7fb6a6` after passing the required build for `8d490ee7337066c21fdcfa6d35edcdc397b83353`. S02 includes measurements of 3.x, separate software migration of 4.x, early GPU prototypes, #338, selection, deployment, and qualification of accepted backends. The plan includes CSS #404 on one cascade, separate physical Android qualification with #537/#538, and incremental scope of charts/diagrams #16. Boundaries for .NET 10/11, #555, #336, and #486 were maintained before public execution in Designer. Agreed proposals GitHub and GAP remain in the plan. [PR #556](https://github.com/ProGraMajster/ModernFormsNext/pull/556) · [Required build #556](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/46055365703/job/140696480590) · [Master Plan](MASTER-PLAN.md)

## Architecture and GAP-01

Application `ModernFormsNext.PerformanceLab` is built with Windows project `net10.0-windows` without new dependencies. The runner on a single STA thread opens the actual Form and uses `PerformanceProfiler` with overlay disabled. The scenario specifies content, version, and flow. The runner jointly verifies the first frame, work intervals, and saves a JSON/Markdown pair as a new directory. The profiler code, runtime framework, and its packages have not changed in this PR.

- `flow-96-controls-v1`. 960 × 640 logical client pixels, 72 labels, and 24 buttons. From Main to Shown and successful full native paint with content.
- `collection-100k-fixed-56px-v1`. 100 000 positions in existing CollectionView. Row 28 px, cache 2, 12 warmup movements and viewport reset. 120 steps after 56 logical px at reported timer interval 16 ms. Range and recycling data come from ItemsControl.
- The registry stores raw observations, frame identifiers, phase start markers, actual backend, and environment. Percentiles are nearest rank. Retry conditions include the same workload, configuration, compiler, session, monitor, DPI, rendering mode, power profile, and load. A change in scenario requires a new identifier. Further scenarios and formal regression comparisons remain part of #114.

## Environment and methodology

- Measurement from code `5ee4218fcb05b08e621915552fe64ef0d5aa2629` in Release, SDK 10.0.404, .NET 10.0.15 x64.
- Windows 11 x64, build 26300, Intel(R) Core(TM) i9-14900K and 32 logical processors. RAM 65252 MiB, NVIDIA window adapter GeForce RTX 5090. DPI
  96. Windows reported 144 Hz in the context of this HWND's monitor.
- Backend is Software / Skia Raster. SkiaSharp managed 3.119.2, native Skia version reported by library 119.0. Executable file hash SHA-256 `E0B6A9B280299BDB3B4483D92FF754B1AAC0A99786102048C917C3BB370ABFF6`.
- Eight fresh processes. OS cache was not forced. The first start after the build was kept, and its interval from the rest of the attempts does not determine the cause. Start time begins at Main, after CLR startup.
- CPU time comes from the process CPU clock, and memory is point values. Layout, render, and native paint are elapsed wall time. Render includes software raster and composition. GDI sample measures synchronous buffer presentation, not a presentation event. Readiness polling and clearing the last paint belong to the CPU interval. No measurement of GPU, separated raster-only, compositor, and physical scanout. Reported 144 Hz and callback intervals do not constitute evidence 144 Hz of physical presentation. Exact constraints are also in JSON.

## Baseline results

| Startup sample | Main → full paint, ms | Layout, ms | Render, ms | CPU, ms | Working set / private, MiB |
| --- | ---: | ---: | ---: | ---: | ---: |
| startup-01 | 433,791 | 18,677 | 56,222 | 265,625 | 67,22 / 29,54 |
| startup-02 | 239,096 | 18,106 | 50,164 | 234,375 | 66,39 / 29,38 |
| startup-03 | 240,103 | 18,088 | 45,578 | 250,000 | 66,59 / 29,57 |
| startup-04 | 244,186 | 18,526 | 49,254 | 234,375 | 66,27 / 29,21 |
| startup-05 | 245,100 | 17,437 | 45,736 | 250,000 | 66,54 / 29,50 |

Median in five fresh processes is **244,186 ms**Each row represents one full paint. Stable extreme start percentiles are not calculated from this small sample.

| Scroll sample | Paint p50 / p95 / p99, ms | Interval p50 / p95 / p99, ms | CPU, ms | Managed alloc procesu, B | Working set / private, MiB |
| --- | ---: | ---: | ---: | ---: | ---: |
| scroll-01 | 3,498 / 5,659 / 9,054 | 29,642 / 33,539 / 36,787 | 1359,375 | 32,277,568 | 107,04 / 64,95 |
| scroll-02 | 3,561 / 5,399 / 11,244 | 26,082 / 32,631 / 36,409 | 1109,375 | 32,240,176 | 107,25 / 65,20 |
| scroll-03 | 3,576 / 5,352 / 9,879 | 30,564 / 33,017 / 40,880 | 1765,625 | 32,194,848 | 107,23 / 65,15 |

In each trial, 120 viewport updates, 120 completed native paint callbacks, and 119 comparable intervals were recorded. The equality of counters is an observation of these trials. The harness waits for paint after warmup and after the last update. Future coalescing of updates may change the number of callbacks. The physical presentation counter is unavailable. Position moved from 0 to 6 720 logical px. In each trial, there were 27 live containers at the end and 240 reuses in the measurement. Layout medians in trials are 0,157–0,175 ms, rendering 3,261–3,346 ms, and GDI 0,165–0,203 ms. The median managed allocation on the UI thread was 238 968 B per frame in each trial. The median callback interval was approximately 26–31 ms at request 16 ms. Both observations are reference data, without a regression threshold or leak evidence.

## Raw evidence and control

[Raw data archive Windows 3.119.2](https://github.com/ProGraMajster/ModernFormsNext/blob/e2f3040d7c626e6afb6988624fd255c6a80b467e/docs/development/2.0.0/evidence/performance-baseline-windows-5ee4218.zip) contains eight original pairs of `results.json` and `report.md`, `identity.json` and `baseline-summary.json`. SHA-256 ZIP is `ac8b46f1800787a7b775dd4e4db8b45f153fdeabf43dab6a66257daf18ed1a9b`. After merging, bytes of all trials were checked against the table and revision compliance with each raw record. The local directory `artifacts/stage2-a/windows-x64-5ee4218/` additionally contains logs and TRX. Measurement code is available at [revision 5ee4218](https://github.com/ProGraMajster/ModernFormsNext/tree/5ee4218fcb05b08e621915552fe64ef0d5aa2629/samples/ModernFormsNext.PerformanceLab).

Preserved metadata allows comparing adapter, reported Hz, DPI, session, OS, CPU, memory, CLR, and Skia. In this series, GPU driver version, identity, full monitor mode, and active power profile were not collected. For the next controlled measurement pair, record them for both configurations and mark condition differences. Historical fields have unknown status.

| Trial | SHA-256 results.json |
| --- | --- |
| startup-01 | `fe1c360d0269d7456532b7f091a08ffd3278c21d4a4ebf4fc2328fcf43444847` |
| startup-02 | `26060b7bbf7ec88fafe2566700e368925f8ee108d769cbeddd4e982a9ea08303` |
| startup-03 | `ea7dc2a8e11469c6dc0dc14f34c3287fe7aa55fbdbf0a9e4818f36c9a4ee9697` |
| startup-04 | `5daa772305aa07c6f895cec26c045292b0f18d8eed0c49b637d1c37dc42435c3` |
| startup-05 | `9138283082e9f3ded848f98d629fd55ec6a358e0f30063f76b6373753f157b97` |
| scroll-01 | `cdb267076ff90235cf99f090ed5fe95127ae143534b5153553844a63f29a5f82` |
| scroll-02 | `a13b48c61254c011e3d56140a3c927593c1ca96bc9de62739da156292f8a45a3` |
| scroll-03 | `d709d9f63a22e4a22a53018afdf0f636f9185996f6b12efc6383d973addffffd` |

- Targeted restore and Release Build of the application. Zero warnings and errors.
- VSTest with `Invoke-SelectiveTests.ps1`, project ModernFormsNext.Tests, class PerformanceProfilerTests, CollectionViewTests and ItemsControlAllocationTests. **35/35**, zero errors and omissions. Full local set outside scope.
- CLI correctly returns help, rejects bad scenario, and preserves the existing complete set of files. From eight raw records, percentiles were calculated, versions verified, actual backend confirmed, no data loss, and viewport movement observed.
- Runtime verification concerns Windows. Android, physical presentation, GPU, and additional workloads remain separate tasks.

## Issue status and next step

#114 remains open after preparing the first cross-section. #58 remains
open. This stage consumes existing observations without changing the profiler implementation. [#114](https://github.com/ProGraMajster/ModernFormsNext/issues/114) · [#58](https://github.com/ProGraMajster/ModernFormsNext/issues/58)

Tracker marks S02-a as integrated. Gate `baseline-perf` is met for the first comparable reference point on Windows. Owner approved **S02-b**. S02-c wymaga osobnej zgody. [Tracker](STAGE-TRACKER.md) · [Instrukcje PerformanceLab](../../../samples/ModernFormsNext.PerformanceLab/README.md)
