# ModernFormsNext 2.0.0 Testing Strategy

<a name="strategia-testowania-modernformsnext-200"></a>

Evidence scope and release conditions describe [MASTER-PLAN.md](MASTER-PLAN.md) and per-issue data in [ISSUES-AUDIT.md](ISSUES-AUDIT.md) and [implementation-plan.json](implementation-plan.json).

## Deployment practice

Run the project or named set for the changed component and its actual dependents and consumers. New sources require `-Build`, modified graph requires restore, and trusted matching binaries can be reused. Record commit, configuration/TFM/RID, scope, results, and evidence of actual CLR. If in doubt about dependencies, expand scope based on the graph. VSTest remains default. TRX and logs are also preserved for failed and interrupted runs. Optional dump from hang may not save within imposed time. [Runbook](../selective-testing.md)

```powershell
./scripts/Invoke-SelectiveTests.ps1 -Component Core -Configuration Release -Filter 'FullyQualifiedName~PreferowanaKlasa' -Build
./scripts/Invoke-SelectiveTests.ps1 -Component Designer -Configuration Release -Filter 'FullyQualifiedName~DesignerPersistenceCoordinatorTests'
```

The first filter is an example to be replaced with a specific class. Required `build` works for PR to `develop/2.0.0`. Release qualification has full build and regression, consumer validation, archives, and version. Do not change required checks, thresholds, or report precision to turn fail into pass. Distinguish observed regression from explained environment issue. [CI](../../ci.md) · [Proces wydawniczy](../../../RELEASING.md)

## Independent types of evidence

| Evidence | Decision scope |
| --- | --- |
| TestHost, fake clock, and raster snapshots | Repeatable states, lifecycle, layout, and focus in controlled scope, logical interactions, axes/DPI, and deterministic animations. |
| Native Windows and out-of-process UIA | Real HWND, boundaries, events, backend, DPI, and windows activation, COM OLE DnD, touchpad/IME on device. |
| Android emulator | Replayable lifecycle, routing, and UI assertions, specific API, and configuration. |
| Physical Android | Touch and device, real keyboard, system IME/TalkBack, scale, refresh, focus/recreate. List specific model and version. |
| Visual Studio with installed VSIX | Isolated profile, version, package hash, exact editor, and Integrated/Separate, real project, and save/recovery. |
| PerformanceLab | Raw measurement in units and environment data, baseline and candidate of the same scenario and artifact versions. |
| CI and package qualification | Exact head and base, full scope of requirements, lib/ and runtimes/ contents, provenance, fresh projects and their execution. |

Record unknown or unavailable combinations as a separate result with justification. Use prior evidence when the contract, inputs, and essential part of the environment are truly unchanged.

## Stages matrix

| Stage | Targeted automated tests | Manual and system validation before release |
| --- | --- | --- |
| S01 | Preserve #554 6 216/6 216 and #553 6 218/6 218 as well as 14/14 CLR 11. | Preserve exact evidence of the actual .NET project 11 in two modes: IDE and Windows consumers 10/11. |
| S02 | Comparative images and fonts, exact native/managed resources, invalidation and 0 B in the current test, deterministic clock, resize/frame generation, separate opt-in reveal. | Windows raster/DPI and standard VSIX, Android ARM64 with measurements, start/paint/present separated. Equivalent environment 3.x/4.x and audit HarfBuzz/Views. Then hardware prototypes, selected GPU backend for accepted combinations, fallback/context loss/driver attempts and `NativeViewHost`. |
| S03 | Precedence matrix, serialization, reparent, measurement rematch, typed/async race, focus and recycle, stale completions, and source-generated consumer. | Actual culture/contrast/orientation change, resize around threshold, Designer roundtrip, Windows .NET 10/11. |
| S04 | Capture/owner, nested offset, snap/cancel, logical viewport, scrollbars, grid mapping, stable IDs, and UIA. Separate RT draw test and headless counter. | Precision touchpad, mouse, and multiple DPIs. Touch devices, hardware keyboard, and TalkBack. 60/90/120/144 Hz only where measured, Explorer DnD, and native keyboard occlusion. |
| S05 | Weighted/unknown/retry, fixed time intervals, reduced motion, per-cell crop, .mfdesign and C# roundtrip, checkpoint, and schema. | ControlGallery on multiple DPIs, high contrast, and under normal clock. Actual IDE and application from template for new serialized options. |
| S06 | Keyboard/focus, ownership, overflow, schema workspace, selection, and RTF/Markdown, extension package boundaries. | Two monitors for dock/floating, physical input, touch doc, and UIA. Windows WebView2/Android WebView in an external repo on qualified pins. |
| S07 | Read-only and mutation boundaries, idempotent transaction, editing, default-off, and lifetime. Isolated AOT artifacts and TFM/IDE matrix. | Standard VSIX, optional qualification VSIX separately. Physical TalkBack and Narrator, dedicated C++/Windows SDK. Security assessment and evidence for declared features. |
| S08 | Series, scales, and primitives, Line/Area, Bar/Column, Pie/Donut, decimation, accessibility, package, and memory. Diagrams, connectors, and export separately. | Windows and physical Android. Keyboard and touch support, themes, tooltip, and animation. Measurement of large series on software and GPU in the declared configuration. |
| S09 | One candidate and full qualification NuGet/VSIX/template, build/security/migration. Android APK hash and compliant software/GPU. | Physical Android #537 and #538, touch/scroll #454, keyboard #109/#402, lifecycle, NativeViewHost, TalkBack. Full matrix and agreement required for status change. |

<a name="regresje-s02-b"></a>

## S02-b regression coverage

Consumer `ModernFormsNext.Testing` reproduces common control behavior on actual CLR .NET 10 and 11. Packages come from the local feed of the same candidate. Resource and theme changes are compared with full repaint in the same environment without new pixel tolerances. Touch simulation uses a production adapter, and Win32 message testing uses an actual HWND. Physical devices, IME, and native DnD maintain separate criteria. [S02-b evidence](MODERNFORMSNEXT-2.0.0-S02-B-REPORT.md) · [Instrukcja konsumenta](../../testing/testhost.md#candidate-package-smoke)

## Performance comparisons

Establish the baseline and scenarios before migration #419. Compare precise `v1.12.1` with final 2.0.0. Separate series document SkiaSharp 3.x/4.x, software/GPU, and .NET 10/11 on an equivalent environment. The registry retains raw data, sums, all independent trials, and precise revisions. Reserve a window without competing host load. If a game or build was running during the test, retain raw trials with condition descriptions and repeat a few in a controlled window.

[Program and measurement registry](PERFORMANCE-BENCHMARKS.md)

S02-e records separate GPU prototype data from the RTX 5090 and physical
NX769J. Before extending support, verify software fallback, context and
device loss, resize, DPI, NativeViewHost, and stability on the selected
drivers. On Android, test a second GPU family, lifecycle, and a 16 KiB
runtime. Presentation trials must retain the surface generation and
correlate submission with the compositor token.
[S02-e report](MODERNFORMSNEXT-2.0.0-S02-E-REPORT.md)

Measure cold and warm separately. Distinguish: startup, first window, and first presented frame, layout, raster, time to presentation, p50/p95/p99, dropped/stale frames, idle/active CPU, memory, and allocations. 1k/10k/50k tests for controls have different ranges and are not a single number. The report includes OS, CPU/GPU, driver, monitor, Hz/DPI, power profile, configuration, backend, and package identity. Ordinary CPU time does not replace input-to-visible measurement. Agree on tolerance with the owner after repetitions. Retain the existing requirement 0 B for the hot-path profiler. [Interpreting performance metrics](../../performance-diagnostics.md) · [#168](https://github.com/ProGraMajster/ModernFormsNext/issues/168)

For Windows frame pacing, record the application request, scheduler wake, UI update, completed native paint, and observed compositor presentation as separate timestamps. Run fixed scroll speed and fixed step independently. Use paired fresh processes for traced and untraced comparisons. Partition PresentMon records by process, measured QPC interval and swap-chain identity. Check expected window visibility and foreground state when interpreting non-displayed bursts. Measure second-window startup from the start of construction in the warmed process to its own completed native paint.

Input-to-display requires a causal witness joining the input to painted content and that content to a corresponding presented frame. Keep an input sequence marker through dispatch and native paint, then match it to an explicit present identity if the backend exposes one. Where the application cannot observe that identity, retain input-to-completed-paint as a separate measurement. Physical input-to-visible qualification can use a synchronized optical witness for a marked content change. [Performance benchmark program](PERFORMANCE-BENCHMARKS.md)

## Targeted GPU qualification and CI

Keep fixture and renderer correctness, physical hardware observations and performance inference independently reproducible. Archive exact APK and module hashes for Android host and restore trials. Keep Graphite cache churn, injected fault policy, physical device loss and 16 KiB execution distinct. For concurrent Windows sessions verify bounded ownership with a deterministic clock and a physical dispatcher peer, then use a longer soak for process and GPU memory attribution. [Physical Graphite](https://github.com/ProGraMajster/ModernFormsNext/pull/629) · [Android restore](https://github.com/ProGraMajster/ModernFormsNext/pull/630) · [Multiwindow retirement](https://github.com/ProGraMajster/ModernFormsNext/pull/633) · [Windows diagnostic](https://github.com/ProGraMajster/ModernFormsNext/pull/634)

The earlier #631 required build logged a timeout at the five-second wait for the real one-shot Designer timer callback. The failed log alone does not establish a scheduler defect or runner starvation. The same scheduler and timeout remained intact. The eight-test targeted Designer persistence group passed locally and the later required build passed for `bbaaa5a`. [Timeout run](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/48128481204/job/147697966312) · [Passing required build](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/48135481626/job/147722749005)

## Performed as part of the audit

Read sources/tests/documentation, history, and control of data completeness GitHub. Verification of this PR was limited to documents and plan relationships. Required GitHub Actions applies the existing policy itself. Application, renderer, and device results in the plan come from earlier documented runs assigned to their sources.
