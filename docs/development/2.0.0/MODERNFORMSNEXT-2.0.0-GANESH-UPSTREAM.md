# ModernFormsNext 2.0.0 — Ganesh Vulkan upstream contribution

The published feature request is [SkiaSharp #5977](https://github.com/mono/SkiaSharp/issues/5977). Searches of open and closed issues for Ganesh, external semaphores, Vulkan swapchain synchronization and mutable texture state found the original availability issue [#252](https://github.com/mono/SkiaSharp/issues/252) and the separate Graphite views issue [#4721](https://github.com/mono/SkiaSharp/issues/4721). The new issue includes the standalone release-contract reproducer and hardware scope for the verified offscreen experiments. The proposed public signatures remain open for maintainer review. [Vulkan interop strategy](MODERNFORMSNEXT-2.0.0-VULKAN-INTEROP-STRATEGY.md)

## Two coordinated changes

1. **mono/skia**. Introduce additive C exports that borrow a Vulkan semaphore, use the existing Ganesh wait, flush with presentation access or mutable texture state, and return separate flush and semaphore outcomes. Keep checked submission and image state query explicit. Validate native types, 64-bit non-dispatchable handles, Vulkan-disabled builds and destruction paths.
2. **mono/SkiaSharp**. Pin and identify the native revision, update binding descriptions, regenerate declarations, and layer the accepted managed API over those outputs. Preserve the existing `void Submit` API and test the new checked result separately. Qualify against the matched native build. Check failure, borrowed handle lifetime, layout/queue state, release ABI and physical presentation on the relevant targets.

The two changes remain a contribution plan. Graphite uses recorder-owned surfaces, recording insertion and separate retirement primitives. The Graphite proof provides platform evidence and does not add the Ganesh APIs. [Graphite presentation](MODERNFORMSNEXT-2.0.0-GRAPHITE-PRESENTATION.md)

## Separate stable SkiaSharp recommendation

Qualify 4.158.1 in a dedicated production dependency PR if the project proceeds with a stable update. It fixes Windows x64 image decoding, surface snapshots, transformed sampling and SkSL inlining. It also improves delivery of pending Ganesh submitted callbacks at teardown. Both 4.158.1 and 4.159.0 refresh Brotli, Expat, libpng and zlib. Those bundled dependency updates are relevant to decoder security and maintenance. This audit assigns no specific CVE to a ModernFormsNext execution path.

The 4.159.0 milestone adds sampling, glyph-atlas, shader and other graphics changes and needs a broader parity and performance comparison. For either candidate, verify actual package signatures, native RIDs, Android, software rendering, text/image parity and the existing WGL, ANGLE and GLES lifecycles. Include targeted PerformanceLab comparisons for affected workloads. Neither stable candidate contains the required Ganesh or Graphite Vulkan handoff. Keep this update separate from the locally built Graphite interop pair. [4.158.1 release notes](https://mono.github.io/SkiaSharp/docs/releases/4.158.1.html) · [4.159.0 release notes](https://mono.github.io/SkiaSharp/docs/releases/4.159.0.html)
