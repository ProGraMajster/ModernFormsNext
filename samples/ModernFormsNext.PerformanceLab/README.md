# ModernFormsNext PerformanceLab

This Windows-first benchmark application runs versioned workloads through
the real window, layout and rendering pipeline. The existing
[PerformanceProfiler](../../docs/performance-diagnostics.md) records framework
work with the overlay disabled. Extra observations are limited to the process,
workload boundaries and Windows environment. The project is a non-packable sample.

## Run

From the repository root, build Release and run a fresh process per sample. Run
in the same Windows session and keep display, DPI, power policy, foreground
workload and rendering options consistent across comparisons. Use a new output
directory each time. The program exits after a valid run and only publishes
both result files together.

```powershell
$project = './samples/ModernFormsNext.PerformanceLab/ModernFormsNext.PerformanceLab.csproj'
dotnet build $project -c Release -m:1 /p:UseSharedCompilation=false
dotnet run --project $project -c Release --no-build -- --scenario startup --backend software --output artifacts/performancelab/startup-01
dotnet run --project $project -c Release --no-build -- --scenario virtualized-scroll --backend software --output artifacts/performancelab/scroll-01
```

The app accepts `software`, `auto`, `opengl` and `angle`. Pin `software` when comparing CPU
baselines. `results.json` contains the versioned scenario, environment, raw
profiler capture, retained frame sequences and process counters. `report.md`
summarizes the same samples. Runtime and actual renderer come from the running
application. The managed Skia version and native Skia version are recorded
separately. Export occurs after measurement.

## Production animation clock qualification

`animation-clock-matrix` uses `AnimationScheduler.Default` for every arm.
Choose `scheduler-default`, `scheduler-native`, `lab-vblank`, `dispatcher` or
`throughput` with `--animation-clock`. The native arm needs a build with
[#693](https://github.com/ProGraMajster/ModernFormsNext/pull/693) and checks for
real native signals inside the measured interval. The other experimental
clocks register only in their fresh lab process. The default arm verifies
that Windows registered no alternative source.

The composite workload animates property values, transforms and opacity,
real Visual State transitions, explicit Layout Transitions, a continuous
CollectionView scroll offset and realized row opacity. Six additional
properties animate concurrently through independent scheduler handles. Pass
`--animation-windows 2` to exercise two independently painted Forms on one
dispatcher. The lab vblank and throughput arms wait for the primary native
paint acknowledgement. The native source waits for UI callback completion.
The receipt counts both WM_PAINT streams and the scheduler's measured tick
and terminal deltas. The scroll input is an animated programmatic offset.
It does not represent a physical gesture or kinetic scrolling result.

Use `Trace-AngleComposition.ps1 -AnimationMatrix` with a verified binary
for matched ETW and untraced arms. Select window counts with
`-AnimationWindows` or an explicit subset with `-AnimationClocks`. Preserve
the argument plan, source commits and manifests next to the receipts.

`startup-warm-window` paints the first stock Form and then opens a second
stock Form in the same process, dispatcher and rendering configuration. The
report keeps the first paint from Main and the second window's own monotonic
open-to-paint boundary. The original `startup` scenario retains its version.

`measuredSnapshots` captures the start and end of adaptive snapshot activity
and publishes interval deltas when both snapshots belong to the same cache.
Cumulative window-lifetime counters remain available for earlier comparisons.
The offscreen `--row-texture-reuse wgl|angle fresh|reuse --output <new file>`
test measures real GL storage allocations and upload calls. Only that test
opts into a single compatible spare. The same charge persists through the last
use fence and reuse. Pixel verification and native storage counts are
separate from compositor presentation and visible-window performance.

## Workloads

| Scenario | Boundary and fixed parameters |
| --- | --- |
| `startup` | Fresh process, from entry to `Main`, a 960 × 640 logical-pixel client area, and a flow layout with 72 labels and 24 buttons. Record Shown and the first completed full native paint with rendered control content. |
| `virtualized-scroll` | 100,000 indexed rows in the existing CollectionView, 28-logical-pixel rows and two extra realized cache items. Warm up 12 updates, reset the viewport, then perform 120 programmatic 56-logical-pixel updates at a requested 16 ms dispatcher interval. Record completed native paint callbacks and actual scroll/realization/recycling evidence. |

The benchmark scrolls through the public scrollbar position. Physical input,
wheel routing, gestures and fling are separate future workloads. Sources,
fixtures and branch versions should be recorded with the results. Extend the
harness by adding a benchmark scenario that supplies content and uses the
runner's timing and report boundaries. Give changed workloads a distinct
version before comparing them with a saved baseline.

## Interpret the data

- Startup ends at the recorded complete native paint. The epoch around
  profiler startup is bracketed with the same monotonic clock. The result
  excludes CLR process initialization before Main. Record the cache state
  separately when comparing multiple fresh processes.
- Framework layout, render, native paint and GDI submission are elapsed wall
  time. They can overlap and must not be summed into CPU time. The render
  category covers software drawing and composition. Isolated raster time is
  unavailable at this checkpoint.
- Process CPU is the delta of the process CPU clock at the reported interval
  boundaries. Startup uses the process sample taken early in Main and the
  readiness callback after paint. Scroll uses the post-warmup interval through
  the final callback. Percent CPU uses one logical core as the reference.
- Process working set and private bytes are point samples. Managed
  process allocations and profiler UI-thread frame allocations are different
  observations. Neither measures GPU memory.
- Distributions use nearest rank. The startup paint has one sample, and the
  first scroll interval is excluded if it could cross the warmup boundary.
  A dispatcher interval is a workload input, not a display cadence.
- The refresh value comes from the Windows device context of the window's
  monitor. It describes the reported mode. GDI submission, repaint intervals
  and a virtual display do not establish the timing of physical presentation.
  GPU execution and compositor presentation are reported as unavailable when
  the production renderer does not supply them.
- Missing frames, changed viewport/backend identities, recorder loss and
  unavailable observations are treated explicitly. Keep the raw data and the
  exact framework, runtime, display, worktree and scenario identities when
  revisiting this baseline for SkiaSharp 4.x or GPU.

[Windows display-device counters](https://learn.microsoft.com/en-us/windows/win32/api/wingdi/nf-wingdi-getdevicecaps)

## CollectionView cache attribution

Use the `virtualized-cache-changing`, `virtualized-cache-constant` and
`virtualized-cache-retained` scenarios for the #570 controls. The second keeps
each item string identical while using the normal detach and text clear
sequence. The third preserves that single constant visual value across
recycling while the framework still detaches the row and clears bindings.

All 27 Windows trials on Software, WGL and ANGLE recorded 120 measured frames,
3,360 compositions, 3,240 repaints, 120 hits and 238 CPU backing allocations.
The measured frames recorded zero releases in the paint scope and 238 releases
in `threadWorkSincePreviousFrame`. The retained-text control reduced
between-frame invalidation requests from 8,392 to 7,914. It kept the same
paint and backing counts.

The default container owner detaches rows before recycling. Visibility
retirement can release the CPU-backed bitmap before the next paint acquires
it. Existing bounds updates dirty both the parent composition and the moving
row even at unchanged size. These routes explain why suppressing text changes
alone leaves buffer turnover and repaints intact. Investigate composition-only
movement separately from retaining a detached row's bitmap under a measured
budget. Validate clipping, DPI, animation, focus and native content before
changing shared behavior. The counters leave actual GPU uploads and residency
unknown.

The owner store contains 86 verified files in
`2.0.0/S02-g1-collection-cache-570/ffb0267f7dcaeb4532d7759e45de877aa090040f/20261209`.
Its manifest SHA-256 is `e44d31a67cd43c62c1d7b6585b9ea17947493a3c23297e3961b3742def2001bd`.

## CollectionView frame-clock controls

Keep `virtualized-cache-changing` as the 16 ms scheduled reference. The two
clock controls below use its stock Form, changing content, 56-pixel offset
updates and completed native paint boundaries. Use a Release build with
`/p:EnableAngleQualification=true` when selecting ANGLE.

- `virtualized-cache-throughput` requests each successive update through a
  synchronous Win32 paint. The backend still presents normally and can block
  on display synchronization. The result measures end-to-end paint throughput
  through the active renderer.
- `virtualized-cache-vblank` waits on the DXGI output that owns the window,
  then dispatches one update. The report records intervals between vblank wait
  completions and the elapsed time to start each UI update. These timestamps
  identify the scheduling boundary. Use separate PresentMon evidence for
  compositor display timing.

Use separate output directories and fresh processes in a balanced arm order.
Record the first complete paint as a fresh-process startup observation and keep
its cache conditions with the receipt. For the steady-state series, pass
`--warmup-ms 5000` and retain the JIT window in the result. A separate
same-process warm startup needs its own window creation and first-paint
observations.

## Frame clock and paint matrix

`virtualized-cache-frame-matrix` crosses dispatcher timer, DXGI vblank and
paint-acknowledged throughput with ordinary invalidation and `UpdateWindow`.
All routes change the same stock CollectionView on its existing STA. An update
owns one outstanding slot until the native `WM_PAINT` returns. No frame queue
can build behind a slow paint. The receipt counts retries where a fixed-speed
clock arrives before the next integer offset and counts other native paints.

Use `fixed-speed` for the same 1,120 logical pixels per second and 2,688-pixel
path. Use `fixed-step` for maximum end-to-end throughput with 120 updates of
56 logical pixels. The old CollectionView scenarios preserve their versioned
behavior. QPC samples expose the nominal dispatcher deadline, observed native
wake where available, UI execution, invalidation and the native paint
boundary. Throughput has no independent wake or due timestamp. Jitter is
reported as absolute deviation from the median interval.

`scripts/Trace-AngleComposition.ps1 -FrameMatrix` selects all six pairs and both
workloads. Supply `-Untraced` for phase CPU and framework results without ETW.
Set `-WarmupMs` explicitly and use a separate output directory for each series.
PresentMon display and GPU metrics use the traced process boundary. A duration
spanning multiple nominal refresh periods estimates a held frame independently
from a dropped Present. These observations do not measure display scanout.

The adaptive snapshot diagnostic accepts `--snapshot-observer-limit 1..64`.
It separates observing entries from the active image cap
(`--snapshot-entry-limit`). CPU backing and GPU texture limits and ownership
continue to use the established byte reservations and retirement paths.

## S02-d experiments

The same executable can run the existing immediate scheduling path and an
optional UI-thread cap on native invalidation requests. Launch each mode in a
fresh process with a different output directory.

```powershell
dotnet run -c Release --project samples/ModernFormsNext.PerformanceLab -- --scenario pacing-tree --pacing reference --output artifacts/pacing-tree-reference
dotnet run -c Release --project samples/ModernFormsNext.PerformanceLab -- --scenario pacing-tree --pacing refresh --output artifacts/pacing-tree-refresh
dotnet run -c Release --project samples/ModernFormsNext.PerformanceLab -- --scenario virtualized-scroll --pacing refresh --warmup-ms 5000 --output artifacts/pacing-scroll-warm
```

Use `pacing-idle`, `pacing-tree`, `pacing-animation`, `pacing-resize` or
`pacing-input` for the additional workloads. `reference` forwards immediately
with the same request counters as `refresh`. If the monitor mode is unavailable,
the experiment forwards immediately. The native paint callback remains the
renderer entry point.

`--warmup-ms` adds lower-bound warmup time with the workload running. The
runner looks for two consecutive windows of at least 500 ms with at most 5 ms
of added compilation time in each. It stops extending warmup after another
6 seconds and includes observed JIT time during the measured window when
warmup is requested or the pacing experiment is active.

Synthetic input uses a posted pointer message to the owned lab HWND and
correlates it with the application handler and completed native paint.
The recorded presentation and scanout availability fields describe the
limits of this Windows path. Counts of merged damage and retired backing
regions describe requests at the application boundary.

## Hardware qualification fixture (S02-e)

Use a fresh output directory for each invocation. The three explicit modes use
the same animated Skia canvas commands on a visible HWND. They run outside
framework startup and exercise neither the default renderer policy nor the
experimental frame request limiter.

```powershell
dotnet build samples/ModernFormsNext.PerformanceLab -c Release -m:1 -p:UseSharedCompilation=false
$lab = './samples/ModernFormsNext.PerformanceLab/bin/Release/net10.0-windows/ModernFormsNext.PerformanceLab.exe'
& $lab --gpu-probe software --output artifacts/gpu/win-raster-01
& $lab --gpu-probe wgl --output artifacts/gpu/win-wgl-01
$env:MFN_GPU_PROBE_ANGLE_DIRECTORY = 'C:/path/to/verified/desktop-angle/win-x64'
& $lab --gpu-probe angle --output artifacts/gpu/win-angle-01
```

The ANGLE mode expects the architecture-matched desktop `av_libglesv2.dll` from
[Avalonia.Angle.Windows.Natives 2.1.27548.20260419](https://www.nuget.org/packages/Avalonia.Angle.Windows.Natives/2.1.27548.20260419).
Its recorded checksum and the measurement boundaries are in the
[S02-e report](../../docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-S02-E-REPORT.md).
The Android ARM64 fixture and reproduction commands are under
[`scripts/tests/fixtures/GpuQualification`](../../scripts/tests/fixtures/GpuQualification).

## Production hardware comparisons

Select `--backend opengl` in the Windows lab to exercise the real WGL Form
renderer. Select `--backend software` for the source-matched raster baseline.
The lab keeps the selected renderer strict and records requested and active
mode and technology. Legacy JSON fields remain available for older readers.

The [Android production fixture](../../scripts/tests/fixtures/GpuQualification/AndroidProduction)
runs paired Android Form workloads independently of the older GPU prototype.
[S02-f2 report](../../docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-S02-F2-REPORT.md)
documents the Android workload conditions and qualification boundaries.

## Windows Software, WGL, and ANGLE

To compare the three Windows production paths, build once with the optional
native package and run the same workload with each backend:

```powershell
dotnet build .\samples\ModernFormsNext.PerformanceLab -c Release -p:EnableAngleQualification=true
dotnet run --project .\samples\ModernFormsNext.PerformanceLab -c Release --no-build -- --scenario startup --backend angle --output .\artifacts\perflab\angle-startup
```

Use `--backend software` and `--backend opengl` for the other controls, with a
fresh output folder for each process. Check `rendering.activeMode` and
`rendering.activeHardwareBackend` in the resulting JSON. The hardware runs
report CPU-side initialization, flush, submit, and swap where measured. Physical
presentation timestamps, GPU execution, and VRAM need separate instrumentation.
[S02-f3 evidence](../../docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-S02-F3-REPORT.md)

## Two-window overhead diagnostic

Build PerformanceLab for Windows x64. For the optional ANGLE test, supply
`-p:EnableAngleQualification=true` during the build and use the same local build
for all three backends.

```powershell
dotnet ./ModernFormsNext.PerformanceLab.dll --window-overhead software --output ./window-overhead-software
dotnet ./ModernFormsNext.PerformanceLab.dll --window-overhead opengl --output ./window-overhead-wgl
dotnet ./ModernFormsNext.PerformanceLab.dll --window-overhead angle --output ./window-overhead-angle
```

Each invocation uses a fresh process, two real framework windows and the same
96-control layout. It records distinct completed native paints, active renderers
and the process CPU, private bytes, working set and managed allocations before
bootstrap, at one and two open windows, after closing the second window and
after closing both. The phases use a minimum 450 ms observation interval.
The final close sample is immediate and includes the environment read performed
before disposing the last HWND. Use controlled repeated, interleaved runs and
longer post-close sampling for cost estimates. The output neither measures
driver-only memory nor reports a VRAM or compositor presentation value.

## Offscreen texture upload probes

The existing Windows context fixture can exercise five composition variants
without showing its HWND. Create a fresh receipt path for each run. For ANGLE,
set `MFN_GPU_PROBE_ANGLE_DIRECTORY` to the qualified Windows native directory.

```powershell
dotnet run -c Release --project samples/ModernFormsNext.PerformanceLab -- --composition-probe wgl damage small --output artifacts/wgl-damage-small.json
```

Receipts include payload sizes for observed native 2D texture data commands,
process memory and a separate pixel-parity replay. See the [experiment report](../../docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-S02-G1-TEXTURE-UPLOADS.md).

## Window composition snapshot experiment

Use the same Release binary for the legacy and opt-in trials. The static
scenario keeps 80 labels unchanged while requesting full Form paints. The
changing CollectionView scenario exercises a frequently updated client layer.

```powershell
dotnet ./ModernFormsNext.PerformanceLab.dll --scenario composition-static --backend opengl --output ./static-legacy
dotnet ./ModernFormsNext.PerformanceLab.dll --scenario composition-static --backend opengl --composition snapshots --output ./static-snapshots
```

The optional compositionSnapshots JSON section reports creations, reused
images, releases, and cache-owned bytes. These counters describe immutable
CPU images. Use independent native instrumentation to measure texture
transfers or GPU residency.

Use `--composition adaptive-snapshots` to qualify admission based on consecutive clean frames. Keep `--composition snapshots` for the eager comparison. Compare factory time, copy bytes and native transfers in separate fields. See the [adaptive results](../../docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-S02-G1-ADAPTIVE-SNAPSHOTS.md).

## GPU retirement qualification

Run `--gpu-retirement-probe wgl --output <new file>` or `--gpu-retirement-probe angle --output <new file>` against a Release build. The ANGLE probe expects the approved desktop ANGLE asset at `MFN_GPU_PROBE_ANGLE_DIRECTORY`, as the offscreen composition probe does. The receipt covers real texture creation, denied admission until a fence is observed, pixel readback, and final accounting. See the [resource qualification](../../docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-S02-G1-GL-RESOURCE-RETIREMENT.md).

## Offscreen glyph composition probe

Compare CPU-backed glyph composition with direct drawing on offscreen raster, WGL or ANGLE targets.
The receipt records exact differing pixels and channels, the maximum channel difference and image
digests across format, color-space, alpha, sampling and font variants. The separate ink-mask
metric does not change any native pixel gate.

```powershell
dotnet run -c Debug --project samples/ModernFormsNext.PerformanceLab -p:EnableAngleQualification=true -- --glyph-composition-probe software --output artifacts/glyph-software.json
dotnet run -c Debug --project samples/ModernFormsNext.PerformanceLab -p:EnableAngleQualification=true -- --glyph-composition-probe wgl --output artifacts/glyph-wgl.json
dotnet run -c Debug --project samples/ModernFormsNext.PerformanceLab -p:EnableAngleQualification=true -- --glyph-composition-probe angle --output artifacts/glyph-angle.json
```

Set `MFN_GPU_PROBE_ANGLE_DIRECTORY` to the architecture-matched directory containing the pinned
`av_libglesv2.dll` before the ANGLE run. The GPU diagnostics create hidden windows for the native
contexts and never present the compared surfaces. Run each backend with a fresh output file.

## Mixed collection composition

The existing 100,000-item stock CollectionView workloads support paired mixed and legacy runs.
Use one exact Release build and the same output format, backend, DPI, content and scroll sequence.
Record `mixedCompositionRequested` alongside the active renderer, repaint, composition and
allocation counts. An enabled request can still use the legacy renderer if the scene requires it.

```powershell
dotnet run -c Release --project samples/ModernFormsNext.PerformanceLab -p:EnableAngleQualification=true -- --scenario virtualized-cache-changing --backend opengl --mixed-composition disabled --output artifacts/collection-legacy
dotnet run -c Release --project samples/ModernFormsNext.PerformanceLab -p:EnableAngleQualification=true -- --scenario virtualized-cache-changing --backend opengl --mixed-composition enabled --output artifacts/collection-mixed
```

Repeat with `virtualized-cache-constant` for constant text through the stock recycling hooks.
Use distinct output directories and repeat the same paired workload for ANGLE. The custom
`virtualized-cache-retained` subclass continues through the legacy composition path.
Native texture payload and GPU residency require their own instrumentation.


## Combined Windows composition qualification

Pass all three opt-ins to exercise adaptive CPU snapshots, GPU texture reuse,
retained damage and mixed layers on the same window and control tree. Run the
legacy arm on the identical executable with mixed composition and retained
damage explicitly disabled and omit the snapshot option. Both arms use a
stock Form and the same completed-frame counter on the UI thread.

```powershell
dotnet run -c Release --project samples/ModernFormsNext.PerformanceLab -- --backend opengl --scenario virtualized-cache-constant --composition adaptive-snapshots --mixed-composition enabled --retained-damage enabled --output artifacts/wgl-combined
```

Repeat on ANGLE and with changing content. The requested options are recorded
separately from observed rendering, repaint and snapshot counters. Timing,
presented pixels, native transfers and actual residency require their own
controlled acquisition.

The ANGLE factorial uses eight assignments of mixed composition, adaptive
snapshots and retained damage on the same stock Form. Set `--mixed-composition`
and `--retained-damage` in every arm, including `disabled`. Omit
`--composition` when adaptive snapshots are off. Keep the 100,000-item changing
workload, 12 warmup steps and 120 measurement steps fixed across arms.

Run `scripts/Trace-AngleComposition.ps1` from an elevated PowerShell session
for an additional native trace of individual arms. Pass the built
PerformanceLab executable, the PresentMon console executable and a fresh
output directory. Use `-PlanOnly` to print the commands and `-Arms` to select
three-bit arm identifiers in mixed/snapshots/retained order. The script saves a
WPR CPU, GPU and DesktopComposition ETL and decodes each process with
PresentMon. The phase receipt provides the process, UI thread and QPC interval.
The script keeps the raw CSV and writes `presentmon-measurement.csv` for frames
whose CPU start falls inside the measured interval. Empty in-phase output leaves
the ETL and any raw CSV available. Treat the traced series separately from the
untraced timing series.

## Offscreen text quality corpus

Run `--text-quality-corpus software|wgl|angle --output <new directory>` against a
Release build. Use a fresh process for each backend. WGL and ANGLE use a hidden
qualification window and an offscreen Ganesh target. ANGLE uses the same
approved asset directory as the GPU retirement probe. The Software run needs no
native window. The receipt records the backend, resolved fonts, shaping and caret
fingerprints, per-pixel comparisons, repeated output stability, and raw examples.
The fractional controls also record the original nearest-sampled snapshot and a
snapshot whose text was rasterized at the same device-pixel phase as direct text.
The DPI levels set the framework's logical-to-device conversion. This probe does
not move a Form between monitors or measure scanout. It does not change the
existing exact-image gates or raster text fallback.
