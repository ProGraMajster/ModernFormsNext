# Android Ganesh Vulkan framework qualification

S02-f6 · 2026-12-06 · [Draft PR #585](https://github.com/ProGraMajster/ModernFormsNext/pull/585)

## Integration and status

[#584](https://github.com/ProGraMajster/ModernFormsNext/pull/584) merged as §110ec2c951e0f70fb13128bbd576bbb74bd488ae§ after the required §build§ passed on owner-approved head §cfe0b6b623187523782d201115a41241c794103d§. It supplies the common Vulkan WSI and Windows Form baseline. [Required build](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/47674416248/job/146160795138) · [Windows S02-f5 report](MODERNFORMSNEXT-2.0.0-GANESH-VULKAN-FRAMEWORK.md) · [Integrated #583 WSI proof](MODERNFORMSNEXT-2.0.0-GANESH-VULKAN-PRESENTATION.md)

**Physical Android host evidence recorded. Final candidate qualification is partial.** NX769J passed the normal Form lifecycle and fourteen fault/policy processes on an earlier APK. A follow-up exercise exposed a crash on close from inside a borrowed frame. The revised candidate built and passed package alignment and selective tests. Its physical close and same-APK regression replay are pending device availability. Android remains Experimental. The production §vulkan-feasibility§ gate remains blocked.

## Android host and Vulkan ownership

The non-packable app uses the real §AndroidActivityHost§, §AndroidSkiaHostView§ and an explicitly selected Ganesh Vulkan target in a stock ModernFormsNext §Form§. The renderer is available only through the internal opt-in host factory. The usual Android provider still prefers OpenGL ES and the default application renderer remains Software. Vulkan uses the canonical §GpuRenderingBackend§, §IGpuRenderTarget§, §IWindowRenderSurface§, §IRenderFrame§ and §PaintEventArgs§ with the control tree's §SKCanvas§.

An opaque §TextureView§ is the producer's consumer within the existing sibling composition order. The Android input, accessibility and IME host stays above it, followed by native view peers. Framework popups remain above the main presentation and use the ordinary Software renderer in this fixture. A $null `ANativeWindow` handle, incompatible configuration or absent maintenance1 support fails through the normal rendering diagnostics. The drawable holds a `Surface` and the acquired `ANativeWindow` reference. When `onSurfaceTextureDestroyed` transfers responsibility to the target, the target releases the texture after Vulkan and its native window reference. [TextureView ownership contract](https://developer.android.com/reference/android/view/TextureView.SurfaceTextureListener)

The shared WSI session owns the device, swapchain, graphics queue and independent acquisition, graphics and presentation fences. One graphics/present family and one frame in flight are supported. Each frame borrows the WSI semaphore, checks both flush result fields and submit, and reads actual image state before WSI. A generation change cancels stale presentation. The usual frame path has no device-wide idle. A same-queue fence can establish graphics retirement for the Android exceptional path. Android retains at most one unresolved native session and deactivates Vulkan if independent retirement cannot be established. The app can continue under Software when permitted. Unproven retirement keeps the Vulkan surface, native window and borrowed synchronization rooted. No process termination is used by this Android path. Actual driver loss, fence timeouts and eventual release of quarantined work remain qualification blockers.

## Physical evidence from the earlier APK

REDMAGIC 9 Pro NX769J, Android 16 SDK 36, ARM64, Adreno 750, Vulkan API 1.3.128 and raw driver version `0x802FA02C`. The loaded libSkiaSharp native SHA-256 was `62696b86782cd1f577817c85668f82fbe25c96cf488eda452b56051a82d300d1`. The runtime assembly reported `4.159.0+cfa4c32a895edc253a6c5864a9fefcfc79b40934`. The installed and host APK hash matched `6a6daa48766a356e603c2ba932bddaddd17a24cd2add7428dc2bbdb6968ac96d`.

| Physical path | Recorded result |
| --- | --- |
| Real Form rendering and interaction | 26 presented frames. Correct composed markers, updated Label pixels, PictureBox and animated Panel pixels. Touch activated Button and TextBox. A touch drag scrolled the bounded CollectionView viewport. |
| IME and native composition | The actual soft keyboard became visible. Synthetic composing and commit calls exercised the real host InputConnection. NativeViewHost displayed a real Android peer above the TextureView with logical and native clipping; a passive framework popup composed above the main Form. |
| Lifecycle | A real extent change and both orientations reused the original device session. Zero extent and background suppressed presentation. Foreground restored image output. Activity recreation rebound the same Form and retained data across a replacement ANativeWindow. Two sessions retired all ten created swapchains. Six generations produced visible frames. |
| Software on and off | All fourteen processes passed initialization, acquire, checked submit after a completed flush, present after graphics submit, recreation, simulated surface loss and simulated device loss with both policies. Recovery was bounded. Software preserved TextBox state and focus and accepted further native clicks when permitted. |
| Validation | Vulkan and synchronization validation reported zero errors for the successful normal run and all fourteen fault processes. Pixel capture establishes compositor output. Measured physical scanout, actual device reset and production timeout recovery remain open. |
| Other device capability | The read-only Vulkan query on M2003J15SC / Mali-G52 did not list `VK_EXT_swapchain_maintenance1`. No app execution result is claimed for that device. |

## Close-in-draw investigation and candidate

The first close-in-draw experiment crashed because synchronous removal of a native sibling changed the child list during Android display-list traversal. Deferring native removal exposed a second ordering issue in which a queued peer cleanup could reach its already disposed parent. The candidate revokes the managed presentation, allows the borrowed frame to retire, and defers native hierarchy mutations until after drawing. Pending native peers remain tracked until their physical cleanup, which runs before the presentation root is disposed. Queued releases are idempotent. The fixture keeps the in-paint close assertion for the pending physical replay. Both crash logs are retained.

Implementation `d26678ed37a7232c522c9540e3bd1c5b14386e67` produced candidate APK SHA-256 `35887ddade9841401e5c520915c183a8f94b3d9657fbd17551db14e526514dcc`. The final package's SkiaSharp, HarfBuzzSharp, validation layer and assembly store ELF load segments and stored APK offsets met 16 KiB alignment. Android `zipalign -c -P 16 4` passed. Physical NX769J uses 4096-byte pages. A physical 16 KiB runtime is unqualified.

The final candidate built with zero warnings and errors. Selective Release runs passed **62 Android** and **19 NativeViewHost** tests. The dependent Windows Ganesh and Graphite Form fixtures rebuilt with no warnings or errors. The portable tests and Android build exercise the changed contract. The exact Android close fix requires physical execution. The APK at the recorded candidate hash and the physical receipts belong to different runs.

The [fixture instructions](../../../scripts/tests/fixtures/GpuQualification/Vulkan/Experimental/README.md#android-ganesh-vulkan-framework-qualification) describe the necessary APK and scenarios. The owner evidence store `2.0.0/S02-f6-android-ganesh-vulkan-framework/d26678ed37a7232c522c9540e3bd1c5b14386e67` contains the candidate APK, earlier runtime receipts, both crash logs and the packaging PoC. All 108 files matched `SHA256SUMS` with digest `f5ea229aea1fdcc442aed9d4246ee8fc413d2f66d6dbe6a85eb55dfcd047cd3b`.

## Distribution and next validation

Plan A remains the preferred official dependency once qualified upstream bindings ship. Plan B's local packages used the same managed pin `cfa4c32a895edc253a6c5864a9fefcfc79b40934` and native pin `9528003892307e6234e05b8c38ba99dc0e7bb39d` without a native rebuild. The Windows and Android native inputs matched the recorded stage receipts for each RID. Both upstream reports remain open. The local mixed restore demonstrates why a separate package ID needs an explicit compatibility and import policy. [Local distribution results](MODERNFORMSNEXT-2.0.0-SKIASHARP-EXPERIMENTAL-DISTRIBUTION.md#local-distribution-proof-of-concept) · [SkiaSharp #5977](https://github.com/mono/SkiaSharp/issues/5977) · [SkiaSharp #5988](https://github.com/mono/SkiaSharp/issues/5988)

Replay the candidate APK on NX769J with the in-paint close enabled, checking old frame retirement without presentation, child cleanup and zero validation errors. Repeat the fourteen fault processes on that same APK before accepting S02-f6 integration. Keep S02-f9 Graphite-specific work separate.

Proposed S02-f10 shares retirement and backpressure work between Ganesh and Graphite after S02-f6 review. Start with two bounded slots, a single live Canvas lease, nonblocking UI polling, coalesced invalidation and an at-most-one-retired-generation budget. Track acquisition and graphics fences per slot and the presentation dependency per image. Keep distinct engine retirement callbacks. Prove semaphore reuse, timeout handling, actual loss handling and retirement without maintenance1 where a safe contract is demonstrable. Keep #566, #570 and #571 independent. Plan S02-h and S03 using their own issue and baseline dependencies.
