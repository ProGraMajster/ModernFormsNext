# ModernFormsNext 2.0.0 — GPU interop integration review

## PR #573 integrated

The approved strategy head was `e2b7520baba645fb72415aeb8ed2d5e25255ef4a`. The follow-up `e611bc845a5b55a088e7a02187953ac55ec86b5a` corrected two Android plan labels and recorded the live issues, PRs and three independent workstreams. The final diff was reviewed and the required `build` completed successfully on that exact head against `b3c51202191ec6439ce59de8f892c0cf8976ac29`.

The pull request was merged into `develop/2.0.0` as `834a69d6d5f02e4826bb5fb53692b7016ef3419f`. The integrated evidence remains offscreen for released SkiaSharp. The production `vulkan-feasibility` gate retains its blocked status. [PR #573](https://github.com/ProGraMajster/ModernFormsNext/pull/573) · [Required build](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/47181116232/job/144520329922)

## PR #572 held after the correctness review

The previously validated head was `442ee09443b27ce9f111b1e1db67ccf2f46d53ce`. Its existing required build applies to that revision and preceding base. A focused hardware test queued an independent child invalidation inside the paint callback of a resized WGL or ANGLE target. The test required a child update to remain pending when the resize frame returned. The original implementation failed on RTX 5090 for both backends. `ValidateRect(child, 0)` validates the whole child update region, which can include damage unrelated to the resize. The trial replacement with `SWP_NOREDRAW` also failed the focused test. Its failure was retained for investigation in the owner evidence. [PR #572](https://github.com/ProGraMajster/ModernFormsNext/pull/572) · [Prior build](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/47170874199/job/144483559499) · [ValidateRect contract](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-validaterect)

| Case reviewed | Result |
| --- | --- |
| Independent update during painting | Runtime test failed on WGL and ANGLE. Hold integration until a targeted fix preserves the update. |
| Expose with unchanged size | The existing child `WM_PAINT` forwards to the parent. The earlier fixture passed a separate exposure after resize. |
| Reentry and stale generation | The shared adapter blocks a second active draw. The target checks parent dimensions, current scale and drawable support before submission and requests a successor for a stale frame. |
| Swap failure | The explicit region validation is after the checked swap. The failure path exits before that call and follows the existing recovery/fallback policy. |
| Close or hide | The target declines a hidden, minimized or disposed frame before the mutation. Active-frame disposal delays destruction through the paint scope. |
| Resize and DPI | The preceding physical fixture covered a synthetic 225% DPI transition and later paint. Combined in-paint DPI/resize remains a distinct candidate test for the repaired code. |

The old performance trial remains in the benchmark registry. WGL and ANGLE each changed from 192 to 96 callbacks. WGL CPU was 1640.62 to 1484.38 ms and ANGLE CPU was 937.50 to 1265.62 ms. ANGLE Private Bytes were 300.05 to 258.83 MiB. The review did not isolate causality for the ANGLE CPU increase. A new correctness candidate needs a focused hardware reproduction, synchronization against the new development base and fresh required CI before an integration decision. #572 remains Draft and #566 remains open. [Original matched report](https://github.com/ProGraMajster/ModernFormsNext/blob/442ee09443b27ce9f111b1e1db67ccf2f46d53ce/docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-S02-G1-A-REPORT.md)

The independent interop experiment is scoped in [Draft PR #575](https://github.com/ProGraMajster/ModernFormsNext/pull/575). The development branch retains its software default. The stable remote branch and `v1.12.1` both resolve to `7c8e25c4955b3a1cfedae5c7355e076735f7bd9d`.
