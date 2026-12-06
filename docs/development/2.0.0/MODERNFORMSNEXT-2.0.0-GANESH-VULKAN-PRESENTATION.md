# Ganesh Vulkan presentation qualification

S02-f4b, 2026-12-05. The unified experimental pair passed Ganesh Vulkan on a real Windows HWND and the five other planned Windows renderer smoke cases. Production Vulkan still requires a supported binding and a broader platform and device matrix.

[#582](https://github.com/ProGraMajster/ModernFormsNext/pull/582) merged on its approved head `5697411cf465a445188755529fe549d5e2aeda7c` after the [required build](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/47559040173/job/145795826455). The integration base is `790ba7dc8e46febc38eb30976294114e3c2d95d6`. The accepted Direct3D Form results preserve simulated loss, actual removal and DRED as separate evidence. [Direct3D Form report](MODERNFORMSNEXT-2.0.0-DIRECT3D12-FRAMEWORK.md)

## Exact source and assets

| Input | Revision or SHA-256 |
| --- | --- |
| Managed baseline | `58b5ae4d17cc995b35a4596d8e99bd920baeb41c` |
| Native baseline | `324024938fc25799c3eb57f9665106c1d96a1a6f` |
| Prior qualified Direct3D managed / native | `2902fc0708df6ea9fa88e4d735233f6229caf6dd` / `ed0e77d69fa1feb2672f5776085f4e7f2f37d1a4` |
| Unified managed / native | `cfa4c32a895edc253a6c5864a9fefcfc79b40934` / `9528003892307e6234e05b8c38ba99dc0e7bb39d` |
| Input managed assembly | `efb2b1956a41f4588d74adcc40705083e4530725aeed8e69793729802a6d72f1` |
| Windows x64 native | `e70758f087da790b60cd8ad5778acfcc082df492d48517375d2d2bad544bede9` |
| Android ARM64 native | `62696b86782cd1f577817c85668f82fbe25c96cf488eda452b56051a82d300d1` |

The previous source checkouts and GN/Ninja outputs were reused incrementally. The managed gitlink matches the native pin. Exact source trees were reconstructed from both original baselines plus the checked-in patches. Previous qualified pairs and native images are retained with their own receipts. The released production dependency is still SkiaSharp 4.158.1 and HarfBuzzSharp 15.0.0.1. [Patch series](../../../scripts/tests/fixtures/GpuQualification/Vulkan/Experimental/Interop/README.md) · [Distribution proposal](MODERNFORMSNEXT-2.0.0-SKIASHARP-EXPERIMENTAL-DISTRIBUTION.md)

## Native and managed handoff

The additive Vulkan methods accept 64-bit non-dispatchable handles, reject zero and wrong ownership, and wrap caller-owned semaphores in Ganesh. The acquire wait uses `GrDirectContext::wait` with ownership retention enabled for the caller. The two signal paths use `GrFlushInfo` with `kPresent` or `MutableTextureStates::MakeVulkan`. Native flush success, semaphore scheduling, and checked submission remain distinct. The image-state query reports the tracked layout and queue family. A tracked state can precede GPU completion.

The first live render with ordinary Ganesh semaphore staging generated a synchronization `WRITE_AFTER_READ` error between acquire and the first undefined-to-color-attachment transition. The previous wait mask covered fragment and transfer stages but failed to order that layout barrier. The separate wait-scope patch uses `ALL_COMMANDS` only for the new borrowed WSI acquire. Ordinary Ganesh texture and transfer waits preserve the previous mask. Another preliminary attempt exposed Ganesh's requirement for real transfer source and destination usages on imported images. The host now requests and verifies the actual per-engine swapchain usages. [Pinned Ganesh import contract](https://github.com/mono/skia/blob/324024938fc25799c3eb57f9665106c1d96a1a6f/src/gpu/ganesh/vk/GrVkGpu.cpp#L1270-L1315)

The common fixture owns all semaphores and uses one frame in flight and one graphics/present queue family. Acquire has a fence for aborted acquisition cleanup. Ganesh's checked submit is followed by a same-queue graphics fence and the present call waits on the render signal. Presentation has its own `VK_EXT_swapchain_maintenance1` fence, independent from graphics retirement. Successful frames wait for both. The teardown test submits an image and retires it without presentation. The ordinary frame and resize path uses no device-wide idle. A device-idle wait is reserved for terminal error cleanup. Swapchain images are reused with a tracked `PRESENT_SRC_KHR` layout. The fixture allocates fresh semaphore pairs for each lease and destroys them after proving retirement. [Vulkan semaphore lifetime](https://docs.vulkan.org/guide/latest/swapchain_semaphore_reuse.html) · [Present fence contract](https://docs.vulkan.org/refpages/latest/refpages/source/VkSwapchainPresentFenceInfoKHR.html)

ABI probes exercised zero acquire/signal handles, a non-Vulkan render-target description, a foreign surface owner, an abandoned-context wait and submit, and a successful no-signal flush with scheduling false. The physical run exercised wrong-owner guards, initial `UNDEFINED`, borrowed waits, both present flush variants, the tracked state after flush, validated submission, and graphics-only teardown. These results cover the exercised x64 ABI and specify full-width encoding for 32-bit callers. A 32-bit runtime test remains outside this stage.

## Windows x64 physical results

RTX 5090, driver 621.47, Windows build 26300, .NET 10.0.15. Ganesh Vulkan presented four frames at 464 × 391 and four at 544 × 431, with composed markers and zero errors under Khronos Validation and synchronization validation. It observed both first-use and previously presented images, with tracked final layout `PRESENT_SRC_KHR` and family 0. Closing the HWND returned `ErrorSurfaceLostKhr` from the subsequent surface query. WSI present-fence completion establishes retirement. The screen check establishes sampled composed pixels, without scanout timing.

| Windows configuration | Same-pair smoke result |
| --- | --- |
| Software Raster | Real PerformanceLab startup completed with Software active. |
| Ganesh OpenGL/WGL | Real startup with hardware OpenGL 4.6, `OPENGL32.DLL` loaded. |
| Ganesh ANGLE/D3D11 | Real startup on the RTX 5090 with OpenGL ES 3.0, the app-local ANGLE module and system D3D11/DXGI loaded. |
| Ganesh Direct3D 12 | Eight standalone DXGI presents across two sizes. Debug Layer recorded zero errors. |
| Ganesh Vulkan | Eight presents across two sizes, composed markers, zero validation errors, separate graphics/presentation retirement. |
| Graphite Vulkan | Eight presents across two sizes, composed markers, zero validation errors and Graphite completion callbacks. |

The WGL and ANGLE cases had fallback disabled and exercised native loader paths. Each process confirmed the same managed and native SHA-256 values. A preliminary Windows run failed because the Vulkan validation layer was absent from the process layer path. The final runs used the verified validation layer. Graphite emitted its existing driver-properties warning.

## Android ARM64

NX769J, Android 16, Adreno 750, arm64, graphics/present family 0. Ganesh
presented six frames in each of three generations. Composed pixel evidence used
ADB screenshots of the on-device surface and sampled the rendered marker.

| Android configuration | Same-APK smoke result |
| --- | --- |
| Ganesh Vulkan | 18 presents across 480 × 400, resized 560 × 440 and resumed 560 × 440. The same activity recreated the native surface after Home and resume. All three sampled markers matched, all three submitted-only teardowns retired, and validation and synchronization validation reported zero errors. |
| Graphite Vulkan | Six presents at 480 × 400 with a matching composed marker and zero validation errors. The activity finished and its native surface was destroyed. |
| Software Raster | Existing software probe completed 100 recorded frames with positive raster readback and native window submission. |
| Ganesh EGL/OpenGL ES | Existing EGL probe completed 100 recorded frames on Adreno 750 with positive readback and native window submission. |

All four modes used the same installed APK. The application resolved the loaded
native module with `dladdr` and hashed it in each process. The managed assembly
reported the exact unified source revision. The installed APK matched host
SHA-256 `315a95141de3d11ea59e467d5d6f597390bcaa8e4e269a7b00398090746a11f7`, and its assembly store had SHA-256 `0a11649d80e3fd0627ffbcc43ef4ecd7bb789b3a95b74c0e8a9d0756e4bfdf04`.
The packed native validation layer matched SHA-256
`7d36b66e72fd11270fba96de10002256ba95c8408047a8167e636673c16760ae`.

ARM64 ELF load segments present 16 KiB alignment and the final stored libraries
and assembly store passed the APK 16 KiB alignment check. The physical phone
reported a 4096-byte page size. Hardware execution on a 16 KiB device remains
unqualified. Android remains Experimental.

Early packaging attempts stopped before managed rendering. A nonstandard
assembly-store configuration omitted a required Mono symbol. A compressed
assembly-store payload then failed runtime discovery. The final unified
profile stores its `.so` entries uncompressed. The USB transport also dropped
during setup and recovered using the already installed ADB 37.0.0 daemon.
The successful physical results use the corrected package and recovered
transport.

## Decision and follow-up

**Experimental GO on the tested Windows and Android devices.** Both hosts
proved one in-flight frame and one graphics/present queue family with present
fences. The next scoped implementations are the existing S02-f5 Win32 adapter
and S02-f6 Android host adapter, using this handoff through the current
framework lifecycle and the unchanged Software fallback. Authorize and
review them separately.

**Production gate remains blocked.** A supported binding, distribution
approval, extension-free swapchain retirement, distinct queue families where
required, device loss, fallback, repeated resize, native view and popup
integration, broader hardware and Android 16 KiB execution still require
evidence. The independent S02-f9 scope continues to cover bounded in-flight
Graphite frames and broader lifecycle work.

Keep S02-f9, S02-g3 and the #566, #570 and #571 diagnostics independent. The supported matrix, `master`, production rendering defaults, and stable package graph are preserved. The upstream update for [SkiaSharp #5977](https://github.com/mono/SkiaSharp/issues/5977) is ready for review. [SkiaSharp #5988](https://github.com/mono/SkiaSharp/issues/5988) and the separate descriptor heap report govern the independent Direct3D work.

The owner evidence receipt for implementation `06ab6556401f85e79d74266b13b7f1914cee7bcd` is
`2.0.0/S02-f4b-ganesh-vulkan/06ab6556401f85e79d74266b13b7f1914cee7bcd`. All 44 files match
`SHA256SUMS`, whose SHA-256 is `153498d31ea4ba26fa14760b8cf26030a59c142ec0f3a4f0cf6f582e850e90f1`. It contains exact
paired assets, APK, Windows and Android raw results, screenshots, and the
preliminary diagnostic failures.

## Draft update for SkiaSharp #5977

We verified a borrowed WSI acquire wait and checked present flush for Ganesh
Vulkan on RTX 5090 (Windows x64) and Adreno 750 (Android ARM64). The initial
native wait mask produced a synchronization validation hazard at the first
swapchain layout transition. A targeted `ALL_COMMANDS` scope on the WSI
acquire semaphore resolved it while preserving ordinary Ganesh texture waits.
Both native `kPresent` and explicit mutable-state flushes yielded
`PRESENT_SRC_KHR` on the single graphics/present family. Native flush success
and signal scheduling were checked independently, followed by checked submit
and separate graphics and presentation fences.

The pinned source series is managed `cfa4c32a895edc253a6c5864a9fefcfc79b40934`, native `9528003892307e6234e05b8c38ba99dc0e7bb39d`.
The Windows fixture presented eight frames across two sizes and the Android
fixture presented 18 across three lifecycle generations, with composed
markers and zero validation errors. The shape tested one in-flight frame with
`VK_EXT_swapchain_maintenance1`. Extension-free retirement and broader queue
ownership remain open. We can split the wait-stage correction from the binding
additions for review.
