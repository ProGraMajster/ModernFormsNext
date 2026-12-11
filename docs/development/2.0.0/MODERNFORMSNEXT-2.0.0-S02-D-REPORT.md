# ModernFormsNext 2.0.0 — S02-d Frame Pacing and Presentation

<a name="modernformsnext-200--s02-d-frame-pacing-i-prezentacja"></a>

## Scope

S02-d ocenia [#338](https://github.com/ProGraMajster/ModernFormsNext/issues/338) on software renderer integrated by [#560](https://github.com/ProGraMajster/ModernFormsNext/pull/560). Base is `e366302dd27ba160f44d208c64e858cdd15fe516` on `develop/2.0.0`. Owner accepted migration to SkiaSharp 4.158.0 and documented Windows first draw cost for further development. [#561](https://github.com/ProGraMajster/ModernFormsNext/issues/561) tracks glyph cost re-evaluation before final publication. S02-c reports, archives, and [migration guide](../../migrations/1.12.1-to-2.0.0.md) retain their own provenance. Android remains Experimental.

## Path from state change to compositor

1. Control invalidates local cache and recalculates damage through parents considering composition and scale. `Application.RequestVisualInvalidation` collects rectangles in the scope of a nested batch, e.g., in one animation update. `WindowBase` combines damage, clips it to client area, and passes it to backend. A normal series of mutations outside the batch may repeatedly enter native invalidation before the platform begins paint.
2. On Windows `InvalidateRect` saves HWND region. `WM_PAINT` is supported when queue allows. `BeginPaint` sets DC and region. `WindowBase.DoPaint` retrieves current presentation via `IRenderingBackend → IWindowRenderSurface → IRenderFrame`. Layout, control properties, drawing, and clip run on the same UI thread. DIB lock determines actual dimensions, stride, and backing generation. Frame release ends `SKSurface` usage and performs GDI copy for damage before `EndPaint`. Later DWM composites the image.
3. On Android `AndroidActivityHost` binds window to current presentation generation. Native invalidation prompts View hierarchy draw. `AndroidSkiaHostView` records View drawing bounds. Software drawing goes through platform hierarchy/buffer to SurfaceFlinger. Activity recreation invalidates binding, and visibility and presentation activity limit frame requests. NX769J measurement includes below existing harness run.
4. `AnimationScheduler` maintains one pending dispatcher update and counts progress from monotonic time. Windows uses fallback `ThreadPoolAnimationTickSource` with interval 16 ms. On Android `AndroidChoreographerAnimationFrameSource` uses native callback when active windows need animation. This is a signal for UI work. Input/layout backpressure and rendering cost still affect callback intervals. With inactive demand, both sources stop requesting further updates.

Windows already merges regions before WM_PAINT. An additional bitmap queue would duplicate demand and increase memory usage. The best chance to reduce duplicates is limiting repeated inputs to native invalidation, even before paint. Layout cost, input handling, dispatcher, GDI copying, and tiered JIT may still affect latency. Access to live controls and `NativeViewHost` remains on the UI thread. On Windows, native HWND has its own window ordering and clipping, while Android maintains native View in the same device hierarchy. Moving the bitmap does not automatically synchronize this frame.

[Software backend architecture](../../architecture/rendering-backends.md) · [Queue boundaries and WM_PAINT](https://learn.microsoft.com/en-us/windows/win32/gdi/synchronous-and-asynchronous-drawing).

## Timers and measurement sources

| Event | Available evidence | Measurement boundary |
| --- | --- | --- |
| Input | PerformanceLab means sending a synthetic WM_MOUSEMOVE to its own HWND. | Physical input requires an additional source. |
| Input handling | Uses monotonic tick and existing Input scope. | Time from sending the synthetic message includes the UI queue. |
| Layout and rendering | Existing PerformanceProfiler ranges. Laboratory paint execution marker ties to the surrounding native frame. | Wall-clock ranges may overlap. |
| Native paint completion and submission | Previous native callback and CPU submission time, independent. | Copy to GDI and EndPaint are pre-presentation stages. |
| Windows presentation | DwmGetCompositionTimingInfo returned a global rhythm of approx. 144 Hz. For non-empty HWND it returned E_INVALIDARG. | No binding between GDI frame and presentation of the given window. PresentMon x64 2.6.0 received access denied before ETW trace started. ETW measurement additionally requires binding the window token to the correct display event. |
| Android presentation | FrameTimeline SurfaceFlinger and DisplayPresentTime from framestats, joined by application identifier. | Measurement concerns the application buffer, not photon hit on the sensor. |
| Physical scanout and number of displayed Windows frames | Unavailable. | Mode refresh observations and callbacks do not provide this metric. |

`DwmFlush` blocks the calling thread and is not an identifier for a specific GDI buffer, so it is not the clock of this path. On Android, `Choreographer` time means signal and schedule, also in the variant with expected presentation and deadline. The current presentation timestamp comes from a separate measurement source. [Microsoft DWM timing](https://learn.microsoft.com/en-us/windows/win32/api/dwmapi/nf-dwmapi-dwmgetcompositiontiminginfo) · [Microsoft DwmFlush](https://learn.microsoft.com/en-us/windows/win32/api/dwmapi/nf-dwmapi-dwmflush) · [Android Choreographer](https://developer.android.com/reference/android/view/Choreographer.FrameData) · [Perfetto FrameTimeline](https://perfetto.dev/docs/data-sources/frametimeline).

## Limited prototype

Benchmark compares on the same build immediate damage submission with an optional frequency limiter, enabled only in one PerformanceLab window. The first request after an idle period has an immediate budget. Within the budget, it waits for one merged rectangle and at most one wake-up in existing DispatcherTimer. If the dispatcher is busy, the callback takes the current UI state. System paint for exposure and geometry changes still goes through the normal path. During resize/DPI, loss of old coordinates causes a transition to the current full request, while hiding, minimizing, and closing cancel the wait. Native surfaces, painter call sites, and the animation thread maintain existing contracts.

Budget is calculated from the monitor refresh rate on which the window resides. Changing position and refresh mode fetches new data, and lack of a reliable value reverts to the immediate path. Deterministic tests include 60, 90, 120, 144, and 240 Hz. Pacing is a frequency limit for sending requests, without a VSync phase promise. The actual Windows timer may wake up later than the calculated budget. Animation may update state with its own clock, and presentation will read the latest state. The number of merged requests and the number of rejected old regions are not counts of missed presentations.

## Possible architectures

| Variant | Ownership and cost | Condition for the next step |
| --- | --- | --- |
| A. UI renders as today, with optional pacing | Keeps live controls, canvas, surface and NativeViewHost on the UI thread. Lowest synchronization cost. | Enable by default only with repeatable gain, without degradation of responsiveness and animation continuity. |
| B. UI creates state, completed buffers are passed separately | The buffer would need its own owner, presentation token, and window/backing generation count, with defined release after use. Potentially removes some copies from the UI, adds a queue and risk of incompatibility with native overlays. | Separate measurement of time and copy cost, full contract for the single latest slot and cancellation. |
| C. Dedicated render thread | Requires immutable state image, independent resources and context owner. Never borrows live controls, SKCanvas or SKSurface from the UI. | Evidence of advantage after B, explicit resize/DPI rules, context loss, closure and synchronization of NativeViewHost. |

Current variant is software. For future GPU, a common contract should pass frame ID and surface generation, next work opportunity, submission time and optional confirmed present. Backend determines signal source and resource ownership, including release order on context loss. CPU retains independent path and fallback. Dependencies #438/#439 concern evaluation of frame source and metric quality, without taking over their full scope. GPU remains within its own scope #46.


## Windows results 144 Hz

Interleaved comparison includes 42 fresh processes, three pairs for each of seven workload variants. SkiaSharp 4.158.0, native Skia 158.0, .NET 10.0.15 x64, i9-14900K, RTX 5090 with driver 621.40, 1920×1080 at 96 DPI and 144 Hz. Balanced power profile was consistent before and after measurements. Host CPU load was 5,7–19,5% with median 9,6%. GPU in snapshots before and after had 13% and 17% usage, temperature was 44,48°C and 42,99°C. Prototype built with `2c79f2a0bc25a16dd4b9daec4ce57d7db9040a48`. Values in tables are sample medians, and p50/p95/p99 distributions and raw observations are provided by the archive.

| Workload | Updates, ref. / limit | Native invalidations, ref. / limit | Native paint ref. / limit | CPU ref. / limit [ms] |
| --- | ---: | ---: | ---: | ---: |
| Idle | 0 / 0 | 0 / 0 | 0 / 1 | 0 / 31,25 |
| CollectionView, initial scroll | 120 / 120 | 7 675 / 177 | 120 / 175 | 1 109,38 / 1 140,63 |
| Animation | 96 / 96 | 96 / 96 | 96 / 96 | 453,13 / 250,00 |
| 320 controls with bursts of invalidation | 96 / 96 | 4 608 / 104 | 96 / 104 | 593,75 / 671,88 |
| Resize events | 96 / 96 | 1 632 / 205 | 96 / 109 | 1 015,63 / 906,25 |
| Synthetic input | 96 / 96 | 96 / 96 | 96 / 96 | 281,25 / 406,25 |
| Warmed CollectionView | 120 / 120 | 7 675 / 185 | 120 / 185 | 281,25 / 343,75 |

During idle, request count and limiter wakeups remained zero. External native paint and CPU time quantization limit interpretation of small differences. Animation and synthetic input sent the same number of requests in both modes, with zero additional wakeups. CPU differences in these tests do not indicate limiter activity. In the resize scenario, the limiter reverted median 96 areas of the previous generation, and paint used the new backing. CPU resize variance is wide.

Strongest result concerns scrolling. Warmed variant with limit sent fewer requests to Win32, but executed median 185 native paint on 120 updates. Immediate path executed 120. First signal may wake native paint, while further rectangles from the same series wait for budget release. Work sharing explains why fewer InvalidateRect calls can yield more callbacks. With a large tree, result direction is the same. Time budget worsens the number of actually executed callbacks per update.

| Warmed scrolling | Ref. | Limit |
| --- | ---: | ---: |
| Native paint p99 [ms] | 5,88 | 4,77 |
| Callback interval p95 [ms] | 32,57 | 25,38 |
| Managed UI allocations p95 [B] | 191 712 | 191 712 |
| Private memory at end [MiB] | 58,85 | 60,63 |
| JIT time in measurement segment [ms] | 3,71 | 3,25 |

Shorter callbacks during additional invocations do not allow inferring faster presentation. The warmed-up CPU had intervals 203–672 ms and 266–859 ms, so the median difference does not qualify the overall CPU cost. All six warmed-up trials achieved at least 5 s of work before measurement and observed a compilation increase ≤5 ms in a window of at least 500 ms. In the first, short scroll trials, the compilation counter was approximately 698–701 ms. CLR counters remained in default configuration. For synthetic input, p95 from message send to end of native paint was 2,54 → 2,43 ms. The median number of correlated records is after 96. These are delays for system messages and drawing.

<a name="fizyczny-android"></a>

## Physical Android device

NX769J, Android 16/API 36, ARM64 with pages 4 KiB, 1116×2480 at 60 Hz. The SHA of the installed APK matched the already qualified fixture software 4.x. The application performed 120 updates and reported 122 callbacks. Of 120 gfxinfo records, 116 contained valid `DisplayPresentTime`. For 115 records, it was possible to find the app token, display frame token, and actual slice SurfaceFlinger. Intervals between correlated presentation timestamps from gfxinfo were p50/p95/p99 **33,15 / 49,73 / 66,30 ms**. With the Late Present class, 121 application layer slices were noted in registration including startup. This is a single base of this workload. The Windows limiter was inactive. Recording accounts for missing tokens and preserves the SHA of the full device trace separately from the published extract. Observation does not include physical scanout. [Dokumentacja framestats](https://developer.android.com/tools/dumpsys#ui).

## Tests and decision

Release PerformanceLab built without errors or warnings. Scripts `Invoke-SelectiveTests.ps1` passed 73 tests for Testing/TestHost, 64 Core, and 141 Windows, totaling 278. TestHost covered the current generation after resize/DPI and closure with pending wake-up. Deterministic tests covered budget change, lack of mode read, boundaries, and wake-up delay, cancellation and re-request during submission. A real HWND was launched for measurements 144 Hz and an existing qualified APK for measurement SurfaceFlinger.

**Recommendation S02-d — leave rendering on the UI thread and current default scheduling.** Keep the limited prototype as a research tool. Our trial showed work splitting, so the refresh limit above `InvalidateRect` does not meet the default pacing criterion. A more confident next trial will combine all changes within the existing batch before the first native signal. Evidence for VSync Windows requires reliable buffer-to-presentation binding. Android retains Choreographer as the work source, and FrameTimeline as a separate measurement source. Current data does not justify variant B or an additional Render Thread. Physical input latency, real scanout, VRR, and monitor change on hardware have not yet been verified. Mode read and budget recalculation were verified deterministically. Remaining work belongs to #338 and #114, and re-qualification of text rendering to #561.

[Raw data archive S02-d](https://github.com/ProGraMajster/ModernFormsNext/blob/e2f3040d7c626e6afb6988624fd255c6a80b467e/docs/development/2.0.0/evidence/performance-s02-d-frame-pacing.zip) · [Measurement register](performance-benchmarks.json#s02dFramePacing) · [PR #562](https://github.com/ProGraMajster/ModernFormsNext/pull/562).
