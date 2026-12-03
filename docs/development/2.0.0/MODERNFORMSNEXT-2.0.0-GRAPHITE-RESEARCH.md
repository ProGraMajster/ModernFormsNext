# ModernFormsNext 2.0.0 — Graphite rendering research

**Proposed experimental engine for 2.0.0.** The released Windows x64 and Android ARM64 binaries execute Graphite Vulkan offscreen. With a recorder image provider, the fixture renders the tested text, emoji, RichTextKit and CPU images. Presentation remains blocked on a supported public contract and separate hardware qualification. Ganesh remains supported for WGL, GLES and ANGLE. Software remains the default. [Vulkan interop strategy](MODERNFORMSNEXT-2.0.0-VULKAN-INTEROP-STRATEGY.md)

## Graphite release API and native coverage

| Exact release | Managed revision | Native Skia pin |
| --- | --- | --- |
| [4.158.0](https://github.com/mono/SkiaSharp/releases/tag/v4.158.0) | `c332e46b6d5e127cc78a03807bd96300c3b6344e` | `b4574ecb9b4292951c64ddce5619628fdaf0451d` |
| [4.159.0](https://github.com/mono/SkiaSharp/releases/tag/v4.159.0) | `ba5e49b756852a9038d9cec881b4f02f90a954f9` | `b2cfee470d3dd16c94fdc84e68184795aead852e` |

| Area | Public 4.158.0 and 4.159.0 | Native state and qualification limit |
| --- | --- | --- |
| `SKGraphiteContext`, `SKGraphiteVkBackendContext` | Create Vulkan from borrowed instance, device, graphics queue and procedure resolver. Dispatchable handles use pointer width. The context retains its resolver delegate. `IsBackendAvailable`, `Backend`, `IsDeviceLost` and `MaxTextureSize` are public. | Availability is a build flag. Context creation must also pass on the target device. The native factory builds its default VMA allocator with `ThreadSafe::kNo` in the stable releases. The managed creation contract omits native extension/feature descriptors and custom allocator control. |
| `SKGraphiteContextOptions`, budgets and cleanup | Options cover correctness workarounds, internal MSAA count, GPU budget, ordered recordings and backend labels. `CreateRecorder` takes a recorder budget. `CurrentBudgetedBytes`, `MaxBudgetedBytes`, `PerformDeferredCleanup` and `FreeGpuResources` expose context controls. | These are Skia cache controls. Track recorder, allocator, driver and process memory separately. Device-loss status indicates a terminal condition that needs a fresh resource graph and path-specific fallback. Actual device loss and recovery remain unqualified. |
| `SKGraphiteRecorder`, `SKGraphiteRecording` | A recorder owns its surface and canvas recording path. `Snap` creates a disposable recording. The same context inserts and submits it. A recorder can take an image provider and release callback for its cache state. | Native Graphite has separate recorder ownership and resource providers, with context-wide resource sharing. Per-recorder single ownership, ordering constraints and allocator synchronization must hold. The stable Vulkan allocator limits the current prototype to serial use. |
| `SKGraphiteBackendTexture` | Allocate a texture with a recorder or wrap an externally owned image. The Vulkan wrap overload accepts image layout and queue family as initial state, and takes `IntPtr` for `VkImage`. `SKSurface.Create` can observe when Skia releases the wrapped texture view. | A 32-bit pointer can truncate a non-dispatchable Vulkan handle. Caller-owned images stay alive until actual GPU and presentation retirement. A texture wrapper release callback alone supplies no presentation proof. |
| `SKGraphiteInsertRecordingInfo` | Contains recording, optional target, translation and clip. `InsertRecording` reports a status. | Native `InsertRecordingInfo` also carries external waits, signals, mutable texture state and finished callback. The stable C shim translates only the public fields. A swapchain handoff needs the additional contract and layout/queue evidence. |
| `SKGraphiteSubmitInfo`, readback | `Submit` returns Boolean success and takes synchronization/frame-boundary options. `RequestReadPixels` delivers callback-scoped data and `CheckAsyncWorkCompletion` drives completion. Copy pixels inside the callback. | For the fixture, `Submit(Sync = true)` drains private rendering and readback. The Graphite surface's ordinary synchronous `ReadPixels` path cannot substitute for this. Capture paths and any promise/image sharing need engine-aware lifetime and transfer rules. |

Across the two audited NuGet releases, all seven Win32 and Android native assets per version include the offscreen Graphite entry points. Inventory covered Windows x64/x86/ARM64 and Android ARM64/ARM/x64/x86. `sk_graphite_context_insert_recording` is present, and the proposed extended insertion export is absent. Factory signatures and export presence alone do not prove a backend is compiled in. `IsBackendAvailable` tests the selected binary, followed by device creation and concrete proof. The runtime execution below covers Windows x64 and Android ARM64. [4.158.0 managed API](https://github.com/mono/SkiaSharp/tree/c332e46b6d5e127cc78a03807bd96300c3b6344e/binding/SkiaSharp/Gpu/Graphite) · [4.159.0 managed API](https://github.com/mono/SkiaSharp/tree/ba5e49b756852a9038d9cec881b4f02f90a954f9/binding/SkiaSharp/Gpu/Graphite) · [Native Vulkan factory](https://github.com/mono/skia/blob/b2cfee470d3dd16c94fdc84e68184795aead852e/src/c/sk_graphite_vulkan.cpp) · [Native recording contract](https://github.com/mono/skia/blob/b2cfee470d3dd16c94fdc84e68184795aead852e/include/gpu/graphite/GraphiteTypes.h)

## Offscreen protocol and observations

The S02-f4 fixture reuses the Vulkan loader, physical-device and graphics-family selection, lifetime ownership and platform capability queries. It executes the versioned `s02-graphite-canvas-v1` workload, a 512 × 512 diagnostic scene extending the existing 32-card qualification scene. The paired Raster, plain Graphite recorder, and Graphite recorder with `SKGraphiteImageCache` receive the same draw commands. The harness records initialization and submit/readback boundaries using the PerformanceLab convention of identifying the workload, engine and device and retaining raw evidence. The test only measures private rendering. The samples have a fixed order and are diagnostic rather than a timed engine comparison.

Each Graphite renderer created a Vulkan context and recorder, drew with `SKCanvas`, checked `Snap` and `InsertRecording`, checked `Submit`, then copied async readback pixels. After surfaces and recorder scopes ended, the context ran deferred cleanup and freed cached GPU resources. The comparisons use maximum absolute RGBA-channel difference against each platform's own raster result. The threshold of 16 identifies differences to inspect. It does not redefine pixel equality.

| Area | Default recorder | Recorder with public image provider |
| --- | --- | --- |
| Encoded image sample | All 868 sampled pixels differed by more than 16. Native warnings recorded dropped image draws. | Exact, 868 of 868. |
| CPU-backed control bitmap sample | 2,160 of 2,257 differed by more than 16. | Exact, 2,257 of 2,257. |
| Direct text, emoji and RichTextKit | Maximum channel delta was 1 or less. | Maximum channel delta was 1 or less. Shaped text includes Polish, Arabic and emoji, with visibly different system emoji between platforms. |
| Gradient cards, clipped text and paths | 33,280 of 145,600 card-area pixels differed by more than 16. | 512 of 145,600 differed by more than 16, maximum 43. The same 512 pixels account for all above-threshold differences in the 262,144-pixel capture. |
| Blur effect | Maximum channel delta was 6 on Windows and 7 on Android. | Same bounds. |

These region counts repeated on both released versions and both devices. Inspected uploaded 4.159.0 captures show the expected card content, text, emoji, bitmap and blur. Presence and compatible behavior in these areas is established. The card region still has measurable differences and larger framework and text matrices remain open. [Fixture instructions](../../../scripts/tests/fixtures/GpuQualification/Vulkan/README.md)

| Device | Runs | Context budgeted bytes after provider readback → after cleanup |
| --- | --- | ---: |
| RTX 5090, Windows x64, NVIDIA 621.47 | 4.158.0 and 4.159.0. Additional run of each with Khronos validation enabled. | 9,533,868 → 6,572 |
| NX769J, Android 16 ARM64, Adreno 750 | 4.158.0 and 4.159.0 on the physical phone. | 1,141,164 → 6,572 |

All runs used a 32 MiB context budget and recorder budget. The Windows layer runs produced no captured Vulkan validation errors. The test uses a Vulkan 1.1 fixture context and Skia reported `VK_KHR_driver_properties` unavailable in this configuration. Record the enabled extension and feature contract when qualifying a production device. The private-frame cleanup results concern Skia's context counters. They leave native memory, total VRAM, repeated resource retention, external texture retirement, and Android validation-layer coverage open. A reported `IsDeviceLost = false` confirms healthy observed runs. Swapchain presentation, resize in-flight retirement and device loss injection were outside the offscreen test.

Evidence identifies fixture source `40a6705e70299204814b09a460e68eebab941980`. Owner receipt `2.0.0/S02-vulkan-interop/40a6705e70299204814b09a460e68eebab941980` retains builds, exact runtime and exported API audits, six Graphite runs with pixels, and signed APK hashes. It contains 85 verified files. `SHA256SUMS` SHA-256 is `0690ebf85982bdc36b23385874c453fe56380cf51e9026fdd27fedb8a2ad9cbf`. The [benchmark program](PERFORMANCE-BENCHMARKS.md) remains the protocol for later matched real-application startup, latency, memory, frame-time and presentation comparisons.

## Architecture comparison and proposed API

| Concern | Raster | Ganesh | Graphite |
| --- | --- | --- | --- |
| Frame path | Owned CPU backing and existing software presentation | Draw into a surface bound to the hardware context, flush and submit, then present | Draw on the recorder-owned canvas, snap, insert and submit, then present after the qualified explicit handoff |
| Current ModernFormsNext use | Default, existing fallback | WGL and ANGLE on Windows, EGL/GLES on Android | Isolated offscreen research |
| CPU images and text | Existing buffer, image and font behavior | Existing Skia uploads, caches and text semantics | Recorder image provider for CPU/encoded images, explicit retention and budget, cross-engine parity required for blur, text, clip, blend and captures |
| Frame/thread ownership | UI thread | UI thread and backend-owned GPU target | Start with UI-thread recording and serialized context operations. Independently owned recorders may be investigated after allocator and ordering guarantees are qualified. |

The rendering seam stays `WindowBase → IWindowRenderSurface → IRenderFrame`. The frame supplies one borrowed canvas. Proposed Graphite engine internals acquire a recorder and private or wrapped target according to the same window and device generation. End-of-frame completes the recording and platform handoff before disposing generation-owned views. Windows and Android share eligible Vulkan device, synchronization and resource-generation infrastructure while owning their own window surfaces and lifecycle. The same controls still use the same layout, input and paint traversal.

The current `Control.GetBackBuffer` allocates a CPU-owned `SKBitmap` in platform color format. This path and encoded images need a Graphite upload/cache policy. Associate textures with their device and engine and invalidate by CPU content revision, DPI and backing generation. Audit immutable image transfers, texture cache hits across frames, text measurement/layout, current subpixel RichTextKit draws, gradient text layers using `SrcIn`, picture/image filters, and screenshot/readback call sites. Give any GPU-backed cache an eviction policy and retire on resize and device loss. Run real ControlGallery and TestHost parity with clipped, overlapping and native child views before supporting it in production. The fixture establishes coverage for its sample operations, and gradient text layers, selection, all blend modes, and framework control lifecycle remain to qualify.

The following is a proposal for a separately approved implementation:

```csharp
public enum HardwareRenderingEngine
{
    Auto,
    Ganesh,
    Graphite
}

Application.ConfigureRendering(new RenderingOptions
{
    Mode = RenderingMode.Hardware,
    HardwareEngine = HardwareRenderingEngine.Graphite,
    HardwareBackend = HardwareRenderingBackend.Vulkan,
    FallbackPolicy = RenderingFallbackPolicy.Software
});
```

| Mode | Engine | Backend | Proposed resolution |
| --- | --- | --- | --- |
| `Auto` or `Software` | `Auto` | `Auto` | Existing software. Existing fallback policy is unused. |
| `Auto` or `Software` | Explicit engine or backend | Any remaining combination | Reject contradictory configuration at startup. |
| `Hardware` | `Auto` or `Ganesh` | `Auto` | Existing WGL/GLES by platform. |
| `Hardware` | `Auto` or `Ganesh` | WGL, GLES, ANGLE | Use the requested supported technology for the platform. |
| `Hardware` | `Auto` or `Ganesh` | Vulkan | Eligible only when that platform and its Ganesh handoff pass qualification. |
| `Hardware` | `Graphite` | Vulkan | Consider as explicitly experimental only after Graphite Vulkan qualification and owner approval. |
| `Hardware` | `Graphite` | `Auto`, WGL, GLES, ANGLE | Reject as an unsupported pairing. Require explicit experimental technology selection. |

Keep early configuration errors distinct from runtime unavailability. Diagnostics would add requested and active hardware engine to technology and mode. Software leaves the active hardware engine absent. Runtime records should identify missing package/driver capability, failed context, failed insertion or submit, and device loss through stable reason codes. An authorized software fallback starts a new raster frame with its reason. Engine changes between Ganesh and Graphite require an explicit request. Preserve the existing legacy mode projection and conflicts. The proposed public types and values require separate acceptance.

### Parallel recording and platform options

A later experiment can snapshot immutable draw commands and resource revisions on the UI thread, assign each worker its own recorder/provider and hand completed recordings back in an ordered queue. Workers cannot traverse live controls, mutate layout or input, use an active canvas owned by a different recorder, or access UI-owned font/cache state without a documented lifetime and thread contract. Context insertion, queue submission and Vulkan presentation stay owned by the platform. Native `RequireOrderedRecordings`, recording order and shareability, resource allocator synchronization, and retired frame generations need stress tests. Released Vulkan binds the default allocator with thread safety disabled. The proposed native patch enables it, which does not establish full framework thread safety. The initial prototype uses the existing UI-thread contract and needs no Render Thread.

| Candidate | Verified evidence and next gate |
| --- | --- |
| Windows Vulkan | Released assets on RTX 5090 execute offscreen. Require fully supported acquisition, final state and synchronization, multiple present modes, resize/DPI and native view qualification. |
| Android Vulkan | Released assets on Adreno 750 execute offscreen. Require safe lifecycle/producer ownership, orientation and swapchain generations, real composition, licensing and device compatibility. |
| Linux Vulkan | Tagged Linux build scripts enable Vulkan and Graphite. Inspect exact target package variations and loader resolution, then qualify actual Wayland/X11 WSI and drivers in a separately approved scope. No Linux hardware execution was done. |
| Apple Metal | Tagged macOS build scripts enable Metal and Graphite. Managed factories exist and upstream Metal view work includes #5807. Package and asset execution for the relevant Apple TFMs, presentation and fallback are separate from Windows/Android Vulkan. |
| Dawn/WebGPU | Public managed factory, build-conditional native backend, and different asynchronous submission rules. Establish exact package provenance and available platforms first. Keep Dawn and WebGPU as a separate experiment. |

[Linux build](https://github.com/mono/SkiaSharp/blob/ba5e49b756852a9038d9cec881b4f02f90a954f9/native/linux/build.cake) · [macOS build](https://github.com/mono/SkiaSharp/blob/ba5e49b756852a9038d9cec881b4f02f90a954f9/native/macos/build.cake) · [Native recorder](https://github.com/mono/skia/blob/b2cfee470d3dd16c94fdc84e68184795aead852e/include/gpu/graphite/Recorder.h)

## Presentation path and issue proposal

[SkiaSharp #3962](https://github.com/mono/SkiaSharp/issues/3962) tracks Graphite generally, and [#4721](https://github.com/mono/SkiaSharp/issues/4721) tracks views. The open [#4729](https://github.com/mono/SkiaSharp/pull/4729) and [mono/skia #345](https://github.com/mono/skia/pull/345) expose a broad Graphite presentation layer with deferred targets. The open [#5810](https://github.com/mono/SkiaSharp/pull/5810) and [mono/skia #466](https://github.com/mono/skia/pull/466) use a descriptor for waits/signals, target state and completion. They fix full-width image and semaphore handles and support state transitions after the recording. With checked insertion/submit and proven GPU and present retirement, these primitives can address the Graphite boundary. They do not change the Ganesh release API. Contribute physical feedback to the existing Graphite work after approval. Keep the narrow Ganesh proposal independent, with full validation on both approved platforms. Local native patches would require one matched distribution and ongoing maintenance. [Contribution and alternatives](MODERNFORMSNEXT-2.0.0-VULKAN-INTEROP-STRATEGY.md#upstream-contribution-package)

A repository issue search found no dedicated Graphite implementation issue. Existing [#46](https://github.com/ProGraMajster/ModernFormsNext/issues/46) covers GPU scope, [#338](https://github.com/ProGraMajster/ModernFormsNext/issues/338) covers presentation, and [#419](https://github.com/ProGraMajster/ModernFormsNext/issues/419) covers the SkiaSharp migration. Proposed new issue body for owner review:

> **[Rendering] Qualify an experimental Graphite engine for Vulkan**
>
> ModernFormsNext 2.0.0 should allow explicit Graphite Vulkan selection on qualified Windows and Android configurations alongside raster and existing Ganesh backends. Reuse the current frame lease, control paint, layout, input, and platform host infrastructure. The repository fixture qualifies the released versions offscreen and demonstrates the image-provider requirement for ordinary control bitmaps and encoded images.
>
> **Dependencies and acceptance**
>
> - Identify a supported matching managed/native release with full-width handles, acquire/render semaphore insertion, final image state, checked insert and submit, and completion suitable for safe retirement.
> - Pass a physical presentation and synchronization qualification on RTX 5090 and Adreno 750, then validate the accepted hardware coverage and driver matrix with software fallback. Use correlated acquired image and generation identifiers, pixels, resize/DPI/orientation, popup and native-view airspace, device loss, and safe retirement.
> - Prove text, RichTextKit, emoji, CPU-backed control caches, image effects, readback and color/clip parity with real application scenes. Verify working set and per-engine resource budgets, pressure and release over repeated use.
> - Propose opt-in mode, engine, technology and fallback configuration and requested/active diagnostics for review. Keep current Ganesh and default Software. Compare startup, CPU/GPU, memory, allocations, frame pacing and reliable presentation using versioned PerformanceLab workloads before making performance claims.
> - Coordinate with #46, #338 and #570 and the upstream Graphite stack. Keep Linux/Apple investigation, Dawn/WebGPU, and worker recording as separately qualified candidates. Present an experimental engine only after owner acceptance.

This proposal can proceed in parallel with #566, early S02-g1, and independent S02-h and S03 work. The Vulkan feasibility gate and final qualification of the approved scope remain the release conditions. [Proposed GPU dependencies](DEPENDENCY-GRAPH.md#proposed-gpu-substeps)
