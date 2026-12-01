# ModernFormsNext 2.0.0 S02-f3 Windows ANGLE/D3D11

## Integration and review

Android EGL and the public rendering configuration from [PR #567](https://github.com/ProGraMajster/ModernFormsNext/pull/567) were integrated into `develop/2.0.0` as `2f71b08774596144aaea9160574bd43283c7cd10`. The required build passed for the owner-approved head `1bd3b88f72fc6f314ccb375c5c9b9ff499faef02`. [Integration check](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/46293609334/job/141442540152)

[S02-f3 draft PR #568](https://github.com/ProGraMajster/ModernFormsNext/pull/568) proposes ANGLE/D3D11 as an opt-in Windows candidate. [Required checks](https://github.com/ProGraMajster/ModernFormsNext/pull/568/checks)

## Native dependency and deployment

The audit reused the [S02-e ANGLE prototype](MODERNFORMSNEXT-2.0.0-S02-E-REPORT.md), its EGL integration and candidate selection, the production WGL drawable, and the production Android EGL ownership pattern. The selected `Avalonia.Angle.Windows.Natives` package contains native assets and an empty managed dependency group. It provides ANGLE `2.1.1`, source revision `1c89805903c1482166356d3b950d474973180e61`. The upstream build targets D3D11 and disables Vulkan, desktop OpenGL, SwiftShader, and D3D9. ModernFormsNext uses EGL entry points and consumes the native package directly in the opting-in application. The backend package does not acquire ANGLE transitively or redistribute the DLL. [Exact NuGet version](https://www.nuget.org/packages/Avalonia.Angle.Windows.Natives/2.1.27548.20260419) · [Upstream build](https://github.com/AvaloniaUI/angle/blob/1c89805903c1482166356d3b950d474973180e61/.github/workflows/build.yml)

The NuGet repository signature passed `dotnet nuget verify`. The package SHA-256 is `76d67901097e9173d155efc4c2b7d2c8e3122f2c2e0415028eb0c88478a386f9`. The embedded ANGLE license uses BSD-style terms. Distributors must retain the copyright notice, conditions, and disclaimer, along with applicable third-party notices. The package audit retained the original license and recorded which notices the package contains. [ANGLE license](https://github.com/AvaloniaUI/angle/blob/1c89805903c1482166356d3b950d474973180e61/LICENSE)

| RID | PE machine | Native bytes | SHA-256 | Qualification |
| --- | --- | ---: | --- | --- |
| win-x64 | 0x8664 | 5,394,096 | `53191a77fe783cd757ca7767077c2a64a662e7043777a5b4ab74980d4a0b73e3` | Physical RTX 5090 |
| win-x86 | 0x014c | 4,794,032 | `1e4df6ab43cc25cdaa5405048cb1088b5ca26660adfdddaeaf88c8954464244a` | Package and import inspection |
| win-arm64 | 0xaa64 | 5,145,776 | `85e3b1103246320a4243d327d678e749a2831675ff24793ce0c0f6697150a6e7` | Package and import inspection |

All three import USER32, KERNEL32, DXGI, and the Windows synchronization API set. ANGLE's audited D3D11 path dynamically loads D3D11, DirectComposition, and D3DCompiler 47. The loader accepts the pinned process-RID file below the application base directory or beside the executable, verifies its hash while holding it open, and loads it with system-only dependency search. It retains verified system copies for the downstream name-only loads. A previously loaded module with the same ANGLE basename, an unexpected system image, or a missing or changed package asset causes `HardwareUnavailable`. The loader keeps its native modules resident for process lifetime. D3D11 hardware and the EGL ES 3 configuration must be available on the target. An update requires rechecking upstream provenance, license and notices, imports and supported RIDs, and refreshing the hashes and qualification together. [Windows loading API](https://learn.microsoft.com/en-us/windows/win32/api/libloaderapi/nf-libloaderapi-loadlibraryexw) · [Application deployment](../../architecture/rendering-backends.md#opt-into-windows-angled3d11)

## Public API and resource ownership

`HardwareRenderingBackend.AngleD3D11` is additive. Existing enum values and the 1.12.1 API bridge are preserved. `RenderingMode.Auto` selects software. Explicit Hardware mode with automatic backend selection still prefers WGL on Windows and EGL/GLES on Android. An explicit ANGLE request uses only ANGLE. Setting `RenderingFallbackPolicy.Software` permits a fresh full GDI paint after terminal failure. With fallback disabled the hardware failure remains observable.

The Windows GPU targets share the existing frame lease, Ganesh backing, child HWND ownership, and normal UI-thread control paint. ANGLE owns an EGL context and window surface for each window and an EGL display shared by live targets. A cleanup pbuffer allows Skia resources to be retired after drawable loss where the context is still usable. The implementation preserves native view layering and the parent HWND for fallback. Resize or DPI change detects stale dimensions before swap. Hidden or minimized windows suspend their child drawable. Lost contexts or eligible surfaces get one target recreation attempt. The Windows EGL provider resolves the bundled DLL's EGL entry points and owns its HWND and DXGI device discovery. Android retains its existing system EGL and TextureView ownership. Common policy, leases, and diagnostics are shared. Native EGL lifetime remains platform specific. [Rendering guide](../../architecture/rendering-backends.md)

Hardware qualification checks the D3D11 device reported by EGL against the DXGI software flag and the GL renderer identity. The physical run reported NVIDIA GeForce RTX 5090, PCI `10DE:2B85`, EGL OpenGL ES 3.0, feature level `0xC100`, and active `AngleD3D11` with disabled fallback. Windows WGL reported NVIDIA OpenGL 4.6. Both exercised actual Ganesh window rendering. [EGL device extension](https://chromium.googlesource.com/angle/angle/+/main/extensions/EGL_ANGLE_device_d3d.txt) · [DXGI adapter flags](https://learn.microsoft.com/en-us/windows/win32/api/dxgi/ne-dxgi-dxgi_adapter_flag)

## Validation and limits

| Scope | Result |
| --- | --- |
| Core rendering, damage, and profiler | 43 passed. Exercises lease semantics, context-loss retry, and injected swap failure with both fallback policies. |
| Windows backend | 145 passed. Includes the normal Windows native process, damage, DPI, profiling, and native view coverage. |
| Android shared GPU target and surface contracts | 46 passed with the isolated Android SDK. The Release `net10.0-android` backend built with zero warnings or errors. No new physical Android run. |
| TestHost rendering configuration and parity | 18 passed. |
| RTX 5090 WGL and ANGLE hardware | Both lifecycle fixtures passed with hardware required. Verified multiple windows, popup, resize, a synthetic native 225% DPI transition, hide/show, minimize/restore, and composed marker pixels before and after the fallback. Closing popups and secondary windows destroyed their drawables. Injected drawable destruction recreated the target once and the second loss rendered on the original GDI HWND. |
| RTX 5090 WGL and ANGLE native views | 90 assertions per backend, covering both decoration modes, clipping, and native airspace. |
| Missing optional native package | The default Debug host contained no ANGLE DLL. Its explicit ANGLE request reported `HardwareUnavailable` and painted in software under the enabled fallback policy. |
| Hosted repository validation | The required `build` context remains the PR gate. [PR checks](https://github.com/ProGraMajster/ModernFormsNext/pull/568/checks) |

Local test subsets ran with `scripts/Invoke-SelectiveTests.ps1`. The native host and PerformanceLab used `dotnet build -c Release -m:1 -p:UseSharedCompilation=false -p:EnableAngleQualification=true`. The initial desktop marker fixture mixed device and logical coordinates after a synthetic DPI change. The final fixture uses DPI-aware coordinates, checks the visible window, and samples the same exact color after DWM has had time to compose it. This qualifies pixels under the tested conditions. Real driver reset or native swap failure was not forced. Fault injection covered drawable loss and the shared terminal presentation failure policy. Physical multi-monitor DPI transitions, x86 and ARM64 execution, AMD, Intel/iGPU, and remote sessions require separate validation. The local solution-wide suite and Visual Studio template qualification were outside this change.

## Matched Windows performance comparison

The six versioned workloads from S02-f1 ran as two rotating triplets each, 36 fresh processes in all. The owner confirmed the game was closed. Each trial began after two readings at or below 12% system CPU, with accepted samples from 1.46% to 11.79%. Each mode used the same Release binary, .NET 10.0.15, SkiaSharp 4.158.0, and a 96 DPI, 144 Hz window. The host was an i9-14900K with 63.7 GiB physical RAM and Windows build 26300. The NVIDIA-reported output was 1920×1080 at 144 Hz with driver 621.47. The power scheme was Balanced. Startup estimates time from Main to the first completed native paint in a fresh process. Cache-cold disk startup was not measured.

Each cell lists **Software / WGL / ANGLE**. CPU is process time during the workload window. Native paint values are p50/p95/p99 in milliseconds, with the median of the two per-run estimates. The startup scenario has one paint per process. Idle has zero measured paints. [Registry and detailed timings](performance-benchmarks.json)

| Scenario | First paint (ms) | Process CPU (ms) | Native paint p50/p95/p99 (ms) | Paint callbacks |
| --- | --- | --- | --- | --- |
| Startup | 275.90 / 428.21 / 450.03 | 250.00 / 421.88 / 445.31 | 85.00/85.00/85.00 · 240.20/240.20/240.20 · 266.11/266.11/266.11 | 1 / 1 / 1 |
| CollectionView | 278.77 / 403.02 / 467.24 | 414.06 / 390.63 / 390.63 | 2.80/4.17/4.74 · 3.35/5.10/5.55 · 2.65/3.81/5.14 | 120 / 120 / 120 |
| Animation | 238.29 / 365.94 / 430.19 | 554.69 / 726.56 / 398.44 | 1.82/2.42/2.77 · 2.48/3.47/4.10 · 1.74/2.92/3.62 | 96.5 / 96 / 95 |
| Large control tree | 323.14 / 452.38 / 517.61 | 1140.63 / 1210.94 / 1210.94 | 4.39/10.61/15.03 · 5.26/10.74/18.41 · 5.27/9.95/18.20 | 96 / 96 / 96 |
| Resize | 236.95 / 384.42 / 426.52 | 937.50 / 1335.94 / 1046.88 | 2.99/3.57/4.89 · 4.30/6.76/7.02 · 3.76/7.16/7.57 | 96 / 192 / 192 |
| Idle | 244.47 / 378.53 / 432.75 | 54.69 / 7.81 / 31.25 | Unavailable | 0 / 0 / 0 |

| Scenario | End working set (MiB) | End private bytes (MiB) | Managed allocations (MiB) |
| --- | --- | --- | --- |
| Startup | 66.09 / 147.60 / 112.39 | 28.94 / 136.51 / 109.01 | 3.87 / 3.92 / 4.13 |
| CollectionView | 100.61 / 162.41 / 149.18 | 59.44 / 149.62 / 138.10 | 24.35 / 24.05 / 24.11 |
| Animation | 68.75 / 130.98 / 115.25 | 28.76 / 120.02 / 110.33 | 0.74 / 0.25 / 0.25 |
| Large control tree | 96.30 / 157.51 / 142.08 | 55.86 / 145.55 / 135.15 | 38.38 / 46.02 / 42.35 |
| Resize | 71.47 / 136.11 / 162.58 | 28.91 / 199.57 / 343.93 | 2.21 / 2.27 / 2.28 |
| Idle | 63.88 / 114.41 / 109.92 | 26.66 / 106.13 / 106.11 | 0.18 / <0.01 / <0.01 |

Native graphics initialization in the startup case took 126.29 ms for WGL and 162.38 ms for ANGLE. Both hardware modes increased first paint across the six scenarios in this sample. ANGLE's CollectionView median native paint was lower than software, while its p99 was higher. ANGLE used less CPU than WGL in animation and resize, with equal observed process CPU in CollectionView and the large tree. Resize raised private bytes most for ANGLE and had twice as many callbacks for both hardware backends. Its swap-call p99 was 6.81 ms for ANGLE and 0.13 ms for WGL. This CPU wall-time difference motivates profiling the resize and presentation boundary. It does not measure GPU execution or scanout. The registry preserves layout, framework render, flush, submit, swap, and allocation distributions. GPU execution/utilization, VRAM, compositor presentation, and displayed FPS remain unavailable.

## Evidence and next decision

The measured production source is `0ab5a779a6fd8412bd938165e58e3acdd5bb78b0`, Git tree `e26aebb4ee501b4b1dc8956a14004552713059ae`. The local binary embedded the starting HEAD because it was built before committing that tree. The staged code tree was captured during the trials and verified against the implementation commit. The benchmark assembly SHA-256 is `902f1f6a8674cb5db0eb597e72c6c47e39f5f16fa3374b6a2bb8a5f04205a395`.

The owner store path is `2.0.0/S02-f3/0ab5a779a6fd8412bd938165e58e3acdd5bb78b0`. It contains 116 files verified against `SHA256SUMS`, whose SHA-256 is `936e0d7943cceacfc964bda318705a8e150c3c6d22bbd9e7367324e11a16e931`. It retains raw trials, test logs, build evidence, and native package audit details. [Benchmark program](PERFORMANCE-BENCHMARKS.md) · [Evidence registry](performance-benchmarks.json)

The next approved investigation should resolve [#566](https://github.com/ProGraMajster/ModernFormsNext/issues/566) before S02-g. Compare resize invalidation count, surface generations, per-window context overhead, and cache lifetime on both Windows backends. Confirm or reject each candidate cost with traces before changing the pipeline. Vulkan remains a 2.0.0 target on Windows and Android, gated by shared feasibility and separate approvals. Direct3D 12 remains a separate candidate for study. [Proposed GPU dependencies](DEPENDENCY-GRAPH.md#proposed-gpu-substeps)

Proposed follow-up issue scopes for owner review:

- **Attribute shared GPU redraw, cache, and texture upload costs.** Replay identical WGL, ANGLE, and EGL workloads, log backing generations and native paint counts, and attribute full-surface paint, CPU-owned cache misses, texture uploads, and retained Ganesh resources. Deliver traces and a measured change proposal if a common cost is reproducible.
- **Measure Android EGL backing churn across surface replacement.** Test repeated resize and lifecycle transitions on physical hardware with PSS, native allocation sampling, surface generations, and correlated presentation evidence where available. Establish baseline versus post-change behavior before altering lifetime or synchronization.

[#46](https://github.com/ProGraMajster/ModernFormsNext/issues/46) and [#338](https://github.com/ProGraMajster/ModernFormsNext/issues/338) remain open.
