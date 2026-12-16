# ModernFormsNext 2.0.0 — S02-b report

**Integrated with `develop/2.0.0`.** PR #558 merged as `ad10f5ae155b299ff0ed2f9047586a5b519d1846` after success of required `build` for `d43abbad7074f803969bdc5c777c0a58b6f5cd06`. S02-b extended existing TestHost before qualification of migration SkiaSharp. [#64](https://github.com/ProGraMajster/ModernFormsNext/issues/64) · [PR #558](https://github.com/ProGraMajster/ModernFormsNext/pull/558) · [Required CI](https://github.com/ProGraMajster/ModernFormsNext/pull/558/checks)

## Integration of S02-a and base 3.x

PR #557 was merged as `6dc3b14b69d853e798ee01daefbe683efe79a56a` after success of required `build` for `feeee7b2913fbee0e3c1f7f4a6cd9406d4672434` on the current base. `baseline-perf` is met for two Windows software scenarios on SkiaSharp 3.119.2. Archive 66 107 B contains eight raw trials, reports, metadata, and checksums. Measurement comes from revision `5ee4218fcb05b08e621915552fe64ef0d5aa2629`. Trials were re-verified based on saved data.

In measurement, approx. 238 968 B managed allocation per frame and median callback interval approx. 26–31 ms at request 16 ms were noted. This is reference data for further analysis. Viewport updates, paint callbacks, and physical presentation are separate metrics. Measurement does not include physical presentation. In the next controlled pair, GPU driver version, full monitor mode, and power profile must be collected. #114 and #58 remain open. [Report S02-a](MODERNFORMSNEXT-2.0.0-S02-A-REPORT.md) · [Measurement archive](https://github.com/ProGraMajster/ModernFormsNext/blob/e2f3040d7c626e6afb6988624fd255c6a80b467e/docs/development/2.0.0/evidence/performance-baseline-windows-5ee4218.zip) · [PR #557](https://github.com/ProGraMajster/ModernFormsNext/pull/557) · [Required CI #557](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/46058440564/job/140706590486)

## Audyt #64

Full issue description, owner alignment with 3 in October, production code, tests, and guide included. The older phase breakdown describes the history. [Uzgodnienie #64](https://github.com/ProGraMajster/ModernFormsNext/issues/64#issuecomment-5971293387)

| Area | Existing capabilities and coverage | Confirmed absence and resolution |
| --- | --- | --- |
| Windows, controls, and lifecycle | `ModernFormsTestHost` and `TestWindowHost` use Form, layout, and the real tree. Tests cover closing, reentrancy, multiple windows, cleanup, and application state restoration. | The same lifecycle was used in new cases and consumers. |
| Dispatcher i animacje | `UiTestDispatcher` performs work and reports exceptions. `TestClock` controls the production scheduler and timers. | Animation step and expected changes are also verified by the package consumer. |
| Mysz, klawiatura, fokus, Tab, IME | `TestInput` routes raw mouse/keyboard, wheel, and committed text through existing input. Tests include focus, validation, navigation, clicks, and shared text composition. | Late `MouseUp` after `CaptureLost` could trigger a click. The router cancels pending buttons before cleanup callbacks. New presses work normally. |
| Touch, gestures, and transfer | Controls used shared `IWindowSurfaceInput` and existing surface routing. Earlier `SkiaControlSurface` tests covered basic gestures and cancellation. | `TestInput.Touch` provides identifiable contact to the real window or popup adapter. Tests include separate properties for two contacts, cancel, late events, and scroll cancellation. |
| Popup i modal | Production `ShowDialog`, modal focus, `TestPopupHost`, custom input, geometry, and popup image. | Failure report adds live popup data, including focus and its events. |
| Layout, DPI, invalidation, clipping, raster | Structural snapshots and `CaptureRenderedSnapshot` use real paint. Tests cover fractional scaling, text, geometry, animation, and partial repaint. | Added text change from DynamicResource and theme change under clip at 100%, 125%, and 200%. The result of partial paint must be identical to full paint. |
| Binding, resources, and themes | Tests use `DataBindings`, `BindingSource`, ThemeManager, and scoped platform services. | Covered the impact of resource and theme updates on raster output. |
| Virtualization, recycling, and Page/AppShell | #55 and #12 provided correct contracts. The repo contains tests for ItemsControl, CollectionView, Page, and AppShell. | Connected AppShell to the existing CollectionView factory for 100 000 items. The test covers scrolling and recycling, end via production routing, focus and selection upon return, source swap, and dispose. |
| Diagnostics and cleanup | Existing detached trees and geometry, pending dispatcher, exceptions, animations, focus, and input history. | `Dump()` includes visibility, viewport/DPI, tree, focus, invalidations, and the last types of popup events. It does not persist typed text or screenshots. |
| Konsumenci pakietu | `ModernFormsNext.Testing` has its own package with neutral `net10.0`. | One fixture played on both TFMs in separate projects outside the repo reference graph. |

Touch simulation goes through the adapter used by Android for common hit testing, capture, and scrolling. Windows message test goes through the real HWND, without a physical mouse. Results for real devices, system IME, native view hosting, and accessibility bridges come from separate qualifications. [Przewodnik TestHost](../../testing/testhost.md)

<a name="wykonana-walidacja"></a>

## Completed validation

Packages with `e3726d9be60a5a76d277c7bc09ad2a020b744c4a` code were tested with the fixture in revision `add5651ebf55771401dbeee71af9e2917bb2d240`. Restore, Release build, and execution with a separate NuGet cache passed for both versions.

| Scope | Result |
| --- | --- |
| `Invoke-SelectiveTests.ps1`, TestHost, and dependent behavior tests | **511/511**Routing, focus/validation, popup, lifecycle, AppShell/Page, resources, clock, DPI, renderer, clipping, and snapshots. |
| `Invoke-SelectiveTests.ps1`, native Windows backend | **10/10**. In this `WM_CANCELMODE`, a delayed release and another valid click on the actual HWND. |
| `Test-TestHostPackageConsumer.ps1 -RuntimeMajor 10` | **PASS**. TFM `net10.0`, SDK 10.0.404, loaded CLR .NET 10.0.15, Skia native 119.0. |
| `Test-TestHostPackageConsumer.ps1 -RuntimeMajor 11` | **PASS**. TFM `net11.0`, SDK 11.0.100, loaded CLR .NET 11.0.0, Skia native 119.0. |
| SDK ApiCompat, kandydat vs opublikowany `ModernFormsNext.Testing` 1.12.1 | **PASS**, no breaking changes. The DLL set in the checked package is byte-identical to the DLL in the package used by consumers. |

Build of projects used by the consumer completed without warnings and errors. Selective tests completed without errors and omissions. Full regression is performed by mandatory CI on PR. Local logs and TRX were saved in `artifacts/stage2-b/testhost-final/` and `native-02/`. Package results are in `consumer-net10-02/result.json`, `consumer-net11-02/result.json`, and ApiCompat in `api-check-refs.log`, under the same stage directory. Dependencies ModernFormsNext were verified after SHA-512 of their files `.nupkg`. Candidate Testing SHA-256 is `7155a561607d98b47094a6805870ed6d2a74124e9d419b344dc1f8970e7208f5`. No packages were published.

API Compatibility. The only new public method is `TestInput.Touch(int, ControlSurfacePointerAction, Point)`. Existing signatures and package resources are preserved. `Dump()` has an additional popup section. The production behavior change concerns a delayed release after canceling an active mouse sequence. A normal non-cancelled click preserves the existing routing order. The renderer and visual test limits have not been changed.

## Readiness and remaining dependencies

S02-b infrastructure has deterministic cases necessary to compare common behavior with the software SkiaSharp 4.x path, including identical partial/full paint conditions and controlled DPI, text, and resources. S02-c includes a separate text corpus #337, comparison #419, packages, and runtime. Native presentation, timing, GPU, and Android on devices require proper evidence outside of TestHostem.

#64 remains open. Extended gestures inherit the production contract
[#181](ISSUES-AUDIT.md#issue-181), and transfer and native drag-and-drop [#57](ISSUES-AUDIT.md#issue-57) and [#308](ISSUES-AUDIT.md#issue-308). Platform-specific criteria also apply. Milestones and delivery scope are preserved.

Master Plan designates S02-a and S02-b as integrated. The owner approved S02-c. [Master Plan](MASTER-PLAN.md) · [Canonical data](implementation-plan.json) · [Tracker](STAGE-TRACKER.md)
