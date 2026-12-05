# Experimental Graphite Vulkan on Android

The pinned experimental pair completed a foreground resize and a background/foreground cycle on the physical NX769J with Android 16 and Adreno 750. The run kept Vulkan 1.3, the acquisition fence, the render-complete semaphore, the presentation fence, and synchronization validation. The source revision was `514acbfd1c2afcb8767ddd359c34e7b76249312c`. Both hashes matched the [experimental build record](MODERNFORMSNEXT-2.0.0-GRAPHITE-EXPERIMENTAL-BUILD.md). The APK SHA-256 was `f186ba1c42170365b9d5c4c7fb0de4f1e94230b8a566774fef4b8aaae7f38e05`.

| Event | Native surface | Swapchain extent | Frames | Composed marker (RGB) |
| --- | ---: | --- | ---: | --- |
| First foreground | 1 | 480 × 400 | 6 | 238, 70, 32 |
| Actual SurfaceView resize | 1 | 560 × 440 | 6 | 38, 208, 120 |
| Return from Home | 2 | 560 × 440 | 6 | 38, 208, 120 |

Every frame reported Graphite completion and a presentation fence. The three generations reported zero validation errors. The test read the original pixel from three actual Android screen captures. The same Activity instance stopped on Home, lost surface 1, resumed with surface 2, and destroyed surface 2 and the Activity on explicit finish. The fixture released each borrowed native window after Vulkan teardown, before recording the lifecycle progression.

The earlier timed trial recorded six frames followed by a destroyed surface, with insufficient lifecycle detail to identify the original trigger. The old runner used one WindowManager dump field as its sole foreground signal and force-stopped the package if that check failed. A new diagnostic run reproduced a false foreground failure on the same handset while the Activity recorded gaining focus. The successful run checked the Activity's focus and current platform state before each capture. It drove resize, Home/resume and finish separately, and kept the screen awake only while the fixture owned its window. The original observation remains historical. This experiment provides direct evidence for ordinary Android surface teardown and recreation outside the production renderer.

Coverage is limited to the diagnostic SurfaceView, one queue family, one in-flight frame and this hardware. Each resize or recreated surface gets a fresh Vulkan session. Production host integration, in-flight device loss and extension-free presentation remain open. The `vulkan-feasibility` production gate remains blocked. [Android surface lifecycle](https://developer.android.com/reference/android/view/SurfaceHolder.Callback) · [Earlier presentation evidence](MODERNFORMSNEXT-2.0.0-GRAPHITE-PRESENTATION.md)

The owner evidence store `2.0.0/S02-graphite-android-lifecycle/514acbfd1c2afcb8767ddd359c34e7b76249312c` contains 10 files. `SHA256SUMS` SHA-256 is `3fa32ca6da3b388f8dbe23ce9a0171630a65430c6353e76c53c9894c71b21f1a`.
