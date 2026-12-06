# Ganesh presentation interop

S02-f7 follow-up, 2026-12-05. The shared candidate adds a present-aware flush and a checked submit. The Direct3D 12 fixture demonstrates the DXGI handoff on a locally built pair. Vulkan still requires a separate native semaphore and WSI qualification on Windows and Android. The released-pair offscreen evidence remains in the [Direct3D 12 feasibility report](MODERNFORMSNEXT-2.0.0-DIRECT3D12-FEASIBILITY.md).

## Audited revisions

| Source | Released m158 | Experimental m159 base |
| --- | --- | --- |
| SkiaSharp | `4688bfed95637af9e0e4e5b3bf43da6459601aae` (4.158.1) | `58b5ae4d17cc995b35a4596d8e99bd920baeb41c` |
| Native Skia | `d7c42e1fa90e1c586172ca1c3d674b3515d1a5a1` | `324024938fc25799c3eb57f9665106c1d96a1a6f` |

Both exact native pins expose `GrDirectContext::FlushResult`. Its `fSuccess` describes the flush operation. Its `fSubmitted` describes semaphore signals scheduled for the subsequent submit. The implicit conversion to the old `GrSemaphoresSubmitted` type maps `fSuccess` and discards `fSubmitted`, despite the enum's name. A successful no-semaphore flush may therefore have `fSubmitted == kNo`. A Vulkan caller has to require both success and the scheduling of its requested render-complete signal. `GrFlushInfo` carries a semaphore array and count along with optional submit and completion callbacks. Native `submit` returns a boolean. Submission and GPU completion are separate events. [m158 header](https://github.com/mono/skia/blob/d7c42e1fa90e1c586172ca1c3d674b3515d1a5a1/include/gpu/ganesh/GrDirectContext.h#L303-L516) · [m159 header](https://github.com/mono/skia/blob/324024938fc25799c3eb57f9665106c1d96a1a6f/include/gpu/ganesh/GrDirectContext.h#L303-L516)

The surface-flush C export in 4.158.1 omits `BackendSurfaceAccess::kPresent` and its result. The C submit export already returns the native boolean, which the released managed `Submit` discards. On both native pins, the Direct3D implementation of `executeFlushInfo` calls `prepareForPresent`, which transitions the resource to `D3D12_RESOURCE_STATE_PRESENT`. This backend code resolves the broad non-Vulkan statement in the header. The published D3D texture and render-target getters return a snapshot of the shared tracked state. Their setters notify Ganesh of state already changed and synchronized by the host. A setter alone schedules no barrier. [m158 D3D GPU](https://github.com/mono/skia/blob/d7c42e1fa90e1c586172ca1c3d674b3515d1a5a1/src/gpu/ganesh/d3d/GrD3DGpu.cpp#L1711-L1742) · [m159 D3D GPU](https://github.com/mono/skia/blob/324024938fc25799c3eb57f9665106c1d96a1a6f/src/gpu/ganesh/d3d/GrD3DGpu.cpp#L1711-L1742) · [Native state contract](https://github.com/mono/skia/blob/324024938fc25799c3eb57f9665106c1d96a1a6f/include/gpu/ganesh/d3d/GrD3DBackendSurface.h)

## Additive API candidate

| Operation | Contract |
| --- | --- |
| `GRContext.FlushForPresent(SKSurface)` | Surface belongs to the calling context. Use the context thread. Return native success and semaphore scheduling separately. The local overload passes empty `GrFlushInfo`. Unsupported backend or mismatched surface ownership yields unsuccessful flush. |
| `GRContext.TrySubmit(bool synchronous = false)` | Forward the existing native submit result. The asynchronous path returns after submission. Existing `Submit` callers retain their signature. |
| `GRBackendRenderTarget.TryGetDirect3DResourceState(out uint state)` | Read the Ganesh-tracked state of a valid D3D render target. Use that result with checked submit and the host queue contract. |
| D3D state notification, if needed | Add a separately specified notification only for an externally transitioned live resource. Require the true state and caller-managed synchronization. The DXGI fixture performs every resource transition through Ganesh. |
| Vulkan-specific additions | Add a checked external semaphore wait, caller-supplied signal semaphores at flush, and a way to select or inspect mutable image layout and queue family. Define failure, semaphore ownership, and lifetime for each operation. |

The two new C exports use fixed-width flush bits and a narrow D3D state query. The checked managed submit reuses the C boolean. The experiment keeps platform wait and retirement separate from the shared flush. [Source patches and build procedure](../../../scripts/tests/fixtures/GpuQualification/Direct3D12/Presentation/README.md)

## Vulkan work still required

1. Acquire with a Vulkan semaphore and use a supported Ganesh wait for that dependency before issuing draw work. A borrowed semaphore stays with WSI. Specify behavior when `wait` rejects the semaphore and when the command queue retires it.
2. Flush with a valid render-complete signal and confirm the independent scheduling flag and checked submit. Ordinary surface flush and an unrelated empty queue submit do not establish this contract.
3. Prove the acquired image's actual layout and queue family at each boundary, including first use, shared or distinct graphics/present queues, and release back to WSI. `GrVkImage::prepareForPresent` chooses `PRESENT_SRC_KHR` when swapchain support is visible and the original queue family is neither EXTERNAL nor FOREIGN. It hands back to the original queue family. Wrapping rules need an explicit proof on each platform.
4. Call `vkQueuePresentKHR` with that render-complete dependency. Track graphics fence completion separately from presentation completion and the correct semaphore-reuse condition. Use present fences where supported and an independently qualified retirement strategy without that extension.
5. Test real Windows composition and Android surface lifecycle with resize, replacement, DPI where applicable, device loss, and Software fallback. Keep the existing Vulkan-feasibility gate blocked pending supported interop and owner review.

[Native Vulkan image handoff](https://github.com/mono/skia/blob/324024938fc25799c3eb57f9665106c1d96a1a6f/src/gpu/ganesh/vk/GrVkImage.cpp) · [Existing Vulkan strategy](MODERNFORMSNEXT-2.0.0-VULKAN-INTEROP-STRATEGY.md)

## S02-f4b Vulkan binding candidate

Scope the first implementation to Vulkan WSI with one graphics/present queue
family, one externally owned binary semaphore for acquire, and one externally
owned binary semaphore for render completion. Add the following operations on
top of the shared checked submit and flush result. Keep the existing API
overloads and the graph of production packages intact.

| Proposed managed operation | Pinned native operation and result |
| --- | --- |
| `GRContext.TryWaitForVulkanSemaphore(ulong semaphore)` | Wrap with `GrBackendSemaphores::MakeVk`, reject null handles and a mismatched backend, call `GrDirectContext::wait(1, ..., false)`, forward acceptance. The caller retains semaphore ownership after acceptance or rejection. |
| `GRContext.FlushForPresent(SKSurface, ulong signalSemaphore)` | Verify context ownership, wrap one pre-created signal semaphore, set `GrFlushInfo.fNumSemaphores` and `fSignalSemaphores`, flush with `kPresent` and return both native results. Verify the signal is scheduled and `TrySubmit` succeeds before calling WSI. |
| `GRBackendRenderTarget.TryGetVulkanImageState(out uint layout, out uint queueFamily)` | Read a `GrBackendRenderTargets::GetVkImageInfo` snapshot. Expose its native image layout and current queue family. This reports Ganesh tracking at the handoff boundary, without waiting for GPU completion. |
| `GRContext.FlushToVulkanImageState(SKSurface, ulong signalSemaphore, uint layout, uint queueFamily)` | Use the native mutable-state surface flush overload and `skgpu::MutableTextureStates::MakeVulkan`. Return both flush results. Verify legal transitions and accepted family policy before broadening to separate graphics and presentation families. |

At the C boundary, carry borrowed non-dispatchable handles as explicit
`uint64_t` and layouts/family indices as `uint32_t`. Convert using the pinned
Vulkan handle ABI. Keep the fixed-width flush bits and use the exact checked C
submit path. Implement ABI and lifetime tests for zero handles, wrong backend
and owner, wait rejection, a successful flush without a scheduled signal,
failed submit and teardown with work pending. Check initial undefined layout
and acquired/presented images separately. The owner releases each semaphore
only after its consumer retires. A graphics fence alone cannot authorize
reuse of a semaphore consumed by presentation.

The first hardware proof must use actual acquire, render, submit, present,
composition or platform presentation evidence, and retirement on Windows x64.
Then repeat with the physical Android surface lifecycle. Test extension-free
retirement independently. Add separate-family support only after confirming the
binding and Skia ownership rules for that path. The stable Vulkan gate requires
a supported distribution and platform decisions. The candidate is implemented in the separate S02-f4b source series. [Physical qualification and remaining production gates](MODERNFORMSNEXT-2.0.0-GANESH-VULKAN-PRESENTATION.md)

## Upstream review

The Direct3D API proposal is now [SkiaSharp #5988](https://github.com/mono/SkiaSharp/issues/5988). The shared flush and submit findings are posted on the [existing Vulkan proposal](https://github.com/mono/SkiaSharp/issues/5977#issuecomment-7443615703). The original draft text below records the starting point for that upstream discussion.

A GitHub search on 2026-12-05 across mono/SkiaSharp and mono/skia covered Direct3D 12 swapchain, resource state, present flush, checked submit, and the descriptor-heap diagnostic. It found the open Vulkan proposal and the earlier Windows Direct3D enablement. No equivalent DXGI handoff issue or PR was found in that search. Coordinate the shared contract in the existing Vulkan proposal before filing the following draft. [SkiaSharp #5977](https://github.com/mono/SkiaSharp/issues/5977) · [SkiaSharp #2823](https://github.com/mono/SkiaSharp/pull/2823)

### Original issue draft

**Title** · Expose a checked Ganesh presentation handoff for Direct3D 12 swapchains

The released SkiaSharp 4.158.1 Win32 native asset creates a hardware Ganesh D3D12 context and wraps a render target. A DXGI client also needs to flush with native presentation access and verify both submission and the resource state before calling `Present`. The current C and managed surface-flush APIs omit that access, and managed `Submit` discards the native result. The missing contract also affects Vulkan acquire and present integration. [Related Vulkan proposal #5977](https://github.com/mono/SkiaSharp/issues/5977)

Please consider adding a shared present flush with the independent native success and semaphore scheduling results, and a checked managed submit that forwards the existing C export. D3D12 also needs a render-target state snapshot. Treat state notification for externally transitioned resources as a distinct operation with a documented synchronization precondition. Native D3D12 `kPresent` already records the required state transition.

A Windows x64 RTX 5090 experiment using the proposed exports presented four DXGI flip-discard frames at each of two HWND sizes. Two distinct desktop markers matched after each generation. Debug Layer and GPU-based validation found a separate CPU-only descriptor handle query in both released m158 offscreen rendering and the uncorrected m159 experiment. A narrow guard restricted GPU handle queries to shader-visible heaps. The final experimental run reported zero errors and one sampler warning per debug mode. [Local DXGI evidence](MODERNFORMSNEXT-2.0.0-DIRECT3D12-PRESENTATION.md)

Acceptance would cover a real flip-model swapchain, state checks, checked submit, resize, bounded backbuffer reuse and clean error-level debug output. A Vulkan regression should independently prove acquire and render-complete semaphores and image ownership without changing existing flush or submit signatures.

## Distribution decision

The source patches and local pair are experimental. Windows x64 was the only build target for this qualification. The existing stable framework dependency remains 4.158.1, and the independent Graphite pairs remain available. A supported release path needs upstream review or a separately approved stewardship plan with exact pins, RID coverage, signatures, license notices, reproducible builds, updates and compatibility qualification. [DXGI proof and gates](MODERNFORMSNEXT-2.0.0-DIRECT3D12-PRESENTATION.md)
