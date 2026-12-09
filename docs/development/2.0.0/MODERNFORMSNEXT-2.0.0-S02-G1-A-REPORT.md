# ModernFormsNext 2.0.0 — S02-g1-a Windows GPU resize

This report preserves the historical #572 candidate and its measurements. The candidate failed a later correctness review. [Replacement and new qualification](MODERNFORMSNEXT-2.0.0-WINDOWS-RESIZE-CORRECTNESS.md)

[S02-f3](MODERNFORMSNEXT-2.0.0-S02-F3-REPORT.md) observed 96 Software paints versus 192 each for WGL and ANGLE during 96 resizes. [#566](https://github.com/ProGraMajster/ModernFormsNext/issues/566) tracks the Windows resize investigation. This slice resolves the duplicated paint in the measured workload. It identifies separable Ganesh and native release behavior and leaves residual process memory attribution open.

## Cause and change

A full parent `WM_PAINT` resizes the GL child window, creates a new backing generation, and swaps the completed hardware frame. The child resize queues its own paint. The child procedure validates that update and invalidates the parent, which paints and swaps the same generation again. Native traces recorded this sequence for both hardware backends. Each of the 96 resizes creates a distinct backing, with generation 97 after the startup allocation.

The shared Windows GL target now validates the child's pending update region after the first successful full swap at the new size. Failed or stale frame leases leave the region intact. Child exposures with unchanged geometry continue to invalidate the parent. The targeted native fixture asserts both resize-region consumption and delivery of a later independent exposure, including the absence of a new backing generation for the latter. The frame remains a full-surface paint.

## Matched comparison

Three fresh Release processes per backend and revision, in rotating blocks, ran the unchanged PerformanceLab workload `s02d-ui-thread-pacing-resize-v1` with disabled hardware fallback. The owner provided a quiet desktop window. Each trial started after two system CPU readings at or below 12%. The host was Windows build 26300, i9-14900K, RTX 5090 with driver 621.47, 96 window DPI, 144 Hz, Balanced power, .NET 10.0.15 and SkiaSharp 4.158.0. Percentiles summarize native callback wall time. CPU is process time during the workload. Timing and allocation figures below are medians of the three per-run estimates. Private Bytes includes the full observed range.

| Backend | Native paints | Paint p50/p95/p99 (ms) | Process CPU (ms) | End Private Bytes (MiB) | Managed allocation (MiB) |
| --- | --- | --- | --- | --- | --- |
| Software before | 96 | 3.06 / 3.55 / 5.39 | 1140.62 | 29.38 [28.82–30.38] | 2.22 |
| Software after | 96 | 3.05 / 3.79 / 5.27 | 828.12 | 29.33 [28.97–29.57] | 2.23 |
| WGL before | 192 | 4.14 / 6.64 / 6.94 | 1640.62 | 194.08 [193.14–194.30] | 2.27 |
| WGL after | 96 | 4.07 / 5.60 / 6.79 | 1484.38 | 191.07 [188.07–204.99] | 2.13 |
| ANGLE before | 192 | 3.91 / 7.15 / 7.86 | 937.50 | 300.05 [265.00–336.24] | 2.28 |
| ANGLE after | 96 | 4.15 / 5.26 / 6.26 | 1265.62 | 258.83 [249.68–288.49] | 2.12 |

All three runs in each hardware group agreed on the callback count. ANGLE median process CPU rose by 35%, and the two sampled CPU ranges were disjoint. The Software control, which uses the same GDI path in both revisions, varied substantially between trials. Capture a CPU call-stack profile and repeat controlled trials before attributing the ANGLE increase. Startup-to-first-complete-paint estimates were 242.54 → 242.48 ms for Software, 352.71 → 364.73 ms for WGL, and 433.43 → 434.04 ms for ANGLE. Midpoint estimates measure first native paint. GPU execution, display presentation, dedicated GPU memory, and disk-cold startup were unavailable. The raw trials retain ranges, layouts, submit and allocation observations.

## Private Bytes and resource lifetime

Both patched GPU traces retained 30 Ganesh cache resources totaling 53,005,088 bytes near final swap. WGL and ANGLE each recreated the backing 96 times. Managed allocations were about 2.1 MiB per workload. Native Private Bytes at workload end remained elevated through a 1.5-second idle. In the separate teardown experiment, after the surface was disposed and GPU work drained, `PurgeUnlockedResources(false)` reduced each Ganesh cache from 29 resources and 50,512,000 bytes to one and 49,152 bytes. Process Private Bytes was unchanged at that sampling point on both backends. After context disposal the observed release interval reduced process Private Bytes by approximately 1.00 MiB on WGL and 40.44 MiB on ANGLE. A teardown trace without the experimental purge showed a similar separation. The release phase covers the backend's native cleanup as a whole.

The cache was recoverable under the probe conditions. The observations localize part of the ANGLE process release to the native teardown interval. They establish neither a heap owner for the remaining committed process memory nor VRAM use or a leak. A subsequent paired startup and post-close study measures per-window context overhead and process-attributed WDDM memory. [Draft #638](https://github.com/ProGraMajster/ModernFormsNext/pull/638) Cache purging and GPU drain were temporary instrumentation and are outside the production change. Next work can correlate repeated resize and window close cycles with per-object lifetimes and native allocation stacks. [Shared GPU cache and uploads #570](https://github.com/ProGraMajster/ModernFormsNext/issues/570) · [Android EGL retention #571](https://github.com/ProGraMajster/ModernFormsNext/issues/571)

## Validation and evidence

- The Windows native selector completed with 145 passed, zero failed and zero skipped. It covered the native WGL runner, DPI, profiler, damage and native views. `scripts/Invoke-SelectiveTests.ps1 -Component Windows -Configuration Debug -Restore -Filter 'FullyQualifiedName~WindowsNativeWglTests|FullyQualifiedName~WindowsNativeDpiChangedTests|FullyQualifiedName~WindowsNativePerformanceTests|FullyQualifiedName~WindowsFramebufferDamageTests|FullyQualifiedName~WindowsNativeViewHostTests'`
- The Release hardware lifecycle runner passed on the physical RTX 5090 with WGL and ANGLE, including the resize assertions, pixel marker, 225% simulated native DPI transition, multiple windows, popup, and drawable-loss software fallback. The hardware native-view runner passed all 90 assertions on each backend. The test host and PerformanceLab were built with `-m:1 -p:UseSharedCompilation=false -p:EnableAngleQualification=true`.
- Hosted required validation uses `build`. This change affects the Windows GPU target internally. Android device tests, Visual Studio template qualification and a local full suite were outside this slice.

The baseline source was `b3c51202191ec6439ce59de8f892c0cf8976ac29`. The measured candidate corresponds to `3921ce9f764373d013e2de2ef56b797f0a4f8e15` (tree `d2ca679bbf1f24079aa07017da279372f6056739`). The assemblies were built before the candidate was committed, so their embedded source revision reports the baseline. Uninstrumented Windows backend assembly SHA-256 values were `4930cc59f3ebfd23afab6eb93e6215ee1ef51ea561a4f9fe124918991a8d8d9e` and `7699562ba6853c0edb2d92b904cdc2cb880cac1855f58dd02832e1e2c79850d4`.

The owner evidence store retains 121 verified files under `2.0.0/S02-g1-a/3921ce9f764373d013e2de2ef56b797f0a4f8e15`. The `SHA256SUMS` SHA-256 is `8393251c4ea9f06287ffcb26df77f8193e8956f73e38914d71b688bd7f830c7e`. The store includes all 18 matched trials, eight instrumented probes, their script and trace data, and the focused test evidence. [Benchmark program](PERFORMANCE-BENCHMARKS.md) · [Benchmark registry](performance-benchmarks.json)

## Two-window diagnostic follow-up

The `--window-overhead` workload extends the open #566 investigation using the released SkiaSharp dependency graph. Each process opens one framework window, opens an equivalent second window, closes the second window and closes the first. The reports preserve both completed native paint source IDs, the active backend and the five process sampling phases. The workload exercises per-window costs separately from the earlier resize callback fix. [Run instructions](../../../samples/ModernFormsNext.PerformanceLab/README.md#two-window-overhead-diagnostic)

One physical Windows smoke per backend passed on NVIDIA GeForce RTX 5090, 621.47. Software, WGL and ANGLE all produced distinct complete native frames and all five phase samples. These are control-flow and instrumentation checks. The cost comparison still requires interleaved trials, longer post-close sampling, profiling stacks and a qualified method for per-process GPU residency. The exact code is `fac72174b6cdbc9e30cc81972314ddf5abf8ebec`. The owner receipt `2.0.0/S02-g1-window-overhead/fac72174b6cdbc9e30cc81972314ddf5abf8ebec/smoke-20261208` contains 8 verified files with `SHA256SUMS` digest `b80fcdf4553891880c44de1190eafd826c0eed7bb2618f97684afabe9451c039`.
