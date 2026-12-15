# Architectural decisions ModernFormsNext 2.0.0

The plan direction is approved for integration after passing CI. Decisions on specific APIs and deployment variants remain subject to review. Current contracts are documented in [architecture](../../architecture.md), [ADR](../../architecture/README.md) and [AGENTS.md](../../../AGENTS.md). Issue scope and order are in [MASTER-PLAN.md](MASTER-PLAN.md).

## D01. Runtime and IDE policy

- **Status.** Sources use SDK 10, Windows apps use packages on CLR 10 and 11. The standard VSIX 18.12 worked with the generated .NET project 11. Roslyn version 4.14 rejected the C# union sample 15. Windows is a supported runtime platform, and Android has Experimental status.
- **Variants.** Maintain SDK/TFM and differentiate clients. Add older TFM only for qualified and supported products. Change SDK when a separate matrix of source and generator builds emerges.
- **Recommendation.** #44 as a support decision, with separate columns for OS, IDE eligibility, SDK, runtime host, and consumer TFM. .NET 8 and 9 reached end of servicing on November 10, 2026, and .NET 10/11 was supported at the time of the audit. #437 investigate in isolation and compare with enums/records. #555 maintain as a qualification for the standard Designer parser. #336 qualifies JIT trim and NativeAOT separately. [Matrix](../dotnet-compatibility.md) · [.NET support lifecycle](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) · [Native AOT requirements](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/)

## D02. Rendering, migration, and thread marshaling

- **Status.** `WindowBase` has synchronous paint to a time-limited `IRenderFrame`. Existing controls receive Skia canvas. Windows software buffer handles damage and transfer, and Android provides an independent platform presentation callback and Choreographer for the scheduler. Calling `Complete` does not mean physical frame presentation.
- **Variants.** UI-thread path with measurements and queue control. Immutable commands or snapshot + presentation worker. Full render thread only after confirming resource ownership and values for the user.
- **Recommendation.** #114 and #58 will provide comparable data, #419 will change only software dependency/compatibility, #338 will evaluate pacing. Invalidation remains in the canonical logical layout, raster/present in pixels. GPU holds texture/swapchain/context and lifetime on its side. Do not pass `Control`, live `SKCanvas`, or borrowed framebuffer between threads. Resize/DPI/hide/context loss invalidate the old generation. [Software contracts](../../architecture/rendering-backends.md) · [Official SkiaSharp releases](https://github.com/mono/SkiaSharp/releases) · [Choreographer](https://developer.android.com/reference/android/view/Choreographer)

## D03. GPU and supported backends

- **Variants.** On Windows, compare ANGLE with D3D11, desktop OpenGL, and Vulkan after verifying official packages and drivers. On Android, compare GLES and Vulkan regarding lifecycle and real device. Metal makes sense with the Apple backend. Linux, macOS, iOS, and WebGL are not supported runtimes of the current framework.
- **Recommendation.** GPU is the primary goal of 2.0.0. After the software base 4.x #46 will execute limited prototypes for Windows Direct3D, ANGLE, OpenGL, and Vulkan and Android GLES/Vulkan, in parallel with measuring #338. Backend selection after measuring draw/present, resize/context loss, GPU memory, driver, packages, and NativeViewHost. One accepted backend at a time with supported software fallback. Total no-go requires evidence and agreement. [ANGLE](https://chromium.googlesource.com/angle/angle/+/HEAD/README.md) · [DXGI](https://learn.microsoft.com/en-us/windows/win32/direct3ddxgi/dxgi-1-3-improvements) · [Android frame pacing](https://developer.android.com/games/sdk/frame-pacing) · [Existing software backend](../../architecture/rendering-backends.md) · [#46](https://github.com/ProGraMajster/ModernFormsNext/issues/46)

### S02-f1 decision and implementation

The owner accepted opt-in WGL/OpenGL with Ganesh as the first Windows backend.
At S02-f1, the owner identified ANGLE/D3D11 as the next Windows candidate and
EGL/GLES as the first Android Experimental candidate. The owner subsequently
set Vulkan as a 2.0.0 target for both platforms. Direct3D 12 remains a separate
candidate for analysis. [GPU delivery](MASTER-PLAN.md#gpu-delivery-in-s02)

WGL borrows the same synchronous `IRenderFrame` and `SKCanvas` as the raster
path. Windows owns a dedicated opaque child drawable, with independent resources
per window. Its immutable Win32 pixel format leaves the parent HWND available
for GDI. A terminal hardware failure removes the child and schedules a fresh
software paint only when fallback was authorized. A detected drawable loss
gets one recreation attempt. The existing scheduler, UI-thread lifetime and
software default remain in service. Availability inspection is side-effect-free,
and the profiler records CPU submission timing. Compositor evidence is still
required for presentation and VSync claims.
[S02-f1 contract and qualification](MODERNFORMSNEXT-2.0.0-S02-F1-REPORT.md) ·
[Integrated PR #565](https://github.com/ProGraMajster/ModernFormsNext/pull/565)

### S02-f2 mode, technology, and Android presentation

The owner split the public policy into RenderingMode and
HardwareRenderingBackend. Auto mode currently selects software. Hardware/Auto
selects the platform candidate. Application and window diagnostics report the
mode and technology separately. The published 1.12.1 members delegate to the
same configuration. Explicit technology selection never tries another GPU.

Android uses an EGL ES 3 Ganesh target under the existing Activity input host.
Its TextureView composes in the same hierarchy as the native view band and
popups. Window and surface ownership remain on the UI thread. An ordinary
surface replacement preserves the context when usable. Epoch and backing
generation changes revoke stale frame presentation. Required fallback remains
explicit. [Rendering guide](../../architecture/rendering-backends.md) ·
[S02-f2 report](MODERNFORMSNEXT-2.0.0-S02-F2-REPORT.md)

### S02-f3 Windows ANGLE and subsequent Vulkan gates

ANGLE/D3D11 borrows the same child HWND, Ganesh lease, and UI-thread paint
path as WGL. The application adds a pinned native package when opting in.
D3D11 hardware is verified through the EGL device and DXGI adapter flags.
An ANGLE request tries its own target, with one recovery attempt for a typed
drawable or context loss. When authorized, raster fallback paints the parent
HWND. The software default and the platform's preferred hardware are retained.
[S02-f3 report](MODERNFORMSNEXT-2.0.0-S02-F3-REPORT.md)

Vulkan feasibility must establish image ownership and safe synchronization at the
SkiaSharp/WSI boundary before either platform implementation. Share reusable
Vulkan device, memory, or synchronization code where possible. Platform-specific
surface and lifecycle work belongs in the relevant backend. Ganesh is the initial
prototype path and Graphite remains a separate research track.
[Vulkan feasibility](MASTER-PLAN.md#vulkan-feasibility-and-release-scope)

### S02-f4 Vulkan feasibility

The shared probe establishes hardware Ganesh drawing on private images.
Win32 and Android WSI are separate, with surface discovery performed on the
existing UI owner in the fixture. The public 4.158.0 Ganesh wrappers do not
provide semaphore handoff or a contract for exporting a presentable layout
and queue family. A supported binding must close that gap before integrating
either platform. Preserve the existing paint lease, window and activity
ownership, and explicit software fallback. Graphite is a separate evaluation.
[Platform evidence and contract](MODERNFORMSNEXT-2.0.0-S02-F4-REPORT.md)

### Proposed Ganesh interop and Graphite engine selection

Prefer additive official Ganesh bindings for borrowed semaphores, checked
flush/submit outcomes, and explicit image state. S02-f4 evidence is integrated
and its presentation gate is blocked. Require release packages and independent
Windows and Android synchronization evidence before a production backend.
Follow the existing Graphite upstream work for its corresponding boundary.
[Vulkan interop strategy](MODERNFORMSNEXT-2.0.0-VULKAN-INTEROP-STRATEGY.md)

Graphite is an optional engine proposal alongside Ganesh and Software Raster.
The proposed engine choice is independent of hardware technology and fallback.
Continue using the existing frame lease, one canvas, and the same control
paint path. UI-thread canvas ownership remains the starting point. Any future
worker recording begins with immutable data and separately owned recorders.
Production support requires public Vulkan synchronization, image-provider and
capture compatibility, bounded per-engine resources and an explicit fallback.
[Graphite experiments and API proposal](MODERNFORMSNEXT-2.0.0-GRAPHITE-RESEARCH.md)

The first local Graphite control fixture implements the existing internal frame lease
and exercises real control bitmap composition. Maintain the existing rendering
backend and render-surface interfaces. A production adapter would retain a
context below those seams and issue recorder-owned frames on the UI thread.
Use a neutral content revision and scaled resource generation for cache
invalidation. Texture ownership stays with the context and engine that created it.
Presentation and graphics retirement are independent.
[Experimental presentation](MODERNFORMSNEXT-2.0.0-GRAPHITE-PRESENTATION.md) · [Cache results](MODERNFORMSNEXT-2.0.0-GPU-DIAGNOSTICS-FOLLOWUP.md)

### Experimental Graphite form integration

The Windows experiment selects an engine and a GPU technology independently of rendering mode and fallback. An internal, window-scoped provider feeds the common GPU adapter. The platform owns its Vulkan drawable and swapchain, and Graphite owns its recorder, surface wrapper and recording. The implementation lives outside supported dependency and packaging flows. Keep production Ganesh and Software selection on their existing path. [Adapter and retirement contract](MODERNFORMSNEXT-2.0.0-GRAPHITE-FRAMEWORK.md)

### Native Direct3D 12 candidate

S02-f7 uses a signed stable SkiaSharp/Vortice pair to prove native Ganesh drawing on a private GPU render target. Native Skia has a present-state transition, and its shipped C/managed facade supplies no equivalent handoff. A production candidate requires a supported, validated handoff before adopting DXGI flip presentation. Own D3D12 resources in the Windows target and reuse the common frame contracts. Keep Ganesh context ownership distinct from Graphite recorder ownership. Reuse the shared cache contract and keep the public mode, engine, technology and fallback choices independent. [Decision and qualification](MODERNFORMSNEXT-2.0.0-DIRECT3D12-FEASIBILITY.md)

Use a shared, additive Ganesh flush for native present access and a checked submit. Preserve native flush success and semaphore scheduling as independent results. The DXGI host owns backbuffer fences and uses the tracked D3D state. The Vulkan host must separately prove semaphore ownership, mutable layout and queue family, and WSI retirement. Graphite continues with its own recorder and submission lifecycle. The local DXGI proof uses a matching app-local pair. An actual framework form and adoption of a supported binding remain separate review decisions. [Interop contract](MODERNFORMSNEXT-2.0.0-GANESH-PRESENTATION-INTEROP.md) · [DXGI proof](MODERNFORMSNEXT-2.0.0-DIRECT3D12-PRESENTATION.md)

S02-f8 uses the window-scoped experimental Ganesh selection on a stock Form. The adapter owns the child drawable, DXGI queue and swapchain, per-buffer fences and tracked Ganesh state. The existing surface and frame contracts retain painting and input, and the shared GPU policy retains responsibility for bounded recovery and Software fallback. Real Form validation passed on the pinned app-local pair. [Form qualification](MODERNFORMSNEXT-2.0.0-DIRECT3D12-FRAMEWORK.md) · [Distribution proposal](MODERNFORMSNEXT-2.0.0-SKIASHARP-EXPERIMENTAL-DISTRIBUTION.md)

S02-f4b verifies a shared Ganesh flush/submit contract on the initial Windows
and Android Vulkan WSI paths. Borrowed acquire waits explicitly include the
first layout transition. Check graphics and presentation retirement independently
before destroying or reusing dependencies. Graphite uses the same diagnostic WSI
host with a separate recorder. Keep backend selection and lifecycle in their
existing platform ownership boundaries. [Qualification and limits](MODERNFORMSNEXT-2.0.0-GANESH-VULKAN-PRESENTATION.md)

### S02-g1 Rendering & Composition Engine 2.0

The owner approved an incremental extension of the existing rendering contracts. Maintain canonical Control, layout, input and accessibility state. Use lightweight retained visual data to decide what is invalidated and which verified resource is reusable.

Select verified immutable CPU snapshots, GPU resources, partial redraw or direct Skia composition at the visual level. GPU-native direct drawing is a primary direction. Preserve full repaint for render targets lacking reliable backing contents, custom paint when pixel compatibility is uncertain, and Software fallback. Keep generation ownership, CPU/GPU budget enforcement, and asynchronous retirement explicit at the existing boundary.

Controls and borrowed canvases remain thread-affine. Research an opt-in immutable frame handoff in #338 once the tested lifecycle contract can enforce bounded backpressure and deterministic release. Supported renderer selection remains subject to #46 and its production gates.

[Architecture and migration plan](MODERNFORMSNEXT-2.0.0-RENDERING-ENGINE-2.md) · [#650](https://github.com/ProGraMajster/ModernFormsNext/issues/650) · [#651](https://github.com/ProGraMajster/ModernFormsNext/issues/651) · [#652](https://github.com/ProGraMajster/ModernFormsNext/issues/652) · [#653](https://github.com/ProGraMajster/ModernFormsNext/issues/653)

## D04. Value rules and selector resolution

- **Status.** `ControlStyle` works with CLR setters, scoped `DynamicResource`, base styles, style states, and presentation transition. ADR ThemeManager specifies priority of explicit scope over default manager resources. It does not imply the full order for every property.
- **Variants.** Document and refine current rules, connect selectors as a style source or replace the mechanism with a property system.
- **Recommendation.** #194 in a separate PR establishes the default/inherited/theme/resource/local/visual state/animation matrix, with cases of different property types, reset, and parent change. #177/#178 apply this resolver, with selective rematch and one source `VisualState`. #174 utilizes the existing `PropertyStore` without per-control cost when metadata is absent. #404 after #194, #177 and #178 in S03-e parses limited CSS into the same rules. The scope of the first experiment includes selectors, variables, and conditions, without HTML DOM and without independent cascade. `ControlTemplate` (#180) has a different property, requires a separate decision. #340 and #189 share normal layout transaction, and geometric transitions remain on the scheduler. [ThemeManager ADR](../../architecture/decisions/ADR-Theme-System.md) · [DynamicResource ADR](../../architecture/decisions/ADR-Dynamic-Resources.md) · [Layout-aware visual states](../../architecture/layout-aware-visual-state-metrics.md)

### Accepted selector precedence

For selector-eligible persistent fields, keep local values and the DynamicResource CLR setter contract first, followed by matched selectors, style inheritance and theme defaults. Order matching declarations by specificity and use later declaration order at equal specificity. Visual States and animations continue through the existing presentation style chains.

The initial code-first rules cover assignable control types, class matching, and persistent foreground and background colors. A class change rematches that control and invalidates affected inherited pixels. Future CSS declarations compile into the same selector ordering and style resolution. [Theme ADR and example](../../architecture/decisions/ADR-Theme-System.md#code-first-selector-rules)

## D05. Binding and data factories

- **Variants.** Stick with descriptors, use typed accessors with cache or add a generator for the limited fast path cross-section. Select scope after measurement and trim/AOT. Maintain dispatch compatibility, source changes, conversions, and `OnValidation`.
- **Recommendation.** #335 measures and indicates the seam before #175. #176 ensures consistent null/unset/error. #341 and #354 share cancellation rules, change generation, and ignore stale results without adding a second engine. #179 extends `IItemContainerFactory` with typed selector with ownership, prepare/clear/discard. Do not read the old index after source change. #191 is limited to lightweight child generation. #172 must work in parallel with imperative construction and the current Designer. [Binding](../../data-binding.md) · [CollectionView item factory](../../collection-view.md)

## D06. One motion transaction, anchor, and virtualization

- **Status.** Router in `SkiaControlSurface` knows gesture, capture, and owner. `ScrollableControl` and scrollbar store position. `ItemsControl` replays the anchor index+offset when measured sizes change. Windows up to `WindowBase` passes fractional deltas of both axes. At this point, the public event path reduces them to integers.
- **Variants.** Built-in normalization and motion along the canonical path, additional shared layer on scroll host or separate platform engine. Prefer the first two at the same offset.
- **Recommendation.** Determine pointer/axis owner, edge handoff, and exceptions `RefreshView` before fling. One committed offset and possible presentation overscroll, without changing scrollbar range. Maintain focus, scroll to unrealized item, and anchor during relayout/recycle. #346 and #453 jointly indicate the correction moment, and #401 and #452 settle/cancel accounting. #451 does not infer device type from a single message. Queue progression does not depend on the number of ticks. [Virtualization](../../virtualization.md) · [Scroll events](../scroll-events.md) · [WM_MOUSEWHEEL](https://learn.microsoft.com/en-us/windows/win32/inputdev/wm-mousewheel)

## D07. Progress as data, controls as view

- **Variants.** Place tracker in control, maintain two models or establish common semantics in data and opt-in adapters.
- **Recommendation.** #212 specifies task identity, unknown total, and separately processed/outcome. #206 has a simple segment option, and #213 aggregates shared snapshots without launching work. Old ProgressBar still works. #223 separates value interpolation and fill effect. #224, #225, #234 and #292 reuse scheduler and time/clip primitives. Designer saves data configuration. Details with prediction, buffer, and markers remain optional. [ProgressBar](../../controls/progress-bar.md) · [Common schedule](../../architecture/decisions/ADR-UI-Animation-Scheduler.md)

## D08. Packages, native views, and platform services

- **Status.** `NativeViewHost` and platform site store geometry, focus, native airspace, and stale session rejection. Applications use existing WindowKit registry, lifecycle, and dispatcher.
- **Variants.** Core for neutral and lightweight contracts. Feature adapters with large or platform dependencies in optional packages and separate repositories.
- **Recommendation.** #309 separates capability, availability and consent, while #183 provides facts. #182 optionally maps DI to the current lifetime without another Application runtime. WebView maintains separate repos and reconciles the actual framework package pin. Media remains plan. #86/#87 extend the existing document model and document RTF/OLE boundaries. [NativeViewHost](../../native-view-hosting.md) · [Package ADRs](../../architecture/decisions/ADR-Optional-Feature-Packages.md) · [WebView](https://github.com/ProGraMajster/ModernFormsNext.WebView) · [Media](https://github.com/ProGraMajster/ModernFormsNext.Media)

## D09. Tools, semantics and authorization

- **Status.** AutomationSession has snapshots and scoped runtime operations. Designer edits `.mfdesign` via existing node IDs, serializer, validator and undo. TestHost already has a controlled timer and injection within its own windows. S02-b uses production `IWindowSurfaceInput` for simulated touch contacts. Capture and cancellation have a single owner in existing routing. Package tests, native HWND and physical qualification have their own evidence.
- **Variants.** Private reimplementations in each tool or limited adapters to these contracts, with separation of read, design-time editing, test replay and live runtime access.
- **Recommendation.** #61/#403 start from read-only data. #364 extracts descriptors without pulling DesignerSession into the runtime. #97 remains default-off and local in the first scope, while #410 works on controlled TestHost and removes sensitive content. #440 uses existing transactions and project scope, #43 first safely changes properties and rolls back. One semantic tree, separate authorization contexts. [Live Bridge](../../automation-live-bridge.md) · [Designer architecture](../../designer-architecture.md)

## D10. Executable preview qualification

- **Variants.** Standard data preview as the default variant. Private qualification mode for resolving #486. Decision on public opt-in only after evidence for the approved matrix.
- **Recommendation.** #44 sets the IDE/OS set. #486 includes only controlled qualification of existing isolation, and #40 audits end-of-session usage, errors, consent and restoration. Historical #485/#499/#510/#533 are evidence of individual steps. Constraints not executed on the OS/VS set remain explicit. Confirm with the owner any potential deferral of public activation. [Standard Visual Studio host](../../visual-studio-designer-host.md) · [Qualification requirements](../designer-executable-preview-qualification.md)

## D11. Common UX controls and public API

- **Recommendation.** First common popup/viewport policy and geometric element identification. Share calculations, ranges, ownership, a11y and focus rules. Collections, panel, document and workflow retain their own, different semantics. #235 extends the image viewport without changing the role of PictureBox. #296 and #297 remain independent of large modules. In #16 common data and scales precede Line/Area, Bar/Column and Pie/Donut. Interaction features, themes, animation, accessibility and large series belong to the charts stage. Diagrams with connectors, advanced views and export retain scope. Split between versions requires owner decision. [Repository rules](../../../AGENTS.md) · [#16 scope difference](https://github.com/ProGraMajster/ModernFormsNext/issues/16)

## D12. Release conditions and plan changes

- **Recommendation.** Critical and public declarations of decisions before implementation, and conclude each experiment with a result record and a decisive decision. #46 requires qualification of accepted backends. Total no-go is an exception requiring evidence and consent. #40 may remain at private qualification, and #44 at the current matrix without unsupported targets. Android remains Experimental until the full physical matrix and owner decision. The full scope of each issue remains visible. [Risks and stop conditions](RISK-REGISTER.md) · [Plan maintenance](MASTER-PLAN.md#plan-maintenance)

### S02-f5 Windows Vulkan window and generation ownership

The pinned experimental Ganesh provider shares Win32 WSI and one live swapchain
generation with the Graphite fixture. It keeps its own context, surface and
flush/submit logic. The canonical window surface and frame lease own control
painting and Software policy. Retire graphics and presentation independently
before replacing a generation. Qualify a bounded two-slot experiment separately
and report actual UI wait and compositor evidence before changing the limit.
The supported Windows and Android gate still requires distribution, hardware,
lifecycle and fallback approval. [Form and lifecycle evidence](MODERNFORMSNEXT-2.0.0-GANESH-VULKAN-FRAMEWORK.md)

### S02-f6 Android drawable and view retirement

The bounded Android Vulkan experiment uses the real Activity host and an opaque
TextureView under the existing Skia input view and native peers. The Android WSI
adapter owns the Surface and ANativeWindow. The shared session owns the Vulkan
queue, swapchain, engine handoff and independent fences. A confirmed retirement
allows release of the native window reference. An unproven retirement keeps one
session rooted and deactivates experimental Vulkan. Native View teardown after
draw preserves Android's traversal and releases peers before the presentation
root. The exact candidate passed physical Form close, whole-host close in Software, EGL and Vulkan, and the fault matrix. The host's terminal container release follows all deferred child releases.
[Android host and follow-up scope](MODERNFORMSNEXT-2.0.0-GANESH-VULKAN-ANDROID-FRAMEWORK.md)


### S02-f10 Shared Vulkan retirement

- **Decision.** Share acquisition, slot limits, synchronization reuse and generation ownership across Ganesh and Graphite in the Windows fixture. Use nonblocking fence polls on the owning dispatcher and retain the separate Skia recording and completion contracts. Gate replacement on retirement of the current swapchain. Keep the existing renderer selection and synchronous Android path.
- **Evidence boundary.** Maintenance present fences establish WSI retirement. Gate direct Vulkan presentation on a mechanism that proves terminal retirement. Core reacquisition and successor presentation established partial ownership proof. Without a retirement mechanism the direct core-only Android terminal path has a technical NO-GO. [Decision and evidence](MODERNFORMSNEXT-2.0.0-VULKAN-CORE-WSI.md#terminal-retirement-decision) Treat pending presentation ownership separately from device and graphics recovery. [Shared lifecycle decision](MODERNFORMSNEXT-2.0.0-VULKAN-SHARED-LIFECYCLE.md)


### Android core Vulkan WSI feasibility

Use one render-finished semaphore per swapchain image in the isolated probe. Reuse requires completed reacquisition of that index. Graphics retirement and presentation retirement keep independent proofs. Bound the probe to one retained previous generation and require a same-surface successor witness. Hold the native owner and disable the experimental provider when a terminal proof is unavailable. Use maintenance1 present fences where the device and surface support them. [Probe and qualification](MODERNFORMSNEXT-2.0.0-VULKAN-CORE-WSI.md)

### Experimental SkiaSharp restore

Prefer released upstream bindings and the official package graph when qualified. For an internal experimental profile, prefer explicit rewritten companion IDs if separate distribution becomes necessary. Lock the full graph, validate source provenance and compare the selected RID asset to the deployed native bytes. Production changes require owner review of physical Android qualification, signing and rollback. [Comparison and evidence](https://github.com/ProGraMajster/ModernFormsNext/pull/630)

### S02-g1 Qualified composition boundaries

Review shared visual revisions separately from adaptive snapshot admission. Admit complete images only after repeated stability and require longer stability after poorly reused copies. Preserve previous CPU allocations independently from the live GPU generation. A context-specific completion witness permits release of a pending GPU charge. The renderer can select raster layers or full scene repaint when resource admission is declined. [Snapshot results](https://github.com/ProGraMajster/ModernFormsNext/blob/2f1f54558a13f228f0d0a59cacefa87a30799df1/docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-S02-G1-ADAPTIVE-SNAPSHOTS.md) · [Resource proof](https://github.com/ProGraMajster/ModernFormsNext/blob/17147dc6b972123a64118f7cd48cb443b85b029b/docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-S02-G1-GL-RESOURCE-RETIREMENT.md)

For WGL and ANGLE partial painting, own a retained surface and copy the full result to the native drawable. On ANGLE, refresh the EGL surface when its native dimensions diverge from the HWND before creating the next Skia backing. Preserve the context and existing Software fallback. Qualify the standalone ANGLE correction in #662 and keep retained paint as a separate experiment in #657. Treat partial presentation as a separate backend contract. [#657](https://github.com/ProGraMajster/ModernFormsNext/pull/657)

Use stock painter reuse for compatible opaque direct panels. Preserve exact baseline comparisons, with raster text and isolated leaves in mixed scenes where the native result needs that behavior. Preserve both the historical direct-glyph failure and the mixed-form success. Perform native checks for further control roles and visual effects before widening admission. [#655](https://github.com/ProGraMajster/ModernFormsNext/pull/655)

The live WGL and ANGLE candidate shares one owner per HWND across render generations. CPU image and GPU texture storage have distinct charges. Externally owned GL textures wait for completion and deletion before returning credit. GPU texture admission requires the experimental painting path, and isolated raster layers keep their existing cache. [#664](https://github.com/ProGraMajster/ModernFormsNext/pull/664)

Retain exact mixed-form parity with raster glyph leaves. Direct GPU text qualification may accept verified edge-only differences in explicitly qualified profiles. Require exact resolved faces, geometry, shaping, clipping, decoration and protected pixels. Use an independent glyph-edge mask and profile-specific percentile and maximum differences, with readability and accessibility checked separately. Existing exact comparisons and raster fallback are required until native qualification. [Text quality corpus](https://github.com/ProGraMajster/ModernFormsNext/blob/c1273add30db79f4aa57417379a1947929ed6c7a/docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-S02-G1-TEXT-QUALITY-CORPUS.md) Diagnose the existing zero-allocation test at its original threshold under neighboring test concurrency. [#663](https://github.com/ProGraMajster/ModernFormsNext/pull/663) · [#661](https://github.com/ProGraMajster/ModernFormsNext/issues/661)

### S02-h deferred first reveal

Issue #439 starts from the common Form preparation path. `WindowBase.TryPrepareShow` owns request version and reentrancy. `Form.PrepareToShow` runs managed layout, one-shot Load, then layout again for Load mutations. Position is finalized before visibility commitment. The existing sequence is Load, visible notification, native show and activation, then Shown. Hidden re-entry and canceled modal attempts retain their current ownership rules.

An opt-in Windows policy should request a backend capability for preparing the first complete frame without exposing it. Readiness is scoped to the current visibility version, size, DPI and surface generation. A complete render from that generation may release the reveal. If the backend lacks a concealed target, initialization fails, or the bounded UI readiness budget expires, complete the ordinary show with a diagnostic. Hide, close, reentrant show and geometry changes invalidate the pending request. Keep focus and modal owner input on the existing show path and release cancellation exactly once. Initial preparation covers synchronous layout and theming. Asynchronous application work runs through the normal dispatcher.

Production Windows Software, WGL and ANGLE need independent capability and compositor checks. Showing the ordinary HWND or painting a headless snapshot provides evidence for different parts of startup. A contained Windows proof needs user-visible first-frame readback and the themed layout marker before a public API change. Android visibility is hosted by Activity and Surface/Texture lifecycles. Android launch and splash qualification is a separate platform decision.

The characterization test verifies that modeless and modal Load install the final theme and layout while the host is still hidden. The first headless frame after the ordinary show contains that layout and styling. This test establishes the starting contract for a Windows reveal experiment. [Issue #439](https://github.com/ProGraMajster/ModernFormsNext/issues/439)

### S02-h scoped bulk mutations

Use `Control.BeginBulkUpdate()` around short synchronous changes on the control's owning dispatcher. The scope reuses the control's `SuspendLayout` nesting and the application's existing damage batch. Only the target control's layout is suspended. Dirty regions for every affected window on that dispatcher are retained. The final scope resumes layout and delivers that damage through the existing window path. Changes made as part of a theme commit use the same invalidation batch.

```csharp
using (panel.BeginBulkUpdate())
{
    panel.Controls.Clear();
    panel.Controls.Add(new Label { Text = "Updated content" });
}
```

Keep the scope within a synchronous operation. Layout, focus, resource changes, binding, accessibility and native view callbacks keep their existing contracts. The scope covers application-generated invalidation requests. Existing platform paint callbacks can still execute. Do large asynchronous updates in bounded dispatcher batches. A disposing target releases the scope without requesting another layout.

The targeted instrumentation comparison issued 250 equivalent layout requests and 250 invalidations. The ordinary path delivered 250 of each. The nested update delivered one layout and one window invalidation. The tests also cover an existing manual suspension, a throwing mutation and a throwing layout-resuming callback.

A visible Software Form with a CollectionView, FlowLayoutPanel and focused text box passed 12 update cases at 96 DPI and after a synthetic change to 144 DPI. Eighty iterations produced one scoped root layout and 159–160 ordinary root layouts. The final pixels and text box focus were checked after each case. Controlled timing, physical mixed-display DPI and broader complex-control and native-host qualification remain open. [Issue #438](https://github.com/ProGraMajster/ModernFormsNext/issues/438)

The visible checks used `d1ce94958072ccb5e7fdc93f13ded5975d492a86`. The owner archive `2.0.0/independent-draft-qualification/183721a-20261210` contains the probe source and receipts under manifest SHA-256 `d3f9d871a546ab5a3da8da02e197ba19868b489fa1e8752090208e87ad9c3191`.

### S03-a property value precedence

Issue #194 specifies the existing value paths so new styling sources can attach to the same contracts. The framework chooses the effective value according to the property family and when it is read.

| Property family | Effective resolution | Clearing and composition |
| --- | --- | --- |
| Ordinary CLR property | The property's own getter, setter, default and validation define its persistent value. Data binding, a dynamic resource and a setter-based animation write through the same accessor. | A direct assignment takes effect immediately. A binding or resource that still owns a subscription can write again. Read the property's own contract for reset behavior. |
| Normal foreground and background colors | Base `Style` value, the nearest valid explicit `ParentStyle` value, then the theme color. `BackColor` and `ForeColor` delegate to the normal style. | Null in the style reveals the inherited or theme value. A control's visual parent does not implicitly replace the `ParentStyle` chain. |
| Visual-state color or metrics | Effective priority is Disabled, Pressed, Hover, Focused, Normal. Use the selected style and follow its actual `ParentStyle` chain. The default Pressed style inherits Hover. Focused and Disabled inherit Normal. The control type defines its Hover chain. | An active visual-state transition exposes temporary presentation values through `CurrentStyle`. The normal style and compatibility getters stay persistent. An unmatched state resolves immediately. Null resets to the next value in that chain. |
| Background and text brushes | An explicit `BackgroundBrush` or `TextBrush` is painted first. The current presentation style supplies an inherited brush next and supplies the color if no brush resolves. | Null on the explicit brush exposes the current state or transition brush. A color assigned through the compatibility setter leaves an explicit brush in place. |
| Font descriptors and size | Typeface and style use the nearest configured `TextFont` or low-level typeface. A nearer low-level typeface terminates inherited text effects. Font size resolves separately, taking an explicit `FontSize` before the same style's descriptor size, then continuing to parents and the theme. | Clear a local source to resume inheritance. A `TextFont` supplies underline and strikeout. An assigned typeface clears the local descriptor and supplies only the flags available from that typeface. |
| Padding and transforms | Presentation padding uses active-state padding, then the persistent CLR `Padding`. Visual opacity multiplies persistent opacity. Translation and rotation add to their persistent values. Scale multiplies persistent scale, visual-state scale and interaction scale. | Cancellation retires presentation overlays through the existing animation scheduler. Padding can trigger layout while the persistent CLR value remains unchanged. |
| Scoped resources | Control, nearest visual ancestors, containing window, application, then theme resources. Within a resource dictionary a local entry wins and the latest matching merged dictionary wins next. A present null value is found. | A dynamic resource writes the resolved value through a CLR setter. Unresolved keys restore the value captured when the reference was installed. Reparenting refreshes the lookup. Clear the resource reference to restore its captured value and detach notifications. |

Style cycles stop after each unique style has been inspected. This contract does not assign selector-level precedence. The selector work must specify the insertion point for each property family and preserve the documented CLR and resource semantics. Typed attached metadata in #174 uses a separate typed key on the existing property store, with explicit defaults and clear semantics. It has no implicit participation in style, resource, state or animation resolution.

Cross-family tests cover visual parent and style parent, a direct CLR assignment with an active dynamic resource, reparenting and clear, transition and explicit brush, state layout and transform composition, and independent font size and text effects. [Issue #194](https://github.com/ProGraMajster/ModernFormsNext/issues/194) · [Theme and resource design](../../architecture/decisions/ADR-Dynamic-Resources.md)

### S03-e selector precedence review

The accepted #194 contract records the value lookup already in production. Selector rules need a documented insertion point before #177 defines its public matching API. A first proposal is to resolve eligible unspecified persistent style fields from matching selectors before seeking inherited or default values. Explicit local values and current dynamic-resource writes retain their existing resolution. Selection among matching rules needs a stable order and specificity policy. Visual states and transitions use their existing paths until their selector interaction is qualified independently.

Exercise a type or class match on an unset persistent field, a local override and reset, dynamic-resource refresh, and reparenting onto a different inherited style. Trace the fields and controls invalidated by a single class change to verify that ordinary rematching stays local. Matching rules that target the same field need explicit specificity and tie-order fixtures once their precedence is agreed.

Use per-property-family tests for direct CLR assignment, shared styles, dynamic resources, reparenting, active states and transition snapshots. #179 uses explicit item binding through the existing CollectionView generator. [#177](https://github.com/ProGraMajster/ModernFormsNext/issues/177) · [#179](https://github.com/ProGraMajster/ModernFormsNext/pull/679)
