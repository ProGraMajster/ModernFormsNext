# ModernFormsNext 2.0.0 — Android Vulkan without swapchain maintenance

The isolated ARM64 SurfaceView fixture completed seven physical cases on 8 December 2026. Image reacquisition and previous-swapchain retirement were confirmed in core mode on Mali-G52 and Adreno 750. Terminal retirement remains unproven in core mode on both devices. The NX769J maintenance1 control retired all resources tracked by the probe across resize, Activity recreation and close. [Draft #631](https://github.com/ProGraMajster/ModernFormsNext/pull/631)

The tested source is `f1cb11264839ab91d7e1f05a7ee8e45c4bfb878c`. The signed APK SHA-256 is `5b4069a05c8b971e7c2889486302916ea254e215305ae4a65990e6e5cc00ab82`. The Release ARM64 build completed with zero warnings and zero errors, and the APK passed 16 KiB package alignment. ADB verified the installed APK digest on both devices. The probe runs independently of the framework and used Khronos synchronization validation 1.4.363.1 in all seven cases.

## Device and extension evidence

ADB `cmd gpu vkjson` identified the two GPUs. The fixture independently confirmed the listed device API, extensions and feature flags, and selected queue family 0 for graphics and presentation on the live Android surface.

| Android model | Android | Physical GPU | Device API | Driver | Maintenance and present-wait inventory |
| --- | --- | --- | --- | --- | --- |
| M2003J15SC | 12 | Mali-G52 | 1.1.131 | Arm r26p0, raw `0x06800000` | `VK_KHR_swapchain`. Neither maintenance1 variant, present ID nor present wait was advertised. |
| NX769J | 16 | Adreno 750 | 1.3.128 | Qualcomm dd5c2581a8, raw `0x802FA02C` | `VK_EXT_swapchain_maintenance1`. KHR maintenance1 and both present ID/wait generations were absent. |

The probe prefers the KHR maintenance1 feature when both the feature and its surface dependencies are available. The EXT path supplies the positive control for NX769J. Both names share the present-fence structure ABI. Probe the independent `presentId`, `presentWait`, `presentId2` and `presentWait2` feature flags only when advertised. The present-wait calls operate on eligible non-retired swapchains and can return before a frame is displayed or return an error on a stale surface. A follow-up must establish which witness safely retires each resource before using those extensions as a general terminal contract. [KHR maintenance1](https://docs.vulkan.org/refpages/latest/refpages/source/VK_KHR_swapchain_maintenance1.html) · [Present wait](https://docs.vulkan.org/refpages/latest/refpages/source/vkWaitForPresentKHR.html) · [Present wait 2](https://docs.vulkan.org/refpages/latest/refpages/source/vkWaitForPresent2KHR.html)

## Ownership proof

The probe submits one graphics operation at a time and uses a separate render-finished semaphore for each swapchain image. A signaled acquire fence during reacquisition of the same image proves that the previous presentation wait released that semaphore. The new graphics submission also waits on its own acquire signal. The graphics fence retires the command buffer. The maintenance path polls its separate present fence. Each step stays on the owning Android looper. Acquire attempts use a zero timeout and a two-second progress limit. [Khronos semaphore reuse](https://docs.vulkan.org/guide/latest/swapchain_semaphore_reuse.html)

For recreation, keep at most one previous swapchain. Complete its graphics before replacing it. The core-only path waits for the reacquisition that proves the first accepted present on the same-surface successor. Both generations use FIFO on the same queue. Resize requests coalesce while the old generation remains owned. If the successor fails to prove retirement in two seconds, stop the experiment. A stale acquire can consume its graphics dependency without presenting an image. [Khronos swapchain recreation sample](https://docs.vulkan.org/samples/latest/samples/api/swapchain_recreation/README.html)

At terminal close, core WSI may leave the last present unproven because a new acquire or successor present is unavailable. A failed present may still enqueue a semaphore wait. The probe records `Unproven` in this case, holds its native window and Vulkan generation as a bounded quarantine, and rejects another session in that process. The renderer remains unavailable for production in this configuration. Graphics completion and idle calls establish no presentation-engine ownership proof here. [vkQueuePresentKHR](https://docs.vulkan.org/refpages/latest/refpages/source/vkQueuePresentKHR.html)

## Physical results

The counts below refer to accepted Vulkan queue presents and synchronization witnesses recorded by the fixture. The experiment measured WSI resource ownership.

| Device | Case | Accepted presents | Graphics fences | Image reacquisitions | Present fences | Swapchains destroyed | Pending presents on close | Terminal result |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | --- |
| M2003J15SC | Core, fixed-size resize | 30 | 30 | 22 | 0 | 1 | 4 | `Unproven` |
| M2003J15SC | Core, Activity rotation | 30 | 30 | 22 | 0 | 1 | 4 | `Unproven` |
| M2003J15SC | Core, Home and return | 52 | 52 | 48 | 0 | 0 | 4 | `Unproven`, session held |
| NX769J | Core, fixed-size resize | 30 | 30 | 20 | 0 | 1 | 5 | `Unproven` |
| NX769J | Core, Activity rotation | 30 | 30 | 20 | 0 | 1 | 5 | `Unproven` |
| NX769J | Core, Home and return | 49 | 49 | 44 | 0 | 0 | 5 | `Unproven`, session held |
| NX769J | EXT maintenance1, two Activity instances, fixed-size resize and close in each | 60 | 60 | 0 | 60 | 4 | 0 | `Retired` in both instances |

All seven cases logged zero Vulkan validation errors and zero unsafe submissions. In each core resize and rotation case, the first accepted present on the same-surface successor was present 13. Reacquiring that image provided the witness used to destroy the previous swapchain. The maximum was two simultaneous generations. Both Home and return cases destroyed and recreated the Android SurfaceView. On return the probe remained quarantined and did not open a second Vulkan session. The logs contain no `VK_ERROR_SURFACE_LOST_KHR` result.

Fixed-size callbacks changed the holder from 1080×2110 to 810×1582 on Mali and from 1116×2480 to 837×1860 on Adreno. Rotation changed the holder to 2110×1080 and 2480×1116 respectively. Each case created a successor swapchain at the original Vulkan image extent. These cases cover Android surface callbacks and swapchain recreation at the reported extent. The maintenance control also confirmed terminal drain on both sides of Activity recreation. Each of its two sessions completed 30 graphics fences, 30 present fences and destruction of two swapchains.

The first Mali runs stopped in the fixture during extension binding. The fixture now resolves Vulkan commands through the instance and device that enabled their extensions. The final candidate used `VK_EXT_debug_utils` on both phones. The optional legacy `VK_EXT_debug_report` path compiled and was not selected in these runs.

Core-only Android support remains blocked on a documented and qualified terminal ownership proof that works when no further image acquisition or successor presentation is possible. Public production support additionally requires framework-host qualification and separate owner approval.

## Reproduction and evidence

Build the standalone `AndroidWsiQualification.csproj` with the Android workload and `ValidationLayerPath` set to the reviewed ARM64 Khronos validation library. Capture the `MfnWsiProbe` and `MfnWsiValidation` tags for each probe process. Use `--ez resize true` for fixed-size resize, `--ez rotate true` for Activity rotation, or `--ez resize true --ez maintenance true --ez recreate true` for the NX769J maintenance control. For Home and return, start with `--ez keepOpen true`, wait for presentation, then send Home and reopen the same Activity without clearing the process.

The owner evidence store contains the signed APK, 28 raw attempts including diagnostic failures, and machine-readable qualification results. Its `2.0.0/S02-f10-android-core-wsi/f1cb11264839ab91d7e1f05a7ee8e45c4bfb878c/physical-20261208` directory contains 106 verified files. The `SHA256SUMS` digest is `fd1af6c86defbbc08fbb51c26a08ccc7fafee087873a50221e0181d844dc9c6d`.

The initial source `9b00d58b87583c2ce33366f3c794270153976bbe` and APK SHA-256 `60497fdd57d33ffc389ac01fe8d18289fd79fff27fc75ef95db667b5cb449c80` remain historical evidence. The inventory and build receipt in `2.0.0/S02-f10-android-core-wsi/9b00d58b87583c2ce33366f3c794270153976bbe` contain eight verified files with `SHA256SUMS` digest `cf9624a28d77599321850eb3fce16eaa710a3e84676446d661737d9674e0c01b`.
