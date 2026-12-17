# ModernFormsNext 2.0.0 master implementation plan

**Plan updated after the owner reviewed PR #556.** The baseline was
`origin/develop/2.0.0` at `86688a649776bc969b6c69d4c06d6aee8410d607`.
The snapshot was taken on November 27, 2026. Stable `origin/master`
points to `7c8e25c4955b3a1cfedae5c7355e076735f7bd9d`, tagged `v1.12.1`.
Stage 1 was integrated in the order #554 → #553. The PRs delivered
selective VSTest and Windows consumer compatibility for .NET 10 and 11.
A real .NET 11 project was saved in both standard Designer modes.
Framework sources use SDK 10. Android remains Experimental.
[PR #554](https://github.com/ProGraMajster/ModernFormsNext/pull/554) ·
[PR #553](https://github.com/ProGraMajster/ModernFormsNext/pull/553) ·
[Compatibility matrix](../dotnet-compatibility.md)

## Implementation status

**S02-a integrated.** Minimum PerformanceLab #114 uses the #58 profiler. **S02-b integrated** via PR #558, with TestHost coverage for simulated touch, diagnostics, and virtualization in navigation. **S02-c1 integrated** as b9026d6 via PR #559. Release comparisons use the exact v1.12.1, while the S02-a archive preserves historical branch results 2.0. Software migration and 3.x/4.x comparison were integrated in PR #560 as `e366302`. The interleaved session with the game closed did not reproduce the p99 increase. Diagnostics narrowed the longer first paint in Windows to the first glyph usage. The earlier increase in scroll CPU time did not recur at that magnitude. On November 28, 2026, the owner accepted software-4x for integration with `develop/2.0.0` in GO WITH KNOWN PERFORMANCE REGRESSIONS mode. The exception includes the cost of the first text draw in Windows. Issue [#561](https://github.com/ProGraMajster/ModernFormsNext/issues/561) tracks re-evaluation before publication. Android remains Experimental. Software functional qualification covers the described environments. Physical Android pages 16 KiB and final release acceptance remain open. Owner accepted replacing `ToSKFilterQuality()` with `ToSKSamplingOptions()`.

**S02-d was integrated** as `e2f3040` through PR #562. In #338, the
UI-thread scheduling experiment reduced Win32 invalidation calls and
increased native paints during warmed-up scrolling. The existing default
schedule and UI-thread ownership remain in place. Windows still requires
compositor correlation. The Android baseline includes SurfaceFlinger
tokens. Evidence for a different default schedule or a render thread is
still missing.

**S02-e integrated** in [#563](https://github.com/ProGraMajster/ModernFormsNext/pull/563) as
`1a618ed16d372ef7d6775e4304558a4b333a0e4f` after the language and artifact policy
merged in [#564](https://github.com/ProGraMajster/ModernFormsNext/pull/564) as `dccddd7`.
The prototype evidence and its original checksums are preserved.

**S02-f1 integrated** as `9d9d98ed9ea8f1dde5b8c373d10d88c7c54fb06a` in
[#565](https://github.com/ProGraMajster/ModernFormsNext/pull/565). The owner
approved opt-in Windows WGL and retained software as the default, including
Auto. S02-f1 evidence remains available in the benchmark registry. Investigate
the observed first-paint, CPU, native memory, and resize paint costs in
[#566](https://github.com/ProGraMajster/ModernFormsNext/issues/566) before S02-g2.

**S02-f2 integrated** as `2f71b08774596144aaea9160574bd43283c7cd10` in
[#567](https://github.com/ProGraMajster/ModernFormsNext/pull/567). It adds the
rendering API split and Experimental Android EGL/OpenGL ES. **S02-f3 integrated**
as `777b528978285209e086f9812c53d20b9b8d8289` in [#568](https://github.com/ProGraMajster/ModernFormsNext/pull/568).
The hardware qualification requirement in #46 and presentation evidence in #338 remain open. [S02-f3 evidence](MODERNFORMSNEXT-2.0.0-S02-F3-REPORT.md)
[S02-f2 implementation and evidence](MODERNFORMSNEXT-2.0.0-S02-F2-REPORT.md) ·
[S02-f1 report](MODERNFORMSNEXT-2.0.0-S02-F1-REPORT.md) ·
[S02-e report](MODERNFORMSNEXT-2.0.0-S02-E-REPORT.md) ·
[Report S02-d](MODERNFORMSNEXT-2.0.0-S02-D-REPORT.md) · [Measurement program](PERFORMANCE-BENCHMARKS.md) · [Report S02-a](MODERNFORMSNEXT-2.0.0-S02-A-REPORT.md) · [Report S02-b](MODERNFORMSNEXT-2.0.0-S02-B-REPORT.md) · [Report S02-c](MODERNFORMSNEXT-2.0.0-S02-C-REPORT.md)

**S02-f4 integrated** as `b3c51202191ec6439ce59de8f892c0cf8976ac29` in
[#569](https://github.com/ProGraMajster/ModernFormsNext/pull/569). Windows and Android verified
hardware Ganesh output in private Vulkan images and platform surface capabilities.
The owner accepted the production NO-GO. Released 4.158.1 and 4.159.0 retain
the public Ganesh WSI blocker. An optional Graphite engine has independent
offscreen evidence. [S02-f4 report](MODERNFORMSNEXT-2.0.0-S02-F4-REPORT.md) ·
[Vulkan interop strategy](MODERNFORMSNEXT-2.0.0-VULKAN-INTEROP-STRATEGY.md) · [Graphite research](MODERNFORMSNEXT-2.0.0-GRAPHITE-RESEARCH.md)

**Graphite lifecycle and framework evidence integrated.** Android qualification
merged in [#576](https://github.com/ProGraMajster/ModernFormsNext/pull/576) as `eb77110`. The experimental
Windows framework adapter merged in [#577](https://github.com/ProGraMajster/ModernFormsNext/pull/577) as `de4a493`.
The combined Android diagnostic replay preserved all three generations. Graphite
remains experimental and production Vulkan feasibility is blocked. [Framework evidence](MODERNFORMSNEXT-2.0.0-GRAPHITE-FRAMEWORK.md)

**S02-g1-a integrated.** The corrected resize candidate merged via [#572](https://github.com/ProGraMajster/ModernFormsNext/pull/572)
as `fe6b0c2`. WGL and ANGLE preserved independent damage during paint
and recorded 96 callbacks per 96 changes in the matched candidate trials. Windows
CPU and memory attribution remain open under #566. [Resize evidence](MODERNFORMSNEXT-2.0.0-WINDOWS-RESIZE-CORRECTNESS.md)

**S02-f7 and the stable dependency patch are integrated.** [#579](https://github.com/ProGraMajster/ModernFormsNext/pull/579)
updated SkiaSharp to 4.158.1 and HarfBuzzSharp to 15.0.0.1. [#580](https://github.com/ProGraMajster/ModernFormsNext/pull/580)
recorded the released Direct3D 12 offscreen proof. A local Ganesh m159 pair then
passed the RTX 5090 DXGI fixture with resize, composed pixels, Debug Layer and
GPU-based validation. Released bindings still lack the handoff. [Presentation](MODERNFORMSNEXT-2.0.0-DIRECT3D12-PRESENTATION.md)

**S02-f10 integrated** in [#586](https://github.com/ProGraMajster/ModernFormsNext/pull/586) at `bed1e56`. The Windows Ganesh and Graphite evidence covers the shared experimental frame retirement with one and two slots. The production feasibility gate remains blocked. [Shared lifecycle](MODERNFORMSNEXT-2.0.0-VULKAN-SHARED-LIFECYCLE.md)

The direct core-only Android terminal path has a technical NO-GO. The physical maintenance1-backed Graphite host and Android restore profiles passed their bounded checks. Windows multiwindow retirement and early #566 diagnostics have separate draft reviews. [Android WSI probe](MODERNFORMSNEXT-2.0.0-VULKAN-CORE-WSI.md) · [Graphite host](https://github.com/ProGraMajster/ModernFormsNext/pull/629) · [Distribution qualification](https://github.com/ProGraMajster/ModernFormsNext/pull/630) · [Multiwindow retirement](https://github.com/ProGraMajster/ModernFormsNext/pull/633) · [Windows diagnostics](https://github.com/ProGraMajster/ModernFormsNext/pull/634)

## Architecture status and ordering reasons

- **Rendering.** We use a working `WindowBase → IWindowRenderSurface → IRenderFrame`. First comparable measurement, then CPU compatibility 4.x, followed by parallel GPU prototypes and VSync/backpressure evaluation. Current software and all existing renderers remain the reference point for selected hardware and damage/typography changes. [Software backend](../../architecture/rendering-backends.md)
- **Values and data.** Status, theme resource, CLR property, layout, and presentation animation already work together. #194 sets the order before new selectors. `ItemsControl` and `IItemContainerFactory` already manage container lifecycles. We build typed templates and reuse on this. `BindingContext` remains the binding mechanism. [Architecture](../../architecture.md) · [Virtualization](../../virtualization.md)
- **Scroll and controls.** Wheel fractions from WindowKit must be brought to the existing scroll position. One policy pointer owner, nested handoff, anchor, and cancel before platforms. TreeView preserves the logical tree, grid one row index. ProgressBar and TaskProgressView preserve common work semantics, and toolbar/ribbon/notification components will use existing popups, focus, and commands. [Scroll](../scroll-events.md) · [Common semantic model](../../accessibility/semantic-model.md)
- **Platforms and tools.** AppShell, WindowKit, NativeViewHost, AutomationSession, and TestHost are in the current baseline. Hot Reload, property inspector, telemetry, and AI tools should use them without duplicating runtime, transport, and tree. WebView evolves in a separate repo with its own qualification, and Media remains a skeleton. [Platforms](../../known-limitations.md) · [NativeViewHost](../../native-view-hosting.md) · [Designer](../../designer-architecture.md)

## Stages and PR split

Stage identifiers order integration and qualification. In independent streams, earlier work may start after meeting a specific issue dependency or gate. Stage S09 accounts for the scope approved by the owner.

| Stage | Topic | Issue | Status |
| --- | --- | ---: | --- |
| [S01](#s01) | .NET compatibility and selective validation | 2 | completed |
| [S02](#s02) | Baseline measurements, software migration, and GPU acceleration | 9 | in progress, experimental Windows retirement integrated, direct Android core-only WSI terminal path has a technical NO-GO, bounded physical Graphite host qualification passed |
| [S03](#s03) | Contracts for values, data, layout, and platforms | 20 | proposal |
| [S04](#s04) | Input, scrolling, integrations, and large data | 20 | proposal |
| [S05](#s05) | Progress model and progress controls | 29 | proposal |
| [S06](#s06) | Application composition, documents, and controls | 21 | proposal |
| [S07](#s07) | Tools, accessibility, and compatibility qualification | 13 | proposal |
| [S08](#s08) | Data visualization and diagrams | 5 | proposal |
| [S09](#s09) | Aggregate Android qualification and release decision | 2 | proposal |

[Statuses and numbers](STAGE-TRACKER.md) · [Gates and graph](DEPENDENCY-GRAPH.md)

### S01

**.NET compatibility and selective validation.** Retain the .NET 10 LTS base and confirm .NET 11 STS applications.

- Integrated process foundation and consumer compatibility.
- Expected status. #554 before #553, both integrated in develop/2.0.0.
- Acceptance criteria. Certified required CI, confirmed restore/build/launch of packages, and actual VSIX.
- Exit conditions and blocks. Closed #435 and #436. NativeAOT and C# parser 15 remain separate items.
- Parallel work. Historical dependencies are closed.
- Stage qualification uses the release base 1.12.1. [Test plan](TESTING-STRATEGY.md#stages-matrix)

| Extracted work | Issues |
| --- | --- |
| S01-a · Selective VSTest | [#436](ISSUES-AUDIT.md#issue-436) |
| S01-b · Konsumenci i Designer .NET 11 | [#435](ISSUES-AUDIT.md#issue-435) |

### S02

**Baseline measurements, software migration and GPU acceleration.** Measure SkiaSharp 3.x, qualify the software path after migration, then evaluate and deliver an accepted scope for GPU on Windows and Android.

- A consistent baseline separates library changes, synchronization effects, and GPU effects. Early prototypes enable path selection before broad integration.
- Expected state. Repeatable harness, supported software and fallback, shared presentation contract, selected GPU adapters and explicit fallback capabilities and reasons.
- Acceptance criteria. 3.x/4.x software comparisons, prototypes and backend decisions, separate implementations of selected paths and measurement and stability on Windows/Android hardware.
- Exit conditions and blocks. Baseline measurement precedes #419. After 4.x GPU prototypes and #338 measurement can be created in parallel. Integration after owner selection. Release requires qualification of the accepted GPU scope or a technical exception justified by the owner.
- Parallel work. Based on 4.x, backends and pacing can be studied independently on a shared scenario. Integrate UI thread, surface and fallback contracts sequentially.
- Stage qualification uses S01. [Test plan](TESTING-STRATEGY.md#stages-matrix)

| Extracted work | Issues |
| --- | --- |
| S02-a · Minimum PerformanceLab and measurement completion | [#114](ISSUES-AUDIT.md#issue-114), [#58](ISSUES-AUDIT.md#issue-58) |
| S02-b · Missing scenarios of existing TestHost | [#64](ISSUES-AUDIT.md#issue-64) |
| S02-c · Text corpus and separate migration of SkiaSharp software | [#337](ISSUES-AUDIT.md#issue-337), [#419](ISSUES-AUDIT.md#issue-419) |
| S02-d · Presentation measurement, frame pacing/VSync and verification of render thread need | [#338](ISSUES-AUDIT.md#issue-338) |
| S02-e · Early comparison and limited GPU prototypes after software 4.x | [#46](ISSUES-AUDIT.md#issue-46) |
| S02-f · Production GPU backends in separate Windows and Android PRs | [#46](ISSUES-AUDIT.md#issue-46) |
| S02-g · GPU qualification, compatibility and software fallback | — |
| S02-h · Separate PRs for coalescing and first reveal | [#438](ISSUES-AUDIT.md#issue-438), [#439](ISSUES-AUDIT.md#issue-439) |

### S03

**Value, data, layout and platform contracts.** Agree on a common order of values, binding, and service availability modes before expanding consumers.

- Local/style/resource/pseudo-state/animation, recycling, and platform results are shared by multiple families.
- Expected state. Precedence matrix, typed/async adapters, selector/template layer without a new engine, capability sheet and layout thresholds. Runtime .NET 10 remains mandatory. A limited CSS parser can feed the same resolver.
- Acceptance criteria. Each PR preserves the old mode and has deterministic semantics for ownership, fallback, invalidation and cancellation.
- Exit conditions and blocks. First modules can start in parallel with S02. Agreed API, JSON edges and contract tests open the right clients.
- Parallel work. Binding, values, layout and device facts have separate streams. Change the canonical resolver in one PR at a time.
- Stage qualification uses S01. [Test plan](TESTING-STRATEGY.md#stages-matrix)

| Extracted work | Issues |
| --- | --- |
| S03-a · Value matrix, then typed metadata | [#194](ISSUES-AUDIT.md#issue-194), [#174](ISSUES-AUDIT.md#issue-174) |
| S03-b · Baseline and binding seam, successively typed and MultiBinding | [#335](ISSUES-AUDIT.md#issue-335), [#175](ISSUES-AUDIT.md#issue-175), [#176](ISSUES-AUDIT.md#issue-176) |
| S03-c · Independent async source with cancellation | [#341](ISSUES-AUDIT.md#issue-341) |
| S03-d · DataTemplate factory, then generator of small repetitions | [#179](ISSUES-AUDIT.md#issue-179), [#191](ISSUES-AUDIT.md#issue-191) |
| S03-e · Classes, selectors, pseudo-states and later CSS parser as separate PRs | [#177](ISSUES-AUDIT.md#issue-177), [#178](ISSUES-AUDIT.md#issue-178), [#404](ISSUES-AUDIT.md#issue-404) |
| S03-f · Separate optional Behavior and declarative prototype | [#173](ISSUES-AUDIT.md#issue-173), [#172](ISSUES-AUDIT.md#issue-172) |
| S03-g · Localization catalog over DynamicResource | [#14](ISSUES-AUDIT.md#issue-14) |
| S03-h · Device facts, ADR accessibility, C# 15 spike | [#183](ISSUES-AUDIT.md#issue-183), [#309](ISSUES-AUDIT.md#issue-309), [#437](ISSUES-AUDIT.md#issue-437) |
| S03-i · Breakpoints and FlexLayout in separate PRs | [#340](ISSUES-AUDIT.md#issue-340), [#189](ISSUES-AUDIT.md#issue-189) |
| S03-j · Optional Application Builder and services handling | [#182](ISSUES-AUDIT.md#issue-182) |

### S04

**Input, scrolling, integrations and large data.** Expand existing routing, viewport, drag/drop, overlay, and specific large controls.

- Common offset, gesture identity, and cancellation must be established before new platform modes. Grid and TreeView use the same environment but can start with isolated model changes.
- Expected state. One owner of motion on a given axis, preserved legacy input, opt-in motion, reuse layout/semantics, runtime transfer and shared popup policy.
- Acceptance criteria. Android and Windows cases, focus/recycle, load, popup/IME/drag, 60–144 Hz only for measured combinations. Legacy signatures and event order secured.
- Exit conditions and blocks. #454 closes the scroll block, device and technical sampling definition are declaration conditions. Separate platform and grid families have their own gates.
- Parallel work. After establishing backend boundaries, the grid model and popup can be created in parallel. Change the viewport owner sequentially.
- Stage qualification uses S02, S03. [Test plan](TESTING-STRATEGY.md#stages-matrix)

| Extracted work | Issues |
| --- | --- |
| S04-a · Pointer and tap/pan in the existing router | [#181](ISSUES-AUDIT.md#issue-181) |
| S04-b · Physics and nested arbitration | [#408](ISSUES-AUDIT.md#issue-408), [#453](ISSUES-AUDIT.md#issue-453) |
| S04-c · Android fling and Windows precision in two PRs | [#450](ISSUES-AUDIT.md#issue-450), [#451](ISSUES-AUDIT.md#issue-451) |
| S04-d · Animated targets, then snap | [#452](ISSUES-AUDIT.md#issue-452), [#401](ISSUES-AUDIT.md#issue-401) |
| S04-e · Hardware matrix and umbrella closure | [#454](ISSUES-AUDIT.md#issue-454), [#449](ISSUES-AUDIT.md#issue-449) |
| S04-f · Separate native keyboard/insets and Windows accent | [#109](ISSUES-AUDIT.md#issue-109), [#402](ISSUES-AUDIT.md#issue-402), [#45](ISSUES-AUDIT.md#issue-45) |
| S04-g · Neutral transfer, later Windows DnD | [#57](ISSUES-AUDIT.md#issue-57), [#308](ISSUES-AUDIT.md#issue-308) |
| S04-h · Popup policy and reusable suggestions | [#378](ISSUES-AUDIT.md#issue-378), [#354](ISSUES-AUDIT.md#issue-354) |
| S04-i · Shared grid geometry, filters, and later persistent configuration | [#250](ISSUES-AUDIT.md#issue-250), [#251](ISSUES-AUDIT.md#issue-251), [#351](ISSUES-AUDIT.md#issue-351) |
| S04-j · Flattened TreeView viewport using existing metrics | [#353](ISSUES-AUDIT.md#issue-353) |

### S05

**Progress model and progress controls.** Provide a single semantics of work and results, used by lightweight ProgressBar and advanced views.

- Pre-rendering model and identity. Animated value and fill effect have different cycles.
- Expected state. Optional model independent of UI, backward-compatible ProgressBar, tracker, visualizations, shared effects, and Designer.
- Acceptance criteria. Model layer covers weight/unknown total and retries. Controls have DPI tests, screen reader test, creation, and roundtrip. Three value types (actual/buffer/forecast) remain disjoint.
- Exit conditions and blocks. After #211, the stable core can be integrated. #222 qualifies advanced views separately. Separate schedules only for independent PRs, shared runtime scheduler.
- Parallel work. Model and renderer have order. Tracker, history, and read-only visualizations can go alongside Designer on agreed snapshots.
- Stage qualification uses S01, S03. [Test plan](TESTING-STRATEGY.md#stages-matrix)

| Extracted work | Issues |
| --- | --- |
| S05-a · First domain model and optional tracker, separate PRs | [#212](ISSUES-AUDIT.md#issue-212), [#213](ISSUES-AUDIT.md#issue-213) |
| S05-b · Segment contract, renderer, and outcome in subsequent PRs | [#206](ISSUES-AUDIT.md#issue-206), [#207](ISSUES-AUDIT.md#issue-207), [#208](ISSUES-AUDIT.md#issue-208) |
| S05-c · Labels, Designer, and a basic demonstration | [#209](ISSUES-AUDIT.md#issue-209), [#210](ISSUES-AUDIT.md#issue-210), [#211](ISSUES-AUDIT.md#issue-211) |
| S05-d · Animation brief, opt-in value, and separate presets/fill/extensibility | [#223](ISSUES-AUDIT.md#issue-223), [#215](ISSUES-AUDIT.md#issue-215), [#224](ISSUES-AUDIT.md#issue-224), [#225](ISSUES-AUDIT.md#issue-225), [#226](ISSUES-AUDIT.md#issue-226) |
| S05-e · Indeterminate, buffer, and logical direction, one PR each | [#214](ISSUES-AUDIT.md#issue-214), [#216](ISSUES-AUDIT.md#issue-216), [#217](ISSUES-AUDIT.md#issue-217) |
| S05-f · ETA, history, timeline, and forecast successively | [#219](ISSUES-AUDIT.md#issue-219), [#228](ISSUES-AUDIT.md#issue-228), [#229](ISSUES-AUDIT.md#issue-229), [#231](ISSUES-AUDIT.md#issue-231) |
| S05-g · Source adapters, TaskProgressView, ProgressRing separately | [#233](ISSUES-AUDIT.md#issue-233), [#218](ISSUES-AUDIT.md#issue-218), [#220](ISSUES-AUDIT.md#issue-220) |
| S05-h · Interactions, checkpoints, and compactness | [#221](ISSUES-AUDIT.md#issue-221), [#230](ISSUES-AUDIT.md#issue-230), [#232](ISSUES-AUDIT.md#issue-232) |
| S05-i · Designer presets i zaawansowane demos | [#227](ISSUES-AUDIT.md#issue-227), [#222](ISSUES-AUDIT.md#issue-222) |
| S05-j · Static skeleton, later shared effect | [#234](ISSUES-AUDIT.md#issue-234) |

### S06

**App composition, documents, and controls.** Incrementally build controls and integrations using canonical routing, popup, layout, navigation, and diagnostics.

- Move common overflow, status, focus, and async rules to earlier stage primitives, without multiple parallel repository systems.
- Expected state. Shared overflow resolution, light dismiss, and ranges. Separated documents and optional native extensions.
- Acceptance criteria. ControlGallery sets, real UIA/Touch for cases in the matrix, and external WebView tests. Default paths do not change appearance.
- Exit conditions and blocks. Parallel families after satisfying their own dependencies. Lack of supported platform is a documented decision, not taking over its services to Core.
- Parallel work. Different families, documents, and WebView can go independently. Shared overflow and popup are created earlier respectively.
- Stage qualification uses S03, S04, S05. [Test plan](TESTING-STRATEGY.md#stages-matrix)

| Extracted work | Issues |
| --- | --- |
| S06-a · In-app notifications and separate workspace model | [#116](ISSUES-AUDIT.md#issue-116), [#21](ISSUES-AUDIT.md#issue-21) |
| S06-b · WebView in external repo | [#20](ISSUES-AUDIT.md#issue-20) |
| S06-c · Portable RichTextBox and Markdown separately | [#86](ISSUES-AUDIT.md#issue-86), [#87](ISSUES-AUDIT.md#issue-87) |
| S06-d · Image viewport and its primary view | [#235](ISSUES-AUDIT.md#issue-235) |
| S06-e · Shared overflow, Toolbar, Ribbon, StatusBar separately | [#257](ISSUES-AUDIT.md#issue-257), [#256](ISSUES-AUDIT.md#issue-256), [#254](ISSUES-AUDIT.md#issue-254) |
| S06-f · Adaptive NavigationPane and independent wizard | [#255](ISSUES-AUDIT.md#issue-255), [#267](ISSUES-AUDIT.md#issue-267) |
| S06-g · SplitButton, SegmentedControl and MultiSelect separately | [#277](ISSUES-AUDIT.md#issue-277), [#278](ISSUES-AUDIT.md#issue-278), [#279](ISSUES-AUDIT.md#issue-279) |
| S06-h · Avatar, Badge, Card and Accordion via small PRs | [#280](ISSUES-AUDIT.md#issue-280), [#283](ISSUES-AUDIT.md#issue-283), [#284](ISSUES-AUDIT.md#issue-284), [#282](ISSUES-AUDIT.md#issue-282) |
| S06-i · NumericUpDown layout, Knob and activity to separate PRs | [#288](ISSUES-AUDIT.md#issue-288), [#289](ISSUES-AUDIT.md#issue-289), [#292](ISSUES-AUDIT.md#issue-292) |

### S07

**Tools, accessibility and compatibility qualification.** Expand tooling without splitting runtime, Designer, and TestHost semantics. Approve the IDE, SDK, and security matrix.

- Read-only snapshots and shared runtime documents/cuts before mutation. Optional execution requires separate complete qualification.
- Expected state. Existing trees and protocols remain canonical. Source tooling, AOT and executable preview have separate matrices and results.
- Acceptance criteria. Data-only is available, go/no-go for code execution has evidence. Privacy and lifecycle are measured. .NET10/11 and IDE qualification defines supported cases.
- Exit conditions and blocks. #44 decision should be made early independent of Doc/UX. Execution, parser migration and AOT after environment and decision. Accessibility complements may start in parallel.
- Parallel work. Standard Designer, accessibility and compatibility have independent paths. Security evidence precedes enabling execution.
- Stage qualification uses S01, S03. [Test plan](TESTING-STRATEGY.md#stages-matrix)

| Extracted work | Issues |
| --- | --- |
| S07-a · Matrix decision and separate trim/AOT qualification | [#44](ISSUES-AUDIT.md#issue-44), [#336](ISSUES-AUDIT.md#issue-336) |
| S07-b · Closing accessibility coverage on existing peers | [#59](ISSUES-AUDIT.md#issue-59) |
| S07-c · Read-only DevTools, separate descriptors and audits | [#61](ISSUES-AUDIT.md#issue-61), [#364](ISSUES-AUDIT.md#issue-364), [#403](ISSUES-AUDIT.md#issue-403) |
| S07-d · Local agent bridge and separate deterministic replay | [#97](ISSUES-AUDIT.md#issue-97), [#410](ISSUES-AUDIT.md#issue-410) |
| S07-e · Semantic .mfdesign operations and separate Hot Reload | [#440](ISSUES-AUDIT.md#issue-440), [#43](ISSUES-AUDIT.md#issue-43) |
| S07-f · #486 qualification, then decision on #40 | [#486](ISSUES-AUDIT.md#issue-486), [#40](ISSUES-AUDIT.md#issue-40) |
| S07-g · Separate C# parser qualification for 15 in Standard Designer | [#555](ISSUES-AUDIT.md#issue-555) |

### S08

**Data visualization and diagrams.** Establish a common model and primitives, build basic charts, then expand diagrams and advanced visualizations.

- Visualizations reuse scales, geometry, and actions. They also work on the software path, and GPU can be qualified separately.
- Expected state. Thin DrawingView, shared data and series, optional chart package and separate diagram scope without second infrastructure.
- Acceptance criteria. Line, Area, Bar, Column, Pie and Donut, axes for Cartesian charts, legend, tooltip, selection, animation, theme, accessibility, export and large dataset measurement. Diagrams with primitives and connectors after foundation.
- Exit conditions and blocks. Data layer and chart foundations before diagrams. All #16 criteria preserved, potential split between versions at owner's decision.
- Parallel work. After data contract, separate renderers for chart families are created. CPU and hardware GPU qualification is independent.
- Stage qualification uses S02, S03. [Test plan](TESTING-STRATEGY.md#stages-matrix)

| Extracted work | Issues |
| --- | --- |
| S08-a · Thin DrawingView and shared primitives | [#188](ISSUES-AUDIT.md#issue-188) |
| S08-b · Shared data model and basic charts, subsequent PRs by family | [#16](ISSUES-AUDIT.md#issue-16) |
| S08-c · Diagrams, connectors and advanced visualizations after foundations | — |
| S08-d · CurveEditor, CalendarHeatmap and TimelineScrubber as separate PRs | [#281](ISSUES-AUDIT.md#issue-281), [#296](ISSUES-AUDIT.md#issue-296), [#297](ISSUES-AUDIT.md#issue-297) |

### S09

**Aggregate Android qualification and release decision.** Gather Android stabilization evidence and qualify the approved 2.0.0 scope on a single candidate.

- Stage status, Scope owner, and final exact-head CI must be consistent.
- Expected state. Reproducible matrix of packages, templates, IDE and devices, release notes and risk/deviation report.
- Acceptance criteria. Required CI, consumer and package matrix, Android set with physical input/IME/TalkBack and selected GPU, explicit decision on Experimental status.
- Exit conditions and blocks. Lack of complete evidence maintains Android Experimental. Status change requires owner decision after complete report. Unexecuted GPU requires separate approval for a technically justified exception.
- Parallel work. Hardware stations may work in parallel on one candidate identifier.
- Stage qualification uses S02, S03, S04, S05, S06, S07, S08. [Test plan](TESTING-STRATEGY.md#stages-matrix)

| Extracted work | Issues |
| --- | --- |
| S09-a · Physical Android matrix, CJK IME and high refresh rate | [#537](ISSUES-AUDIT.md#issue-537), [#538](ISSUES-AUDIT.md#issue-538) |
| S09-b · Consolidated Android release gate and status decision | — |
| S09-c · Package qualification, migration, and release decision | — |

## Critical sequence and owner decisions

Two main streams converge at #454. The first leads from base measurements 3.x through #419 and a separate presentation measurement contract. The second leads from #181 through #408 and #453 to platform motion and #452 and #401. #449 closes the evidence scope. Evaluation of #338 may result in leaving rendering on the UI thread. Software scroll qualification can proceed in parallel with GPU. In the release branch, #46 delivers the main feature 2.0.0. GPU and pacing prototypes merge before backend selection. The consolidated Android matrix combines GPU and scroll qualification from #537 and #538. These are separate release conditions. [Dependency graph](DEPENDENCY-GRAPH.md)

The following decisions and environments require approval:

- Scope of supported OS/VS/SDK and TFM, NativeAOT declarations, and the Windows position with complete SDK and C++.
- Budget after measurement on selected hardware, including precision touchpad, 60–144 Hz modes, and physical Android devices. Selection of initial GPU backends after prototypes. Total no-go requires evidence and approval.
- Precedence matrix, public binding/template seam, and definition of common scroll/grid/progress scenarios before consumer APIs.
- Scope of code-executing tools, qualification matrix, and responsibility for product admission.
- Disposition of #16, #44, #46, and activation of #40. Corrections to Project fields and scope shifts require separate decisions. [Decyzje](ARCHITECTURE-DECISIONS.md)

## Documents and reference point

- [Issue audit and GitHub](ISSUES-AUDIT.md)
- [Dependency graph](DEPENDENCY-GRAPH.md)
- [Proposed architectural decisions](ARCHITECTURE-DECISIONS.md)
- [Testing strategy](TESTING-STRATEGY.md)
- [Risks and stop conditions](RISK-REGISTER.md)
- [Stage statuses and next work](STAGE-TRACKER.md)
- [Canonical plan data](implementation-plan.json)

## Plan maintenance

After each completed PR and stage, fetch the develop state and issue, board, and check data. First update `implementation-plan.json`, then in the same PR its Markdown projections.

1. Enter the PR number, implementation and integration commit, branch, and mandatory check result in `verificationHistory`. For platform trials, add the environment, package version, and evidence scope.
2. Update issue, stage, and gate status. Keep GitHub status separate from `auditStatus` and `proposedDisposition`. Assign `nextAction` from the pool of satisfied dependencies and note blockers in the data.
3. Record order change, owner decision, and reason in `planHistory`. If the version scope changes, indicate the original issue and disposition.
4. Compare issue and stage sets between tracker, audit, and JSON, traverse hard DAG, check reverse dependencies, graphs, and links. Update projections from the same data before sending for review.
5. Start the next stage from the current `origin/develop/2.0.0`. The owner approves the start of S02, significant scope changes, and final integration and publication. [AGENTS.md](../../../AGENTS.md)

## GPU delivery in S02

| Wave | Scope |
| --- | --- |
| S02-a | Base measurements #114 on SkiaSharp 3.x, profiler #58 |
| S02-c | Migration of #419 and confirmation of software 4.x |
| S02-d | Prototype integrated. #338 remains open for VSync, Windows presentation, physical scanout, and input-to-display qualification. |
| S02-e | Integrated WGL, ANGLE/D3D11, and Android EGL/GLES prototype evidence in #563. |
| S02-f1 | Integrated shared GPU contract and opt-in Windows WGL/Ganesh via #565. |
| S02-f2 | Review Android Experimental EGL/GLES/Ganesh, raster fallback, and separate mode/technology configuration. |
| S02-f3 | Integrated opt-in ANGLE/D3D11 and preserved the Software/WGL/ANGLE baseline in #568. |
| S02-f4 | Integrated private-image evidence and platform surface capabilities. Review the upstream Ganesh proposal, then requalify `vulkan-feasibility` after a supported bridge exists. [Interop strategy](MODERNFORMSNEXT-2.0.0-VULKAN-INTEROP-STRATEGY.md) |
| Graphite experiment | #574 tracks the optional engine. The local pair rendered a native framework form on Windows. The separate Android fixture passed surface recreation. Stable interop, device-loss recovery and production parity remain open. [Framework experiment](MODERNFORMSNEXT-2.0.0-GRAPHITE-FRAMEWORK.md) |
| S02-f4b | Integrated in [#583](https://github.com/ProGraMajster/ModernFormsNext/pull/583). Unified experimental pair passed Ganesh WSI on Windows and Android with independent retirement and composed pixels. Production gate is blocked. [Qualification](MODERNFORMSNEXT-2.0.0-GANESH-VULKAN-PRESENTATION.md) |
| S02-f5 | Integrated in [#584](https://github.com/ProGraMajster/ModernFormsNext/pull/584). The Windows x64 experiment passed with the canonical Form, independent Vulkan retirement, resize, DPI and Software on/off faults. Supported integration requires the platform gate. [Form evidence](MODERNFORMSNEXT-2.0.0-GANESH-VULKAN-FRAMEWORK.md) |
| S02-f6 | The Experimental AndroidActivityHost passed exact-APK lifecycle and Form close, renderer-specific whole-host close and the fourteen fault/policy trials. Integrated in [#585](https://github.com/ProGraMajster/ModernFormsNext/pull/585) after the required build. Supported integration requires the platform gate. [Android host evidence](MODERNFORMSNEXT-2.0.0-GANESH-VULKAN-ANDROID-FRAMEWORK.md) |
| S02-f7 | #580 integrated the released offscreen proof. The app-local Ganesh pair passed experimental DXGI presentation. The stable binding remains blocked. [Feasibility](MODERNFORMSNEXT-2.0.0-DIRECT3D12-FEASIBILITY.md) · [Presentation](MODERNFORMSNEXT-2.0.0-DIRECT3D12-PRESENTATION.md) |
| S02-f8 | Experimental native Windows Form, fault injection and Software fallback qualified on RTX 5090. Supported distribution and broader hardware qualification remain open. [Form evidence](MODERNFORMSNEXT-2.0.0-DIRECT3D12-FRAMEWORK.md) |
| S02-f9 | Windows driver-properties and Form checks passed. NX769J passed physical Graphite host, fallback and image revision stress. Long-duration resource accounting and production qualification remain open. [#629](https://github.com/ProGraMajster/ModernFormsNext/pull/629) [Scope](MODERNFORMSNEXT-2.0.0-VULKAN-SHARED-LIFECYCLE.md#s02-f9-graphite-follow-up) |
| S02-f10 | Integrated in [#586](https://github.com/ProGraMajster/ModernFormsNext/pull/586) as the Windows x64 experimental shared retirement. All four native lifecycle cases and twelve diagnostic slot-comparison trials passed on RTX 5090. Two controlled Windows multiwindow timeout cases passed in [#633](https://github.com/ProGraMajster/ModernFormsNext/pull/633). The direct core-only Android terminal path has a technical NO-GO. [Report](MODERNFORMSNEXT-2.0.0-VULKAN-SHARED-LIFECYCLE.md) · [Android WSI](MODERNFORMSNEXT-2.0.0-VULKAN-CORE-WSI.md) |
| S02-g1 | Develop Rendering & Composition Engine 2.0 in measured slices. Keep #566 CPU/memory and #571 EGL separate. See [the implementation sequence](#rendering--composition-engine-20). |
| S02-g2 | Qualify the release matrix after #566, S02-g1, and the agreed Windows and Android Vulkan integrations. Require evidence for each approved backend and software fallback. |
| S02-g3 | Proposed D3D12 hardware, compatibility and equivalent workload comparison after S02-f8. |

### Vulkan feasibility and release scope

Vulkan is a ModernFormsNext 2.0.0 target on Windows and Android. Excluding either platform requires concrete technical evidence and separate owner approval. Native Direct3D 12 is a proposed 2.0.0 Windows target. Its feasibility can proceed independently from Vulkan. Graphite Vulkan is a separate experimental engine proposal for 2.0.0 alongside Ganesh and Software Raster.

S02-f4 must verify the exact SkiaSharp 4.158.0 Ganesh Vulkan build, including `GRContext.CreateVulkan`, `GRVkBackendContext`, and `GRVkImageInfo`. Evaluate maintained .NET Vulkan bindings, native loader and RID availability, deployment and licensing. Trace ownership from instance and physical-device selection through logical device, graphics and presentation queues, swapchain, and render-target images. Prove image layout transitions and queue ownership, acquire/submit/present semaphore and fence ordering, and safe synchronization across SkiaSharp and Vulkan without unsupported interop workarounds. Exercise available present modes, frame pacing, device loss, swapchain recreation, resize/DPI, in-flight resource lifetime, GPU memory accounting, and software fallback.

Reuse the shared rendering contract, control paint path, and platform-neutral Vulkan infrastructure wherever practical. Isolate WSI, native window surfaces, and lifecycle in their respective backends. A later integration would add the optional `HardwareRenderingBackend.Vulkan` value to the existing `RenderingMode`, `HardwareRenderingBackend`, and `RenderingFallbackPolicy` design. Changing the default renderer requires separate owner approval.

S02-g2 compares real ModernFormsNext applications with identical workloads. The Windows comparison covers Software, Ganesh WGL, ANGLE/D3D11 and the approved Vulkan paths. After S02-f8, S02-g3 adds qualified native Ganesh D3D12 to a comparable Windows matrix, including experimental Graphite Vulkan where the same workload can be measured. Android runs Software, OpenGL ES and qualified Vulkan. Record startup, CPU/GPU, RAM/VRAM, managed allocations, animations, scrolling, High DPI, frame pacing, and reliable presentation evidence where available. Record unavailable metrics and avoid an assumed performance ranking. Keep [#46](https://github.com/ProGraMajster/ModernFormsNext/issues/46) open through backend qualification and [#338](https://github.com/ProGraMajster/ModernFormsNext/issues/338) open for presentation and VSync evidence.

The formal `vulkan-feasibility` gate requires integrated S02-f3 and S02-f4 and
owner-approved GPU selection. The owner reviews each platform's eligibility before its production
integration. Passing requires hardware-backed Skia output, correct presented pixels,
safe acquire through present, swapchain generation and resource retirement, validation
evidence, deployable dependencies, and a feasible fallback. The current gate is blocked
on both platforms pending supported bindings and distribution, retirement and lifecycle coverage, broader hardware and separate owner decisions. Bounded experimental evidence comes from [#583](https://github.com/ProGraMajster/ModernFormsNext/pull/583), integrated [S02-f5 Form results](MODERNFORMSNEXT-2.0.0-GANESH-VULKAN-FRAMEWORK.md) and [S02-f6 Android host results](MODERNFORMSNEXT-2.0.0-GANESH-VULKAN-ANDROID-FRAMEWORK.md). The exact experimental Android candidate has a physical receipt. Production compatibility and distribution still require qualification.
[Gate data](implementation-plan.json) · [Decision options](MODERNFORMSNEXT-2.0.0-S02-F4-REPORT.md#gate-decision)

### Independent implementation paths

- **A. Ganesh Vulkan.** Coordinate a common present flush and checked submit with the existing proposal. The unified experimental pair proved these operations on the tested Windows and Android paths. S02-f5 exercised the actual Windows Form with the pinned pair. S02-f6 exercised the actual Android host and qualified whole-host teardown in Software, EGL and Ganesh Vulkan on the final APK. Keep the production gate blocked until supported interop and broader retirement and compatibility are qualified. [SkiaSharp #5977](https://github.com/mono/SkiaSharp/issues/5977) · [Interop audit](MODERNFORMSNEXT-2.0.0-GANESH-PRESENTATION-INTEROP.md)
- **B. Graphite Vulkan.** S02-f9 reuses the S02-f10 slot and retirement contract. It qualifies Graphite-specific lifetime, device loss and fallback after review of the shared slice. Extension-free retirement has its own feasibility probe. Qualify the Android framework host, NativeViewHost, popups and DPI separately. Distribution needs owner approval. [Experimental frame contract](MODERNFORMSNEXT-2.0.0-GRAPHITE-FRAMEWORK.md)
- **C. Native Ganesh Direct3D 12.** S02-f8 qualified a Form with debug validation, lifecycle, injected failures and Software fallback. Upstream #5988 covers the supported handoff. Require actual device-loss and broader compatibility evidence before public support. Dawn remains separate research. [Form evidence](MODERNFORMSNEXT-2.0.0-DIRECT3D12-FRAMEWORK.md) · [Distribution proposal](MODERNFORMSNEXT-2.0.0-SKIASHARP-EXPERIMENTAL-DISTRIBUTION.md) · [#578](https://github.com/ProGraMajster/ModernFormsNext/issues/578)
- **D. Shared GPU performance optimization.** #570 began with stable 4.158.1 Windows cache-counter captures on the integrated resize code. Measure uploads and retirement before proposing an optimization. Keep #566 and #571 independent. The shared cache contract uses content revision, immutable snapshots, DPI, dimensions, context generation, engine ownership, sampling requirements, bounded memory, eviction and deferred retirement. [Cache diagnostics](PERFORMANCE-BENCHMARKS.md#s02-g1-shared-gpu-cache-diagnostics)

Continue controlled #566 trials from [#634](https://github.com/ProGraMajster/ModernFormsNext/pull/634). Reuse qualified counters for #570 and run #571 independently. Begin independent S02-h and S03 PRs after their issue dependencies and owner approval. For S02-h, #438 depends on #436 and #439 on #435, and both require the software baseline. S03 eligibility follows its existing issue graph. Final S02-g1 and S02-g2 qualify the agreed GPU scope, including the accepted Vulkan backends.

### Shared GPU optimization hypotheses

Use #566 to measure WGL initialization, per-window context overhead, resize paints, and native memory. Across WGL, ANGLE, and Android EGL, attribute CPU work to full-surface paint, control caches, bitmap uploads, Ganesh flush/submit, and swap separately. Compare the same invalidation sequence with surface generation counts and native callbacks. Contrast CPU-backed cache hit, miss, and upload costs before evaluating GPU-backed alternatives. Measure allocation and lifetime of Ganesh resources, backing surfaces, and textures across resize and window close. Validate pixel parity and popup/native-view stacking before changing reuse or damage behavior. Investigate Android EGL surface replacement and GL/presentation synchronization as its own workload, with physical device, thermal conditions, and compositor evidence. Measure steady-state, resize peaks, and post-idle retirement with frame and generation IDs before classifying high Private Bytes as a leak. Capture separate traces for accepted Vulkan backends before completing S02-g1. #566 remains mandatory before S02-g2. [Windows resize #566](https://github.com/ProGraMajster/ModernFormsNext/issues/566) · [Shared cache and uploads #570](https://github.com/ProGraMajster/ModernFormsNext/issues/570) · [Android EGL retention #571](https://github.com/ProGraMajster/ModernFormsNext/issues/571)

### Rendering & Composition Engine 2.0

S02-g1 evolves the existing Control, Skia and WindowKit pipeline. Keep logical control, accessibility and input ownership canonical. Retain the visual state required by content revisions, layout and presentation geometry, clipping, transforms, opacity, z-order, damage and generation-owned resources.

Use immutable CPU snapshots, GPU cache entries, partial damage and GPU-native direct composition within the same form where each visual's contract permits it. Direct composition is a primary 2.0 direction. Honor painter semantics and provide full-render and Software paths for unsupported capabilities or unsafe reuse.

| Slice | Evidence and order |
| --- | --- |
| [#650](https://github.com/ProGraMajster/ModernFormsNext/issues/650) Visual revisions and immutable CPU snapshots | Split invalidation first. Validate ownership, provenance, same-content reuse and presenter lifetime. |
| [#651](https://github.com/ProGraMajster/ModernFormsNext/issues/651) Real Form damage | Follow #650. Compare partial and full rendering after moves, clipping, overlap and target generation changes. |
| [#652](https://github.com/ProGraMajster/ModernFormsNext/issues/652) Ownership, retirement and budgets | Begin after #650 in parallel with #651. Establish separate CPU/GPU caps and completion-aware reuse before broad retention. |
| [#653](https://github.com/ProGraMajster/ModernFormsNext/issues/653) Direct drawing, retained layers and large controls | Follow #651 and #652. Qualify narrowly before combining strategies on actual controls and large workloads. |
| [#338](https://github.com/ProGraMajster/ModernFormsNext/issues/338) Immutable recording and scheduling | Evaluate command packets, uploads, bounded backpressure, latency and pacing after visual/resource contracts are exercised. A measured no-go remains valid. |
| [#46](https://github.com/ProGraMajster/ModernFormsNext/issues/46) Accepted backend qualification | Complete the scoped S02-g1 checks and existing S02-g2/g3 hardware and fallback gates. |

Use #570 and its experimental measures to define the comparisons. Keep #58/#114 for diagnostics and workloads, #55/#454 for virtualization and scrolling, and #561 for first-use glyph requalification. Software remains the default. Android remains Experimental. Renderer promotion and public API changes require separate review. Independent S03–S08 work retains its existing dependencies.

[Architecture and migration plan](MODERNFORMSNEXT-2.0.0-RENDERING-ENGINE-2.md) · [Composition dependencies](DEPENDENCY-GRAPH.md#rendering-composition-dependencies) · [Benchmark plan and evidence](PERFORMANCE-BENCHMARKS.md#rendering-composition-qualification)

### S02-g1 qualification checkpoint

The integrated architecture is recorded in [#654](https://github.com/ProGraMajster/ModernFormsNext/pull/654). Visual revisions are integrated as `1877fc7` via [#658](https://github.com/ProGraMajster/ModernFormsNext/pull/658). Require separate qualification before release use of the adaptive snapshot experiment in [#656](https://github.com/ProGraMajster/ModernFormsNext/pull/656). The real static and changing controls demonstrate that repeated stability is a useful admission gate. Use comparable low-load trials and instrument native transfers before assigning a performance benefit.

[#657](https://github.com/ProGraMajster/ModernFormsNext/pull/657) traces the ANGLE resize problem to the stale EGL drawable observed at swap. [#662](https://github.com/ProGraMajster/ModernFormsNext/pull/662) integrated the production fix at `14c234b` after standalone EGL and visible window qualification and required CI. It recreates the window surface before wrapping the resized buffer and keeps the GL context. [#666](https://github.com/ProGraMajster/ModernFormsNext/pull/666) qualifies epoch-scoped logical damage transport in the Android host. Native EGL retained painting still needs an owned backing and physical validation. D3D12 and Vulkan require a complete presentation and resource lifetime contract before retaining separate paint storage.

[#655](https://github.com/ProGraMajster/ModernFormsNext/pull/655) proves a scoped mixed Form with byte-identical native output. Stock opaque panels can draw directly. The existing raster text layer remains the runtime path while native text is qualified. The [text quality corpus](https://github.com/ProGraMajster/ModernFormsNext/blob/c1273add30db79f4aa57417379a1947929ed6c7a/docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-S02-G1-TEXT-QUALITY-CORPUS.md) characterizes edge-only differences per profile. Backend admission requires exact protected pixels and geometry plus visible readability and accessibility evidence. Keep ordered, isolated composition for incompatible painters and blending. Expand retained visual metadata only as consumers need it, with independent own-content and child-composition revisions. [#663](https://github.com/ProGraMajster/ModernFormsNext/pull/663) adds a real 100,000-item CollectionView mixed-composition candidate. Changing and constant recyclers have paired headless pixels and counters. Native transfer, latency, memory and visible interactions need their own comparisons. The resource budget foundation landed via [#659](https://github.com/ProGraMajster/ModernFormsNext/pull/659). [#664](https://github.com/ProGraMajster/ModernFormsNext/pull/664) joins A–D on the same qualification workload. DataGridView, TreeView and #338 retain their own correctness and recording gates.

The internal resource ledger has real WGL and ANGLE completion evidence for one owned Ganesh context. Live loss, checked teardown and cross-backend integration remain required before broad admission. Independent S03–S08 work follows its existing approvals and qualification. [Resource proof](https://github.com/ProGraMajster/ModernFormsNext/blob/17147dc6b972123a64118f7cd48cb443b85b029b/docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-S02-G1-GL-RESOURCE-RETIREMENT.md) · [Tracker](STAGE-TRACKER.md#composition-and-independent-qualification-checkpoint)

Keep #656 and #663 on separate qualification paths against the integrated ANGLE resize fix. Keep #664 in Draft while the real-window ANGLE comparison attributes CPU across frame phases and threads, including native synchronization, transfers, and measured presentation and GPU memory where observable. The archived runs already reproduce higher process CPU with mixed composition alone, despite lower framework render P95. The raster fallback and exact protected-text checks stay active. [CPU and transfer evidence](PERFORMANCE-BENCHMARKS.md#angle-phase-attribution-and-offscreen-transfers)

### ANGLE composition isolation

Treat Adaptive Immutable Snapshots (A), explicit GPU Texture Cache (B), Retained/Partial Damage (C), and Direct/Mixed Composition (D) as separate experimental factors. The December 16 untraced changing CollectionView comparison favors D+C on ANGLE at 96 DPI. Treat that result as a candidate for this workload. Keep renderer defaults subject to separate cross-backend and workload qualification.

Use the stock Form and the same completed paint counter for D+C, A+D, A+C+D with GPU image realization disabled, and A+B+C+D. Qualify 4, 8, 16, and 32 entry limits against the same CPU and GPU byte budgets. Record occupied observation slots, cache admissions and reuse, native upload shapes, and fence-based retirement. Compare WPR profiles separately from the untraced timing series.

Trial the least disruptive upload changes first. Test compatible row textures for in-place reuse before measuring region-limited updates. Compare atlas batching and direct row-content rendering after validating exact clipping, DPI, text, animation and native child behavior. An atlas requires bounded pages, gutters, eviction, and retirement on the existing resource ledger. Direct rows retain the established raster text path until their text quality gate passes.

### Windows timer and frame-clock gates

The Windows dispatcher consumes absolute deadlines on its monotonic clock. Qualify changes to its Win32 relative wait independently from compositor experiments. Compare timer expiry, early native wakeups, message-queue overhead, and app ticks before and after the correction. Keep the existing 16 ms workload as a historical comparator.

Qualify maximum native paint throughput and DXGI vblank-driven submission as separate controls. For steady-state results, record a measured JIT-quiet warmup and keep early first-window startup, warm window startup, and steady-state samples distinct. PresentMon display events are a separate outcome from native callbacks and render P95.

Prioritize the clock-by-paint matrix in [#338](https://github.com/ProGraMajster/ModernFormsNext/issues/338). Use fixed scroll speed to compare pacing and a separate fixed-step throughput control. Compare untraced phases and PresentMon display events under the same argument plan. The opt-in Windows animation source uses the existing scheduler contract. Per-output suitability, shared scheduler behavior across windows, idle, fallback and native shutdown require independent qualification before any default change. The repeat with #691 preserved the slow DispatcherTimer callback cadence. Keep the 144 Hz clock and native animation results independent of the compositor roll-out decision. Repeat the fixed-speed non-displayed-frame observation and collect animation presentation by swap chain before qualifying the prototype. [Post-dispatcher matrix](PERFORMANCE-BENCHMARKS.md#post-dispatcher-angle-matrix)

### Direct composition qualification expansion

Keep the current unit-scale and stock-template admission guards while qualifying Direct Composition at 125%, 150%, 175%, 200% and 225%. At each scale compare exact stock raster and mixed pixels across clipped and partially visible rows, fractional window offsets, independent layout and device rectangles, scrolling, focus, translucent overlaps, and scale changes in both directions. Probe simulated scales first, then per-monitor Windows DPI changes on hardware. Record renderer, effective DPI and fallback reason before any change to admission.

For custom CollectionView templates, start with a bounded typed row through the existing #679 lifecycle. Compare creation, preparation, recycling, bindings, item order, clipping, focus and accessibility under WGL and ANGLE. Include a template with transparent pixels and a template with a native child as rejection witnesses. Retain the current template and text fallbacks pending exact pixel, behavioral and lifetime evidence.

### Independent S03 qualification

The [#668 baseline](https://github.com/ProGraMajster/ModernFormsNext/pull/668) and [#688 typed getter experiment](https://github.com/ProGraMajster/ModernFormsNext/pull/688) establish the activation, update, source replacement and recycling comparison for S03-b. The lifecycle phase probe locates the largest replacement and recycling cost in weak-manager sweeps. The typed context prototype coalesces sweeps and keeps the existing Binding lifecycle. Target and source descriptor dependencies remain part of the NativeAOT and trimming qualification for a prospective generated endpoint contract. [#680](https://github.com/ProGraMajster/ModernFormsNext/pull/680) integrated opt-in one-way asynchronous sources independently through the same Binding path.

[#679](https://github.com/ProGraMajster/ModernFormsNext/pull/679) integrated the typed CollectionView template slice after refreshing with the [#683 scheduler test fix](https://github.com/ProGraMajster/ModernFormsNext/pull/683) and passing CI. Typed attached metadata landed through [#665](https://github.com/ProGraMajster/ModernFormsNext/pull/665) on the canonical property store. The [#689](https://github.com/ProGraMajster/ModernFormsNext/pull/689) CSS probe routes Focused and Disabled through the shared rule set. Keep explicit state and local color values and the DynamicResource contract ahead of selectors. Resolve selector ties by specificity and declaration order. The prototype covers local rematches and interruption through the existing visual-state scheduler. Hover, press and combined state selectors have a separate inheritance gate.

Window Device Capabilities and Smooth Scrolling retain independent qualification. [#681](https://github.com/ProGraMajster/ModernFormsNext/pull/681) integrated confirmed window metrics with separate Windows and Android evidence. [#684](https://github.com/ProGraMajster/ModernFormsNext/pull/684) records 63 physical releases on the NX769J, including 62 scrolling gestures. Physical qualification of a changed terminal coordinate remains open. The Android host synthetic check reached that branch, and the Windows station had no touch digitizer.

## Stages of #16

| Wave | Scope |
| --- | --- |
| S08-a | Shared geometry, DrawingView, and boundary of optional package |
| S08-b | Data, series, axes, Line/Area, Bar/Column, Pie/Donut in separate PRs with legend, tooltip, selection, themes, animation, accessibility, large datasets, and tests |
| S08-c | Diagrams, connectors, advanced visualization, and export. Version split requires owner approval. |

## Gate for changing Android support status

Experimental applies at this stage. The owner may change the status when the full matrix passes on approved physical configurations and the same APK candidate. After any failure, an explicit gap remains and the status is Experimental. Releasing 2.0 with this status requires an agreed scope.

| Area | Evidence | Related |
| --- | --- | --- |
| Rendering and GPU | Software and selected GPU, fallback, Skia/RID, resize, DPI, resume, and surface change | [#46](ISSUES-AUDIT.md#issue-46), [#419](ISSUES-AUDIT.md#issue-419), [#338](ISSUES-AUDIT.md#issue-338), [#538](ISSUES-AUDIT.md#issue-538) |
| Performance, memory, refresh rate | At least two different physical configurations model/GPU/OS. 60 and active 90/120 Hz on appropriate hardware, p50/p95/p99, CPU, PSS, resources, and soak with thermals. Compositor and scanout separately. | [#58](ISSUES-AUDIT.md#issue-58), [#114](ISSUES-AUDIT.md#issue-114), [#454](ISSUES-AUDIT.md#issue-454), [#538](ISSUES-AUDIT.md#issue-538) |
| Touch, gestures, and scrolling | Physical multi-touch sequences, independent release and cancel. Nested ownership, fling, and virtualization. Separate emulator and injected events. | [#181](ISSUES-AUDIT.md#issue-181), [#449](ISSUES-AUDIT.md#issue-449), [#450](ISSUES-AUDIT.md#issue-450), [#453](ISSUES-AUDIT.md#issue-453), [#454](ISSUES-AUDIT.md#issue-454), [#538](ISSUES-AUDIT.md#issue-538) |
| IME and both keyboards | Actual Latin and CJK, candidates, focus, composition, and cancel. Occlusion and show/hide, physical keyboard with modifiers, and legacy API with unknown visibility. | [#62](https://github.com/ProGraMajster/ModernFormsNext/issues/62), [#109](ISSUES-AUDIT.md#issue-109), [#131](https://github.com/ProGraMajster/ModernFormsNext/issues/131), [#402](ISSUES-AUDIT.md#issue-402), [#537](ISSUES-AUDIT.md#issue-537) |
| Lifecycle and NativeViewHost | Activity recreate, background/foreground, Back, and settlement of released surfaces, view, focus, and callbacks. NativeViewHost verified on actual view. | [#60](https://github.com/ProGraMajster/ModernFormsNext/issues/60), [#63](https://github.com/ProGraMajster/ModernFormsNext/issues/63), [#69](https://github.com/ProGraMajster/ModernFormsNext/issues/69), [#72](https://github.com/ProGraMajster/ModernFormsNext/issues/72), [#538](ISSUES-AUDIT.md#issue-538) |
| Accessibility and status | Physical TalkBack, focus/state/action, text, scroll, and keyboard. Save APK hash, commit, Workload, OS/model/driver, Android API, result, and constraints. Stability only after matrix and agreement. | [#59](ISSUES-AUDIT.md#issue-59), [#69](https://github.com/ProGraMajster/ModernFormsNext/issues/69), [#454](ISSUES-AUDIT.md#issue-454), [#538](ISSUES-AUDIT.md#issue-538) |
