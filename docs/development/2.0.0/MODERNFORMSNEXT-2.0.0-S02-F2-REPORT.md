# ModernFormsNext 2.0.0 — S02-f2 Android OpenGL ES qualification

## Integration and scope

[#565](https://github.com/ProGraMajster/ModernFormsNext/pull/565) merged
`700e2dee13d357bedd87260efda09b128c184683` as development base
`9d9d98ed9ea8f1dde5b8c373d10d88c7c54fb06a` after the required
[build](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/46285088765/job/141415796133).
The owner approved WGL as opt-in and retained raster as the default.
[R18](RISK-REGISTER.md) carries the original measurements.
[#566](https://github.com/ProGraMajster/ModernFormsNext/issues/566) schedules
the WGL startup, memory, redraw, resource reuse, duplicate-paint, and
presentation investigation before S02-g.
[Historical S02-f1 report](MODERNFORMSNEXT-2.0.0-S02-F1-REPORT.md)

S02-f2 implementation `ec61e7e2c7c011f906acb288748ea6a56903cd49` is submitted in
[draft #567](https://github.com/ProGraMajster/ModernFormsNext/pull/567).
Android remains Experimental. [Required check](https://github.com/ProGraMajster/ModernFormsNext/pull/567/checks)

## Public renderer configuration

```csharp
Application.ConfigureRendering(new RenderingOptions
{
    Mode = RenderingMode.Hardware,
    HardwareBackend = HardwareRenderingBackend.OpenGLES,
    FallbackPolicy = RenderingFallbackPolicy.Software
});
```

Configure before the first Form, Run, or platform initialization since the
framework copies and freezes the policy. `RenderingMode.Auto` selects software
at this checkpoint. `Software` forces raster. `Hardware` with hardware
`Auto` chooses WGL on Windows and EGL on Android. Use `OpenGL` for an explicit
Windows request. A concrete hardware technology requires Hardware mode.
Explicit technology selection remains strict, and fallback requires
`RenderingFallbackPolicy.Software`.

Application and window diagnostics report requested mode, requested technology,
active mode, active technology, and configured fallback separately. A window
reports hardware after a successful swap. At application scope, mixed active
modes or technologies have a null aggregate for the differing fields.
Availability checks inspect an individual mode or technology without creating a
context. The profiler adds these fields to detached records and retains legacy
projections for existing evidence consumers. Window diagnostics include the
typed failure and driver strings.

The 1.12.1 legacy enum used Auto = 0 and Software = 1. The enum, options
property, application properties, and frame fields retain their signatures
and have obsolete migration messages. Development-only Gpu and OpenGL retain
their values in the compatibility projection. The canonical GLES technology
projects to Gpu for older readers. Consistent mixed options are accepted.
Contradictory axes throw before configuration freezes in either setter order.
[Migration guide](../../migrations/1.12.1-to-2.0.0.md#rendering-configuration) ·
[Public API and capability discovery](../../architecture/rendering-backends.md)

## Native implementation

The platform provider selects the technology and creates the corresponding
target. Both GPU backends share `IRenderingBackend`, `IWindowRenderSurface`,
`IRenderFrame`, the one-retry context loss policy, and existing control paint.
Future technologies add a provider implementation and a public hardware value
while retaining the mode and fallback contract.

Android owns an EGL ES 3 context, an RGBA8/stencil window surface, and Ganesh.
It binds the Java texture through an ANativeWindow and wraps framebuffer zero.
The program paints through the native frame canvas, flushes and submits Ganesh,
and swaps with EGL. Existing individual control bitmap caches remain in the
shared pipeline. The renderer composites those and draws window paint directly
on the GPU surface. The software host remains independent.

A noninteractive TextureView composes below the existing input host and the
NativeViewHost sibling band. The Activity and AndroidSkiaHostView continue
to own invalidation, animation scheduling, focus, IME, touch and accessibility
on the UI thread. There is one draw opportunity through the existing host.
TextureView buffer-queue waits remain relevant under sustained load.
[TextureView graphics architecture](https://source.android.com/docs/core/graphics/arch-tv) ·
[EGL 1.5 specification](https://registry.khronos.org/EGL/specs/eglspec.1.5.pdf)

An ordinary size change rewraps the framebuffer and advances its generation.
An Activity change retires the old drawable and invalidates its outstanding
frame leases. Surface loss gets a bounded same-context retry. Context loss
interrupts the shared frame, which can create one new target. Terminal errors
activate raster only under the configured fallback policy. Drawing after a
pause or a changed surface generation cannot swap a stale frame.

## Qualification

| Evidence | Observed result |
| --- | --- |
| Local Release | Core 40, TestHost 18, Android 57, Windows 144, and 24 cross-platform sample tests passed. |
| Physical NX769J | REDMAGIC 9 Pro, Android 16 ARM64, 4096-byte pages, Qualcomm Adreno 750 using OpenGL ES 3.2 driver V@0762.44. Hardware/Auto selected OpenGL ES. A strict desktop OpenGL request returned UnsupportedConfiguration and no active renderer. |
| Physical NativeViewHost | 48 assertions in GLES and 48 in authorized software fallback. Evidence includes native clipping, z-order, popup/modal hosting, pointer and keyboard routing, IME, focus, orientation, Activity recreation, and background/resume. |
| Composed pixels | 2,170,620 identical RGB pixels across the app crop in software and GLES. The shared adapter covered the direct window marker in both modes, so the comparison qualifies the composed scene. |
| API 36 x64 emulator | 16384-byte runtime pages. SwiftShader was rejected as HardwareUnavailable. The app completed the raster workload through explicit fallback. Emulator results are separate from physical GPU results. |
| Static APK checks | ARM64 and x64 ZIP alignment passed at 16 KiB. Twelve ELF libraries per APK passed PT_LOAD alignment and offset checks. |

The physical series used Release Mono JIT APKs from the existing Android
toolchain and preserved package hashes per evidence subset. The Android accessibility hierarchy exposed both the framework editor and the native editor in GLES and in software fallback. Real driver context
reset, other physical GPU families, physical 16 KiB, TalkBack exploration,
physical multitouch and display power transitions remain open. Unit tests cover
revoking leases and resizing or replacing an attached drawable. The physical
NativeViewHost test exercises repeated Activity attachment rather than a forced
driver reset. ADB detected one physical Android model.

## Software and GLES on NX769J

The same APK was used within each matched pair. The screen mode was 1116 × 2480
at approximately 60 Hz. Backend order alternated, and startup used fresh
processes with uncontrolled OS caches. Timings start at managed Activity entry
and use the completion timestamp of the first observed native paint. The mixed
workload combines a 100,000-row CollectionView, a large control tree, multilingual
text, image tiles, clipping, gradients, and animated updates after warmup.
The resize fixture changes a live popup's geometry and verifies at least four
actual framebuffer sizes from one frame source. Idle records a separate quiet
interval. The original fixed-size resize trials remain diagnostic evidence.

Values are per-mode medians. The table shows software → GLES. Native frame
percentiles are taken per process before aggregating across trials.

| Workload | Pairs | First paint (ms) | Native paint p50 / p95 / p99 (ms) | Process CPU (ms) | End PSS (MiB) |
| --- | ---: | ---: | --- | ---: | ---: |
| Mixed control workload | 3 | 654.154 → 732.988 | 13.431 / 23.854 / 28.914 → 13.499 / 19.311 / 23.961 | 4,005 → 4,069 | 236.536 → 243.885 |
| Idle | 2 | 668.016 → 712.145 | No measured native paints | 181 → 175 | 198.251 → 213.337 |
| Native popup resize v2 | 2 | 675.220 → 706.136 | 5.416 / 8.352 / 10.188 → 4.886 / 8.373 / 11.691 | 1,525.5 → 1,466.5 | 195.549 → 235.490 |

GLES lowered the mixed callback p99 for native paint duration while the interval
p99 between callbacks increased. Startup and total PSS were higher for the
mixed workload. Live resize increased median callback count from 96 to 112 and end PSS by about 40 MiB. The raw registry includes allocations, GC, native PSS,
callback intervals, and CPU wall time in swap. Android reported thermal
status 0 at the boundaries of the first series while on USB power.
The captured SurfaceFlinger layer included desired and actual presentation timestamps
from one Activity-layer snapshot. These timestamps were not correlated with
the benchmark's render sequences. Physical scanout, per-trial SurfaceFlinger
presentation, GPU execution, VRAM, and energy remain unavailable.

## Evidence and next decision

The owner store path is `2.0.0/S02-f2/ec61e7e2c7c011f906acb288748ea6a56903cd49`.
`SHA256SUMS` covers 86 files, with manifest SHA-256
`5f9ef28a25c93442cd15a0c925ce73652bbfb64e700334161d50f1b31bc29405`. The evidence covers raw trials, validation, APK identity, page-size
checks, and images. [Benchmark program](PERFORMANCE-BENCHMARKS.md) ·
[Machine-readable registry](performance-benchmarks.json)

Review #567 and its required check for the current head. Keep [#46](https://github.com/ProGraMajster/ModernFormsNext/issues/46)
and [#338](https://github.com/ProGraMajster/ModernFormsNext/issues/338) open
for qualification. WGL investigation #566 precedes S02-g. S02-f3 and later
backend work require separate approval.

## S02-g1 EGL retention after popup close

The `android-production-egl-retention-v1` workload at `25a2078a1cf5a4309028cb5241e4141c975afc82` used the ordinary Android host and popup path on NX769J, Android 16, Adreno 750, `Xxhigh` density, .NET 10.0.12 and native Skia 158.0. Three interleaved pairs alternated Software and EGL/OpenGL ES in fresh processes. Android reported thermal status 0 before and after each trial. The installed qualification APK SHA-256 was `c79a8920638e4de0fd83888b0899b33c0e728f2b8a1c686290d16b5d35e3075d`.

Each trial opened three independent popups on the same main Form. Every popup painted four distinct native extents, closed, and left no attached popup in the window diagnostics. The EGL frame recorder witnessed four distinct backing generations for each popup. The main Form stayed open during observations at 5, 15 and 30 seconds.

| Median across three trials | Software | EGL/OpenGL ES |
| --- | ---: | ---: |
| Main Form PSS before opening any popup (KiB) | 198,958 | 217,114 |
| Peak observed PSS during popup paints (KiB) | 193,511 | 221,090 |
| PSS immediately after third close (KiB) | 189,031 | 204,086 |
| PSS after 30 seconds idle (KiB) | 189,091 | 204,174 |
| Native heap PSS after 30 seconds idle (KiB) | 79,649 | 71,649 |
| Process native allocator growth from baseline (bytes) | 4,506,768 | 4,621,744 |
| Paired-in-trial PSS change from final close to 30 seconds (KiB) | +72 | +88 |

The median in-trial PSS change uses the paired samples from each process. Both renderers retained some process-wide allocated bytes while total PSS fell below the initial sample. The Software control showed similar native allocator growth. The measured interval cannot establish driver or Ganesh ownership of the residual allocation.

The source audit shows the `TextureView` target retains its EGL context, private pbuffer and Ganesh cache while replacing the window surface. Replacing the render extent releases the previous Skia framebuffer wrapper with the context current. Popup teardown releases the context and its bindings before deferred native-view removal. Directly attribute any longer-running retention to these ownership boundaries with native allocator and EGL/driver traces before changing purge or context policy. [Performance benchmarks](PERFORMANCE-BENCHMARKS.md)

The owner store contains 35 verified files under `2.0.0/S02-g1-android-egl-571/25a2078a1cf5a4309028cb5241e4141c975afc82/20261209T185001`. Its `SHA256SUMS` digest is `9c6e91d475d7d534491140831de2dc478870d959cd22870a01768fed3ccf08e1`.
