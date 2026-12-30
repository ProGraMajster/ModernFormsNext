# ModernFormsNext cross-platform sample

This directory is one multi-target application project targeting `net10.0-windows` and
`net10.0-android`. `App`, `MainForm`, `MainPage`, state, layout, and interaction logic compile unchanged for
both targets. Platform startup and native adaptation are isolated under `Platforms/Windows` and
`Platforms/Android`; there is no MAUI, XAML, AndroidX, separate shared project, or duplicated page.

The shared page uses real ModernFormsNext controls and exercises scrolling, resizing, single-line
and multiline IME input, Polish/Asian/RTL text, emoji, focus, buttons, checkboxes, flow layout,
dispatcher callbacks, lifecycle/density diagnostics, an explicit camera permission flow, and the
shared animation runtime. The animation smoke section covers ripple, press scale, visual states,
layout/presentation transitions, simultaneous animations, theme transitions, reduced motion, and
idle-to-wake diagnostics.

The **Platform services** section exercises file open/save, folder selection, URI launching,
sharing, explicit notification permission, show/update/dismiss, framework MessageBoxForm and a
separate Native message button using SystemMessageBox.ShowAsync. Native results are shown in
the status label. Use the native API for OS styling/accessibility and MessageBoxForm for framework
themes. It uses the production neutral contracts. See the [capability and lifecycle guide](../../docs/android-platform-services.md).
Its explicit PlatformServicesValidationInstrumentation runner uses only synthetic documents;
native logs/screenshots and package files belong under artifacts/issue-79, not in source control.

Choose **Open demo document** in **Platform services** to hold one page lease and return
a spare buffer. The status starts at one idle buffer and page byte 42. On Android, background
and resume the app. After a hidden-UI signal the status should show zero idle buffers and the
same leased byte. Choose **Close demo document** to release the session. The headless
`DocumentButtonKeepsOpenPageAcrossTrimAndDetachesOnClose` test drives both reasons
without requiring a low-memory system. See [memory reclamation](../../docs/application-lifecycle.md#release-idle-buffers-under-memory-pressure).

The **Use system accessibility preferences** checkbox is an explicit opt-in to the
sample's authored normal/high-contrast themes and one-time scaling of theme typography.
It begins unchecked, reports unknown detection separately, and uses an owned UI-dispatched
subscription that survives borrowed Activity/surface recreation. The page measures larger
text rows; its existing scrollbars expose overflow from single-line controls. Explicit
fonts stay authored. Turning following off retains the current theme. See
[accessibility preferences](../../docs/accessibility/preferences.md) for platform sources,
lifetime and the separate validation status; physical/manual preference checks are not
implied by the headless tests.

The Android-only `ACCESSIBILITY_PHASE4` intent opens a separate, opt-in fixture of
real link, numeric, date, grid, rich-text, protected-text and scroll controls. Its
`AccessibilityPhase4Instrumentation` runner uses the native `UiAutomation` service
connection. Both it and the `ACCESSIBILITY_DEMO` / Phase 3 runner now use the backend-owned
Form presentation. See [Phase 4 native checks](../../docs/accessibility/android-phase4-validation.md)
for invocation and coverage, and the [#72 final review](../../docs/development/issue-72-final-review.md)
for their current host validation. An ordinary launch does not open or execute either
instrumentation fixture.

The explicit `VirtualizationValidationInstrumentation` runner certifies two synthetic
100,000+ item consumers, bounded recycling, native input and a paced memory workload.
Its variable/template consumer is now the concrete CollectionView, including native
End/Enter, template replacement, logical peers, pointer selection and orientation recovery.
It runs only when requested through adb. See [shared virtualization certification](../../docs/virtualization-certification.md)
for invocation and separate emulator/physical/manual evidence requirements.

Windows attaches `App.Root` through the shared `MainForm`. Android calls
`Application.Run(new MainForm(app))` from `AndroidWindowActivity.OnStartApplication`. The backend
owns native Skia presentation and the existing shared input pipeline. Activity recreation retains
the same Form and root. Android remains experimental; see the
[window capability policy](../../docs/android-windowing.md) and
[issue #72 final validation](../../docs/development/issue-72-final-review.md).

The shared command section uses Ctrl+S, Ctrl+Shift+S and F1 with real command-backed buttons
and an availability fallback. Android connects the native hardware-key handler to the same
surface input resolver; Activity recreation keeps the shared page and its registrations.
F1 selects a RoutedCommand handled by the page in the current input route. The page removes its
exact Application registration before child disposal, including after Application exit.
This addition has deterministic and scoped API 34 emulator validation. See the [hardware input contract and evidence matrix](../../docs/android-hardware-input.md)
and the [sample interaction checklist](../../docs/cross-platform-sample.md#hardware-command-section).
Physical hardware keyboards are **NOT EXECUTED — environment unavailable**. Software-keyboard
composition and the observed Gboard hardware-text fallback limit remain separate test paths.

Touch uses stable pointer IDs, deepest-control hit testing, independent capture, one-click tap
semantics, drag cancellation, and the real `ScrollableControl` scrollbar state. The diagnostic
area separates control-action receipt from platform-service invocation and completion.

From the repository root:

```powershell
.\scripts\windows\Run-CrossPlatformSample.ps1
.\scripts\android\Run-CrossPlatformSample.ps1 -DeviceId <serial>
```

See [`docs/cross-platform-sample.md`](../../docs/cross-platform-sample.md) for Visual Studio steps,
ADB/emulator commands, limitations, and the general manual validation checklist. The animation-
specific architecture, support matrix, and rotate/background/multi-touch/reduced-motion checklist
are in
[`docs/architecture/android-animation-runtime.md`](../../docs/architecture/android-animation-runtime.md).
