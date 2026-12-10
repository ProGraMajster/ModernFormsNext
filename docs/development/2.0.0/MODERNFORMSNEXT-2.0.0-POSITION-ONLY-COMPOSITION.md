# Position-only control composition qualification

This is the production geometry follow-up to the paired candidate in [#645](https://github.com/ProGraMajster/ModernFormsNext/pull/645). It starts at the integration branch and contains the geometry change without the experimental recycling policy. The paired CPU, RAM, WDDM and transfer data remain in the [original report](https://github.com/ProGraMajster/ModernFormsNext/blob/e11c5ce7cb51f69c374a062e6040450e95e3fd9d/docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-S02-G1-CONTROL-CACHE-REPORT.md).

A same-size move invalidates the composition owner and retains trusted local pixels. Previous paint provenance and current renderer registration both matter. Switching back to the stock Label renderer after only partially repainting a custom-rendered bitmap leaves that buffer ineligible until a full repaint. Non-stock control types and custom interaction effects keep the conservative path.

## Qualification

The focused Windows tests cover partially visible nested controls, newly exposed pixels, cached ancestors, z-order, custom position-dependent painters and partial repaints after restoring a renderer. The same run exercised core animation, vector geometry and reentrant ItemsControl layout. It passed 86 tests.

A separate focused Release run passed 87 rendering damage, parent notification, CollectionView, ItemsControl reentrancy and interaction effects tests. This run included control reparenting and container retirement callbacks that change the parent during the operation.

| Backend | Environment | Observations |
| --- | --- | --- |
| Ganesh Direct3D 12 | RTX 5090, validation enabled | 10 frame receipts. Pixel-identical move, old location erased, resize, synthetic DPI, minimize/restore and hide/show. Zero debug errors. |
| Ganesh Vulkan | RTX 5090, synchronization validation | 16 frame receipts. Same move and pixel checks, resize, synthetic DPI and close with an active lease. |
| Graphite Vulkan | RTX 5090, pinned experimental pair | 8 frame receipts. Same move and pixel checks, resize and synthetic DPI. |
| Software and OpenGL ES | NX769J, Android 16 | 140 frames each. The real Form reported reuse of the same clean stock Label bitmap, and the active renderer matched the request. |

Windows used framework source `13cac87`. Android used `df66494` with the same production geometry code and a test-only marker. The successful Android APK SHA-256 was `0ffc2df461abe70d13ad5bc25741b51017b01a9c03998d01f51774e718a44673`. The initial Android packaging invocation forced assembly compression off and failed in native initialization at `compressed_assembly_count`. Building with compression restored fixed the qualification package. The Android receipt checks bitmap identity and actual frame callbacks. It carries no device screenshot comparison.

### Native peer and popup ordering

Two visible Direct3D 12 forms ran with the Release framework assemblies built from `0fc440594eb0ebe4811be36b06e9cff77592ecc9`. The [composition fixture](https://github.com/ProGraMajster/ModernFormsNext/blob/f6a2088686bfaed7c868b59b82b6a2cc2b4d5209/scripts/tests/fixtures/GpuQualification/Direct3D12/Framework/Direct3D12CompositionProbe.cs) from [#643](https://github.com/ProGraMajster/ModernFormsNext/pull/643) used the same pinned Ganesh interop pair on each adapter.

Both the RTX 5090 and Intel UHD 770 passed at 96 DPI. The sampled Desktop Window Manager pixel tracked the white child `HWND`, the blue framework popup covering it, and the white child after popup dismissal and both forms resizing. The primary form presented again after the other closed. Each run recorded three primary and two secondary frame receipts, two independently retired sessions, and zero validation errors. The debug layer continued to report four `CreateSamplerComparisonFuncIgnored` warnings per adapter.

The host had one active physical display and a virtual second display. Mixed-DPI transitions between physical displays remain open for hardware qualification. The existing logical clipping, focus and damage APIs are unchanged. The Software renderer remains the default.

## Evidence

Owner archive `2.0.0/S02-g1-position-only-composition/20261210` has 15 verified files. Manifest SHA-256 `ec7f8ba205942cd1bcac589e93089d4c2b087069dbc28a2fc1cb98765fd215e2`.

Owner archive `2.0.0/S02-g1-position-only-composition/20261210-native-peer-0fc4405` has 11 verified files, including frame receipts, input assembly hashes, display inventory and focused test results. Manifest SHA-256 `2f443de6045e5dbdf21d0ecaeb54c608feca77854415373e9112eb11a7f12eeb`.
