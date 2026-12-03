# ModernFormsNext 2.0.0 — Vulkan interop strategy

**Production decision remains NO-GO.** S02-f4 is integrated in [#569](https://github.com/ProGraMajster/ModernFormsNext/pull/569) at `b3c51202191ec6439ce59de8f892c0cf8976ac29`. Required `build` passed on the approved head `5c927712734860d3e3c689c06c4f204415a3afc3`. The prototype establishes private-image Ganesh rendering and independent platform surface capabilities on RTX 5090 and Adreno 750. A validated presentation handoff is still required on both platforms. [Original results](MODERNFORMSNEXT-2.0.0-S02-F4-REPORT.md) · [Required check](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/46732264768/job/142950024777)

## Exact release audit

| Release | Managed revision | Native Skia pin | Result |
| --- | --- | --- | --- |
| [4.158.1](https://github.com/mono/SkiaSharp/releases/tag/v4.158.1) | `4688bfed95637af9e0e4e5b3bf43da6459601aae` | `d7c42e1fa90e1c586172ca1c3d674b3515d1a5a1` | Release assemblies report native 158.0. Public Ganesh handoff remains incomplete. |
| [4.159.0](https://github.com/mono/SkiaSharp/releases/tag/v4.159.0) | `ba5e49b756852a9038d9cec881b4f02f90a954f9` | `b2cfee470d3dd16c94fdc84e68184795aead852e` | Release assemblies report native 159.0. The Ganesh gap is unchanged. |

The audit verified the `SkiaSharp`, `SkiaSharp.NativeAssets.Win32` and `SkiaSharp.NativeAssets.Android` NuGet repository signatures and recorded hashes for both versions. PE and ELF export inventories covered Windows x64, x86 and ARM64, and Android ARM64, ARM, x64 and x86. All 14 libraries exposed Vulkan context creation, wrapped target creation, ordinary surface flush and submit. They lacked Ganesh exports for importing/waiting on an external semaphore, signaling one during explicit surface flush, requesting present access or mutable layout/queue state, or retrieving the current Vulkan image state from a wrapper. An exported factory alone can be a disabled-backend stub.

The standalone `net10.0` reproducer ran against both released package pairs. `GRContext.CreateVulkan` and `GRVkImageInfo` support constructing a context and describing initial image state. `GRContext.Flush(SKSurface)` returns `void` and dispatches a native flush with an empty `GrFlushInfo`. Managed `Submit(bool)` drops the native Boolean. The reflection output and the source and export audit establish the missing boundary independently of ModernFormsNext. [Standalone reproducer](../../../scripts/tests/fixtures/GpuQualification/GaneshVulkanContract/README.md) · [Managed context](https://github.com/mono/SkiaSharp/blob/ba5e49b756852a9038d9cec881b4f02f90a954f9/binding/SkiaSharp/GRContext.cs) · [Native C bridge](https://github.com/mono/skia/blob/b2cfee470d3dd16c94fdc84e68184795aead852e/src/c/gr_context.cpp)

Both releases carry third-party dependency refreshes, including Brotli 1.2.1, Expat 2.11.0, libpng 1.6.59 and zlib 1.4. The 4.158.1 release also includes image decoding, snapshot and shader fixes. The 4.159.0 milestone adds Skia graphics changes and a wider rendering qualification surface. Review the release notes and dependency advisories for the runtimes actually shipped before deciding on a package update. A 4.158.1 patch trial would isolate a smaller change and should cover image/text and existing GPU lifecycle. A 4.159.0 trial should additionally compare software and existing hardware workloads, text and pixels on both platforms, and repeat package/RID qualification. Neither release clears the Vulkan gate. [4.158.1 release notes](https://mono.github.io/SkiaSharp/docs/releases/4.158.1.html) · [4.159.0 release notes](https://mono.github.io/SkiaSharp/docs/releases/4.159.0.html)

## Upstream and comparable implementations

Reviewed on December 3, 2026. The original [Vulkan support issue #252](https://github.com/mono/SkiaSharp/issues/252) is closed and covers Vulkan availability. The Graphite feature [#3962](https://github.com/mono/SkiaSharp/issues/3962) and native/MAUI views [#4721](https://github.com/mono/SkiaSharp/issues/4721) remain open. Searches covered both states and both repos for Ganesh, wait/signal semaphores, layout, submit, ownership and swapchain terms. The matches included closed view experiments [#4728](https://github.com/mono/SkiaSharp/pull/4728) and native sync release work [#359](https://github.com/mono/skia/pull/359). None of the reviewed changes exposed the required Ganesh contract in the audited stable artifacts.

| Open work | Code and dependencies | Implication |
| --- | --- | --- |
| [SkiaSharp #4729](https://github.com/mono/SkiaSharp/pull/4729) and [mono/skia #345](https://github.com/mono/skia/pull/345) | Managed interop PR targets `main`, pins native head `75ab194f` and precedes [views #5329](https://github.com/mono/SkiaSharp/pull/5329). Adds Graphite semaphore and state wrappers, full-width Vulkan handles, deferred canvas and completion. The native entry point takes individual arguments. The PR also guards a deferred canvas failure involving MSAA and tessellation. | Useful Graphite contract and test evidence. The native pin and managed APIs are absent from 4.159.0. |
| [SkiaSharp #5810](https://github.com/mono/SkiaSharp/pull/5810) and [mono/skia #466](https://github.com/mono/skia/pull/466) | Managed head `58b5ae4d` is stacked on [#5807](https://github.com/mono/SkiaSharp/pull/5807) and pins native head `32402493`. `sk_graphite_context_insert_recording_with_args` carries a target surface, target state, wait/signal arrays and finished callback in an additive descriptor within Mono WASM argument limits. Also adds 64-bit texture and semaphore handles and thread-safe default VMA. | A possible upstream route for Graphite Vulkan. The callbacks and checked submit support a retirement design. Physical WSI, presentation-engine retirement, failure handling and release packaging still need proof. |

Avalonia 12.1.1 uses an intermediate Skia render image. Its app-owned Vulkan commands blit into the acquired swapchain image, and its presentation path waits for the entire device. The Skia target flush uses the stable public API and the Vulkan wrapper supplies the image layout used for the subsequent transitions. This demonstrates that a split pipeline can display images, with different copying and synchronization costs. It leaves the general public Ganesh state handoff unresolved. The separate external-object implementation wraps ordinary Skia flush in queue semaphore work. [Avalonia Skia target](https://github.com/AvaloniaUI/Avalonia/blob/e33eaed9c106846b200680751022385d9cc5dc6f/src/Skia/Avalonia.Skia/Gpu/Vulkan/VulkanSkiaRenderTarget.cs) · [Avalonia presentation interop discussion](https://github.com/AvaloniaUI/Avalonia/issues/19944)

## Proposed Ganesh API

Keep the existing `Flush` and `Submit` overloads. Start with one externally created Vulkan binary semaphore for acquire and one for render completion. The publisher owns them throughout. `TryWaitVulkanSemaphore` uses `GrDirectContext::wait` with `deleteSemaphoresAfterWait=false`. A successful call borrows the semaphore through the GPU wait. A failed call does not queue a wait. The native guarantee covers transfer and fragment work. Qualify its interaction with the first image transition and attachment access using validation on the target GPUs.

Draft signatures for upstream review:

```text
public bool GRContext.TryWaitVulkanSemaphore(ulong semaphore);
public GRFlushResult GRContext.FlushForPresent(SKSurface surface, ulong signalSemaphore);
public GRFlushResult GRContext.FlushWithVulkanState(
    SKSurface surface, GRVkMutableTextureState state, ulong signalSemaphore);
public bool GRContext.TrySubmit(bool synchronous = false);
public bool GRBackendRenderTarget.TryGetVulkanImageState(out GRVkImageState state);
public bool GRBackendTexture.TryGetVulkanImageState(out GRVkImageState state);
```

`GRFlushResult` carries independent `Succeeded` and `SignalSemaphoreEnqueued` fields. Reporting `fSuccess` separately from `fSubmitted` is essential in m159. The transitional implicit conversion uses success for its return value. A successful flush can omit the signal, and a failed flush may already have queued the semaphore. Keep the required signal nonzero, emit one borrowed semaphore in `GrFlushInfo`, and require both fields plus a successful `TrySubmit` before presenting. `GRVkMutableTextureState` holds layout and family. `GRVkImageState` reports the `ulong` image and the layout and family tracked by Skia. A snapshot of tracked state explains the outcome of scheduled GPU work and provides no completion proof. These identifiers are draft API names. [GrDirectContext](https://github.com/mono/skia/blob/b2cfee470d3dd16c94fdc84e68184795aead852e/include/gpu/ganesh/GrDirectContext.h) · [Vulkan wrappers](https://github.com/mono/skia/blob/b2cfee470d3dd16c94fdc84e68184795aead852e/include/gpu/ganesh/vk/GrVkBackendSurface.h)

### C shim and managed binding

Add functions to the existing C Ganesh bridge in `mono/skia`:

| Proposed export | Native implementation |
| --- | --- |
| `gr_direct_context_wait_vk_semaphore` | Build a local `GrBackendSemaphore` via `GrBackendSemaphores::MakeVk` and borrow the nonzero input by calling `wait` as described above. |
| `gr_direct_context_flush_surface_for_vk_present` | Use `SkSurfaces::BackendSurfaceAccess::kPresent` with a `GrFlushInfo` containing the supplied signal. Return both flush fields. The native operation returns the image to its original queue and uses `PRESENT_SRC_KHR` when the original family is neither EXTERNAL nor FOREIGN. |
| `gr_direct_context_flush_surface_with_vk_state` | Build the state with `skgpu::MutableTextureStates::MakeVulkan` and call the mutable-state flush overload. It schedules a GPU transition and includes it in synchronization. `VK_IMAGE_LAYOUT_UNDEFINED` and `VK_QUEUE_FAMILY_IGNORED` preserve the respective state under the native contract. |
| `gr_backendrendertarget_try_get_vk_image_state`, `gr_backendtexture_try_get_vk_image_state` | Copy image, layout and family using `GetVkImageInfo`. Keep `GrBackendRenderTargets::SetVkImageLayout` and other metadata notification APIs outside the first patch. If a separate target-state change outside flush becomes necessary, evaluate the native `setBackend*State` GPU operation with its own completion contract. |
| Existing `gr_direct_context_submit` | Reuse its Boolean return for `TrySubmit`. Managed `Submit` keeps its existing signature. |

Append exports and use fixed-width fields and out parameters. Use `uint64_t` for Vulkan non-dispatchable handles, with conversion matching `VK_USE_64_BIT_PTR_DEFINES`. Dispatchable instance, physical device, device and queue handles stay pointer-sized. Emit consistent disabled-Vulkan stubs, validate pointers and backend identity before reading objects, and zero output fields on boundary rejection. The shim uses the owning `libSkiaSharp` and its native types. Test C and managed layout sizes and field offsets on both 32-bit and 64-bit. Convert results explicitly to managed value types. Add XML ownership, thread and error documentation, including the distinction between rejected input, enqueued work and completed work. Preserve legacy entry points and their generated ABI.

### WSI and retirement proof

1. Start with one graphics/present queue family on the owning UI thread. Check image format, usage, present mode and acquired index. Wrap the exact generation with its actual initial image state. Retain the native loader, queue, resolver and image owner through the frame.
2. Acquire with a frame-slot binary semaphore. Insert a checked Ganesh wait, draw through the existing frame lease, and request a present flush. Verify that layout and queue family agree with the WSI handoff. Transition planning for split families needs both native ownership directions or separately qualified concurrent sharing.
3. Check flush success, signal enqueue and submit independently. Present the acquired index with the completion semaphore for that swapchain image. Keep the semaphore distinct from reusable frame slots. A graphics fence or Skia finished callback retires graphics work. Reacquire or a supported present fence establishes presentation-engine retirement. Record generations and stop reuse whenever the ownership proof is unavailable.
4. Exercise failure after acquisition, rejected insertion or flush, failed submit, out-of-date and suboptimal surfaces, zero extent, resize and DPI/orientation, and device loss. Capture semaphores and image lifetimes through cancellation, fallback and teardown. Discard failed rendering even if a signal was enqueued. Use bounded, explicit retirement of stale generations. Per-frame device-idle waits, private native symbols and guessed layout state fall outside the design.

The fixture should check actual composed pixels and CPU/GPU/presentation timestamps independently. Vary acquired image ordering and deliberately exercise a stale generation. Add source-level/native tests for non-Vulkan stubs, null or foreign-context targets, 64-bit handle round trips, rejected waits, distinct flush outcomes, submit failure and preservation of old signatures. Test physical RTX 5090 and Adreno 750 with Vulkan validation and synchronization validation, repeated generations, surface loss/recovery, visible window lifecycle, software fallback and clean resource ownership. Validate old callers against the new native library, matching runtime/native on Windows and Android, and inspect remaining package RIDs separately. [Vulkan semaphore reuse guidance](https://docs.vulkan.org/guide/latest/swapchain_semaphore_reuse.html)

## Upstream contribution package

### Draft upstream issue

> **Expose Ganesh Vulkan acquire and present synchronization through the public bindings**
>
> Consumers that own their Vulkan queues and swapchain can create a Ganesh context and render to a private or wrapped Vulkan image. With SkiaSharp 4.158.1 and 4.159.0, the public API lacks external semaphore waits and signals, a present or mutable-state flush, a state query, and a checked submit result. The ordinary surface flush cannot express this contract. Offscreen checks passed on Windows/RTX 5090 and Android/Adreno 750. The attached independent package reproducer displays the published signatures and native version on Windows.
>
> Can we add a narrow, additive Ganesh API for one borrowed acquire semaphore, a present flush and a borrowed completion semaphore, an optional explicit state transition, and a checked submit? It would reuse the existing native Ganesh operations, keep separate flush success and signal-enqueued results, and preserve non-dispatchable Vulkan handles on 32-bit platforms. The Graphite work in #4729 and #5810 covers a related engine. Please advise on the API naming, first-patch scope and the expected native and physical-device validation.

### Proposed patch order and distribution

1. Discuss the issue and exact API shape with maintainers. Target the native PR to `mono/skia:skiasharp`. Limit it to additive C bindings, disabled-backend stubs and focused native contract tests. Audit declared exports, 32-bit ABI and all actual supported package configurations.
2. Target the managed PR to `mono/SkiaSharp:main`. Pin the reviewed native gitlink, update `cgmanifest.json` alongside it and update `binding/libSkiaSharp.json`. Run `pwsh ./utils/generate.ps1` and check generated declarations, XML documentation, API approvals and matched runtime tests. Validate the matching native and managed revisions on Windows and Android, then use upstream CI and distribution.
3. Adopt only after an exact matching upstream package is available and the ModernFormsNext presentation gate passes. Toolchain/release acceptance includes signed packages, licensing and dependency provenance, symbols and repeatable artifacts, x86/ARM32 handle coverage and x64/ARM64 target execution. Budget native and managed builds independently and retain the existing upstream build/release process. [Contributing](https://github.com/mono/SkiaSharp/blob/main/CONTRIBUTING.md) · [Adding APIs](https://github.com/mono/SkiaSharp/blob/main/documentation/dev/adding-apis.md) · [API design](https://github.com/mono/SkiaSharp/blob/main/documentation/dev/api-design.md) · [Generator](https://github.com/mono/SkiaSharp/blob/main/utils/generate.ps1)

| Option | Expected ownership and decision |
| --- | --- |
| Official Ganesh extension | Smallest compatible change to the current renderer pipeline. Native/managed review and release lead time are external. ModernFormsNext still owns WSI and qualification. Preferred contribution route. |
| Official Graphite presentation | Reuse the ongoing upstream work and offer device qualification after a stable, matching release. Adds engine-specific recording, image upload, lifecycle and parity work. Evaluate alongside Ganesh and avoid duplicating the Graphite PRs. |
| Local additive native patch | Build a single replacement `libSkiaSharp` per affected RID from pinned sources and pair it with the managed build. This gives schedule control and adds coordinated builds, ABI, licensing, security servicing, support and redistribution responsibilities. Requires separate owner approval. |
| Maintained SkiaSharp fork | Ongoing cost for rebases, security updates, all release builds, package provenance, signing, support and behavior drift. Revisit only with a funded maintenance decision. |
| Split engine-rendered texture and app-owned present | Possible if synchronized ownership and layout are public on both sides. Additional copy, formats and memory synchronization require measurement. The reviewed public Ganesh path provides no supported end-to-end handoff. |

## Evidence and parallel work

The audit, exact 4.158.1 and 4.159.0 runtime reproducer output, 21 native export records spanning the audited versions, signature logs, and offscreen Graphite runs are retained in `2.0.0/S02-vulkan-interop/40a6705e70299204814b09a460e68eebab941980`. All 85 receipt files were checked. `SHA256SUMS` SHA-256 is `0690ebf85982bdc36b23385874c453fe56380cf51e9026fdd27fedb8a2ad9cbf`. The live Graphite results and proposed engine selection are recorded separately. [Graphite research](MODERNFORMSNEXT-2.0.0-GRAPHITE-RESEARCH.md)

Vulkan remains part of 2.0.0 on Windows and Android. Requalify `vulkan-feasibility` first and review S02-f5 and S02-f6 separately. Early S02-g1, [#566](https://github.com/ProGraMajster/ModernFormsNext/issues/566), related GPU investigations, and independent S02-h and S03 work can proceed after their own dependencies and approval. Final S02-g1 and S02-g2 qualify the accepted GPU scope, including Vulkan. [Dependency graph](DEPENDENCY-GRAPH.md#proposed-gpu-substeps) · [GPU resize PR #572](https://github.com/ProGraMajster/ModernFormsNext/pull/572)
