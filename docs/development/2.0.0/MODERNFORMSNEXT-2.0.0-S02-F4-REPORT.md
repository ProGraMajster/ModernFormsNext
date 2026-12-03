# ModernFormsNext 2.0.0 S02-f4 Vulkan feasibility

## Integration and recommendation

[PR #568](https://github.com/ProGraMajster/ModernFormsNext/pull/568) integrated optional ANGLE/D3D11 into `develop/2.0.0` as `777b528978285209e086f9812c53d20b9b8d8289` after the required build passed for the owner-approved head `f8194ec7f91ae26a30c5c0d62e0dcbf9edf6ac4b`. [Required build](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/46708563699/job/142861504367) · [S02-f3 evidence](MODERNFORMSNEXT-2.0.0-S02-F3-REPORT.md)

**NO-GO — TECHNICAL BLOCKERS** for S02-f5 on Windows and S02-f6 on Android with the released public SkiaSharp 4.158.0 API. Both platforms passed hardware-backed Ganesh drawing on private images and reported real WSI surface capabilities. Both remain blocked on a supported Skia-to-Vulkan presentation handoff. The `vulkan-feasibility` gate requires separate platform decisions by the owner. Vulkan remains in the 2.0.0 scope on both platforms. [Draft PR #569](https://github.com/ProGraMajster/ModernFormsNext/pull/569) · [Required checks](https://github.com/ProGraMajster/ModernFormsNext/pull/569/checks)

## Exact SkiaSharp audit

Managed build revision `c332e46b6d5e127cc78a03807bd96300c3b6344e` pins native Skia `b4574ecb9b4292951c64ddce5619628fdaf0451d`. The shipped Win32 assets cover x64, x86, and ARM64. The Android package covers ARM64, ARM, x64, and x86. PE and ELF inventories of all seven assets contain the Ganesh Vulkan factory, Vulkan target wrapper, flush and submit, and the Graphite Vulkan factory. The build scripts enable Vulkan and Graphite. Native factories can return null on disabled builds or failed context creation. Actual execution establishes Ganesh Vulkan support on Windows x64 and Android ARM64 only. [Exact package](https://www.nuget.org/packages/SkiaSharp/4.158.0) · [Win32 build](https://github.com/mono/SkiaSharp/blob/c332e46b6d5e127cc78a03807bd96300c3b6344e/native/windows/build.cake) · [Android build](https://github.com/mono/SkiaSharp/blob/c332e46b6d5e127cc78a03807bd96300c3b6344e/native/android/build.cake)

| Boundary | 4.158.0 result |
| --- | --- |
| Context | `GRContext.CreateVulkan` takes `GRVkBackendContext` with instance, physical and logical device, queue, family, procedure resolver, enabled features and extensions. The native factory provides a default memory allocator when omitted. The fixture retains the resolver and extension context until Ganesh disposal. |
| Render target | `GRVkImageInfo` describes the starting layout, queue family, format, usage, sampling, and allocation. `GRBackendRenderTarget` and `SKSurface.Create` successfully wrap a private, device-local application image on both devices. |
| Acquire dependency | The managed Ganesh API has no supported wait method taking a Vulkan semaphore. A Vulkan same-queue initial wait or a diagnostic host wait could establish acquisition ordering in isolation. |
| End of render | Managed `Flush(SKSurface)` forwards an empty `GrFlushInfo` and the native overload uses `kNoAccess`. The wrapper cannot request `kPresent`, specify a mutable image state, signal a Vulkan semaphore, or query the current tracked layout and queue family of the wrapped image. There is no matching Ganesh C export in the audited assets. |
| Submission | Native submit returns success as a boolean. Managed `GRContext.Submit` returns void, with optional CPU wait. Completion of a blocking submit does not supply a presentable layout or proof that the presentation engine retired a wait semaphore. |
| Graphite | The Vulkan factory and backend texture APIs use a recorder and recording model. The exposed insert-recording descriptor carries recording, target and placement, with no acquire/release semaphore descriptors. A separate prototype would need to prove a supported presentation contract, compatibility and migration cost. |

[Managed Ganesh API](https://github.com/mono/SkiaSharp/blob/c332e46b6d5e127cc78a03807bd96300c3b6344e/binding/SkiaSharp/GRContext.cs) · [Native C bridge](https://github.com/mono/skia/blob/b4574ecb9b4292951c64ddce5619628fdaf0451d/src/c/gr_context.cpp) · [Native Ganesh synchronization](https://github.com/mono/skia/blob/b4574ecb9b4292951c64ddce5619628fdaf0451d/include/gpu/ganesh/GrDirectContext.h) · [Graphite descriptor](https://github.com/mono/SkiaSharp/blob/c332e46b6d5e127cc78a03807bd96300c3b6344e/binding/SkiaSharp/Generated/SKGraphiteInsertRecordingInfo.generated.cs)

## Vulkan binding and distribution audit

| Option | Assessment |
| --- | --- |
| SkiaSharp's public Vulkan context | Direct public bridge to Ganesh. The application supplies Vulkan object handles, feature and extension declarations, lifetime ownership and procedure dispatch. It does not create Vulkan or WSI objects. |
| `SkiaSharp.Vulkan.Silk.NET` 4.158.0 | Official matching adapter over Silk.NET 2.23.0. It adds typed handle and resolver conveniences. It uses the same Ganesh bridge and needs the same presentation API improvements. |
| `SkiaSharp.Vulkan.SharpVk` 4.158.0 and SharpVk 0.4.2 | Matching adapter available. The binding's latest stable line is older, targets .NET Standard 2.0, and would need separate extension, ABI and trimming/NativeAOT qualification. A typed adapter cannot extend the native Ganesh export set. |
| `Silk.NET.Vulkan` and `Silk.NET.Vulkan.Extensions.KHR` 2.23.0 | Selected for the fixtures. MIT, API generation through Vulkan 1.4.336, plain core and KHR packages, custom loader injection, and public Skia interop. Windows x64 JIT on .NET 10/11 and Android ARM64 JIT passed. Trimmed and NativeAOT deployment remain to qualify, including extension activation and managed callbacks. |
| `Vortice.Vulkan` 3.4.0 | Maintained MIT alternative with a NativeAOT-friendly binding design. Candidate if deployment size, AOT or dispatch constraints justify a comparison. The Android app-visible loader, Win32 WSI, x64/ARM64 ABI and callbacks need execution evidence for this project. |
| Handwritten interop | Restricted to platform window ownership calls such as `ANativeWindow_fromSurface`. Vulkan structs and WSI functions come from the selected binding. A separate native Skia bridge would require owner approval and coordinated binaries on every supported RID. |

The three direct/transitive Silk package archives total approximately 6.49 MiB before RID/TFM reduction, including multiple managed target assemblies. The restored graph also includes `Microsoft.Extensions.DependencyModel` and `Microsoft.DotNet.PlatformAbstractions`. Measure deployed size before selecting production bindings. Windows loads `vulkan-1.dll` by absolute Windows system path with System32 search. Android loads the platform `libvulkan.so` in the app-visible loader namespace. The Vulkan loader, driver, native validation layers, and Silk.NET dependencies have no new production package reference. Practical production distribution requires a supported public SkiaSharp bridge, unchanged stable package provenance, app deployment checks, and RID-specific review. [SkiaSharp Silk adapter](https://www.nuget.org/packages/SkiaSharp.Vulkan.Silk.NET/4.158.0) · [SharpVk adapter](https://www.nuget.org/packages/SkiaSharp.Vulkan.SharpVk/4.158.0) · [Silk.NET release and license](https://github.com/dotnet/Silk.NET/releases/tag/v2.23.0) · [Vortice package](https://www.nuget.org/packages/Vortice.Vulkan/3.4.0)

## Physical probe results

The shared fixture uses the existing versioned cards scene and an offscreen emoji marker. On each device it creates a real Vulkan instance, rejects software/CPU candidates, selects a physical graphics family with presentation support, creates a logical device and queue, and runs two Ganesh paths. The first path reads the marker from an internally allocated GPU surface and verifies a texture-backed snapshot. The second wraps a private application-owned RGBA `VkImage` and verifies the marker on that target. PNG inspection confirmed geometry, text, color emoji, image, gradients, clipping and alpha blending. Both image paths use one queue under the fixture's UI owner. The WSI probes create and query `VkSurfaceKHR` separately. No swapchain image is acquired or presented. [Fixture source and commands](../../../scripts/tests/fixtures/GpuQualification/Vulkan/README.md)

| Physical host | Ganesh and Vulkan | Surface capabilities | Observed lifecycle |
| --- | --- | --- | --- |
| Windows x64, RTX 5090 | Vulkan 1.4.357, NVIDIA 621.47, PCI `10DE:2B85`, graphics/present family 0. GPU drawing and borrowed image verified under .NET 10.0.15 and .NET 11.0.0 with the same assembly. | Hidden Win32 HWND. `VK_KHR_swapchain` available, RGBA/BGRA formats. FIFO, FIFO_RELAXED, MAILBOX, IMMEDIATE, FIFO_LATEST_READY_EXT enumerated. Availability is per surface and additional features must be enabled before use. | Several process lifetimes create and destroy WSI, device, and private images. Visible resize/DPI and swapchain recreation remain unexecuted. |
| NX769J, Android 16 ARM64, 4 KiB, Adreno 750 | Vulkan 1.3.128, driver raw version `2150604844`, PCI-style identity `5143:43051401`, family 0. GPU drawing and borrowed image verified using the released ARM64 Skia asset. | SurfaceView and balanced `ANativeWindow` retain/release. `VK_KHR_swapchain` available, RGBA surface format and FIFO, MAILBOX, SHARED_DEMAND_REFRESH, SHARED_CONTINUOUS_REFRESH enumerated. | Portrait 1116×2480, Activity recreation, background surface destruction, and restored foreground surface verified across three generations. Separate app-requested landscape run 2480×1116. These exercise surface acquisition and cleanup, without pending presentation work. |

Khronos validation ran separately from the normal probes. The Windows loader confirmed the app-local nightly layer at source revision `c7e31178c0cf9b7ab0bf0f89f43bde9e5500626b`, with synchronization validation requested through the process environment. The Android loader confirmed the app-local SDK 1.4.363.1 layer in a separate landscape run. The captured diagnostic channels reported no VUID or validation error for either executed private-image path. An initial Windows attempt correctly failed with `VK_ERROR_LAYER_NOT_PRESENT` before the portable layer was supplied. The actual swapchain, present, and in-flight loss paths still need validation. [Khronos Validation Layers](https://github.com/KhronosGroup/Vulkan-ValidationLayers/releases)

## Supported synchronization required for presentation

Start with one graphics/present queue family and a known swapchain format. Each Vulkan surface owns its generation and native window, and the swapchain owns its images. The backend owns image views, wrapped targets, and per-image present semaphores. The framework continues to borrow a single-frame Skia canvas. Queue submissions and retirement stay on the owning UI thread.

1. Acquire with a binary semaphore and respect the returned image index and generation. Handle timeout or out-of-date without leasing a target. Wait before the first image access using a supported Skia wait or an explicitly ordered Vulkan submit with documented memory scope.
2. Start the Skia lease with the actual layout and queue family. A discarded first image can start undefined, while a reacquired image must agree with the recorded native state. Multiple queue families require explicit ownership transfers or a verified concurrent sharing policy.
3. Draw on the existing Ganesh canvas. Flush for presentation with a documented final `PRESENT_SRC_KHR` transition, correct queue ownership, and an initialized signal semaphore. Verify flush and submission results before presenting.
4. Present the same image and generation after its render-complete semaphore. The present call records an enqueue boundary. Correlate compositor timing separately through #338. Use timestamp queries only on supported queues and apply the observed valid bits and period. The current devices reported timer capabilities, without captured GPU timestamps.
5. Protect frame-slot reuse with render completion. Reuse an image's present semaphore only after the presentation wait has completed, established by reacquire plus the acquire wait for that image or a supported present fence. Retire a complete old swapchain generation after both graphics and presentation dependency proof. A bounded present-fence path is preferred where `VK_KHR_swapchain_maintenance1` or `VK_EXT_swapchain_maintenance1` is available. If absent, qualify a conservative Khronos-style deferred retirement path before supporting recreation or shutdown. Per-frame device or queue idle waits are outside the target design.

The 4.158.0 handoff fails at the final layout and ownership step even if acquire were synchronized by the application. Explicit waits solve ordering within Vulkan. They cannot reveal the layout Skia selected or persuade Ganesh to emit a sanctioned release transition. A guessed old layout or an idle wait after a plain flush would leave the ownership contract unverified. Accordingly the probe uses a blocking Skia drain for private image lifetime only. [Khronos semaphore reuse](https://docs.vulkan.org/guide/latest/swapchain_semaphore_reuse.html) · [Swapchain generation example](https://docs.vulkan.org/samples/latest/samples/api/swapchain_recreation/README.html) · [Present fence](https://docs.vulkan.org/refpages/latest/refpages/source/VkSwapchainPresentFenceInfoKHR.html)

## Architecture, failures, and fallback

A future shared Vulkan implementation may negotiate instance/device support, choose compatible queues, account for owned memory and queue transfers, and implement bounded image/generation retirement. Win32 WSI belongs to an isolated child HWND under the established NativeViewHost ordering, with surface sizing in device pixels and fallback on the original top-level HWND. Android can obtain its `ANativeWindow` from the existing TextureView route if the Android producer contract and NativeViewHost composition pass. The fixture's SurfaceView creates a separately composed layer. Its success establishes Android WSI, with clipping, popup stacking, z-order, and input yet to qualify against `AndroidActivityHost`. Keep one producer per native surface and release the Android native reference after Vulkan retires the surface.

For future integration, handle `VK_ERROR_OUT_OF_DATE_KHR` and repeated `VK_SUBOPTIMAL_KHR` through bounded generation replacement, suspending at zero extent or minimization. Retire and recreate `VkSurfaceKHR` after `VK_ERROR_SURFACE_LOST_KHR`, with a new window attachment if needed. Treat `VK_ERROR_DEVICE_LOST` as device-wide, revoke leases, stop new submits, abandon Ganesh, and permit bounded reinitialization with a fresh device. Preserve typed diagnostics for missing loader, extensions, format and memory failures. For terminal failures retire hardware when safe and request a full software repaint only under the existing fallback policy. The production resolver, default renderer, render thread policy, and public API are unchanged. Device-loss, resize/DPI, pending-present close and fallback from a live swapchain require later qualification.

## Performance and validation evidence

These observations are startup-stage diagnostic wall times on an offscreen scene. First verified readback includes draw submission and synchronization. The repeated Android Activity observations reuse the process. Cache bytes are the Ganesh resource cache, with no claim about total VRAM. A full comparison with Software/WGL/ANGLE on Windows and Software/EGL on Android requires matching workloads, image output and equivalent presentation stages. No warmed frame distribution or GPU execution sample was fabricated.

| Observation | Initialization (ms) | First verified readback (ms) |
| --- | ---: | ---: |
| Windows .NET 10 fresh process | 212.92 | 22.55 |
| Windows .NET 11 fresh process | 198.86 | 29.57 |
| Android portrait, first process generation | 125.08 | 66.32 |
| Android portrait, recreated Activity | 12.65 | 43.85 |
| Android portrait, foreground surface restored | 8.85 | 41.95 |

Each reported device captured a 14,934,016 byte Ganesh cache after this scene. The sample counts and blocking readback preclude performance or runtime rankings. The benchmark registry retains the normal and validation samples. The required hosted job remains the gate for the PR. Local Release fixture builds passed with zero warnings and errors. The selective wrapper ran `RenderingBackendTests` and reported 29 passed. The local full suite was outside this scope. [Benchmark program](PERFORMANCE-BENCHMARKS.md) · [Machine-readable results](performance-benchmarks.json)

### Shared GPU investigation proposals

The S02-f3 matched production observations remain Software / WGL / ANGLE. [Original measurements](MODERNFORMSNEXT-2.0.0-S02-F3-REPORT.md#matched-windows-performance-comparison)

| Metric | Software | WGL | ANGLE |
| --- | ---: | ---: | ---: |
| Startup first paint (ms) | 275.90 | 428.21 | 450.03 |
| Resize Private Bytes (MiB) | 28.91 | 199.57 | 343.93 |
| Resize native paints | 96 | 192 | 192 |
| CollectionView native paint p99 (ms) | 4.74 | 5.55 | 5.14 |
| Animation process CPU (ms) | 554.69 | 726.56 | 398.44 |
| Animation managed allocations (MiB) | 0.74 | 0.25 | 0.25 |

**Extend #566 with the ANGLE control.** The current WGL issue already owns Windows duplicate paint, per-window context and native memory attribution. Add equivalent Win32 WGL/ANGLE traces to the same investigation. Record parent HWND and child expose IDs, resource generations, soft GPU cache limits, upload counters, steady-state memory, peak resize memory, and post-idle retirement. Repeated high Private Bytes is an observation. Verify unbounded growth or retained objects before qualifying a leak. Keep compositor correlation in #338. [#566](https://github.com/ProGraMajster/ModernFormsNext/issues/566) · [#338](https://github.com/ProGraMajster/ModernFormsNext/issues/338)

**Proposed issue — Attribute shared GPU cache and texture-upload costs.** Use #114 workloads and #58 counters for identical invalidation, small damage, text/image changes, and collection scroll on WGL, ANGLE, and EGL. Record CPU-backed cache hit, miss and regeneration costs, texture upload counts and bytes, Ganesh resource reuse, GPU-backed candidate cache bytes, and per-frame paint counts. Capture cold, warm, and post-retirement resources. Acceptance is a verified attribution with pixel parity and a bounded resource budget before proposing a cache change. Add all accepted Vulkan paths to final S02-g1 validation. Keep Windows-specific startup and resize root causes in #566.

**Proposed issue — Attribute Android EGL surface reuse and memory retention.** Repeat native resize, orientation, background transitions, and window/Activity recreation on physical Android. Correlate Activity and drawable generations, texture and context lifetimes, native PSS, discard/recreate counts, transfer timings, UI scheduling and EGL swap waits. Seek compositor tokens through #338 and preserve #538 for broad device qualification. Acceptance is a reproducible explanation of peaks versus retained resources and a bounded reuse candidate with native view/popup correctness. Physical-device compatibility and Vulkan later qualify separately. [#58](https://github.com/ProGraMajster/ModernFormsNext/issues/58) · [#114](https://github.com/ProGraMajster/ModernFormsNext/issues/114) · [#538](https://github.com/ProGraMajster/ModernFormsNext/issues/538)

## Gate decision

The preferred route is a public SkiaSharp upstream change for external semaphore wait/signal, final Vulkan mutable image state or explicit present flush, and observable flush/submit outcomes, released as a matched managed/native stable build. This adds upstream review and release timing plus Win32 and Android ABI and hardware qualification. Re-audit a newer stable package when the required surface exists. A separately approved narrow native bridge or a maintained fork could shorten dependency lead time, with ownership for synchronized source/native versions, security updates, ABI, licensing, RID build matrix and distribution. That route requires separate approval before implementation. Graphite is research with a wider recording, caching, and integration cost. None establishes a safe 4.158.0 presentation path today.

Approve a supported interop strategy before either production integration. The current report passes private Ganesh and WSI capability evidence on each platform. The full present, ownership, retirement, lifecycle and software fallback matrix blocks both platform decisions. #46, #338, and #566 remain open. S02-g2 requires #566, and final shared optimization must cover every accepted Vulkan backend. [Gate definition](implementation-plan.json) · [GPU dependencies](DEPENDENCY-GRAPH.md#proposed-gpu-substeps)

## Evidence receipt

The prototype commit is `711fe8a0a43f087e514c91585e9cb7a12425239e`. Owner store `2.0.0/S02-f4/711fe8a0a43f087e514c91585e9cb7a12425239e` contains 68 verified files. Manifest `SHA256SUMS` SHA-256 is `b401f093235e0c1e83605b81e3b7c33050a60c938e07c25578e299d7905fa980`. It includes exact native asset inventories, driver and layer receipts, filtered fixture logs, offscreen PNGs, and selective test evidence. The Android qualification APK SHA-256 is `9cdbe54485064a497919769c5fb83d45212ed50954b9af27dbd1ee964f34e409`. Prior S02 benchmark entries are retained.
