# ModernFormsNext 2.0.0 — S02-f1 Windows WGL integration

## Integration checkpoint

| Change | Integration state | Required check |
| --- | --- | --- |
| Repository language and artifact policy [#564](https://github.com/ProGraMajster/ModernFormsNext/pull/564) | Merged as `dccddd7ccfbac2572a0c9565a11986590b45550b` | [Build for `b1e8410`](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/46275658882/job/141386220429) |
| S02-e GPU prototypes [#563](https://github.com/ProGraMajster/ModernFormsNext/pull/563) | Merged as `1a618ed16d372ef7d6775e4304558a4b333a0e4f` | [Build for `f4b14e9`](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/46280480943/job/141401358108) |
| S02-f1 [#565](https://github.com/ProGraMajster/ModernFormsNext/pull/565) | Draft against `develop/2.0.0`. Implementation `140df4d1861b570e5ae7903cf98f6abf890301d8` | [Required checks](https://github.com/ProGraMajster/ModernFormsNext/pull/565/checks) |

The policy and prototype integrations preserve the benchmark registry and its historical checksums. The seven original archives have verified owner copies. The protected development branch accepted a merge commit for #563. Its current tree excludes the removed ZIP archives, and original evidence remains accessible through the immutable historical revisions.

S01 is complete. S02-a through S02-e are integrated. SkiaSharp 4.158.0 was accepted for development with [#561](https://github.com/ProGraMajster/ModernFormsNext/issues/561) tracking Windows first-use glyph cost. S02-d kept UI-thread rendering and the default scheduler. The owner approved WGL/Ganesh as the first Windows candidate, with ANGLE/D3D11 as the second candidate and D3D12 and Vulkan for investigation. EGL/GLES/Ganesh is the first Android Experimental candidate, with Vulkan later. [Master Plan](MASTER-PLAN.md) · [S02-e report](MODERNFORMSNEXT-2.0.0-S02-E-REPORT.md)

## Rendering policy and diagnostics

```csharp
Application.ConfigureRendering(new RenderingOptions
{
    Backend = RenderingBackend.OpenGL,
    FallbackPolicy = RenderingFallbackPolicy.Software
});
```

Configure rendering before creating windows. `Auto` and `Software` use raster today. `Gpu` selects the current Windows GPU candidate, and `OpenGL` explicitly selects WGL. A GPU request with the default `Disabled` fallback policy reports failure through diagnostics and produces no software frame. Applications that permit fallback may set `Software` explicitly.

`WindowBase.GetRenderingBackendAvailability` inspects the platform and current window configuration without creating a context. A compatible unprobed window returns `NotProbed`. The per-window `RenderingDiagnostics` snapshot exposes the requested and reported active backend, capabilities, the last failure and its typed reason, and device, vendor, and driver strings after a successful hardware frame. `Application.ActiveRenderingBackend` reports a single active renderer for explicit GPU requests when the painted windows agree. Read per-window diagnostics when choices differ. The API returns values and strings on the UI thread.

`PerformanceProfiler` records the actual renderer, redraw mode, backing generation, and typed software fallback reason. The native paint boundary measures CPU wall time. For WGL, `PresentationCpuTime` measures the CPU wall time inside `SwapBuffers`. GPU execution, compositor timestamps, physical scanout, and VSync control remain unavailable here.

## Windows implementation

`IRenderingBackend`, `IWindowRenderSurface`, and `IRenderFrame` still own window painting. WindowKit supplies an internal optional GPU target feature. The application borrows an `SKCanvas` through a frame lease and uses the same control paint and layout path. WGL/Ganesh wraps the hardware double-buffered default framebuffer in RGBA8888 with stencil. Each paint redraws the full drawable. Incomplete frame leases skip the swap.

Win32 permits setting an HWND's pixel format once. Windows therefore owns a private `CS_OWNDC` child HWND for WGL. The native-view sibling remains above this child. The top-level HWND remains available for GDI. Normal opaque system and managed decorations are supported. Layered or transparent windows and extended native glass are rejected as unsupported. Each drawable owns its WGL context and Skia resources on the UI thread. Acquisition binds the correct current context, and disposal restores the previous thread binding, including when a second window paints. Resize and DPI change advance the backing generation. Hide, minimize, restore, and window destruction use the native window lifecycle. [SetPixelFormat](https://learn.microsoft.com/en-us/windows/win32/api/wingdi/nf-wingdi-setpixelformat) · [Win32 pixel format flags](https://learn.microsoft.com/en-us/windows/win32/api/wingdi/ns-wingdi-pixelformatdescriptor) · [WGL rendering contexts](https://learn.microsoft.com/en-us/windows/win32/opengl/rendering-contexts)

The first detected context or drawable loss retires the old target and schedules one recreation for the window. Terminal failure retires the child. With authorized software fallback, the existing raster backend repaints the entire client through a fresh paint DC, so the old child clip cannot exclude fallback pixels. Windows and popups keep independent resources, and retirement waits for an active render-frame lease to close.

## Qualification

| Evidence | Scope and result |
| --- | --- |
| Selective Release Core | 37 passed. Covers rendering policy, damage, profiler, frame ownership, initialization failure, opt-in fallback, loss and recovery, and mixed window state. |
| Selective Release Testing | 32 passed. Covers TestHost policy snapshots and existing rendering and native-view parity. |
| Selective Release Windows | 144 passed. Includes WGL lifecycle and the selected native DPI, profiler, framebuffer damage, and NativeViewHost suites. |
| Physical Windows desktop | RTX 5090. Actual WGL with 225% synthetic `WM_DPICHANGED`, resize, hide/show, minimize/restore, independent windows and popup, destroyed-drawable recovery, fallback on the second loss, and matching sampled composed pixels before and after fallback. |
| Physical NativeViewHost on WGL | 90 assertions. Hardware renderer required on both system-decorated and custom-chrome windows. Checks native airspace, placement, focus, input, and disposal. |
| PerformanceLab Release | Built without warnings or errors. Ran 28 production backend trials. |

Local validation used `scripts/Invoke-SelectiveTests.ps1 -Component Core|Testing|Windows -Filter <component filter> -Build -Configuration Release -OutputDirectory <ignored path>` sequentially. The owner evidence store retains the filters, TRX results, and separate native host logs. The hardware-specific native host commands are `--wgl-rendering --require-hardware` and `--wgl-native-view`. The hosted Windows smoke accepts verified hardware or a software fallback with matching reason when the driver cannot supply WGL. Full local suite, Visual Studio template qualification, Android hardware, driver TDR, long-running GPU resource pressure, remote sessions, Intel/AMD, multi-monitor transition, and physical high-DPI hardware were outside this checkpoint.

The published baseline command pins the original S02-c1 consumer source because the development lab now uses newer APIs. A separate compatibility smoke built that consumer against the exact 1.12.1 packages verified by nuspec commit and completed all eight trials. The historical 1.12.1 comparison results retain their original values and evidence links.

## Paired software and WGL measurements

All trials used the same Release PerformanceLab executable and .NET 10.0.15 x64, Windows build 26300, Intel i9-14900K, NVIDIA RTX 5090, OpenGL 4.6 with driver 621.40, SkiaSharp managed 4.158.0/native 158.0, 96 window DPI, and 144 Hz reported refresh. After the series Windows reported 1920 × 1080 on the NVIDIA output and a separate 5120 × 2880 virtual display, both at 144 Hz. The Windows Balanced scheme stayed active. The user confirmed the desktop was free of the game and other intensive applications. Each fresh process began after two CPU samples at or below 12%. Backend order alternated within workloads. The first-paint results start at managed `Main`. OS caches were uncontrolled. Scroll used reference pacing and a 1000 ms warm-up. The raw registry preserves the individual trials and measured windows.

Each row reports software / WGL. Percentiles are computed per process, then summarized by the median across that mode's trials. CPU is total process CPU time inside the scenario measurement window. Working set is the end snapshot. Native paint includes the callback and its synchronous backend work.

| Workload | Pairs | First paint estimate, ms | Native paint p50 / p95 / p99, ms (software → WGL) | CPU, ms | Working set, MiB |
| --- | ---: | ---: | --- | ---: | ---: |
| Startup | 3 | 279.432 / 404.209 | — | 281.250 / 390.625 | 65.941 / 118.094 |
| CollectionView scroll | 3 | 291.780 / 410.062 | 2.982 / 3.352 / 3.612 → 3.538 / 4.054 / 5.340 | 390.625 / 656.250 | 100.035 / 162.352 |
| Animation | 2 | 255.050 / 367.100 | 2.040 / 2.333 / 2.548 → 2.702 / 3.406 / 3.934 | 421.875 / 609.375 | 68.367 / 130.631 |
| Large control tree | 2 | 333.788 / 459.936 | 4.191 / 8.446 / 15.736 → 5.618 / 11.603 / 19.761 | 1070.312 / 1289.062 | 96.131 / 158.250 |
| Resize | 2 | 249.084 / 381.396 | 3.426 / 3.966 / 5.382 → 4.568 / 6.661 / 7.447 | 1218.750 / 1648.438 | 71.932 / 136.447 |
| Idle | 2 | 240.122 / 356.933 | — | 23.438 / 70.312 | 63.734 / 114.955 |

Startup recorded one paint per process, so its percentiles would repeat that sample. Idle recorded no measured paint in either mode. WGL increased first complete paint in the startup comparison by 44.7%. WGL also increased native paint p99 in all four active workloads and increased end working set in all six. Resize was the exception for the framework draw phase. Its draw p50 fell from 2.899 ms to 1.707 ms while native paints doubled from 96 to 192. The resize results include that callback-count difference. The registry preserves layout, render, callback, submission, managed allocations, private memory, and native paint separately.

These observations describe one Windows configuration and the paired workloads. The production benchmark does not measure GPU execution, VRAM, GPU utilization, displayed FPS, input-to-display latency, or true cold startup. Native resource evidence covers HWND lifetime in the lifecycle test. Long-duration resource counters and driver-reset behavior remain open. [Benchmark program](PERFORMANCE-BENCHMARKS.md) · [Registry](performance-benchmarks.json)

## Evidence and next decision

Raw trials, harness commands, hardware logs, selective test records, and build provenance are in the owner evidence store at `2.0.0/S02-f1/140df4d1861b570e5ae7903cf98f6abf890301d8`. Its `SHA256SUMS` covers 71 files and has SHA-256 `374c716b60869dedba4271ab72f95a72c3008ffd35d728eecdff023bbc19e7ff`. The measured working-tree build embeds the integration base in its assembly version. Provenance records the corresponding source blobs and hashes of the assemblies used in the trials.

Review #565 after the required check for its current head. Keep [#46](https://github.com/ProGraMajster/ModernFormsNext/issues/46) open through hardware and fallback qualification. Require separate owner approval to integrate #565, advance to S02-f2 Android EGL/GLES, or start S02-f3 Windows ANGLE/D3D11 evaluation. [#338](https://github.com/ProGraMajster/ModernFormsNext/issues/338) continues to track compositor correlation, VSync, and render-thread evidence. [Risk register](RISK-REGISTER.md)
