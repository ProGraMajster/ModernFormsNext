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

On 8 December 2026 the ARM64 APK `com.modernformsnext.graphitevulkanframework` with SHA-256 `07efa9b8af0b6d438e1d091b5503a3375e1eeb6d16a13efe8475636f141ac7e7` passed on NX769J, Android 16, Adreno 750. The normal host case submitted 28 presents and passed 45 checks across two AndroidActivityHost sessions. The fixture read back composed pixels for the Form, picture revisions, native peer, Software popup and restored content. It exercised real IME visibility and committed text through the canonical input connection, native tap and scrolling, resize, zero extent, rotation, Home and return, and Activity recreation. The Form and whole host both closed during paint with safe retirement of the borrowed image.

The seven controlled faults covered initialization, acquire, submit, present, recreation, surface loss and device loss. Each ran once with Software fallback allowed and once with fallback denied. The loss cases reached both injected failure attempts and then selected the configured policy. The 14 cases preserved control data and focus through the transition. The enabled route also checked composed Software pixels and continued input where applicable. These were injected errors.

The follow-up build at `a458f526f668101c8ea66ffb2a4d965a2a34f5cd` used APK SHA-256 `716fd7f8a2e6f65656727ce547f93bba5553e626d781cc7591c65b6bee52e7c7`. It replaced 480 bitmaps across three measured generations, with 288 replacements in the first generation, exceeding the provider's 256-entry capacity under the source identity model. Fifteen composed pixel checks matched and the original picture returned after the stress phase. The roughly 27.9-second stress phase was part of a 512-present run. Both sessions retired all 16 created swapchains and reported zero synchronization validation errors. The test samples the application process PSS because the pinned provider does not expose cache occupancy or Vulkan memory accounting. The nine samples ranged from 327,914 to 416,674 KiB and ended at 416,674 KiB. These observations cover correctness under image churn and surface generation replacement. The 480-revision run did not collect provider counters or idle samples. A longer run and measured eviction are recorded in Draft #639. Attributable GPU residency remains open. [Extended qualification](https://github.com/ProGraMajster/ModernFormsNext/pull/639)

The physical owner store contains 59 verified files in `2.0.0/S02-f9-graphite-android/a458f526f668101c8ea66ffb2a4d965a2a34f5cd/physical-20261208`. The `SHA256SUMS` digest is `20bbe6c1556ef82bfe61978f975e1251ce680c6c784e05130de263e1f7272d22`. The experimental qualification leaves the production gate closed.

The archive contains 7 verified files in `2.0.0/S02-f9-graphite-shared-host/ef6e6e8f6db26c5e60bb947ff8255c17724d3481`. The manifest SHA-256 is `d1c265e814ba1c95cd3561e56db64e2aa08a5571e983e5c45e425a3c5e88ec91`. [Evidence registry](performance-benchmarks.json)
