# ModernFormsNext 2.0.0 — Android Vulkan without swapchain maintenance

The isolated ARM64 SurfaceView fixture at `9b00d58b87583c2ce33366f3c794270153976bbe` built with synchronization validation available and requires only the core Android WSI extensions plus `VK_KHR_swapchain` in its core mode. The APK digest is `60497fdd57d33ffc389ac01fe8d18289fd79fff27fc75ef95db667b5cb449c80`. The devices were occupied, so the APK and the maintenance positive control await physical execution. The APK is separate from the framework applications. [Draft #631](https://github.com/ProGraMajster/ModernFormsNext/pull/631)

## Current device inventory

ADB `cmd gpu vkjson` enumerated the following physical devices and drivers. The fixture independently queries extensions, device feature booleans and the graphics/present queue on the live Android surface. Those fixture results are pending.

| Android model | Android | Physical GPU | Device API | Driver | Maintenance and present-wait inventory |
| --- | --- | --- | --- | --- | --- |
| M2003J15SC | 12 | Mali-G52 | 1.1.131 | Arm r26p0, raw `0x06800000` | `VK_KHR_swapchain`. Neither maintenance1 variant, present ID nor present wait was advertised. |
| NX769J | 16 | Adreno 750 | 1.3.128 | Qualcomm dd5c2581a8, raw `0x802FA02C` | `VK_EXT_swapchain_maintenance1`. KHR maintenance1 and both present ID/wait generations were absent. |

The probe prefers the KHR maintenance1 feature when both the feature and its surface dependencies are available. The EXT path supplies the positive control for NX769J. Both names share the present-fence structure ABI. Probe the independent `presentId`, `presentWait`, `presentId2` and `presentWait2` feature flags only when advertised. The present-wait calls operate on eligible non-retired swapchains and can return before a frame is displayed or return an error on a stale surface. A follow-up must establish which witness safely retires each resource before using those extensions as a general terminal contract. [KHR maintenance1](https://docs.vulkan.org/refpages/latest/refpages/source/VK_KHR_swapchain_maintenance1.html) · [Present wait](https://docs.vulkan.org/refpages/latest/refpages/source/vkWaitForPresentKHR.html) · [Present wait 2](https://docs.vulkan.org/refpages/latest/refpages/source/vkWaitForPresent2KHR.html)

## Ownership proof

The probe submits one graphics operation at a time and uses a separate render-finished semaphore for each swapchain image. A signaled acquire fence during reacquisition of the same image proves that the previous presentation wait released that semaphore. The new graphics submission also waits on its own acquire signal. The graphics fence retires the command buffer. The maintenance path polls its separate present fence. Each step stays on the owning Android looper. Acquire attempts use a zero timeout and a two-second progress limit. [Khronos semaphore reuse](https://docs.vulkan.org/guide/latest/swapchain_semaphore_reuse.html)

For recreation, keep at most one previous swapchain. Complete its graphics before replacing it. The core-only path waits for the reacquisition that proves the first accepted present on the same-surface successor. Both generations use FIFO on the same queue. Resize requests coalesce while the old generation remains owned. If the successor fails to prove retirement in two seconds, stop the experiment. A stale acquire can consume its graphics dependency without presenting an image. [Khronos swapchain recreation sample](https://docs.vulkan.org/samples/latest/samples/api/swapchain_recreation/README.html)

At terminal close, core WSI may leave the last present unproven because a new acquire or successor present is unavailable. A failed present may still enqueue a semaphore wait. The probe records `Unproven` in this case, holds its native window and Vulkan generation as a bounded quarantine, and rejects another session in that process. The renderer remains unavailable for production in this configuration. Graphics completion and idle calls establish no presentation-engine ownership proof here. [vkQueuePresentKHR](https://docs.vulkan.org/refpages/latest/refpages/source/vkQueuePresentKHR.html)

## Physical cases queued

| Case | Expected evidence |
| --- | --- |
| Mali-G52 and Adreno in core mode | Record actual image reacquisition, semaphore reuse, accepted presents and separate graphics proofs under synchronization validation. |
| Resize on each device | Record previous-generation retirement after a same-surface successor witness, or the timeout and bounded hold. |
| NX769J maintenance1 control | Confirm present-fence retirement across resize, Activity recreation and terminal close. |
| Background and foreground | Capture SurfaceView destruction, missing-witness shutdown and the controlled decision to withhold a second Vulkan session. |
| Core-only final close and native surface loss | Measure any unproven pending present, retain the native owner and record the precise result. A logically lost SurfaceView and a returned Vulkan surface error are reported independently. |

Public Android Vulkan support requires a successful terminal contract, the framework-host integration and separate owner approval. The immediate next action uses the isolated fixture on Mali-G52 and NX769J before modifying the framework renderer.

Build the standalone `AndroidWsiQualification.csproj` with the Android workload and `ValidationLayerPath` set to the reviewed ARM64 Khronos validation library. The current APK passed 16 KiB package alignment. Use the same APK across devices and capture the `MfnWsiProbe` and `MfnWsiValidation` tags. After installation, start the resize case with the activity flag `--ez resize true`. Add `--ez maintenance true --ez recreate true` for the NX769J control. The evidence store includes the device selection and replay scripts.

The owner evidence store contains 8 verified files in `2.0.0/S02-f10-android-core-wsi/9b00d58b87583c2ce33366f3c794270153976bbe`. The `SHA256SUMS` digest is `cf9624a28d77599321850eb3fce16eaa710a3e84676446d661737d9674e0c01b`.
