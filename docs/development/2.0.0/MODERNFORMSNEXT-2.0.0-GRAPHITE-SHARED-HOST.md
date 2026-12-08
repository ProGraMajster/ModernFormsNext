# ModernFormsNext 2.0.0 — Graphite Vulkan shared hosts

The S02-f9 candidate `ef6e6e8f6db26c5e60bb947ff8255c17724d3481` uses the shared S02-f10 lifetime contract. It selects Graphite explicitly in the Windows and Android qualification applications. Android uses the existing maintenance1-backed synchronous frame path through the same shared session. [Shared lifecycle](MODERNFORMSNEXT-2.0.0-VULKAN-SHARED-LIFECYCLE.md)

## Driver properties

The pinned Graphite C initialization ABI passes Vulkan handles, the maximum API version and the procedure loader. The ABI has no enabled-extension list. Graphite checks for core Vulkan 1.2 or the enabled driver-properties extension before querying `VkPhysicalDeviceDriverProperties`. Enabling only the device extension in the host would leave Graphite's extension inventory empty. The Windows Graphite fixture requests Vulkan 1.2 when offered by the loader and caps the context API at the selected adapter's supported version. The Vulkan 1.1 driver path and upstream ABI work remain relevant to adapters with a lower API level. [SkiaSharp Graphite Vulkan bindings](https://github.com/mono/SkiaSharp/pull/5810) · [Vulkan driver properties](https://docs.vulkan.org/refpages/latest/refpages/source/VK_KHR_driver_properties.html)

Both Windows RTX 5090 trials used the same pinned SkiaSharp pair with synchronization validation enabled. The warning about disabled driver properties was absent from both complete process logs. The Form checks exercised composed pixels, six resizes, synthetic DPI, minimize, hide, zero client extent and closing during paint.

| Graphite slots | Accepted presents | Graphics-only discards | Retired swapchains | Validation errors |
| --- | ---: | ---: | ---: | ---: |
| 1 | 15 | 2 | 8 | 0 |
| 2 | 15 | 2 | 8 | 0 |

## Recording and texture ownership

Each Canvas lease owns a wrapped image and records on the shared generation's recorder. Snap transfers the recording to a local wrapper. Insertion passes the borrowed acquire semaphore, render signal and final texture state to native Graphite. The finished callback reports completion independently of the graphics and present fences. The Windows queue releases the image wrapper after its separate proofs. The Android path uses the same ownership with bounded synchronous waits.

The SkiaSharp provider keys cached textures by immutable image identity and mipmap requirement, holds a native reference per entry and evicts at 256 entries. The recorder budget is 32 MiB. Outstanding work keeps its native references when cache entries are evicted. Generation retirement disposes the recorder after accepted frames retire. The pinned recorder invokes the cache disposal callback before deleting the native recorder. The entry cap and the recorder budget measure different resource sets. The physical Android scenario changes the picture content, checks the composed update and restores the original content.

## Android host and fallback

The separate Graphite APK `com.modernformsnext.graphitevulkanframework` built for ARM64 with SHA-256 `07efa9b8af0b6d438e1d091b5503a3375e1eeb6d16a13efe8475636f141ac7e7`. Its instrumentation reuses the actual AndroidActivityHost and control tests, including the native peer, popup layering, IME, resize, Activity recreation and closure during a paint. It routes the same controlled initialization, acquire, submit, present, recreation and device/surface loss faults through the existing rendering diagnostics and Software policy. The devices were occupied during this qualification window, so Android results are compile-only. Physical renderer recovery and fallback, input and overlay coverage, the picture invalidation case and whole-host close are pending. Device loss will use controlled faults. Production support still requires separate approval.

The archive contains 7 verified files in `2.0.0/S02-f9-graphite-shared-host/ef6e6e8f6db26c5e60bb947ff8255c17724d3481`. The manifest SHA-256 is `d1c265e814ba1c95cd3561e56db64e2aa08a5571e983e5c45e425a3c5e88ec91`. [Evidence registry](performance-benchmarks.json)
