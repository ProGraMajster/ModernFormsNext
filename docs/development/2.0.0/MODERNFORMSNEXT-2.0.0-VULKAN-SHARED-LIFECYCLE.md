# ModernFormsNext 2.0.0 — Shared Vulkan frame retirement

## S02-f6 integration

[PR #585](https://github.com/ProGraMajster/ModernFormsNext/pull/585) merged into develop/2.0.0 at commit `db6d299860a5e521207c57779fa097985dcd03c9` after the exact required build passed. It qualified the Android host on NX769J with Android 16 and Adreno 750. The installed ARM64 APK matched SHA-256 `bf97c16214d20f183171be60c73eaa52621a7f75b5bd953382aed7e6c2c7f08c`. Exercise of the earlier APK remains in the historical record.

The final APK passed the Form close during paint, all three whole-host close runs (Software, EGL/OpenGL ES and Ganesh Vulkan), and all 14 fault and fallback processes. The normal lifecycle included 26 presented images, two host sessions, 10 created and retired swapchains, and an acquired close frame retired after graphics with no stale presentation. The Vulkan runs reported zero validation errors with synchronization validation enabled. The repeated host disposal checked release of the native peer, presentation root and host container.

The host marks disposal before detaching the active generation and lets the same Android dispatcher complete the draw before releasing child views and then the Activity container. A rejected Handler post leaves the cleanup owned by the host until a safe lifecycle boundary. The focused suites passed 66 Android and 19 NativeViewHost tests.
[Full Android evidence](MODERNFORMSNEXT-2.0.0-GANESH-VULKAN-ANDROID-FRAMEWORK.md) · [Required build](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/47681121324/job/146182183735)

## Windows x64 first slice

The existing experimental Windows target uses the same Vulkan queue and WSI session with either the Ganesh flush and checked submit contract or the Graphite snap, insert, asynchronous submit and completion callback. The target borrows a single Canvas on the UI thread, then hands off its frame to retirement. A qualification option admits one or two accepted frames with no dedicated rendering thread. The synchronous path continues to serve the existing experimental fixtures and Android host.

Each admitted frame tracks the acquire fence and graphics queue fence. The engine completes its own retirement contract independently of the maintenance1 present fence. With timeout-zero acquisition and polling through `vkGetFenceStatus`, busy slots defer paint and coalesce the repaint request. The dispatcher wakes the window when a slot is usable. Resize and DPI changes coalesce while the old generation has work. The first slice keeps one native swapchain at a time and creates its replacement only after draining the old one. Closing, cancellation and reentrant resize submit the recording for graphics retirement without enqueuing a stale present.

A successful present fence provides the WSI completion proof for recycling the slot's binary semaphores. The reusable slot also requires acquire and graphics/engine proof. A failed zero-time acquisition leaves synchronization unsignaled. Graphics-only stale frames can leave a signaled render semaphore and destroy their synchronization after graphics retirement. The normal frame loop performs no device idle wait. The asynchronous path allows up to two seconds for progress and uses a separate 250 ms budget at terminal teardown. A failed proof retains the owning session in the qualification process and prevents further queued targets there. Real device loss, explicit timeout exercise and a recoverable owner outside the fixture are follow-ups.

### Qualification evidence

The Windows x64 candidate at `433e561292467fb59a045c5afbb02f4a97cc3db8` built both framework fixtures with zero warnings and errors. Android ARM64 evidence for S02-f10 is compile-only.

The no-window qualification ran the actual slot/coalescing policy with a deterministic clock and simulated native completion.

| Scenario | Result |
| --- | --- |
| One slot | Pass. Graphics completion alone kept the slot occupied. Two deferred requests produced one wake after presentation proof. |
| Two slots | Pass. A third lease was deferred, the younger slot could retire independently, and replacing the generation waited for the older slot. |
| Acquisition | Pass. A zero-time miss requested a repaint. Repeated unavailability reached the retry deadline and the test reset the deadline. |
| Retirement timeout | Pass. The queue stopped periodic retries and kept ownership of the unproven lease. |

The hardware replay used PR head `d77916724d874337c5dd83b24067846c0280cf3f` and the same Windows x64 fixture built at `433e561292467fb59a045c5afbb02f4a97cc3db8`. The loaded managed and native pair matched SHA-256 `efb2b1956a41f4588d74adcc40705083e4530725aeed8e69793729802a6d72f1` and `e70758f087da790b60cd8ad5778acfcc082df492d48517375d2d2bad544bede9`.

The RTX 5090 ran driver 621.47 on Windows 11 build 26300 with .NET 10.0.15 and Khronos synchronization validation enabled. Vulkan layer API version was 1.4.369. The physical display reported 1920 × 1080 at 144 Hz and the virtual display reported 5120 × 2880 at 144 Hz. The burst ran at 100% scale with the Balanced power plan. The environment samples showed 30% GPU utilization before lifecycle and 35% before the burst.

#### Native lifecycle

| Engine | Slot limit | Accepted presents | Graphics-only discards | Retired swapchains | Reused sync slots | Validation errors |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Ganesh | 1 | 15 | 2 | 8 | 15 | 0 |
| Ganesh | 2 | 15 | 2 | 8 | 15 | 0 |
| Graphite | 1 | 15 | 2 | 8 | 15 | 0 |
| Graphite | 2 | 15 | 2 | 8 | 15 | 0 |

All four processes passed the actual Form and composed-pixel assertions, including six native resizes, synthetic 150% DPI, minimize, hide, zero client extent and close during paint. Each process retired 17 leases and reached one pending frame. The subsequent burst exercised two concurrent frames in every two-slot process.

#### Slot comparison

Each engine and limit ran in three fresh processes in alternating order. Each process warmed up for 350 ms after the initial frames, then issued batches of four paints on a 600 × 440 logical-pixel Form for about one second. Queue throughput measures accepted Vulkan presents per second during that window. Canvas elapsed time measures scene recording on the UI thread in the same window. Backpressure counts cover the full process, including warmup.

| Engine | Slots | Queued frames/s, median (range) | Canvas p50 / p95, median of trials (ms) | Peak pending | Backpressure events across 3 trials |
| --- | ---: | ---: | ---: | ---: | ---: |
| Ganesh | 1 | 143.2 (142.0–146.5) | 0.207 / 0.284 | 1 | 406 |
| Ganesh | 2 | 144.8 (142.6–145.9) | 0.206 / 0.248 | 2 | 396 |
| Graphite | 1 | 127.9 (110.4–131.1) | 0.394 / 0.518 | 1 | 592 |
| Graphite | 2 | 144.6 (144.4–145.5) | 0.386 / 0.446 | 2 | 461 |

The two-slot median queue rate changed by +1.2% for Ganesh and +13.0% for Graphite. Ganesh's trial ranges overlapped. All three Graphite one-slot results, including the slowest, remain in the registry. The short comparison is diagnostic for this driver and workload. Physical display cadence and end-to-end rendering cost were unavailable.

All twelve burst processes retired their queues with zero validation errors. The Graphite processes emitted a Skia warning because `VK_KHR_driver_properties` was disabled, which can affect driver workaround selection. The warning remains in the raw logs.

The owner evidence store contains 36 verified files in `2.0.0/S02-f10-windows-vulkan-retirement/d77916724d874337c5dd83b24067846c0280cf3f/20261206T191949`. The `SHA256SUMS` digest is `b54a3c115e38d8e4725c23c0c59d18904d2deb24a6cf25d7ac6745e1fece3e20`. The prior headless policy receipt remains in the registry. [Per-trial data](performance-benchmarks.json)

[Windows candidate](https://github.com/ProGraMajster/ModernFormsNext/pull/586)

## Devices without swapchain maintenance

The secondary M2003J15SC with Mali-G52 did not advertise `VK_EXT_swapchain_maintenance1` in the captured driver inventory. Start the next feasibility slice with capability enumeration on that exact device and a positive control on NX769J. Check the promoted KHR feature and dependencies, present-ID and present-wait variants, per-queue graphics and present support, and core-only FIFO surface capabilities. A present-wait extension and a maintenance present fence have different contracts. Verify both support and the usable proof for each accepted result, especially on stale surfaces and retired swapchains.
[Khronos maintenance1 proposal](https://docs.vulkan.org/features/latest/features/proposals/VK_KHR_swapchain_maintenance1.html) · [Present wait](https://docs.vulkan.org/refpages/latest/refpages/source/vkWaitForPresentKHR.html) · [Present wait 2](https://docs.vulkan.org/refpages/latest/refpages/source/vkWaitForPresent2KHR.html)

For a core-only probe, assign a render-finished semaphore to each swapchain image. Reacquiring that image and establishing completion of its acquire signal proves the prior presentation wait consumed that image's semaphore. A graphics fence supplies graphics proof only. At recreation the Khronos sample holds the old generation until proof for a present on the successor generation. Impose a budget of one active and one retained generation for that experiment. Coalesce successive resize or minimize requests while the old generation is retained. Exercise rapid recreation, hidden and zero-size drawables, and acquire/present error returns. Capture fence and image-index timelines with validation enabled and verify that no handle is recycled before its proof.
[Khronos semaphore reuse guide](https://docs.vulkan.org/guide/latest/swapchain_semaphore_reuse.html) · [Khronos swapchain recreation sample](https://docs.vulkan.org/samples/latest/samples/api/swapchain_recreation/README.html)

Closing or permanently losing the surface may leave no successor acquisition. Establish a separate terminal proof for that case, including the last accepted present and pending wait, before qualifying the provider. Keep the current maintenance1 requirement for both platforms while terminal ownership is unproven. The next slice is an isolated Android fixture with a test that records unsupported shutdown explicitly. Extend to the shared Activity host only after the fixture proves both steady state and terminal retirement. Simulate recoverable failure cases without forcing a physical driver reset.

## S02-f9 Graphite follow-up

Proceed after review of the shared retirement contract. Reuse its capacity, generations, presentation proof and backpressure. Independently validate Graphite recorder/texture ownership, completion callbacks, image cache release, recovery and Software fallback. Repeat under the actual Android framework host with NativeViewHost, popups and DPI. Keep cache revision evidence, Direct3D 12 and #566, #570 and #571 as independent work.

## Separate work item for mixed restore

The local distribution proof detected both official SkiaSharp and an experimental package in `project.assets.json`. The process was stopped before loading a mixed deployment. Resolve that graph before extending experimental distribution.
[Distribution proof and owner decisions](MODERNFORMSNEXT-2.0.0-SKIASHARP-EXPERIMENTAL-DISTRIBUTION.md)

**Plan A.** Prefer signed official SkiaSharp when the required API and RID assets are available. Pin the verified managed/native pair and validate the RichTextKit and SkiaSharp.HarfBuzz transitive closure. Confirm WSI compatibility and fallback in ProGraMajster's fixtures before changing dependencies.

**Plan B.** Maintain the experimental distribution as an owner-approved alternative. Compare a curated source with exclusive NuGet source mappings for matching package IDs against distinct experimental IDs with companion packages explicitly rebuilt against them. Matching IDs need unambiguous source selection, a fresh source-isolated package cache, deterministic locks, package signatures and provenance, and a rollback to a previously qualified set. Distinct IDs need explicit dependency rewriting through the full graph, including RichTextKit and SkiaSharp.HarfBuzz, plus a controlled fixture that consumes those same package IDs as a downstream app. A package alias or asset exclusion leaves dependency resolution unchanged. Preserve license declarations and verify the external consumer restore before choosing either strategy.
[NuGet dependency resolution](https://learn.microsoft.com/en-us/nuget/concepts/dependency-resolution) · [NuGet package source mapping](https://learn.microsoft.com/en-us/nuget/consume-packages/package-source-mapping)

**Acceptance.** Use locked restore and a lightweight MSBuild gate after package asset resolution to check the resolved graph and actual compiler/runtime inputs against a pairing manifest. Reject mixed provenance, incompatible versions, unexpected RID assets, missing companions and late replacements. Check publish output after copying and inspect bundled or packaged output for self-contained, trimmed, single-file, NativeAOT and Android variants as applicable. Require exactly one verified managed/native mapping per RID, with a matching digest for deployed native bytes. Test intentionally mixed restore, wrong native revision, duplicate library and a modified downstream publish file. Successful restore, publish and smoke execution of the controlled downstream graph are the acceptance conditions for a distribution solution.


## Integration review

The required build passed for `ef982aed0f51a2ff2490f8f67b4ff3026b1437af` and #586 merged into develop/2.0.0 as `bed1e566b044861a612eac707cb63522c6037a2d`. The final review verified the exact archive and reran the deterministic queue checks. The standalone Windows fixture owns one Canvas lease, at most two pending frames, a pool of at most two synchronization sets and one live swapchain. It drains both graphics and present proof before replacement. Normal polling makes no explicit fence waits. The terminal 250 ms budget quarantines a session with unproven ownership. The process-level quarantine applies to the single-window qualification path. Broader window concurrency and a recoverable native ownership policy require separate validation. [#586](https://github.com/ProGraMajster/ModernFormsNext/pull/586) · [Required build](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/47685013783/job/146194515494) · [Isolated Android WSI probe](MODERNFORMSNEXT-2.0.0-VULKAN-CORE-WSI.md)

### Prerequisites for reclaiming quarantined sessions

A future reaper should retain the full owner and poll the stored engine completion, graphics, acquisition and maintenance present evidence from the original dispatcher. Each unresolved operation needs a positive terminal witness. Keep the queue bounded during the poll. A repeated timeout leaves the session quarantined. Device loss needs a separately qualified teardown policy. A later successful frame on a peer window does not prove retirement for the quarantined owner.

Give the quarantined native drawable its own identity and destruction record. A numeric Win32 handle can be reused after the parent destroys a child. Check lifetime identity before any late native window operation. Order release of a proved-retired generation before releasing its retained session, surface and remaining native window ownership. A detached target must never request another frame.

Keep a budget for quarantined sessions and their estimated retained resources separately from ordinary window admission. Estimate known allocations by device, generation, extent, format and image count, and report unknown driver allocations separately. The three-owner cap belongs to the experimental fixture. A later production policy needs measured device and process budgets, per-owner accounting, a bounded reaper, and the configured fallback when a new native target cannot safely be admitted. Existing healthy owners must keep progressing. First exercise late and absent proofs with a deterministic clock and a simulated native window epoch. Then run controlled larger and repeated multiwindow trials. [Maintenance1 and Graphite evidence](MODERNFORMSNEXT-2.0.0-GRAPHITE-SHARED-HOST.md#maintenance1-and-extended-android-image-churn)

### Repeated larger Windows surfaces

On RTX 5090, each engine at `fa1257a12b754ad73371060f8891f3b75ffba4c3` opened a persistent 1440 × 900 logical-pixel Form and four consecutive pairs of secondary Forms. Both windows in each pair presented at their initial extents and then at confirmed successor pixel extents of 1280 × 800 and 1220 × 760. The two-slot queue kept three owners concurrently, returned to one after each pair closed, and reached zero after closing the persistent peer. Both engines retired all 17 swapchains with KHR maintenance1 and zero synchronization validation errors.

| Process Private Bytes, MiB rounded | Ganesh | Graphite |
| --- | ---: | ---: |
| Persistent peer before pairs | 373 | 397 |
| Peak observed during pair trials | 574 | 679 |
| After the last pair closed | 548 | 648 |
| 25 s idle with the peer open | 431 | 529 |
| After the peer closed | 144 | 137 |

These were two serial correctness trials with synchronization validation. The samples show process memory during teardown and idle, and do not establish comparative production performance or driver-only residency. The healthy retirement path reached zero retained owners. The separate timeout scenario remains the evidence for held owners, fallback and peer progress.

The first startup lacked the local validation layer path and exercised Software fallback. Both final trials set the verified layer path. The exact fixture SHA-256 is `00a5037c2f684924350be93295689982fd4bc97ba1072003b86190a1aac7e580`. The owner store contains 11 verified files in `2.0.0/S02-f9-windows-large-multiwindow/fa1257a12b754ad73371060f8891f3b75ffba4c3/20261209`. Its `SHA256SUMS` digest is `cf2e1ae9f98e353f434f613b0e256082afa2a16e281021d0329a755f999e25b7`.

### Deterministic late-proof observation

A simulated timeout kept an owner in the fixture budget. Later graphics completion by itself left the frame and the owner retained. Once the independent presentation proof arrived, the existing close poll retired the frame. Admission opened only after the owner released its reservation explicitly. This verifies the queue rule and owner handoff with a deterministic clock. The native Windows target still requires lifetime identity and a qualified reaper to perform that handoff outside the fixture.

The source is `8587d0b762cf386debe4ea991fa73a263b464b41`. The two-file owner-store receipt is under `2.0.0/S02-f9-windows-late-proof/8587d0b762cf386debe4ea991fa73a263b464b41`. The `SHA256SUMS` digest is `c3958bcad8a4463a632d9187aec0cf82d7e9c13e79835dec5644662fcf8f6f6d`.
