# Audit of ModernFormsNext 2.0.0 issues

Snapshot z 2026-11-27, `origin/develop/2.0.0` `86688a649776bc969b6c69d4c06d6aee8410d607`. Milestone #5 obejmuje **117 issue**, w tym **Open 115** i **Closed 2**. Audit marked **Partially completed 34**, 80 with available foundation, 2 completed, and 1 collective. Partial status indicates a specific realized scope element, confirmed in sources or earlier evidence. The plan also includes four related issues without milestone: #404, #537, #538, and #555. Their status and milestone counts are separate. The base classification above remains a snapshot. After S02-a integration there are 35 partials and 79 with foundation. The first cross-section of #114 in S02-a is noted together with [report](MODERNFORMSNEXT-2.0.0-S02-A-REPORT.md).

Retrieved all REST pages containing 410 issue and 144 PR repository, and all 550 Project #3 items. GraphQL checked parents, subtasks, references, and linked PRs for 146 selected issues. Scope of all issues was also searched via comments, implementation history, and source tests as evidence availability allowed. Milestone has no hard edges recorded for blockedBy/blocking. Plan edges are inferences from current code and scopes.

[Milestone #5](https://github.com/ProGraMajster/ModernFormsNext/milestone/5) · [Project #3](https://github.com/users/ProGraMajster/projects/3) · [Plan data](implementation-plan.json)

## Milestone, Project, and label consistency

- All 117 issues with a milestone are on Project #3. Card statuses are 113 Backlog, 2 Blocked (#40, #486), and 2 Done (#435, #436). There were no open PRs in the main repository in this snapshot. #553 and #554 were merged exclusively into the development branch.
- **40** issue ma puste `Target version`: [#109](ISSUES-AUDIT.md#issue-109), [#212](ISSUES-AUDIT.md#issue-212), [#213](ISSUES-AUDIT.md#issue-213), [#214](ISSUES-AUDIT.md#issue-214), [#215](ISSUES-AUDIT.md#issue-215), [#216](ISSUES-AUDIT.md#issue-216), [#217](ISSUES-AUDIT.md#issue-217), [#218](ISSUES-AUDIT.md#issue-218), [#219](ISSUES-AUDIT.md#issue-219), [#221](ISSUES-AUDIT.md#issue-221), [#222](ISSUES-AUDIT.md#issue-222), [#223](ISSUES-AUDIT.md#issue-223), [#224](ISSUES-AUDIT.md#issue-224), [#225](ISSUES-AUDIT.md#issue-225), [#226](ISSUES-AUDIT.md#issue-226), [#227](ISSUES-AUDIT.md#issue-227), [#228](ISSUES-AUDIT.md#issue-228), [#229](ISSUES-AUDIT.md#issue-229), [#230](ISSUES-AUDIT.md#issue-230), [#231](ISSUES-AUDIT.md#issue-231), [#232](ISSUES-AUDIT.md#issue-232), [#233](ISSUES-AUDIT.md#issue-233), [#267](ISSUES-AUDIT.md#issue-267), [#289](ISSUES-AUDIT.md#issue-289), [#292](ISSUES-AUDIT.md#issue-292), [#296](ISSUES-AUDIT.md#issue-296), [#297](ISSUES-AUDIT.md#issue-297), [#401](ISSUES-AUDIT.md#issue-401), [#408](ISSUES-AUDIT.md#issue-408), [#436](ISSUES-AUDIT.md#issue-436), [#437](ISSUES-AUDIT.md#issue-437), [#438](ISSUES-AUDIT.md#issue-438), [#439](ISSUES-AUDIT.md#issue-439), [#440](ISSUES-AUDIT.md#issue-440), [#449](ISSUES-AUDIT.md#issue-449), [#450](ISSUES-AUDIT.md#issue-450), [#451](ISSUES-AUDIT.md#issue-451), [#452](ISSUES-AUDIT.md#issue-452), [#453](ISSUES-AUDIT.md#issue-453), [#454](ISSUES-AUDIT.md#issue-454). Others **77** have 2.0.0. No cards with 2.0.0 were found only in Target version without a milestone.
- All milestone issues have the `target: 2.0.0` label. The label without a milestone has [#249](https://github.com/ProGraMajster/ModernFormsNext/issues/249), [#252](https://github.com/ProGraMajster/ModernFormsNext/issues/252), [#253](https://github.com/ProGraMajster/ModernFormsNext/issues/253), [#259](https://github.com/ProGraMajster/ModernFormsNext/issues/259), [#260](https://github.com/ProGraMajster/ModernFormsNext/issues/260), [#263](https://github.com/ProGraMajster/ModernFormsNext/issues/263). [#16](ISSUES-AUDIT.md#issue-16) additionally has `target: 2.2.0`. Decision on chart/diagram scope and target version pending.
- Widok Project **Current release** filtruje `target-version:1.12.0`. **Release roadmap** wyklucza 1.9.0–1.11.0, a **Development board** no filter is applied. The plan covers the entire milestone #5.
- Descriptions of #14, #16, #43, #45, and many subsequent issues still contain “Future” or a missing milestone. #109 mentions a small scope PublishKey from before #118. Historical entry #486 provides a draft #533 that has already been merged. Separate qualification gaps remain for #486.
- The repo roadmap is based on 1.10.0. It indicates missing Page/AppShell and recycling in historical descriptions. #12 and #55 are closed, and the current branch contains code and tests for both foundations. [Historyczna roadmapa](../../roadmap/ModernFormsNext-Framework-Roadmap.md)

## Duplicates and scope boundaries

- **Potwierdzony historyczny duplikat.** #193 and #192 described the Toolkit strategy. #193 was closed as a duplicate. Both are outside the milestone.
- **Active scopes with overlaps.** #215 and #224 (Smooth as one preset), #217 and #230 (threshold geometry and checkpoint overflow), #220 and #292 (indeterminate arc), #234 and #456 (skeleton and general loading host). Issues retain their own goals, and the common fragment is implemented once.
- #449 groups #401/#408 and #450–#454. #40 and #486 have a real parent/subtask relationship. #46 has closed #170. #419 and #338 are separate works regarding this path. #61, #97, #440, and #410 have separate boundaries of the same ecosystem. #180 ControlTemplate has a different source and lifetime than DataTemplate #179.
- #57 and #308 share runtime transfer. The Windows adapter is part of this scope, while the Designer clipboard has its own transactions. #249, #279, and #265 use separate single/multi/token models. #250, #251, #351, #503, and #516 require a single grid geometry index.

## Kryteria audytu

P0–P4 and relative complexity XS–XL are proposals. P0 means foundation or critical decision, P1 shared scope, P2 significant extension, P3 independent improvement, P4 polish or qualification. “Hard” means required order, “soft” means preferred order or scope coordination. “Recipients” include reverse edges. Analysis and gates do not change GitHub fields. Links to GitHub, comments/PRs, and file lists are in JSON. All groups have [code and test index](#code-and-test-index).

## Proposed Project and label ordering

- Fill in Target version 2.0.0 for 40 cards after the owner confirms their scope. Retain Done #436 and the list of actual blockers.
- For #249, #252, #253, #259, #260, #263, resolve item by item whether to include in the milestone or correct the label to the actual scope. Proposal: retain as a follow-up outside 2.0 for a separate decision.
- For #16, retain all criteria. After the chart/diagram decision, remove the inconsistent label or schedule separate version items.
- Update descriptions from Future and old checkpoints. Retain history. Change the Current release view to 2.0.0 or add a separate 2.0.0 view with missing target tracking.

Changes to GitHub require separate acceptance. GAP-01 is part of #114. Remaining GAPs primarily belong to the indicated existing issues.

## Issues in milestone and separately tagged related work

### S01 · .NET compatibility and selective validation

#### Issue 436

**[[Testing] Evaluate .NET 11 test runner improvements and selective test execution](https://github.com/ProGraMajster/ModernFormsNext/issues/436)**

- **S01 / S01-a · P0 · M** · done · retain integration evidence · milestone.
- **Code status.** VSTest and wrapper with filter, reuse, deadline, cancellation, Windows Job, TRX and runbook already working. MTP comparison performed in Stage 1.
- **Remaining scope.** Reuse compatible binaries. Best-effort collection of optional dump. Do not migrate default runner without new evidence.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#435](ISSUES-AUDIT.md#issue-435) · **Hard / soft dependents** [#58](ISSUES-AUDIT.md#issue-58), [#64](ISSUES-AUDIT.md#issue-64), [#114](ISSUES-AUDIT.md#issue-114), [#194](ISSUES-AUDIT.md#issue-194), [#335](ISSUES-AUDIT.md#issue-335), [#438](ISSUES-AUDIT.md#issue-438) / —.
- **Regression risk** niski · **API impact** internal or qualification · **Performance impact** niski · **Platforms** tooling/CI/.NET.
- **Testing.** CI #554 6216/6216. Test same DLL, timeout and process tree break.
- **Shared components** [TEST](#kod-test), [SDK](#kod-sdk). [Invoke-SelectiveTests.ps1](../../../scripts/Invoke-SelectiveTests.ps1) · [global.json](../../../global.json)
- **History.** [PR #554](https://github.com/ProGraMajster/ModernFormsNext/pull/554)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S01](MASTER-PLAN.md#s01)
- **Integration** `b7634113d3c86f4c49fa997633de376d65ca05c5`. [Required build](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/46034272634/job/140625594877)

#### Issue 435

**[Add .NET 11 support while preserving .NET 10 LTS compatibility](https://github.com/ProGraMajster/ModernFormsNext/issues/435)**

- **S01 / S01-b · P0 · L** · done · retain integration evidence · milestone.
- **Code status.** Consumer net11.0-windows and SDK 10 for confirmed sources. Standard VSIX opened, saved and restored project in both modes. template and package retain .NET 10.
- **Remaining scope.** Maintain separate boundaries of consumer, source toolchain, framework language and IDE parser. Android Experimental. Controls #553 are integration evidence.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** — · **Hard / soft dependents** [#44](ISSUES-AUDIT.md#issue-44), [#336](ISSUES-AUDIT.md#issue-336), [#337](ISSUES-AUDIT.md#issue-337), [#419](ISSUES-AUDIT.md#issue-419), [#437](ISSUES-AUDIT.md#issue-437), [#439](ISSUES-AUDIT.md#issue-439), [#555](ISSUES-AUDIT.md#issue-555) / [#183](ISSUES-AUDIT.md#issue-183), [#436](ISSUES-AUDIT.md#issue-436).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** CI 6218/6218, CLR11 14/14, both runtime and real project in IDE.
- **Shared components** [SDK](#kod-sdk), [DES](#kod-des). [global.json](../../../global.json) · [DesignDocumentSerializer.cs](../../../ModernFormsNext.Designing/Serialization/DesignDocumentSerializer.cs)
- **History.** [PR #553](https://github.com/ProGraMajster/ModernFormsNext/pull/553)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S01](MASTER-PLAN.md#s01)
- **Integration** `86688a649776bc969b6c69d4c06d6aee8410d607`. [Required build](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/46039464552/job/140643192540)

### S02 · Base measurements, software migration, and GPU acceleration

#### Issue 114

**[Add dedicated PerformanceLab benchmark and stress-test application](https://github.com/ProGraMajster/ModernFormsNext/issues/114)**

- **S02 / S02-a · P0 · XL** · partial · split into subsequent narrow PRs · milestone.
- **Code status.** ControlGallery and scripts have controlled scenarios, while PerformanceProfiler measures actual phases and allocations. The first cross-section of PerformanceLab is integrated on Windows along with the SkiaSharp 3.119.2 database. [Report](MODERNFORMSNEXT-2.0.0-S02-A-REPORT.md)
- **Remaining scope.** First, a thin harness exporting versioned measurements for identical 3.x and 4.x scenarios. Stress expansion of 1k/10k/50k, scrolling, long sessions, and Android in subsequent PRs. Without a second profiler.
- **Hard dependencies** [#436](ISSUES-AUDIT.md#issue-436) · **Gates** — · **Soft dependencies** [#58](ISSUES-AUDIT.md#issue-58), [#64](ISSUES-AUDIT.md#issue-64) · **Hard / soft dependents** — / —.
- **Regression risk** average · **API impact** internal or qualification · **Performance impact** niski · **Platforms** Windows, Android Experimental.
- **Testing.** Repeatable start and first frame, p50/p95/p99, idle, allocations, memory/soak, result pairs with the same hardware.
- **Shared components** [PERF](#kod-perf), [TEST](#kod-test), [FRAME](#kod-frame), [ITEM](#kod-item). [PerformanceProfiler.cs](../../../ModernFormsNext/Diagnostics/PerformanceProfiler.cs) · [Invoke-SelectiveTests.ps1](../../../scripts/Invoke-SelectiveTests.ps1) · [IRenderFrame.cs](../../../ModernFormsNext/Rendering/IRenderFrame.cs) · [ItemsControl.Layout.cs](../../../ModernFormsNext/ItemsControl.Layout.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Own scope after meeting hard conditions. [Path S02](MASTER-PLAN.md#s02)

#### Issue 58

**[Add runtime performance overlay, profiling counters and diagnostics hooks](https://github.com/ProGraMajster/ModernFormsNext/issues/58)**

- **S02 / S02-a · P0 · M** · partial · fill in confirmed gaps · milestone.
- **Code status.** PR #121 introduced PerformanceProfiler, limited snapshots, overlay, instrumentation of layout/input/render/animation and export.
- **Remaining scope.** Clarify cost in idle state and after warmup, missing presentation attribution and unavailability markers. Maintain limit 0 B with #168. Use current snapshots in #114.
- **Hard dependencies** [#436](ISSUES-AUDIT.md#issue-436) · **Gates** — · **Soft dependencies** — · **Hard / soft dependents** — / [#46](ISSUES-AUDIT.md#issue-46), [#61](ISSUES-AUDIT.md#issue-61), [#114](ISSUES-AUDIT.md#issue-114), [#219](ISSUES-AUDIT.md#issue-219), [#228](ISSUES-AUDIT.md#issue-228), [#335](ISSUES-AUDIT.md#issue-335), [#337](ISSUES-AUDIT.md#issue-337), [#338](ISSUES-AUDIT.md#issue-338), [#419](ISSUES-AUDIT.md#issue-419), [#438](ISSUES-AUDIT.md#issue-438), [#439](ISSUES-AUDIT.md#issue-439).
- **Regression risk** wysoki · **API impact** internal or qualification · **Performance impact** niski · **Platforms** Windows, Android Experimental.
- **Testing.** Recording tests and HUD, verification of 0 B on stable runtime, CPU comparison and publication of data with constraints.
- **Shared components** [PERF](#kod-perf), [FRAME](#kod-frame). [PerformanceProfiler.cs](../../../ModernFormsNext/Diagnostics/PerformanceProfiler.cs) · [IRenderFrame.cs](../../../ModernFormsNext/Rendering/IRenderFrame.cs)
- **History.** [PR #121](https://github.com/ProGraMajster/ModernFormsNext/pull/121) · [PR #469](https://github.com/ProGraMajster/ModernFormsNext/pull/469)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Own scope after meeting hard conditions. [Path S02](MASTER-PLAN.md#s02)

#### Issue 64

**[Add headless TestHost and application UI testing infrastructure](https://github.com/ProGraMajster/ModernFormsNext/issues/64)**

- **S02 / S02-b · P0 · M** · partial · fill in confirmed gaps · milestone.
- **Code status.** The existing host has a dispatcher, clock, text composition, raster, modal, popup, and controlled services. S02-b adds touch simulation via the canonical adapter, popup diagnostics, regressions AppShell/CollectionView, and package consumer qualification. [Report S02-b](MODERNFORMSNEXT-2.0.0-S02-B-REPORT.md)
- **Remaining scope.** Gesture coverage extension after [#181](#issue-181), drag-and-drop po [#57](#issue-57) and [#308](#issue-308), native matrix, and any further user examples. The issue remains open.
- **Hard dependencies** [#436](ISSUES-AUDIT.md#issue-436) · **Gates** — · **Soft dependencies** — · **Hard / soft dependents** — / [#59](ISSUES-AUDIT.md#issue-59), [#97](ISSUES-AUDIT.md#issue-97), [#114](ISSUES-AUDIT.md#issue-114), [#181](ISSUES-AUDIT.md#issue-181), [#182](ISSUES-AUDIT.md#issue-182), [#338](ISSUES-AUDIT.md#issue-338), [#403](ISSUES-AUDIT.md#issue-403), [#410](ISSUES-AUDIT.md#issue-410), [#438](ISSUES-AUDIT.md#issue-438), [#440](ISSUES-AUDIT.md#issue-440), [#454](ISSUES-AUDIT.md#issue-454).
- **Regression risk** average · **API impact** internal or qualification · **Performance impact** niski · **Platforms** Windows, tooling/CI/.NET.
- **Testing.** Deterministic lifecycle, touch/cancel, lists, and navigation plus smoke testing of the fresh package.
- **Shared components** [TEST](#kod-test), [POP](#kod-pop), [ITEM](#kod-item). [Invoke-SelectiveTests.ps1](../../../scripts/Invoke-SelectiveTests.ps1) · [PopupWindow.cs](../../../ModernFormsNext/PopupWindow.cs) · [ItemsControl.Layout.cs](../../../ModernFormsNext/ItemsControl.Layout.cs)
- **History.** [PR #93](https://github.com/ProGraMajster/ModernFormsNext/pull/93) · [PR #96](https://github.com/ProGraMajster/ModernFormsNext/pull/96)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Own scope after meeting hard conditions. [Path S02](MASTER-PLAN.md#s02)

#### Issue 337

**[[Text] Audit glyph fallback, emoji and multilingual font shaping](https://github.com/ProGraMajster/ModernFormsNext/issues/337)**

- **S02 / S02-c · P1 · L** · partial · split into subsequent narrow PRs · milestone.
- **Code status.** FontResolutionDiagnostics, typography and IME model exist. There is a simple renderer and rich text paths, but their metrics do not prove a fallback catalog.
- **Remaining scope.** First body on 3.x, then compare under #419. Separate fallback and shaping from IME transport. Agree on test fonts, grapheme and shared measure/draw.
- **Hard dependencies** [#435](ISSUES-AUDIT.md#issue-435) · **Gates** — · **Soft dependencies** [#58](ISSUES-AUDIT.md#issue-58) · **Hard / soft dependents** — / [#14](ISSUES-AUDIT.md#issue-14), [#16](ISSUES-AUDIT.md#issue-16), [#86](ISSUES-AUDIT.md#issue-86), [#87](ISSUES-AUDIT.md#issue-87), [#207](ISSUES-AUDIT.md#issue-207), [#235](ISSUES-AUDIT.md#issue-235), [#280](ISSUES-AUDIT.md#issue-280), [#419](ISSUES-AUDIT.md#issue-419), [#537](ISSUES-AUDIT.md#issue-537).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** Latin+CJK+emoji+RTL, caret/hit test, font without glyphs, screenshots on Windows and physical Android with different fonts.
- **Shared components** [TEXT](#kod-text), [RENDER](#kod-render), [IME](#kod-ime). [FontResolutionDiagnostics.cs](../../../ModernFormsNext/FontResolutionDiagnostics.cs) · [RenderManager.cs](../../../ModernFormsNext/Renderers/RenderManager.cs) · [WindowBase.TextInput.cs](../../../ModernFormsNext/WindowBase.TextInput.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Own scope after meeting hard conditions. [Path S02](MASTER-PLAN.md#s02)

#### Issue 419

**[[Rendering] Upgrade SkiaSharp 3.x to latest stable 4.x](https://github.com/ProGraMajster/ModernFormsNext/issues/419)**

- **S02 / S02-c · P0 · XL** · foundation · split into subsequent narrow PRs · milestone.
- **Code status.** 3.119.2 pinned in WindowKit, backends and assets. Android uses Views, docs and samples also indicate HarfBuzz/RichTextKit.
- **Remaining scope.** Separate software-only migration with measurement before change. Check public signatures of Skia, HarfBuzz, images, VSIX, transitive RID and Android ABI. Stable version of entire required package on execution date.
- **Hard dependencies** [#435](ISSUES-AUDIT.md#issue-435) · **Gates** `baseline-perf` · **Soft dependencies** [#58](ISSUES-AUDIT.md#issue-58), [#337](ISSUES-AUDIT.md#issue-337) · **Hard / soft dependents** [#46](ISSUES-AUDIT.md#issue-46), [#338](ISSUES-AUDIT.md#issue-338) / [#188](ISSUES-AUDIT.md#issue-188), [#438](ISSUES-AUDIT.md#issue-438).
- **Regression risk** wysoki · **API impact** risk of behavior or ABI change · **Performance impact** wysoki · **Platforms** Windows, Android Experimental, tooling/CI/.NET.
- **Testing.** ApiCompat and binary client, pixel fixtures, CI/pack, 60/120 Hz software trace, VSIX Integrated/Separate, APK ARM64/device qualification.
- **Shared components** [SDK](#kod-sdk), [FRAME](#kod-frame), [TEXT](#kod-text), [DES](#kod-des). [global.json](../../../global.json) · [IRenderFrame.cs](../../../ModernFormsNext/Rendering/IRenderFrame.cs) · [FontResolutionDiagnostics.cs](../../../ModernFormsNext/FontResolutionDiagnostics.cs) · [DesignDocumentSerializer.cs](../../../ModernFormsNext.Designing/Serialization/DesignDocumentSerializer.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Own scope after meeting hard conditions. [Path S02](MASTER-PLAN.md#s02)

#### Issue 338

**[[Rendering] Evaluate dedicated render thread and frame pacing / VSync](https://github.com/ProGraMajster/ModernFormsNext/issues/338)**

- **S02 / S02-d · P0 · XL** · foundation · prototype or decision before API stabilization · milestone.
- **Code status.** IRenderFrame enforces thread, WindowBase draws synchronously. Android has Choreographer for animations. Lacks a contract measuring presentation and queue.
- **Remaining scope.** After #419 compare software UI-thread and safe handoff on the same scenarios. In parallel with #46 prototypes define observable present, VSync and backpressure. Render thread only after measured benefit and without violating ownership.
- **Hard dependencies** [#419](ISSUES-AUDIT.md#issue-419) · **Gates** `software-4x` · **Soft dependencies** [#58](ISSUES-AUDIT.md#issue-58), [#64](ISSUES-AUDIT.md#issue-64) · **Hard / soft dependents** — / [#408](ISSUES-AUDIT.md#issue-408), [#439](ISSUES-AUDIT.md#issue-439), [#450](ISSUES-AUDIT.md#issue-450), [#451](ISSUES-AUDIT.md#issue-451), [#452](ISSUES-AUDIT.md#issue-452), [#454](ISSUES-AUDIT.md#issue-454), [#538](ISSUES-AUDIT.md#issue-538).
- **Regression risk** wysoki · **API impact** risk of behavior or ABI change · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** Input traces → present, p95/p99 and dropped frames, reentrant resize/DPI, hide/show and surface recovery, comparison under identical conditions.
- **Shared components** [FRAME](#kod-frame), [PERF](#kod-perf), [ANIM](#kod-anim), [NATIVE](#kod-native). [IRenderFrame.cs](../../../ModernFormsNext/Rendering/IRenderFrame.cs) · [PerformanceProfiler.cs](../../../ModernFormsNext/Diagnostics/PerformanceProfiler.cs) · [AnimationScheduler.cs](../../../ModernFormsNext/Animations/AnimationScheduler.cs) · [NativeViewHost.cs](../../../ModernFormsNext/NativeViewHost.cs)
- **Scope binding** [#438](ISSUES-AUDIT.md#issue-438), [#439](ISSUES-AUDIT.md#issue-439), [#46](ISSUES-AUDIT.md#issue-46). Delaying paint, reveal, and a separate thread may change event order or ownership. Separate opt-in policies and synchronous fallback.
- **Parallel work.** Own scope after meeting hard conditions. [Path S02](MASTER-PLAN.md#s02)

#### Issue 46

**[GPU Accelerated support like Avalonia.OpenGL,Avalonia.Vulkan and more](https://github.com/ProGraMajster/ModernFormsNext/issues/46)**

- **S02 / S02-e · P0 · XL** · partial · split into subsequent narrow PRs · milestone.
- **Code status.** #170/#171 provided private IRenderingBackend/IWindowRenderSurface/IRenderFrame and software fallback as the current Auto path. No GPU selection, context or platform capability guarantees.
- **Remaining scope.** S02-e: after #419 limited prototypes Direct3D, ANGLE, OpenGL and Vulkan on Windows and GLES/Vulkan on Android. Concurrently #338 investigates presentation, pacing and VSync. S02-f: accepted backends in separate PRs. S02-g: hardware qualification and CPU fallback. Total no-go only by owner decision with evidence.
- **Hard dependencies** [#419](ISSUES-AUDIT.md#issue-419) · **Gates** `gpu-selection` · **Soft dependencies** [#58](ISSUES-AUDIT.md#issue-58) · **Hard / soft dependents** — / [#538](ISSUES-AUDIT.md#issue-538).
- **Regression risk** wysoki · **API impact** risk of behavior or ABI change · **Performance impact** wysoki · **Platforms** Windows, Android Experimental · hardware/dedicated environment.
- **Testing.** Confirm active backend, failover and cause, resize/DPI, context loss, resources and native views compatibility. Physical traces Windows/Android, driver/device matrix, separation of CPU, submission, GPU and presentation.
- **Shared components** [FRAME](#kod-frame), [PERF](#kod-perf), [NATIVE](#kod-native), [SDK](#kod-sdk). [IRenderFrame.cs](../../../ModernFormsNext/Rendering/IRenderFrame.cs) · [PerformanceProfiler.cs](../../../ModernFormsNext/Diagnostics/PerformanceProfiler.cs) · [NativeViewHost.cs](../../../ModernFormsNext/NativeViewHost.cs) · [global.json](../../../global.json)
- **Partial gate scope.** gpu-selection includes the target implementation S02-f. S02-e prototypes use software-4x and run in parallel with #338.
- **History.** [PR #171](https://github.com/ProGraMajster/ModernFormsNext/pull/171)
- **Relacje GitHub.** Rodzic —. Podzadania [#170](https://github.com/ProGraMajster/ModernFormsNext/issues/170).
- **Scope binding** [#438](ISSUES-AUDIT.md#issue-438), [#439](ISSUES-AUDIT.md#issue-439), [#338](ISSUES-AUDIT.md#issue-338). Delaying paint, reveal, and a separate thread may change event order or ownership. Separate opt-in policies and synchronous fallback.
- **Scope binding** [#20](ISSUES-AUDIT.md#issue-20). GPU compositing and native child have different airspace and ownership. NativeViewHost is responsible for geometry, focus, and lifecycle. GPU documents composition boundaries.
- **Parallel work.** Own scope after meeting hard conditions. [Path S02](MASTER-PLAN.md#s02)

#### Issue 438

**[[Rendering] Add scoped bulk UI mutation with layout and painting coalescing](https://github.com/ProGraMajster/ModernFormsNext/issues/438)**

- **S02 / S02-h · P1 · L** · partial · split into subsequent narrow PRs · milestone.
- **Code status.** Control.SuspendLayout, LayoutTransaction, damage/invalidation and Theme.BeginUpdate are real but separate. Coordinated scope layout+paint is missing.
- **Remaining scope.** Scope with documented scope in UI thread, nesting and deterministic flush/cancel on exception. Notification protection and reentrancy. Fast path without opt-in.
- **Hard dependencies** [#436](ISSUES-AUDIT.md#issue-436) · **Gates** `baseline-perf` · **Soft dependencies** [#58](ISSUES-AUDIT.md#issue-58), [#64](ISSUES-AUDIT.md#issue-64), [#419](ISSUES-AUDIT.md#issue-419) · **Hard / soft dependents** — / [#43](ISSUES-AUDIT.md#issue-43), [#250](ISSUES-AUDIT.md#issue-250), [#340](ISSUES-AUDIT.md#issue-340).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** TestHost one flush, nesting, exception/dispose, view 10 changes and damage in PerformanceLab.
- **Shared components** [LAY](#kod-lay), [FRAME](#kod-frame), [ITEM](#kod-item), [THEME](#kod-theme). [LayoutTransaction.cs](../../../ModernFormsNext/Layout/LayoutTransaction.cs) · [IRenderFrame.cs](../../../ModernFormsNext/Rendering/IRenderFrame.cs) · [ItemsControl.Layout.cs](../../../ModernFormsNext/ItemsControl.Layout.cs) · [ControlStyle.cs](../../../ModernFormsNext/ControlStyle.cs)
- **Scope binding** [#439](ISSUES-AUDIT.md#issue-439), [#338](ISSUES-AUDIT.md#issue-338), [#46](ISSUES-AUDIT.md#issue-46). Delaying paint, reveal, and a separate thread may change event order or ownership. Separate opt-in policies and synchronous fallback.
- **Parallel work.** Own scope after meeting hard conditions. [Path S02](MASTER-PLAN.md#s02)

#### Issue 439

**[[Windowing] Add optional deferred first reveal after initial layout and theming](https://github.com/ProGraMajster/ModernFormsNext/issues/439)**

- **S02 / S02-h · P1 · L** · foundation · split into subsequent narrow PRs · milestone.
- **Code status.** Form/WindowBase has standard Load, Show, lifecycle and first paint, while the Designer's startup is measured organizationally.
- **Remaining scope.** Separate opt-in reveal after the first full layout/theme and presentation signal with a timeout. Without waiting for application I/O. Android decision per host.
- **Hard dependencies** [#435](ISSUES-AUDIT.md#issue-435) · **Gates** `baseline-perf` · **Soft dependencies** [#58](ISSUES-AUDIT.md#issue-58), [#338](ISSUES-AUDIT.md#issue-338) · **Hard / soft dependents** — / —.
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** Hiding and the first full frame in HWND, modal/owner/activation, reshow/minimize, failure and timeout, NativeViewHost.
- **Shared components** [WIN](#kod-win), [FRAME](#kod-frame), [NATIVE](#kod-native), [THEME](#kod-theme). [Application.cs](../../../ModernFormsNext/Application.cs) · [IRenderFrame.cs](../../../ModernFormsNext/Rendering/IRenderFrame.cs) · [NativeViewHost.cs](../../../ModernFormsNext/NativeViewHost.cs) · [ControlStyle.cs](../../../ModernFormsNext/ControlStyle.cs)
- **Scope binding** [#438](ISSUES-AUDIT.md#issue-438), [#338](ISSUES-AUDIT.md#issue-338), [#46](ISSUES-AUDIT.md#issue-46). Delaying paint, reveal, and a separate thread may change event order or ownership. Separate opt-in policies and synchronous fallback.
- **Parallel work.** Own scope after meeting hard conditions. [Path S02](MASTER-PLAN.md#s02)

### S03 · Value, data, layout, and platform contracts

#### Issue 194

**[Audit and formalize style/property value precedence](https://github.com/ProGraMajster/ModernFormsNext/issues/194)**

- **S03 / S03-a · P0 · L** · partial · split into subsequent narrow PRs · milestone.
- **Code status.** ControlStyle, PropertyStore, scoped resources, current VisualState and animated presentation style resolve different value sources. Existing ADRs define a partial order.
- **Remaining scope.** Common matrix of values and invalidation for live, Designer, and generator. Explicit reset/clear, compatible BackColor/ForeColor, parent change, state, and animation. Approve the matrix before selectors.
- **Hard dependencies** [#436](ISSUES-AUDIT.md#issue-436) · **Gates** — · **Soft dependencies** — · **Hard / soft dependents** [#174](ISSUES-AUDIT.md#issue-174), [#177](ISSUES-AUDIT.md#issue-177), [#179](ISSUES-AUDIT.md#issue-179), [#340](ISSUES-AUDIT.md#issue-340), [#404](ISSUES-AUDIT.md#issue-404) / [#14](ISSUES-AUDIT.md#issue-14), [#43](ISSUES-AUDIT.md#issue-43), [#45](ISSUES-AUDIT.md#issue-45), [#172](ISSUES-AUDIT.md#issue-172), [#173](ISSUES-AUDIT.md#issue-173), [#175](ISSUES-AUDIT.md#issue-175), [#178](ISSUES-AUDIT.md#issue-178), [#188](ISSUES-AUDIT.md#issue-188), [#206](ISSUES-AUDIT.md#issue-206), [#210](ISSUES-AUDIT.md#issue-210), [#212](ISSUES-AUDIT.md#issue-212), [#223](ISSUES-AUDIT.md#issue-223), [#255](ISSUES-AUDIT.md#issue-255), [#278](ISSUES-AUDIT.md#issue-278), [#288](ISSUES-AUDIT.md#issue-288), [#364](ISSUES-AUDIT.md#issue-364), [#440](ISSUES-AUDIT.md#issue-440).
- **Regression risk** wysoki · **API impact** risk of behavior or ABI change · **Performance impact** wysoki · **Platforms** Windows, Android Experimental, tooling/CI/.NET.
- **Testing.** Matrix value tests, parent/theme and source changes, reset, compile fixtures, roundtrip, and performance of a large tree.
- **Shared components** [THEME](#kod-theme), [STATE](#kod-state), [LAY](#kod-lay), [DES](#kod-des). [ControlStyle.cs](../../../ModernFormsNext/ControlStyle.cs) · [PropertyStore.cs](../../../ModernFormsNext/Layout/PropertyStore.cs) · [LayoutTransaction.cs](../../../ModernFormsNext/Layout/LayoutTransaction.cs) · [DesignDocumentSerializer.cs](../../../ModernFormsNext.Designing/Serialization/DesignDocumentSerializer.cs)
- **History.** [PR #421](https://github.com/ProGraMajster/ModernFormsNext/pull/421)
- **Scope binding** [#177](ISSUES-AUDIT.md#issue-177), [#178](ISSUES-AUDIT.md#issue-178), [#174](ISSUES-AUDIT.md#issue-174), [#340](ISSUES-AUDIT.md#issue-340). Competing value sources and different invalidation moments. Matrix precedence before selectors, additional metadata in PropertyStore and the current VisualState.
- **Parallel work.** Own scope after meeting hard conditions. [S03 path](MASTER-PLAN.md#s03)

#### Issue 174

**[Add attached-property infrastructure for cross-cutting control metadata](https://github.com/ProGraMajster/ModernFormsNext/issues/174)**

- **S03 / S03-a · P0 · L** · foundation · implement incrementally · milestone.
- **Code status.** PropertyStore registers internal keys. Resources, semantics, layout, and serialization have their own controlled metadata.
- **Remaining scope.** Typed optional keys without a new dependency-property tree. Inheritance is explicit; changes go to current transactions. First use in one framework scenario.
- **Hard dependencies** [#194](ISSUES-AUDIT.md#issue-194) · **Gates** — · **Soft dependencies** [#336](ISSUES-AUDIT.md#issue-336) · **Hard / soft dependents** — / [#173](ISSUES-AUDIT.md#issue-173), [#177](ISSUES-AUDIT.md#issue-177), [#179](ISSUES-AUDIT.md#issue-179), [#189](ISSUES-AUDIT.md#issue-189), [#191](ISSUES-AUDIT.md#issue-191), [#283](ISSUES-AUDIT.md#issue-283).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental, tooling/CI/.NET.
- **Testing.** Default and clear, parent, reentrancy, unroot, memory per control, Designer, and trimmed app.
- **Shared components** [STATE](#kod-state), [LAY](#kod-lay), [DES](#kod-des). [PropertyStore.cs](../../../ModernFormsNext/Layout/PropertyStore.cs) · [LayoutTransaction.cs](../../../ModernFormsNext/Layout/LayoutTransaction.cs) · [DesignDocumentSerializer.cs](../../../ModernFormsNext.Designing/Serialization/DesignDocumentSerializer.cs)
- **Scope binding** [#194](ISSUES-AUDIT.md#issue-194), [#177](ISSUES-AUDIT.md#issue-177), [#178](ISSUES-AUDIT.md#issue-178), [#340](ISSUES-AUDIT.md#issue-340). Competing value sources and different invalidation moments. Matrix precedence before selectors, additional metadata in PropertyStore and the current VisualState.
- **Parallel work.** Own scope after meeting hard conditions. [S03 path](MASTER-PLAN.md#s03)

#### Issue 335

**[[Performance] Investigate typed/compiled binding fast paths and trimming-safe binding metadata](https://github.com/ProGraMajster/ModernFormsNext/issues/335)**

- **S03 / S03-b · P0 · L** · foundation · split into subsequent narrow PRs · milestone.
- **Code status.** Binding and CurrencyManager use descriptors, conversion and existing trimming annotations. Collections expand bindings before recycling.
- **Remaining scope.** First measure 10k binding allocations and source changes. Compare shared accessors, expression compilation and generator, AOT policy in the fallback variant. Choose seam before #175.
- **Hard dependencies** [#436](ISSUES-AUDIT.md#issue-436) · **Gates** — · **Soft dependencies** [#336](ISSUES-AUDIT.md#issue-336), [#58](ISSUES-AUDIT.md#issue-58) · **Hard / soft dependents** [#175](ISSUES-AUDIT.md#issue-175) / [#341](ISSUES-AUDIT.md#issue-341), [#364](ISSUES-AUDIT.md#issue-364).
- **Regression risk** wysoki · **API impact** internal or qualification · **Performance impact** wysoki · **Platforms** Windows, Android Experimental, tooling/CI/.NET.
- **Testing.** Benchmark startup/update/recycle, compare behavior on validation, AOT-mode smoke, zero context loss.
- **Shared components** [BIND](#kod-bind), [ITEM](#kod-item), [PERF](#kod-perf). [Binding.cs](../../../ModernFormsNext/DataBinding/Binding.cs) · [ItemsControl.Layout.cs](../../../ModernFormsNext/ItemsControl.Layout.cs) · [PerformanceProfiler.cs](../../../ModernFormsNext/Diagnostics/PerformanceProfiler.cs)
- **Scope binding** [#175](ISSUES-AUDIT.md#issue-175), [#176](ISSUES-AUDIT.md#issue-176), [#341](ISSUES-AUDIT.md#issue-341), [#354](ISSUES-AUDIT.md#issue-354), [#511](https://github.com/ProGraMajster/ModernFormsNext/issues/511). Duplicated bindings, stale async source, and debouncing in multiple controls. One BindingContext mechanic and generation/cancellation convention.
- **Parallel work.** Own scope after meeting hard conditions. [S03 path](MASTER-PLAN.md#s03)

#### Issue 175

**[Add strongly typed expression-based data binding API](https://github.com/ProGraMajster/ModernFormsNext/issues/175)**

- **S03 / S03-b · P1 · L** · foundation · implement incrementally · milestone.
- **Code status.** DataBindings.Add, BindingContext, and form validation are existing APIs. The text path still applies.
- **Remaining scope.** Typed adapter on one engine, sharing directions, triggers, and cleanup. Generic delegates/generator after #335 experiment. No API divergence from #172.
- **Hard dependencies** [#335](ISSUES-AUDIT.md#issue-335) · **Gates** — · **Soft dependencies** [#336](ISSUES-AUDIT.md#issue-336), [#194](ISSUES-AUDIT.md#issue-194) · **Hard / soft dependents** [#176](ISSUES-AUDIT.md#issue-176) / [#172](ISSUES-AUDIT.md#issue-172), [#179](ISSUES-AUDIT.md#issue-179), [#341](ISSUES-AUDIT.md#issue-341).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental, tooling/CI/.NET.
- **Testing.** OneWay/TwoWay/OneTime, null/converter, notification reentrancy, UI threading, test compilation, and trim.
- **Shared components** [BIND](#kod-bind), [DES](#kod-des). [Binding.cs](../../../ModernFormsNext/DataBinding/Binding.cs) · [DesignDocumentSerializer.cs](../../../ModernFormsNext.Designing/Serialization/DesignDocumentSerializer.cs)
- **Scope binding** [#176](ISSUES-AUDIT.md#issue-176), [#335](ISSUES-AUDIT.md#issue-335), [#341](ISSUES-AUDIT.md#issue-341), [#354](ISSUES-AUDIT.md#issue-354), [#511](https://github.com/ProGraMajster/ModernFormsNext/issues/511). Duplicated bindings, stale async source, and debouncing in multiple controls. One BindingContext mechanic and generation/cancellation convention.
- **Parallel work.** Own scope after meeting hard conditions. [S03 path](MASTER-PLAN.md#s03)

#### Issue 176

**[Add MultiBinding and value-converter composition](https://github.com/ProGraMajster/ModernFormsNext/issues/176)**

- **S03 / S03-b · P1 · M** · foundation · implement incrementally · milestone.
- **Code status.** BindingValueFormatter and Format/Parse handle single-source conversion.
- **Remaining scope.** Define unset/error/null and atomic value composition. Initially one-way; evaluate reverse conversion separately. Use the same disposal and subscription life.
- **Hard dependencies** [#175](ISSUES-AUDIT.md#issue-175) · **Gates** — · **Soft dependencies** [#341](ISSUES-AUDIT.md#issue-341) · **Hard / soft dependents** — / —.
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Multiple changing sources in one transaction, errors/null, dispose, fallback, and old binding behavior.
- **Shared components** [BIND](#kod-bind), [STATE](#kod-state). [Binding.cs](../../../ModernFormsNext/DataBinding/Binding.cs) · [PropertyStore.cs](../../../ModernFormsNext/Layout/PropertyStore.cs)
- **Scope binding** [#175](ISSUES-AUDIT.md#issue-175), [#335](ISSUES-AUDIT.md#issue-335), [#341](ISSUES-AUDIT.md#issue-341), [#354](ISSUES-AUDIT.md#issue-354), [#511](https://github.com/ProGraMajster/ModernFormsNext/issues/511). Duplicated bindings, stale async source, and debouncing in multiple controls. One BindingContext mechanic and generation/cancellation convention.
- **Parallel work.** Own scope after meeting hard conditions. [S03 path](MASTER-PLAN.md#s03)

#### Issue 341

**[[DataBinding] Add asynchronous source bindings with cancellation and stale-result protection](https://github.com/ProGraMajster/ModernFormsNext/issues/341)**

- **S03 / S03-c · P1 · L** · foundation · split into subsequent narrow PRs · milestone.
- **Code status.** Binding and SearchBar have synchronous source handling. Task/ValueTask is not a unified change model for DataContext.
- **Remaining scope.** First the internal contract for generation and cancellation, then provider and loading/error state. UI dispatch and old read completions cut off at detach and recycle.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#335](ISSUES-AUDIT.md#issue-335), [#175](ISSUES-AUDIT.md#issue-175) · **Hard / soft dependents** — / [#176](ISSUES-AUDIT.md#issue-176), [#179](ISSUES-AUDIT.md#issue-179), [#191](ISSUES-AUDIT.md#issue-191), [#213](ISSUES-AUDIT.md#issue-213), [#233](ISSUES-AUDIT.md#issue-233), [#354](ISSUES-AUDIT.md#issue-354).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** Fake clock and reverse completion, token stale, callback reentrancy, memory after dispose and repeatable virtualization.
- **Shared components** [BIND](#kod-bind), [ITEM](#kod-item), [TEST](#kod-test). [Binding.cs](../../../ModernFormsNext/DataBinding/Binding.cs) · [ItemsControl.Layout.cs](../../../ModernFormsNext/ItemsControl.Layout.cs) · [Invoke-SelectiveTests.ps1](../../../scripts/Invoke-SelectiveTests.ps1)
- **Scope binding** [#175](ISSUES-AUDIT.md#issue-175), [#176](ISSUES-AUDIT.md#issue-176), [#335](ISSUES-AUDIT.md#issue-335), [#354](ISSUES-AUDIT.md#issue-354), [#511](https://github.com/ProGraMajster/ModernFormsNext/issues/511). Duplicated bindings, stale async source, and debouncing in multiple controls. One BindingContext mechanic and generation/cancellation convention.
- **Scope binding** [#234](ISSUES-AUDIT.md#issue-234), [#456](https://github.com/ProGraMajster/ModernFormsNext/issues/456). Parallel loading/empty/error presenters and content tree duplication. #234 skeletons, #456 general state host, #341 data and cancel.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [S03 path](MASTER-PLAN.md#s03)

#### Issue 179

**[Add reusable DataTemplate and template-selection infrastructure](https://github.com/ProGraMajster/ModernFormsNext/issues/179)**

- **S03 / S03-d · P0 · L** · partial · split into subsequent narrow PRs · milestone.
- **Code status.** CollectionView.ItemTemplate uses IItemContainerFactory with Prepare/Clear/Discard and existing DataContext transfer. No general typed selector and resolution.
- **Remaining scope.** Adapter factory with explicit ownership, reuse key and cleanup. Code-first and bounded Designer. Do not create a new generator or container cache.
- **Hard dependencies** [#194](ISSUES-AUDIT.md#issue-194) · **Gates** — · **Soft dependencies** [#174](ISSUES-AUDIT.md#issue-174), [#175](ISSUES-AUDIT.md#issue-175), [#341](ISSUES-AUDIT.md#issue-341) · **Hard / soft dependents** [#172](ISSUES-AUDIT.md#issue-172), [#191](ISSUES-AUDIT.md#issue-191) / [#16](ISSUES-AUDIT.md#issue-16), [#218](ISSUES-AUDIT.md#issue-218), [#234](ISSUES-AUDIT.md#issue-234), [#256](ISSUES-AUDIT.md#issue-256), [#267](ISSUES-AUDIT.md#issue-267), [#279](ISSUES-AUDIT.md#issue-279), [#282](ISSUES-AUDIT.md#issue-282), [#284](ISSUES-AUDIT.md#issue-284), [#353](ISSUES-AUDIT.md#issue-353), [#354](ISSUES-AUDIT.md#issue-354).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental, tooling/CI/.NET.
- **Testing.** Template swap, duplicate occurrence, reentrancy, clear bindings, recycling height variables and memory.
- **Shared components** [ITEM](#kod-item), [BIND](#kod-bind), [DES](#kod-des). [ItemsControl.Layout.cs](../../../ModernFormsNext/ItemsControl.Layout.cs) · [Binding.cs](../../../ModernFormsNext/DataBinding/Binding.cs) · [DesignDocumentSerializer.cs](../../../ModernFormsNext.Designing/Serialization/DesignDocumentSerializer.cs)
- **History.** [PR #201](https://github.com/ProGraMajster/ModernFormsNext/pull/201) · [PR #268](https://github.com/ProGraMajster/ModernFormsNext/pull/268) · [PR #298](https://github.com/ProGraMajster/ModernFormsNext/pull/298)
- **Scope binding** [#180](https://github.com/ProGraMajster/ModernFormsNext/issues/180), [#172](ISSUES-AUDIT.md#issue-172), [#191](ISSUES-AUDIT.md#issue-191). DataTemplate and ControlTemplate have different instance properties. Data factory with recycling and optional chrome composition share a common ownership rule.
- **Parallel work.** Own scope after meeting hard conditions. [S03 path](MASTER-PLAN.md#s03)

#### Issue 191

**[Add BindableLayout-style item generation for ordinary layout containers](https://github.com/ProGraMajster/ModernFormsNext/issues/191)**

- **S03 / S03-d · P2 · M** · foundation · implement incrementally · milestone.
- **Code status.** Body of ItemsControl resolves source mutation and ownership. Regular layout containers take regular Controls.
- **Remaining scope.** Thin non-virtualized adapter for small collection, reuse prepare/clear phases and lifecycle. Separate default manual and generated children explicitly.
- **Hard dependencies** [#179](ISSUES-AUDIT.md#issue-179) · **Gates** — · **Soft dependencies** [#174](ISSUES-AUDIT.md#issue-174), [#341](ISSUES-AUDIT.md#issue-341) · **Hard / soft dependents** — / —.
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Insert/move/replace/reset, child ownership, exception rollback, binding detach, opt-out i focus.
- **Shared components** [ITEM](#kod-item), [LAY](#kod-lay), [BIND](#kod-bind). [ItemsControl.Layout.cs](../../../ModernFormsNext/ItemsControl.Layout.cs) · [LayoutTransaction.cs](../../../ModernFormsNext/Layout/LayoutTransaction.cs) · [Binding.cs](../../../ModernFormsNext/DataBinding/Binding.cs)
- **Scope binding** [#179](ISSUES-AUDIT.md#issue-179), [#180](https://github.com/ProGraMajster/ModernFormsNext/issues/180), [#172](ISSUES-AUDIT.md#issue-172). DataTemplate and ControlTemplate have different instance properties. Data factory with recycling and optional chrome composition share a common ownership rule.
- **Parallel work.** Own scope after meeting hard conditions. [S03 path](MASTER-PLAN.md#s03)

#### Issue 177

**[Add style classes and selector-based style matching](https://github.com/ProGraMajster/ModernFormsNext/issues/177)**

- **S03 / S03-e · P1 · XL** · foundation · split into subsequent narrow PRs · milestone.
- **Code status.** Renderer uses ControlStyle, style inheritance, and dynamic lookup. No documented conditional class/selector matching.
- **Remaining scope.** Small type/name/class range, deterministic specificity and selective invalidation. Separate tree measurement and relationship decision. #404 parser over existing resolver, when accepted.
- **Hard dependencies** [#194](ISSUES-AUDIT.md#issue-194) · **Gates** `style-precedence` · **Soft dependencies** [#174](ISSUES-AUDIT.md#issue-174) · **Hard / soft dependents** [#178](ISSUES-AUDIT.md#issue-178), [#404](ISSUES-AUDIT.md#issue-404) / —.
- **Regression risk** wysoki · **API impact** risk of behavior or ABI change · **Performance impact** wysoki · **Platforms** Windows, Android Experimental, tooling/CI/.NET.
- **Testing.** Order test, branch invalidation and reparent, rest of 10 nodes, Designer/DevTools show resolved source.
- **Shared components** [THEME](#kod-theme), [STATE](#kod-state), [LAY](#kod-lay). [ControlStyle.cs](../../../ModernFormsNext/ControlStyle.cs) · [PropertyStore.cs](../../../ModernFormsNext/Layout/PropertyStore.cs) · [LayoutTransaction.cs](../../../ModernFormsNext/Layout/LayoutTransaction.cs)
- **Scope binding** [#194](ISSUES-AUDIT.md#issue-194), [#178](ISSUES-AUDIT.md#issue-178), [#174](ISSUES-AUDIT.md#issue-174), [#340](ISSUES-AUDIT.md#issue-340). Competing value sources and different invalidation moments. Matrix precedence before selectors, additional metadata in PropertyStore and the current VisualState.
- **Scope binding** [#178](ISSUES-AUDIT.md#issue-178), [#404](ISSUES-AUDIT.md#issue-404). CSS, selectors, and VisualState may have separate cascades. #404 as syntax over the same resolver after a separate decision.
- **Parallel work.** Own scope after meeting hard conditions. [S03 path](MASTER-PLAN.md#s03)

#### Issue 178

**[Add pseudo-state selectors integrated with existing Visual States](https://github.com/ProGraMajster/ModernFormsNext/issues/178)**

- **S03 / S03-e · P1 · M** · foundation · implement incrementally · milestone.
- **Code status.** Control already exposes hover/pressed/focused/disabled states and has VisualStateTransitionCollection.
- **Remaining scope.** Pseudo-states as read of canonical states and control information. Agree on co-occurring checked/selected and priority, without duplicating state machine.
- **Hard dependencies** [#177](ISSUES-AUDIT.md#issue-177) · **Gates** `style-precedence` · **Soft dependencies** [#194](ISSUES-AUDIT.md#issue-194) · **Hard / soft dependents** [#404](ISSUES-AUDIT.md#issue-404) / [#277](ISSUES-AUDIT.md#issue-277), [#278](ISSUES-AUDIT.md#issue-278).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental, tooling/CI/.NET.
- **Testing.** Pointer capture, focus, disabled, multi-state, high contrast, retargeting without redundant rematch.
- **Shared components** [STATE](#kod-state), [THEME](#kod-theme), [ANIM](#kod-anim). [PropertyStore.cs](../../../ModernFormsNext/Layout/PropertyStore.cs) · [ControlStyle.cs](../../../ModernFormsNext/ControlStyle.cs) · [AnimationScheduler.cs](../../../ModernFormsNext/Animations/AnimationScheduler.cs)
- **Scope binding** [#194](ISSUES-AUDIT.md#issue-194), [#177](ISSUES-AUDIT.md#issue-177), [#174](ISSUES-AUDIT.md#issue-174), [#340](ISSUES-AUDIT.md#issue-340). Competing value sources and different invalidation moments. Matrix precedence before selectors, additional metadata in PropertyStore and the current VisualState.
- **Scope binding** [#177](ISSUES-AUDIT.md#issue-177), [#404](ISSUES-AUDIT.md#issue-404). CSS, selectors, and VisualState may have separate cascades. #404 as syntax over the same resolver after a separate decision.
- **Parallel work.** Own scope after meeting hard conditions. [S03 path](MASTER-PLAN.md#s03)

#### Issue 404

**[[Styling] Investigate optional CSS-compatible stylesheet parser and cascade](https://github.com/ProGraMajster/ModernFormsNext/issues/404)**

- **S03 / S03-e · P1 · XL** · foundation · split into subsequent narrow PRs · outside milestone.
- **Code status.** ControlStyle, ThemeManager, DynamicResource and Visual States are ready. Common selector/cascade remains scope of #194/#177/#178.
- **Remaining scope.** After foundations prepare a limited parser with classes/id/pseudo-states, variables and environment conditions. Map to existing values and invalidation. Later diagnostics, editor, reload and explicit extension scope. No DOM.
- **Hard dependencies** [#194](ISSUES-AUDIT.md#issue-194), [#177](ISSUES-AUDIT.md#issue-177), [#178](ISSUES-AUDIT.md#issue-178) · **Gates** — · **Soft dependencies** [#340](ISSUES-AUDIT.md#issue-340) · **Hard / soft dependents** — / —.
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** Resolver comparison for code-first and CSS, reset/precedence, bounded parser, invalidation on resize/theme; Designer roundtrip and large tree measurement.
- **Shared components** [THEME](#kod-theme), [RES](#kod-res), [STATE](#kod-state), [DES](#kod-des). [ControlStyle.cs](../../../ModernFormsNext/ControlStyle.cs) · [Control.Resources.cs](../../../ModernFormsNext/Control.Resources.cs) · [PropertyStore.cs](../../../ModernFormsNext/Layout/PropertyStore.cs) · [DesignDocumentSerializer.cs](../../../ModernFormsNext.Designing/Serialization/DesignDocumentSerializer.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Own scope after meeting hard conditions. [S03 path](MASTER-PLAN.md#s03)

#### Issue 173

**[Add extensible Behavior<T> attachment system](https://github.com/ProGraMajster/ModernFormsNext/issues/173)**

- **S03 / S03-f · P2 · M** · foundation · implement incrementally · milestone.
- **Code status.** Control has events, command, animations with ownership, and teardown on detach. No general Behavior<T> collection.
- **Remaining scope.** Optional attach/detach to one owner, reentrancy, and dispose. Separate the Designer Descriptor from application execution.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#174](ISSUES-AUDIT.md#issue-174), [#194](ISSUES-AUDIT.md#issue-194) · **Hard / soft dependents** — / [#172](ISSUES-AUDIT.md#issue-172).
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Double attachment, parent move, closure during callback, weak retention, and opt-in.
- **Shared components** [CTRL](#kod-ctrl), [STATE](#kod-state), [CMD](#kod-cmd). [Control.cs](../../../ModernFormsNext/Control.cs) · [PropertyStore.cs](../../../ModernFormsNext/Layout/PropertyStore.cs) · [CommandRouting.cs](../../../ModernFormsNext/DataBinding/CommandRouting.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [S03 path](MASTER-PLAN.md#s03)

#### Issue 172

**[Proposal: Optional code-first declarative UI API](https://github.com/ProGraMajster/ModernFormsNext/issues/172)**

- **S03 / S03-f · P3 · L** · foundation · prototype or decision before API stabilization · milestone.
- **Code status.** Imperative code-first and C# generator exist. Both operate on the same Control hierarchy.
- **Remaining scope.** Plan a small optional builder/factory example after binding/template contracts. Package selection and scope after measurement and public API review. The current Designer remains first-class.
- **Hard dependencies** [#179](ISSUES-AUDIT.md#issue-179) · **Gates** — · **Soft dependencies** [#175](ISSUES-AUDIT.md#issue-175), [#173](ISSUES-AUDIT.md#issue-173), [#194](ISSUES-AUDIT.md#issue-194) · **Hard / soft dependents** — / —.
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental, tooling/CI/.NET.
- **Testing.** Mixed sample, comparison of count/allocation/build, lifecycle with the current project, and Designer compatibility.
- **Shared components** [CTRL](#kod-ctrl), [BIND](#kod-bind), [DES](#kod-des). [Control.cs](../../../ModernFormsNext/Control.cs) · [Binding.cs](../../../ModernFormsNext/DataBinding/Binding.cs) · [DesignDocumentSerializer.cs](../../../ModernFormsNext.Designing/Serialization/DesignDocumentSerializer.cs)
- **Scope binding** [#179](ISSUES-AUDIT.md#issue-179), [#180](https://github.com/ProGraMajster/ModernFormsNext/issues/180), [#191](ISSUES-AUDIT.md#issue-191). DataTemplate and ControlTemplate have different instance properties. Data factory with recycling and optional chrome composition share a common ownership rule.
- **Parallel work.** Own scope after meeting hard conditions. [S03 path](MASTER-PLAN.md#s03)

#### Issue 14

**[Add JSON-based localization system](https://github.com/ProGraMajster/ModernFormsNext/issues/14)**

- **S03 / S03-g · P1 · L** · foundation · split into subsequent narrow PRs · milestone.
- **Code status.** DynamicResource has keys, ranges, and invalidation, while RTL Flow/Table has separate settings. There is no shared culture directory or language switching.
- **Remaining scope.** Provider and JSON are validated outside the theme model. Pipeline fallback/format/plural, culture change on UI thread, typed identity, diagnostics, and Designer. Do not duplicate resource scope.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#194](ISSUES-AUDIT.md#issue-194), [#337](ISSUES-AUDIT.md#issue-337) · **Hard / soft dependents** — / [#215](ISSUES-AUDIT.md#issue-215), [#233](ISSUES-AUDIT.md#issue-233), [#283](ISSUES-AUDIT.md#issue-283), [#296](ISSUES-AUDIT.md#issue-296).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental, tooling/CI/.NET.
- **Testing.** Neutral/specific fallback, parameter conversion, malformed/bounded JSON, RTL/IME, culture change without tree recreation.
- **Shared components** [THEME](#kod-theme), [RES](#kod-res), [TEXT](#kod-text), [DES](#kod-des). [ControlStyle.cs](../../../ModernFormsNext/ControlStyle.cs) · [Control.Resources.cs](../../../ModernFormsNext/Control.Resources.cs) · [FontResolutionDiagnostics.cs](../../../ModernFormsNext/FontResolutionDiagnostics.cs) · [DesignDocumentSerializer.cs](../../../ModernFormsNext.Designing/Serialization/DesignDocumentSerializer.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [S03 path](MASTER-PLAN.md#s03)

#### Issue 183

**[Add device capability and form-factor abstraction](https://github.com/ProGraMajster/ModernFormsNext/issues/183)**

- **S03 / S03-h · P0 · M** · partial · implement incrementally · milestone.
- **Code status.** Screens and WindowKit drive DPI, size and pointer kinds, backends know part of device/display facts. No public consistent snapshot of capabilities and form factor.
- **Remaining scope.** Capability/available/unknown separate, no device identification. Stable events and availability after lifecycle. Base on existing services.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#435](ISSUES-AUDIT.md#issue-435) · **Hard / soft dependents** [#309](ISSUES-AUDIT.md#issue-309), [#340](ISSUES-AUDIT.md#issue-340) / —.
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Headless fake, no data, monitor/orientation change, current capabilities after cancel, Windows/Android real input.
- **Shared components** [SERV](#kod-serv), [INPUT](#kod-input), [WIN](#kod-win). [Screens.cs](../../../ModernFormsNext.WindowKit/Screens.cs) · [SkiaControlSurface.cs](../../../ModernFormsNext/SkiaControlSurface.cs) · [Application.cs](../../../ModernFormsNext/Application.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [S03 path](MASTER-PLAN.md#s03)

#### Issue 309

**[[Platform Services] Define cross-platform hardware service API and availability contracts](https://github.com/ProGraMajster/ModernFormsNext/issues/309)**

- **S03 / S03-h · P0 · M** · partial · prototype or decision before API stabilization · milestone.
- **Code status.** Backend registry, platform lifecycle and permission services exist. They do not yet constitute an established taxonomy for new hardware services.
- **Remaining scope.** ADR and contract tests before public API. Unify availability, permission, operation, cancellation/UI thread, Try/exceptions and tests. #184–#187 context, not a gateway of complete services.
- **Hard dependencies** [#183](ISSUES-AUDIT.md#issue-183) · **Gates** — · **Soft dependencies** — · **Hard / soft dependents** [#402](ISSUES-AUDIT.md#issue-402), [#437](ISSUES-AUDIT.md#issue-437) / [#20](ISSUES-AUDIT.md#issue-20), [#57](ISSUES-AUDIT.md#issue-57), [#182](ISSUES-AUDIT.md#issue-182).
- **Regression risk** wysoki · **API impact** risk of behavior or ABI change · **Performance impact** niski · **Platforms** Windows, Android Experimental.
- **Testing.** Two representative services, denied/permanent/unavailable, no implementation, API/attributes control and privacy.
- **Shared components** [SERV](#kod-serv), [WIN](#kod-win). [Screens.cs](../../../ModernFormsNext.WindowKit/Screens.cs) · [Application.cs](../../../ModernFormsNext/Application.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Own scope after meeting hard conditions. [S03 path](MASTER-PLAN.md#s03)

#### Issue 437

**[[API Design] Evaluate C# 15 union types and closed hierarchies for platform capability results](https://github.com/ProGraMajster/ModernFormsNext/issues/437)**

- **S03 / S03-h · P2 · S** · foundation · prototype or decision before API stabilization · milestone.
- **Code status.** Existing result/permission types exist. Stage 1 confirmed union compilation by SDK 11 and rejection of example by current parser.
- **Remaining scope.** Compare records/enums/Try with C# prototype 15 outside product contract. Default choice portable for .NET 10. Do not bind this to parser #555.
- **Hard dependencies** [#309](ISSUES-AUDIT.md#issue-309), [#435](ISSUES-AUDIT.md#issue-435) · **Gates** — · **Soft dependencies** [#336](ISSUES-AUDIT.md#issue-336) · **Hard / soft dependents** — / —.
- **Regression risk** wysoki · **API impact** risk of behavior or ABI change · **Performance impact** niski · **Platforms** Windows, Android Experimental, tooling/CI/.NET.
- **Testing.** Compile .NET 10/11, switch i binary API/metadata, AOT i Designer recognition example.
- **Shared components** [SERV](#kod-serv), [SDK](#kod-sdk), [DES](#kod-des). [Screens.cs](../../../ModernFormsNext.WindowKit/Screens.cs) · [global.json](../../../global.json) · [DesignDocumentSerializer.cs](../../../ModernFormsNext.Designing/Serialization/DesignDocumentSerializer.cs)
- **History.** [PR #553](https://github.com/ProGraMajster/ModernFormsNext/pull/553)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Own scope after meeting hard conditions. [S03 path](MASTER-PLAN.md#s03)

#### Issue 340

**[[Layout] Add adaptive layout triggers and responsive breakpoints](https://github.com/ProGraMajster/ModernFormsNext/issues/340)**

- **S03 / S03-i · P1 · L** · foundation · implement incrementally · milestone.
- **Code status.** Layouts measure real constraints, VisualState has limited layout metrics and animated bounds. No declaration of breakpoints and their priorities.
- **Remaining scope.** Single source of container size, documented conditions and hysteresis, interruptions and invalidation coalescing. Without a second layout loop.
- **Hard dependencies** [#183](ISSUES-AUDIT.md#issue-183), [#194](ISSUES-AUDIT.md#issue-194) · **Gates** `style-precedence` · **Soft dependencies** [#438](ISSUES-AUDIT.md#issue-438) · **Hard / soft dependents** [#255](ISSUES-AUDIT.md#issue-255) / [#21](ISSUES-AUDIT.md#issue-21), [#116](ISSUES-AUDIT.md#issue-116), [#189](ISSUES-AUDIT.md#issue-189), [#232](ISSUES-AUDIT.md#issue-232), [#256](ISSUES-AUDIT.md#issue-256), [#257](ISSUES-AUDIT.md#issue-257), [#267](ISSUES-AUDIT.md#issue-267), [#282](ISSUES-AUDIT.md#issue-282), [#404](ISSUES-AUDIT.md#issue-404).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental, tooling/CI/.NET.
- **Testing.** Size around threshold, high DPI, orientation/keyboard, nested host, reduced motion, Designer parity.
- **Shared components** [LAY](#kod-lay), [STATE](#kod-state), [ANIM](#kod-anim), [DES](#kod-des). [LayoutTransaction.cs](../../../ModernFormsNext/Layout/LayoutTransaction.cs) · [PropertyStore.cs](../../../ModernFormsNext/Layout/PropertyStore.cs) · [AnimationScheduler.cs](../../../ModernFormsNext/Animations/AnimationScheduler.cs) · [DesignDocumentSerializer.cs](../../../ModernFormsNext.Designing/Serialization/DesignDocumentSerializer.cs)
- **Scope binding** [#194](ISSUES-AUDIT.md#issue-194), [#177](ISSUES-AUDIT.md#issue-177), [#178](ISSUES-AUDIT.md#issue-178), [#174](ISSUES-AUDIT.md#issue-174). Competing value sources and different invalidation moments. Matrix precedence before selectors, additional metadata in PropertyStore and the current VisualState.
- **Parallel work.** Own scope after meeting hard conditions. [S03 path](MASTER-PLAN.md#s03)

#### Issue 189

**[Add FlexLayout container](https://github.com/ProGraMajster/ModernFormsNext/issues/189)**

- **S03 / S03-i · P2 · L** · foundation · implement incrementally · milestone.
- **Code status.** FlowLayout and TableLayout provide existing measurement and documented RTL. No grow/shrink/basis/align for flex elements.
- **Remaining scope.** New LayoutEngine of existing type. Small set of properties, reuse if actually needed typed metadata #174. Separate CSS parser #404.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#340](ISSUES-AUDIT.md#issue-340), [#174](ISSUES-AUDIT.md#issue-174) · **Hard / soft dependents** — / —.
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental, tooling/CI/.NET.
- **Testing.** Constraint, wrap, min/max, RTL, nesting, geometry parity, measurements of 1 children.
- **Shared components** [LAY](#kod-lay), [DES](#kod-des). [LayoutTransaction.cs](../../../ModernFormsNext/Layout/LayoutTransaction.cs) · [DesignDocumentSerializer.cs](../../../ModernFormsNext.Designing/Serialization/DesignDocumentSerializer.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [S03 path](MASTER-PLAN.md#s03)

#### Issue 182

**[Add optional application builder and Microsoft.Extensions.DependencyInjection integration](https://github.com/ProGraMajster/ModernFormsNext/issues/182)**

- **S03 / S03-j · P2 · L** · foundation · split into subsequent narrow PRs · milestone.
- **Code status.** Application.Run, registry and ApplicationLifecycle work. AppShell has its own factories. No agreed optional DI host.
- **Remaining scope.** Optional package and adapter of existing runtime scope, first startup/dispose, separate hosted services and cancellation. Do not scan services in Designer or require DI in simple app.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#64](ISSUES-AUDIT.md#issue-64), [#309](ISSUES-AUDIT.md#issue-309) · **Hard / soft dependents** — / —.
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental, tooling/CI/.NET.
- **Testing.** Bare App.Run, opt-in builder, lifecycle shutdown and startup error, detached async phases, TestHost actual Run.
- **Shared components** [WIN](#kod-win), [SERV](#kod-serv), [NAV](#kod-nav), [TEST](#kod-test). [Application.cs](../../../ModernFormsNext/Application.cs) · [Screens.cs](../../../ModernFormsNext.WindowKit/Screens.cs) · [AppShell.cs](../../../ModernFormsNext/AppShell.cs) · [Invoke-SelectiveTests.ps1](../../../scripts/Invoke-SelectiveTests.ps1)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [S03 path](MASTER-PLAN.md#s03)

### S04 · Input, scrolling, integrations, and large data

#### Issue 181

**[Add unified pointer/touch gesture recognizers](https://github.com/ProGraMajster/ModernFormsNext/issues/181)**

- **S04 / S04-a · P0 · XL** · partial · split into subsequent narrow PRs · milestone.
- **Code status.** SkiaControlSurface has pointer identity/capture/gesture owner, axis threshold and cancel. Carousel/Refresh use these hooks.
- **Remaining scope.** Extract contract for tap/pan and competition with the current path. Pinch/rotate/long press separate PRs. Raw events, available alternatives and existing capture remain.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#64](ISSUES-AUDIT.md#issue-64) · **Hard / soft dependents** [#408](ISSUES-AUDIT.md#issue-408), [#453](ISSUES-AUDIT.md#issue-453) / [#57](ISSUES-AUDIT.md#issue-57), [#109](ISSUES-AUDIT.md#issue-109), [#221](ISSUES-AUDIT.md#issue-221), [#235](ISSUES-AUDIT.md#issue-235), [#281](ISSUES-AUDIT.md#issue-281), [#289](ISSUES-AUDIT.md#issue-289), [#297](ISSUES-AUDIT.md#issue-297), [#308](ISSUES-AUDIT.md#issue-308), [#378](ISSUES-AUDIT.md#issue-378), [#410](ISSUES-AUDIT.md#issue-410), [#449](ISSUES-AUDIT.md#issue-449).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** Two fingers, child/parent, reentrant cancel/capture loss/disable, Windows stylus and physical Android.
- **Shared components** [INPUT](#kod-input), [SCROLL](#kod-scroll), [CMD](#kod-cmd). [SkiaControlSurface.cs](../../../ModernFormsNext/SkiaControlSurface.cs) · [ScrollableControl.cs](../../../ModernFormsNext/ScrollableControl.cs) · [CommandRouting.cs](../../../ModernFormsNext/DataBinding/CommandRouting.cs)
- **History.** [PR #298](https://github.com/ProGraMajster/ModernFormsNext/pull/298)
- **Scope binding** [#408](ISSUES-AUDIT.md#issue-408), [#453](ISSUES-AUDIT.md#issue-453), [#401](ISSUES-AUDIT.md#issue-401), [#450](ISSUES-AUDIT.md#issue-450), [#451](ISSUES-AUDIT.md#issue-451), [#452](ISSUES-AUDIT.md#issue-452), [#346](https://github.com/ProGraMajster/ModernFormsNext/issues/346), [#449](ISSUES-AUDIT.md#issue-449). Offset may move in parallel across two gestures, normalization, and snap. One offset, one owner per axis, explicit settle and completion. #449 tracks.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [S04 path](MASTER-PLAN.md#s04)

#### Issue 408

**[[Scrolling] Investigate configurable inertial physics and overscroll](https://github.com/ProGraMajster/ModernFormsNext/issues/408)**

- **S04 / S04-b · P0 · L** · foundation · split into subsequent narrow PRs · milestone.
- **Code status.** Touch moves canonical scrollbar by whole positions. We have monotonic AnimationScheduler. No common energy model and boundaries.
- **Remaining scope.** Pure physics and opt-in policy on existing offset. Overscroll presentation out of scope for scrollbar. Small single-owner model with break, passive movement preferences.
- **Hard dependencies** [#181](ISSUES-AUDIT.md#issue-181) · **Gates** — · **Soft dependencies** [#338](ISSUES-AUDIT.md#issue-338) · **Hard / soft dependents** [#450](ISSUES-AUDIT.md#issue-450), [#451](ISSUES-AUDIT.md#issue-451), [#453](ISSUES-AUDIT.md#issue-453) / [#449](ISSUES-AUDIT.md#issue-449), [#452](ISSUES-AUDIT.md#issue-452).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** Deterministic dt 60–144 Hz, clamp/stall, extent change, direction, no per-frame heap after warmup.
- **Shared components** [SCROLL](#kod-scroll), [ANIM](#kod-anim), [PERF](#kod-perf). [ScrollableControl.cs](../../../ModernFormsNext/ScrollableControl.cs) · [AnimationScheduler.cs](../../../ModernFormsNext/Animations/AnimationScheduler.cs) · [PerformanceProfiler.cs](../../../ModernFormsNext/Diagnostics/PerformanceProfiler.cs)
- **Scope binding** [#181](ISSUES-AUDIT.md#issue-181), [#453](ISSUES-AUDIT.md#issue-453), [#401](ISSUES-AUDIT.md#issue-401), [#450](ISSUES-AUDIT.md#issue-450), [#451](ISSUES-AUDIT.md#issue-451), [#452](ISSUES-AUDIT.md#issue-452), [#346](https://github.com/ProGraMajster/ModernFormsNext/issues/346), [#449](ISSUES-AUDIT.md#issue-449). Offset may move in parallel across two gestures, normalization, and snap. One offset, one owner per axis, explicit settle and completion. #449 tracks.
- **Parallel work.** Own scope after meeting hard conditions. [S04 path](MASTER-PLAN.md#s04)

#### Issue 453

**[[Scrolling] Define nested scroll ownership, edge handoff and interruption policies](https://github.com/ProGraMajster/ModernFormsNext/issues/453)**

- **S04 / S04-b · P0 · L** · partial · split into subsequent narrow PRs · milestone.
- **Code status.** SkiaControlSurface selects the gesture owner by axis and possible movement. RefreshView preserves the existing lack of takeover during drag.
- **Remaining scope.** One owner per sequence and axis, explicit handoff at the edge, rejection in disallowed modes, and separated inert takeover. Include anchor policy #346.
- **Hard dependencies** [#181](ISSUES-AUDIT.md#issue-181), [#408](ISSUES-AUDIT.md#issue-408) · **Gates** `scroll-anchor-policy` · **Soft dependencies** — · **Hard / soft dependents** [#401](ISSUES-AUDIT.md#issue-401), [#450](ISSUES-AUDIT.md#issue-450), [#451](ISSUES-AUDIT.md#issue-451), [#452](ISSUES-AUDIT.md#issue-452), [#454](ISSUES-AUDIT.md#issue-454) / [#250](ISSUES-AUDIT.md#issue-250), [#353](ISSUES-AUDIT.md#issue-353), [#402](ISSUES-AUDIT.md#issue-402).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** Nested touch/wheel, pass-through without double offset, two re-pointer IDs, capture loss, focus/recycle.
- **Shared components** [INPUT](#kod-input), [SCROLL](#kod-scroll), [ITEM](#kod-item). [SkiaControlSurface.cs](../../../ModernFormsNext/SkiaControlSurface.cs) · [ScrollableControl.cs](../../../ModernFormsNext/ScrollableControl.cs) · [ItemsControl.Layout.cs](../../../ModernFormsNext/ItemsControl.Layout.cs)
- **History.** [PR #466](https://github.com/ProGraMajster/ModernFormsNext/pull/466)
- **Scope binding** [#181](ISSUES-AUDIT.md#issue-181), [#408](ISSUES-AUDIT.md#issue-408), [#401](ISSUES-AUDIT.md#issue-401), [#450](ISSUES-AUDIT.md#issue-450), [#451](ISSUES-AUDIT.md#issue-451), [#452](ISSUES-AUDIT.md#issue-452), [#346](https://github.com/ProGraMajster/ModernFormsNext/issues/346), [#449](ISSUES-AUDIT.md#issue-449). Offset may move in parallel across two gestures, normalization, and snap. One offset, one owner per axis, explicit settle and completion. #449 tracks.
- **Parallel work.** Own scope after meeting hard conditions. [S04 path](MASTER-PLAN.md#s04)

#### Issue 450

**[[Android][Scrolling] Implement touch fling and optional elastic overscroll](https://github.com/ProGraMajster/ModernFormsNext/issues/450)**

- **S04 / S04-c · P1 · L** · partial · implement incrementally · milestone.
- **Code status.** The Android host provides touch points and completes the sequence. ScrollableControl moves with a finger swipe, and the Choreographer drives the shared animation.
- **Remaining scope.** Maintain direct 1:1, separate release velocity and optional spring. No new native View per item. Lifecycle and reduce motion cancel the session.
- **Hard dependencies** [#408](ISSUES-AUDIT.md#issue-408), [#453](ISSUES-AUDIT.md#issue-453) · **Gates** — · **Soft dependencies** [#338](ISSUES-AUDIT.md#issue-338) · **Hard / soft dependents** [#454](ISSUES-AUDIT.md#issue-454) / [#401](ISSUES-AUDIT.md#issue-401).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Android Experimental.
- **Testing.** Physical fast/slow swipe, 60/90/120 Hz where available, scroll limits, pause/resume, nested, active IME.
- **Shared components** [INPUT](#kod-input), [SCROLL](#kod-scroll), [ANIM](#kod-anim). [SkiaControlSurface.cs](../../../ModernFormsNext/SkiaControlSurface.cs) · [ScrollableControl.cs](../../../ModernFormsNext/ScrollableControl.cs) · [AnimationScheduler.cs](../../../ModernFormsNext/Animations/AnimationScheduler.cs)
- **History.** [PR #465](https://github.com/ProGraMajster/ModernFormsNext/pull/465)
- **Scope binding** [#181](ISSUES-AUDIT.md#issue-181), [#408](ISSUES-AUDIT.md#issue-408), [#453](ISSUES-AUDIT.md#issue-453), [#401](ISSUES-AUDIT.md#issue-401), [#451](ISSUES-AUDIT.md#issue-451), [#452](ISSUES-AUDIT.md#issue-452), [#346](https://github.com/ProGraMajster/ModernFormsNext/issues/346), [#449](ISSUES-AUDIT.md#issue-449). Offset may move in parallel across two gestures, normalization, and snap. One offset, one owner per axis, explicit settle and completion. #449 tracks.
- **Parallel work.** Own scope after meeting hard conditions. [S04 path](MASTER-PLAN.md#s04)

#### Issue 451

**[[Windows][Scrolling] Add smooth high-resolution wheel and precision touchpad input](https://github.com/ProGraMajster/ModernFormsNext/issues/451)**

- **S04 / S04-c · P1 · L** · partial · implement incrementally · milestone.
- **Code status.** Win32 provides both wheel directions as a Vector. WindowBase casts both components to int before MouseEventArgs, losing sub-pixel precision.
- **Remaining scope.** Maintain precision to accumulation and protect the existing public event. Separate discrete wheel from continuous stream only based on reliable data. Ctrl/handled preserve.
- **Hard dependencies** [#408](ISSUES-AUDIT.md#issue-408), [#453](ISSUES-AUDIT.md#issue-453) · **Gates** — · **Soft dependencies** [#338](ISSUES-AUDIT.md#issue-338) · **Hard / soft dependents** [#454](ISSUES-AUDIT.md#issue-454) / [#401](ISSUES-AUDIT.md#issue-401).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows.
- **Testing.** Physical precision touchpad and mouse, both axes, small deltas and inversion, 125–200% DPI, without double smoothing.
- **Shared components** [INPUT](#kod-input), [SCROLL](#kod-scroll), [WIN](#kod-win). [SkiaControlSurface.cs](../../../ModernFormsNext/SkiaControlSurface.cs) · [ScrollableControl.cs](../../../ModernFormsNext/ScrollableControl.cs) · [Application.cs](../../../ModernFormsNext/Application.cs)
- **History.** [PR #465](https://github.com/ProGraMajster/ModernFormsNext/pull/465)
- **Scope binding** [#181](ISSUES-AUDIT.md#issue-181), [#408](ISSUES-AUDIT.md#issue-408), [#453](ISSUES-AUDIT.md#issue-453), [#401](ISSUES-AUDIT.md#issue-401), [#450](ISSUES-AUDIT.md#issue-450), [#452](ISSUES-AUDIT.md#issue-452), [#346](https://github.com/ProGraMajster/ModernFormsNext/issues/346), [#449](ISSUES-AUDIT.md#issue-449). Offset may move in parallel across two gestures, normalization, and snap. One offset, one owner per axis, explicit settle and completion. #449 tracks.
- **Parallel work.** Own scope after meeting hard conditions. [S04 path](MASTER-PLAN.md#s04)

#### Issue 452

**[[Scrolling] Add cancellable animated ScrollTo and ScrollIntoView operations](https://github.com/ProGraMajster/ModernFormsNext/issues/452)**

- **S04 / S04-d · P1 · L** · partial · implement incrementally · milestone.
- **Code status.** ScrollControlIntoView with #163 and ScrollToItem already support immediate change and logical unfulfilled goals.
- **Remaining scope.** Opt-in asynchronous movement based on the existing scheduler and canonical viewport transaction. Cancel/replace/complete on source change, detach, input/reduce motion. The legacy method preserves frame pacing.
- **Hard dependencies** [#453](ISSUES-AUDIT.md#issue-453) · **Gates** — · **Soft dependencies** [#408](ISSUES-AUDIT.md#issue-408), [#338](ISSUES-AUDIT.md#issue-338) · **Hard / soft dependents** [#401](ISSUES-AUDIT.md#issue-401), [#454](ISSUES-AUDIT.md#issue-454) / [#402](ISSUES-AUDIT.md#issue-402).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** Faktyczny logiczny cel, dwa nested hosty, unrealized item, dynamiczna zmiana, sequence owner i end-state.
- **Shared components** [SCROLL](#kod-scroll), [ITEM](#kod-item), [ANIM](#kod-anim), [ACC](#kod-acc). [ScrollableControl.cs](../../../ModernFormsNext/ScrollableControl.cs) · [ItemsControl.Layout.cs](../../../ModernFormsNext/ItemsControl.Layout.cs) · [AnimationScheduler.cs](../../../ModernFormsNext/Animations/AnimationScheduler.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs)
- **History.** [PR #466](https://github.com/ProGraMajster/ModernFormsNext/pull/466)
- **Scope binding** [#181](ISSUES-AUDIT.md#issue-181), [#408](ISSUES-AUDIT.md#issue-408), [#453](ISSUES-AUDIT.md#issue-453), [#401](ISSUES-AUDIT.md#issue-401), [#450](ISSUES-AUDIT.md#issue-450), [#451](ISSUES-AUDIT.md#issue-451), [#346](https://github.com/ProGraMajster/ModernFormsNext/issues/346), [#449](ISSUES-AUDIT.md#issue-449). Offset may move in parallel across two gestures, normalization, and snap. One offset, one owner per axis, explicit settle and completion. #449 tracks.
- **Parallel work.** Own scope after meeting hard conditions. [S04 path](MASTER-PLAN.md#s04)

#### Issue 401

**[[Scrolling] Add configurable snap points and snap alignment](https://github.com/ProGraMajster/ModernFormsNext/issues/401)**

- **S04 / S04-d · P2 · M** · foundation · implement incrementally · milestone.
- **Code status.** ScrollableControl and CarouselView have position and instant page selection. No general snap resolver.
- **Remaining scope.** One settle strategy for mandatory/proximity and positions derived from list metrics. Disabling preserves previous events and Carousel selection.
- **Hard dependencies** [#453](ISSUES-AUDIT.md#issue-453), [#452](ISSUES-AUDIT.md#issue-452) · **Gates** — · **Soft dependencies** [#450](ISSUES-AUDIT.md#issue-450), [#451](ISSUES-AUDIT.md#issue-451) · **Hard / soft dependents** [#454](ISSUES-AUDIT.md#issue-454) / —.
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Variable extents, DPI, RTL, proximity fuzz, motion interruption, native touch/wheel, without additional event.
- **Shared components** [SCROLL](#kod-scroll), [ITEM](#kod-item), [NAV](#kod-nav). [ScrollableControl.cs](../../../ModernFormsNext/ScrollableControl.cs) · [ItemsControl.Layout.cs](../../../ModernFormsNext/ItemsControl.Layout.cs) · [AppShell.cs](../../../ModernFormsNext/AppShell.cs)
- **Scope binding** [#181](ISSUES-AUDIT.md#issue-181), [#408](ISSUES-AUDIT.md#issue-408), [#453](ISSUES-AUDIT.md#issue-453), [#450](ISSUES-AUDIT.md#issue-450), [#451](ISSUES-AUDIT.md#issue-451), [#452](ISSUES-AUDIT.md#issue-452), [#346](https://github.com/ProGraMajster/ModernFormsNext/issues/346), [#449](ISSUES-AUDIT.md#issue-449). Offset may move in parallel across two gestures, normalization, and snap. One offset, one owner per axis, explicit settle and completion. #449 tracks.
- **Parallel work.** Own scope after meeting hard conditions. [S04 path](MASTER-PLAN.md#s04)

#### Issue 454

**[[Scrolling][Testing] Qualify 60–144 Hz smooth scrolling, virtualization and accessibility](https://github.com/ProGraMajster/ModernFormsNext/issues/454)**

- **S04 / S04-e · P0 · L** · foundation · qualification · milestone.
- **Code status.** There are indicated metrics #58, headless and earlier functional evidence of scroll/virtualization. No documented frame pacing matrix with real frequencies.
- **Remaining scope.** Repeat equivalent before/after scenarios and assign each improved path to trace and limit. Publish raw times, hardware/DPI/mode and unmeasured combinations.
- **Hard dependencies** [#450](ISSUES-AUDIT.md#issue-450), [#451](ISSUES-AUDIT.md#issue-451), [#452](ISSUES-AUDIT.md#issue-452), [#453](ISSUES-AUDIT.md#issue-453), [#401](ISSUES-AUDIT.md#issue-401) · **Gates** `pacing-contract`, `scroll-anchor-policy` · **Soft dependencies** [#338](ISSUES-AUDIT.md#issue-338), [#64](ISSUES-AUDIT.md#issue-64) · **Hard / soft dependents** [#449](ISSUES-AUDIT.md#issue-449) / [#538](ISSUES-AUDIT.md#issue-538).
- **Regression risk** wysoki · **API impact** internal or qualification · **Performance impact** niski · **Platforms** Windows, Android Experimental · hardware/dedicated environment.
- **Testing.** Physical 60/90/120/144 Hz where supported, input/present p95/p99, idle CPU/memory/power, UIA/TalkBack, focus and recycle.
- **Shared components** [PERF](#kod-perf), [SCROLL](#kod-scroll), [TEST](#kod-test), [ACC](#kod-acc). [PerformanceProfiler.cs](../../../ModernFormsNext/Diagnostics/PerformanceProfiler.cs) · [ScrollableControl.cs](../../../ModernFormsNext/ScrollableControl.cs) · [Invoke-SelectiveTests.ps1](../../../scripts/Invoke-SelectiveTests.ps1) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs)
- **History.** [PR #273](https://github.com/ProGraMajster/ModernFormsNext/pull/273) · [PR #466](https://github.com/ProGraMajster/ModernFormsNext/pull/466)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Own scope after meeting hard conditions. [S04 path](MASTER-PLAN.md#s04)

#### Issue 449

**[[Scrolling] Smooth Scrolling 2.0 — cross-platform motion and UX tracking](https://github.com/ProGraMajster/ModernFormsNext/issues/449)**

- **S04 / S04-e · P0 · XS** · tracking · resolve subtask evidence · milestone.
- **Code status.** Description groups #401/#408 and #450–#454. The historical description does not account for all subsequent deployments.
- **Remaining scope.** Track status and opt-in matrix. Do not add a separate engine or require GPU. Completion after evidence #454 and explicit supported modes policy.
- **Hard dependencies** [#454](ISSUES-AUDIT.md#issue-454) · **Gates** `scroll-qualified` · **Soft dependencies** [#181](ISSUES-AUDIT.md#issue-181), [#408](ISSUES-AUDIT.md#issue-408) · **Hard / soft dependents** — / —.
- **Regression risk** niski · **API impact** internal or qualification · **Performance impact** niski · **Platforms** Windows, Android Experimental · hardware/dedicated environment.
- **Testing.** Matrix, version, and evidence list compliance check for the entire function.
- **Shared components** [SCROLL](#kod-scroll), [INPUT](#kod-input), [PERF](#kod-perf). [ScrollableControl.cs](../../../ModernFormsNext/ScrollableControl.cs) · [SkiaControlSurface.cs](../../../ModernFormsNext/SkiaControlSurface.cs) · [PerformanceProfiler.cs](../../../ModernFormsNext/Diagnostics/PerformanceProfiler.cs)
- **History.** [PR #465](https://github.com/ProGraMajster/ModernFormsNext/pull/465) · [PR #466](https://github.com/ProGraMajster/ModernFormsNext/pull/466)
- **Scope binding** [#181](ISSUES-AUDIT.md#issue-181), [#408](ISSUES-AUDIT.md#issue-408), [#453](ISSUES-AUDIT.md#issue-453), [#401](ISSUES-AUDIT.md#issue-401), [#450](ISSUES-AUDIT.md#issue-450), [#451](ISSUES-AUDIT.md#issue-451), [#452](ISSUES-AUDIT.md#issue-452), [#346](https://github.com/ProGraMajster/ModernFormsNext/issues/346). Offset may move in parallel across two gestures, normalization, and snap. One offset, one owner per axis, explicit settle and completion. #449 tracks.
- **Parallel work.** Own scope after meeting hard conditions. [S04 path](MASTER-PLAN.md#s04)

#### Issue 109

**[Complete Android hardware shortcut forwarding and modifier parity](https://github.com/ProGraMajster/ModernFormsNext/issues/109)**

- **S04 / S04-f · P2 · S** · partial · fill in confirmed gaps · milestone.
- **Code status.** PR #118 expanded mapper and command routing with letters, functions, modifiers, and provided tests. Description limited to a few keys is historical.
- **Remaining scope.** Reproduce physical positive matrix and other languages/layouts, fill only confirmed gaps. Separate emulator report from actual keyboard.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#181](ISSUES-AUDIT.md#issue-181) · **Hard / soft dependents** — / [#537](ISSUES-AUDIT.md#issue-537).
- **Regression risk** average · **API impact** internal or qualification · **Performance impact** niski · **Platforms** Android Experimental · hardware/dedicated environment.
- **Testing.** Physical AltGr/dead key and Ctrl+S/Ctrl+Shift+S, repeat, focus loss, Gboard/IME, and no duplicated text.
- **Shared components** [INPUT](#kod-input), [IME](#kod-ime), [CMD](#kod-cmd). [SkiaControlSurface.cs](../../../ModernFormsNext/SkiaControlSurface.cs) · [WindowBase.TextInput.cs](../../../ModernFormsNext/WindowBase.TextInput.cs) · [CommandRouting.cs](../../../ModernFormsNext/DataBinding/CommandRouting.cs)
- **History.** [PR #118](https://github.com/ProGraMajster/ModernFormsNext/pull/118) · [PR #470](https://github.com/ProGraMajster/ModernFormsNext/pull/470)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [S04 path](MASTER-PLAN.md#s04)

#### Issue 402

**[[Platform Services] Add software keyboard visibility and occlusion service](https://github.com/ProGraMajster/ModernFormsNext/issues/402)**

- **S04 / S04-f · P1 · L** · partial · implement incrementally · milestone.
- **Code status.** WindowBase.Insets and IWindowInsetsProvider already pass geometry. Android API 30+ separates actual occlusion IME, and host has show/hide. No common visibility state service and Windows parity.
- **Remaining scope.** Extend existing IWindowInsetsProvider and host, unify availability and explicit requests. On Android API 23–29 do not interpret insets 0 as a lack of keyboard.
- **Hard dependencies** [#309](ISSUES-AUDIT.md#issue-309) · **Gates** — · **Soft dependencies** [#453](ISSUES-AUDIT.md#issue-453), [#452](ISSUES-AUDIT.md#issue-452) · **Hard / soft dependents** — / —.
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental · hardware/dedicated environment.
- **Testing.** Window partially obscured, rotate/activation, hardware keyboard, no Win capability, verification on device.
- **Shared components** [SERV](#kod-serv), [IME](#kod-ime), [SCROLL](#kod-scroll). [Screens.cs](../../../ModernFormsNext.WindowKit/Screens.cs) · [WindowBase.TextInput.cs](../../../ModernFormsNext/WindowBase.TextInput.cs) · [ScrollableControl.cs](../../../ModernFormsNext/ScrollableControl.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Own scope after meeting hard conditions. [S04 path](MASTER-PLAN.md#s04)

#### Issue 45

**[Add dynamic Windows 11 accent color and system theme integration](https://github.com/ProGraMajster/ModernFormsNext/issues/45)**

- **S04 / S04-f · P2 · L** · partial · implement incrementally · milestone.
- **Code status.** Win32PlatformSettings publishes read preference changes. WindowsAccessibilityPreferenceReader uses COLOR_HIGHLIGHT and COLOR_HIGHLIGHTTEXT, and ThemeManager can track variants. Missing proper Windows accent palette 11 and separate policy for its changes.
- **Remaining scope.** Adapter system changes to a single ThemeManager, with reentrancy/batch and explicitly higher application override. Document unsupported and contrast.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#194](ISSUES-AUDIT.md#issue-194) · **Hard / soft dependents** — / —.
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows.
- **Testing.** Windows 11 true mode/accent change, wallpaper, high-contrast and limited invalidation.
- **Shared components** [THEME](#kod-theme), [SERV](#kod-serv), [STATE](#kod-state). [ControlStyle.cs](../../../ModernFormsNext/ControlStyle.cs) · [Screens.cs](../../../ModernFormsNext.WindowKit/Screens.cs) · [PropertyStore.cs](../../../ModernFormsNext/Layout/PropertyStore.cs)
- **History.** [PR #421](https://github.com/ProGraMajster/ModernFormsNext/pull/421)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [S04 path](MASTER-PLAN.md#s04)

#### Issue 57

**[Add cross-platform Clipboard and runtime Drag & Drop infrastructure](https://github.com/ProGraMajster/ModernFormsNext/issues/57)**

- **S04 / S04-g · P1 · XL** · partial · split into subsequent narrow PRs · milestone.
- **Code status.** Clipboard exposes text, WindowKit has IDataObject/DataObject and Windows transfer OLE. TestHost substitutes the text service.
- **Remaining scope.** Types/data/ownership, public attribute of allowed transfers and intra-app drag in one contract. Separate platform integration, Designer clipboard unchanged.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#181](ISSUES-AUDIT.md#issue-181), [#309](ISSUES-AUDIT.md#issue-309) · **Hard / soft dependents** [#308](ISSUES-AUDIT.md#issue-308) / [#86](ISSUES-AUDIT.md#issue-86), [#87](ISSUES-AUDIT.md#issue-87).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** Formats and stream life, threading/cancel/focus, fake host, native text and Android privacy.
- **Shared components** [CLIP](#kod-clip), [INPUT](#kod-input), [SERV](#kod-serv). [Clipboard.cs](../../../ModernFormsNext/Clipboard.cs) · [SkiaControlSurface.cs](../../../ModernFormsNext/SkiaControlSurface.cs) · [Screens.cs](../../../ModernFormsNext.WindowKit/Screens.cs)
- **History.** [PR #197](https://github.com/ProGraMajster/ModernFormsNext/pull/197)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [S04 path](MASTER-PLAN.md#s04)

#### Issue 308

**[[Windows] Implement native OS Drag & Drop for files, images and text](https://github.com/ProGraMajster/ModernFormsNext/issues/308)**

- **S04 / S04-g · P1 · L** · foundation · implement incrementally · milestone.
- **Code status.** Windows has OLE/COM interop and format descriptors. The current user path primarily shares clipboard, not full OS DnD.
- **Remaining scope.** Adapter in backend to canonical runtime transfer. STA thread, effect passing, format constraints, teardown and modal. No Win32 API in Core.
- **Hard dependencies** [#57](ISSUES-AUDIT.md#issue-57) · **Gates** — · **Soft dependencies** [#181](ISSUES-AUDIT.md#issue-181) · **Hard / soft dependents** — / [#21](ISSUES-AUDIT.md#issue-21), [#87](ISSUES-AUDIT.md#issue-87).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows.
- **Testing.** Actual Explorer → app and app → Explorer, text/image and rejection, dpi and file lifetime, cleanup.
- **Shared components** [CLIP](#kod-clip), [INPUT](#kod-input), [WIN](#kod-win). [Clipboard.cs](../../../ModernFormsNext/Clipboard.cs) · [SkiaControlSurface.cs](../../../ModernFormsNext/SkiaControlSurface.cs) · [Application.cs](../../../ModernFormsNext/Application.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Own scope after meeting hard conditions. [S04 path](MASTER-PLAN.md#s04)

#### Issue 378

**[[Overlay] Investigate shared overlay and popup placement manager](https://github.com/ProGraMajster/ModernFormsNext/issues/378)**

- **S04 / S04-h · P1 · L** · partial · prototype or decision before API stabilization · milestone.
- **Code status.** PopupWindow, ToolTip, modal forms and menu have lifecycles, while ManagedPopupPositioner and IPopupPositioner already resolve geometry. No common policy for owner, stacking, dismiss and restore.
- **Remaining scope.** ADR, then a small shared helper in the existing hierarchy. Select owner, focus restoration, light dismiss, collision/anchor per monitor and NativeViewHost airspace.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#181](ISSUES-AUDIT.md#issue-181), [#59](ISSUES-AUDIT.md#issue-59) · **Hard / soft dependents** [#116](ISSUES-AUDIT.md#issue-116), [#257](ISSUES-AUDIT.md#issue-257), [#277](ISSUES-AUDIT.md#issue-277), [#279](ISSUES-AUDIT.md#issue-279) / [#16](ISSUES-AUDIT.md#issue-16), [#21](ISSUES-AUDIT.md#issue-21), [#209](ISSUES-AUDIT.md#issue-209), [#221](ISSUES-AUDIT.md#issue-221), [#251](ISSUES-AUDIT.md#issue-251), [#283](ISSUES-AUDIT.md#issue-283), [#354](ISSUES-AUDIT.md#issue-354).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** Native popup/modal DPI, RTL, keyboard Escape, owner disposal, Android Back and overlay over native view.
- **Shared components** [POP](#kod-pop), [ACC](#kod-acc), [WIN](#kod-win). [PopupWindow.cs](../../../ModernFormsNext/PopupWindow.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs) · [Application.cs](../../../ModernFormsNext/Application.cs)
- **Scope binding** [#116](ISSUES-AUDIT.md#issue-116), [#277](ISSUES-AUDIT.md#issue-277), [#279](ISSUES-AUDIT.md#issue-279), [#494](https://github.com/ProGraMajster/ModernFormsNext/issues/494), [#360](https://github.com/ProGraMajster/ModernFormsNext/issues/360). Popover, modal, and messages may compete for focus and maintain their own stacking. One positioning policy and ownership over the popup/modal host.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [S04 path](MASTER-PLAN.md#s04)

#### Issue 354

**[[Input] Add reusable autocomplete/suggestion provider infrastructure](https://github.com/ProGraMajster/ModernFormsNext/issues/354)**

- **S04 / S04-h · P2 · M** · partial · implement incrementally · milestone.
- **Code status.** SearchBar already emits SuggestionRequest and uses a virtualized popup. ComboBox is a single selection. No common provider and stale protection.
- **Remaining scope.** Typed provider separated from UI and reuse lifecycle of the popup, cancellation and cache. Do not depend on full #249 nor put networking into the framework.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#341](ISSUES-AUDIT.md#issue-341), [#179](ISSUES-AUDIT.md#issue-179), [#378](ISSUES-AUDIT.md#issue-378) · **Hard / soft dependents** — / [#251](ISSUES-AUDIT.md#issue-251), [#279](ISSUES-AUDIT.md#issue-279).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Input/IME, fast reverse results, stop after dispose, keyboard and positioning, large list.
- **Shared components** [SUGGEST](#kod-suggest), [BIND](#kod-bind), [POP](#kod-pop), [IME](#kod-ime). [SearchBar.Suggestions.cs](../../../ModernFormsNext/SearchBar.Suggestions.cs) · [Binding.cs](../../../ModernFormsNext/DataBinding/Binding.cs) · [PopupWindow.cs](../../../ModernFormsNext/PopupWindow.cs) · [WindowBase.TextInput.cs](../../../ModernFormsNext/WindowBase.TextInput.cs)
- **History.** [PR #301](https://github.com/ProGraMajster/ModernFormsNext/pull/301)
- **Scope binding** [#175](ISSUES-AUDIT.md#issue-175), [#176](ISSUES-AUDIT.md#issue-176), [#335](ISSUES-AUDIT.md#issue-335), [#341](ISSUES-AUDIT.md#issue-341), [#511](https://github.com/ProGraMajster/ModernFormsNext/issues/511). Duplicated bindings, stale async source, and debouncing in multiple controls. One BindingContext mechanic and generation/cancellation convention.
- **Scope binding** [#279](ISSUES-AUDIT.md#issue-279), [#249](https://github.com/ProGraMajster/ModernFormsNext/issues/249), [#265](https://github.com/ProGraMajster/ModernFormsNext/issues/265). Suggestion controls may swap single/multi/model tokens. Common provider and popup. Each retains its own selection model.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [S04 path](MASTER-PLAN.md#s04)

#### Issue 250

**[[DataGridView] Add frozen columns with independent horizontal scrolling](https://github.com/ProGraMajster/ModernFormsNext/issues/250)**

- **S04 / S04-i · P1 · XL** · foundation · split into subsequent narrow PRs · milestone.
- **Code status.** Grid has logical columns, cell/editor geometry, scroll levels, and existing AccessibleGridMetadata. No separation of frozen/scrollable on the same table.
- **Remaining scope.** Single view coordinates mapping and hit-tests with two clip zones. Use it for header, editor, and UIA without recalculating width. Visible/hidden/reordered column policies.
- **Hard dependencies** — · **Gates** `grid-view-contract` · **Soft dependencies** [#453](ISSUES-AUDIT.md#issue-453), [#438](ISSUES-AUDIT.md#issue-438) · **Hard / soft dependents** [#351](ISSUES-AUDIT.md#issue-351) / [#251](ISSUES-AUDIT.md#issue-251).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** Frozen during scroll/resize/edit, RTL and hi-DPI, child clipping, UIA bounds, large table performance.
- **Shared components** [GRID](#kod-grid), [SCROLL](#kod-scroll), [ACC](#kod-acc). [DataGridView.cs](../../../ModernFormsNext/DataGridView.cs) · [ScrollableControl.cs](../../../ModernFormsNext/ScrollableControl.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs)
- **Scope binding** [#251](ISSUES-AUDIT.md#issue-251), [#351](ISSUES-AUDIT.md#issue-351), [#350](https://github.com/ProGraMajster/ModernFormsNext/issues/350), [#502](https://github.com/ProGraMajster/ModernFormsNext/issues/502), [#503](https://github.com/ProGraMajster/ModernFormsNext/issues/503), [#516](https://github.com/ProGraMajster/ModernFormsNext/issues/516). Different mapping of rows, dimensions, and editor in filter, freeze, persistence, and virtual source. Grid-view-contract. Complex sorting and true virtual grid maintain separate scopes.
- **Parallel work.** Own scope after meeting hard conditions. [S04 path](MASTER-PLAN.md#s04)

#### Issue 251

**[[DataGridView] Add optional column header filtering and composable filter model](https://github.com/ProGraMajster/ModernFormsNext/issues/251)**

- **S04 / S04-i · P1 · L** · foundation · split into subsequent narrow PRs · milestone.
- **Code status.** DataGridView sorts and consumes lists, separates selection/editing. No platform-neutral filter in header or descriptors.
- **Remaining scope.** First row view and opt-in composable descriptors, then popup. Use stable row identity, external IBindingList/provider delegates, and typed values. #350/#503 share view/source map.
- **Hard dependencies** — · **Gates** `grid-view-contract` · **Soft dependencies** [#250](ISSUES-AUDIT.md#issue-250), [#354](ISSUES-AUDIT.md#issue-354), [#378](ISSUES-AUDIT.md#issue-378) · **Hard / soft dependents** — / [#351](ISSUES-AUDIT.md#issue-351).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** Sort/filter order, duplicate, edit commit, source outside, keyboard/popup, without eager materialization of the entire source.
- **Shared components** [GRID](#kod-grid), [BIND](#kod-bind), [POP](#kod-pop). [DataGridView.cs](../../../ModernFormsNext/DataGridView.cs) · [Binding.cs](../../../ModernFormsNext/DataBinding/Binding.cs) · [PopupWindow.cs](../../../ModernFormsNext/PopupWindow.cs)
- **History.** [PR #298](https://github.com/ProGraMajster/ModernFormsNext/pull/298)
- **Scope binding** [#250](ISSUES-AUDIT.md#issue-250), [#351](ISSUES-AUDIT.md#issue-351), [#350](https://github.com/ProGraMajster/ModernFormsNext/issues/350), [#502](https://github.com/ProGraMajster/ModernFormsNext/issues/502), [#503](https://github.com/ProGraMajster/ModernFormsNext/issues/503), [#516](https://github.com/ProGraMajster/ModernFormsNext/issues/516). Different mapping of rows, dimensions, and editor in filter, freeze, persistence, and virtual source. Grid-view-contract. Complex sorting and true virtual grid maintain separate scopes.
- **Parallel work.** Own scope after meeting hard conditions. [S04 path](MASTER-PLAN.md#s04)

#### Issue 351

**[[DataGridView] Add column chooser and persisted column layouts](https://github.com/ProGraMajster/ModernFormsNext/issues/351)**

- **S04 / S04-i · P2 · M** · foundation · implement incrementally · milestone.
- **Code status.** Columns have width, Visible and collection, but no contract for versioned layout presets. No unified frozen index for writing.
- **Remaining scope.** Stable user IDs and clean layout snapshot. Check restoration against schema evolution without losing selection and filtering settings. Separate UI chooser.
- **Hard dependencies** [#250](ISSUES-AUDIT.md#issue-250) · **Gates** `grid-view-contract` · **Soft dependencies** [#251](ISSUES-AUDIT.md#issue-251) · **Hard / soft dependents** — / —.
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental, tooling/CI/.NET.
- **Testing.** Roundtrip/rejection of bad JSON, missing/duplicate ID, frozen and RTL, keyboard, Designer preserve.
- **Shared components** [GRID](#kod-grid), [DES](#kod-des), [ACC](#kod-acc). [DataGridView.cs](../../../ModernFormsNext/DataGridView.cs) · [DesignDocumentSerializer.cs](../../../ModernFormsNext.Designing/Serialization/DesignDocumentSerializer.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs)
- **Scope binding** [#250](ISSUES-AUDIT.md#issue-250), [#251](ISSUES-AUDIT.md#issue-251), [#350](https://github.com/ProGraMajster/ModernFormsNext/issues/350), [#502](https://github.com/ProGraMajster/ModernFormsNext/issues/502), [#503](https://github.com/ProGraMajster/ModernFormsNext/issues/503), [#516](https://github.com/ProGraMajster/ModernFormsNext/issues/516). Different mapping of rows, dimensions, and editor in filter, freeze, persistence, and virtual source. Grid-view-contract. Complex sorting and true virtual grid maintain separate scopes.
- **Parallel work.** Own scope after meeting hard conditions. [S04 path](MASTER-PLAN.md#s04)

#### Issue 353

**[[TreeView] Add viewport virtualization and recycling for large hierarchies](https://github.com/ProGraMajster/ModernFormsNext/issues/353)**

- **S04 / S04-j · P1 · XL** · partial · split into subsequent narrow PRs · milestone.
- **Code status.** TreeView has the previous VirtualMode, while ItemsControl has actual bounded realization/recycling, stable identities and metrics. These are different paths.
- **Remaining scope.** Projection of expanded nodes onto a common generator without replacing the old API. Separate hierarchy, realization, logical peer and potential state check for #258.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#179](ISSUES-AUDIT.md#issue-179), [#453](ISSUES-AUDIT.md#issue-453) · **Hard / soft dependents** — / [#87](ISSUES-AUDIT.md#issue-87).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** 100k nodes, deep branch/collapse, stable identity, focus/recycle, anchor/DPI and logical UIA/TalkBack.
- **Shared components** [TREE](#kod-tree), [ITEM](#kod-item), [ACC](#kod-acc), [SCROLL](#kod-scroll). [TreeView.cs](../../../ModernFormsNext/TreeView.cs) · [ItemsControl.Layout.cs](../../../ModernFormsNext/ItemsControl.Layout.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs) · [ScrollableControl.cs](../../../ModernFormsNext/ScrollableControl.cs)
- **History.** [PR #201](https://github.com/ProGraMajster/ModernFormsNext/pull/201) · [PR #268](https://github.com/ProGraMajster/ModernFormsNext/pull/268) · [PR #273](https://github.com/ProGraMajster/ModernFormsNext/pull/273)
- **Scope binding** [#258](https://github.com/ProGraMajster/ModernFormsNext/issues/258), [#55](https://github.com/ProGraMajster/ModernFormsNext/issues/55). Flattening the tree and node states may mix the logical model and realized row. One hierarchy and AccessibleObject, metrics/recycling from #55.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [S04 path](MASTER-PLAN.md#s04)

### S05 · Progress model and progress controls

#### Issue 212

**[[Progress] Design shared task progress model and reporting contracts](https://github.com/ProGraMajster/ModernFormsNext/issues/212)**

- **S05 / S05-a · P0 · M** · foundation · split into subsequent narrow PRs · milestone.
- **Code status.** ProgressBar has a single int range. Common dispatcher and cancellation mechanisms exist, but there is no view-independent work model.
- **Remaining scope.** First define identity, processed vs outcome, unknown total, hierarchy, retry, lifetime, monotonic timestamps, and immutable snapshot. #206 uses established semantics, without task execution.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#194](ISSUES-AUDIT.md#issue-194) · **Hard / soft dependents** [#206](ISSUES-AUDIT.md#issue-206), [#213](ISSUES-AUDIT.md#issue-213), [#220](ISSUES-AUDIT.md#issue-220), [#230](ISSUES-AUDIT.md#issue-230) / —.
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Deterministic aggregation of weights and sizes, concurrency, zero/unknown, reset/retry.
- **Shared components** [PROG](#kod-prog), [BIND](#kod-bind), [ANIM](#kod-anim). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [Binding.cs](../../../ModernFormsNext/DataBinding/Binding.cs) · [AnimationScheduler.cs](../../../ModernFormsNext/Animations/AnimationScheduler.cs)
- **Scope binding** [#206](ISSUES-AUDIT.md#issue-206), [#213](ISSUES-AUDIT.md#issue-213), [#208](ISSUES-AUDIT.md#issue-208), [#233](ISSUES-AUDIT.md#issue-233). Risk of three aggregation models and confusing result with work quantity. Common meanings and identification, control adapter, and one nonvisual aggregation.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [S05 path](MASTER-PLAN.md#s05)

#### Issue 213

**[[Progress] Implement optional ProgressTracker with weighted hierarchy and parallel aggregation](https://github.com/ProGraMajster/ModernFormsNext/issues/213)**

- **S05 / S05-a · P1 · L** · foundation · implement incrementally · milestone.
- **Code status.** No standalone tracker in the framework. Application IProgress<T> and Value method do not resolve hierarchy.
- **Remaining scope.** Optional portable aggregation and snapshots. No source properties or task execution, UI bridge is explicit. Bounded notifications by default.
- **Hard dependencies** [#212](ISSUES-AUDIT.md#issue-212) · **Gates** — · **Soft dependencies** [#341](ISSUES-AUDIT.md#issue-341) · **Hard / soft dependents** [#218](ISSUES-AUDIT.md#issue-218), [#219](ISSUES-AUDIT.md#issue-219), [#228](ISSUES-AUDIT.md#issue-228), [#233](ISSUES-AUDIT.md#issue-233) / [#208](ISSUES-AUDIT.md#issue-208).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** Weights/bytes, parallel children, unknown total, retry/reparent/dispose, race cancellation.
- **Shared components** [PROG](#kod-prog), [BIND](#kod-bind), [ANIM](#kod-anim). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [Binding.cs](../../../ModernFormsNext/DataBinding/Binding.cs) · [AnimationScheduler.cs](../../../ModernFormsNext/Animations/AnimationScheduler.cs)
- **Scope binding** [#206](ISSUES-AUDIT.md#issue-206), [#212](ISSUES-AUDIT.md#issue-212), [#208](ISSUES-AUDIT.md#issue-208), [#233](ISSUES-AUDIT.md#issue-233). Risk of three aggregation models and confusing result with work quantity. Common meanings and identification, control adapter, and one nonvisual aggregation.
- **Parallel work.** Own scope after meeting hard conditions. [S05 path](MASTER-PLAN.md#s05)

#### Issue 206

**[[ProgressBar] Add segmented progress model and backward-compatible API](https://github.com/ProGraMajster/ModernFormsNext/issues/206)**

- **S05 / S05-b · P0 · L** · foundation · split into subsequent narrow PRs · milestone.
- **Code status.** ProgressBar preserves Minimum/Maximum/Value/Step and one RangeValue peer. No segment collections.
- **Remaining scope.** Add opt-in segment identity and compatible aggregate policy. Establish value source and validation without control dependency on ProgressTracker.
- **Hard dependencies** [#212](ISSUES-AUDIT.md#issue-212) · **Gates** — · **Soft dependencies** [#194](ISSUES-AUDIT.md#issue-194) · **Hard / soft dependents** [#207](ISSUES-AUDIT.md#issue-207), [#210](ISSUES-AUDIT.md#issue-210), [#223](ISSUES-AUDIT.md#issue-223) / [#216](ISSUES-AUDIT.md#issue-216), [#267](ISSUES-AUDIT.md#issue-267).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental, tooling/CI/.NET.
- **Testing.** ApiCompat, default appearance, mutable collection lifecycle, incorrect scope, and mode transitions.
- **Shared components** [PROG](#kod-prog), [ACC](#kod-acc), [DES](#kod-des). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs) · [DesignDocumentSerializer.cs](../../../ModernFormsNext.Designing/Serialization/DesignDocumentSerializer.cs)
- **Scope binding** [#212](ISSUES-AUDIT.md#issue-212), [#213](ISSUES-AUDIT.md#issue-213), [#208](ISSUES-AUDIT.md#issue-208), [#233](ISSUES-AUDIT.md#issue-233). Risk of three aggregation models and confusing result with work quantity. Common meanings and identification, control adapter, and one nonvisual aggregation.
- **Parallel work.** Own scope after meeting hard conditions. [S05 path](MASTER-PLAN.md#s05)

#### Issue 207

**[[ProgressBar] Render weighted multicolor segments and partial stage progress](https://github.com/ProGraMajster/ModernFormsNext/issues/207)**

- **S05 / S05-b · P1 · L** · foundation · implement incrementally · milestone.
- **Code status.** ProgressBarRenderer divides the length of a single horizontal path based on Value, with color from Theme and no segments.
- **Remaining scope.** One multicolor render in the existing renderer, disjoint rects, deterministic rounding, padding/radius/gap, and clip without separate Control per segment.
- **Hard dependencies** [#206](ISSUES-AUDIT.md#issue-206) · **Gates** — · **Soft dependencies** [#337](ISSUES-AUDIT.md#issue-337) · **Hard / soft dependents** [#208](ISSUES-AUDIT.md#issue-208), [#209](ISSUES-AUDIT.md#issue-209), [#214](ISSUES-AUDIT.md#issue-214), [#215](ISSUES-AUDIT.md#issue-215), [#217](ISSUES-AUDIT.md#issue-217), [#225](ISSUES-AUDIT.md#issue-225) / [#216](ISSUES-AUDIT.md#issue-216).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** Pixel sets at 100/125/225%, RTL, and very small width, verified partial fill, multiple segments.
- **Shared components** [PROG](#kod-prog), [RENDER](#kod-render), [THEME](#kod-theme). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [RenderManager.cs](../../../ModernFormsNext/Renderers/RenderManager.cs) · [ControlStyle.cs](../../../ModernFormsNext/ControlStyle.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Own scope after meeting hard conditions. [S05 path](MASTER-PLAN.md#s05)

#### Issue 208

**[[ProgressBar] Visualize per-segment outcome statuses and dynamic tasks](https://github.com/ProGraMajster/ModernFormsNext/issues/208)**

- **S05 / S05-b · P1 · M** · foundation · implement incrementally · milestone.
- **Code status.** Theme provides colors, existing Value indicates completion ratio without per-task results.
- **Remaining scope.** Separate work progress from result, semantic color roles, errors count as processed. Map updates/failures and retries without recreating all elements.
- **Hard dependencies** [#207](ISSUES-AUDIT.md#issue-207) · **Gates** — · **Soft dependencies** [#213](ISSUES-AUDIT.md#issue-213) · **Hard / soft dependents** [#211](ISSUES-AUDIT.md#issue-211), [#218](ISSUES-AUDIT.md#issue-218), [#233](ISSUES-AUDIT.md#issue-233) / [#209](ISSUES-AUDIT.md#issue-209), [#214](ISSUES-AUDIT.md#issue-214).
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** 8 successes/2 errors, adding and resetting, high contrast, no indicator relying solely on color.
- **Shared components** [PROG](#kod-prog), [THEME](#kod-theme), [ACC](#kod-acc). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [ControlStyle.cs](../../../ModernFormsNext/ControlStyle.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs)
- **Scope binding** [#206](ISSUES-AUDIT.md#issue-206), [#212](ISSUES-AUDIT.md#issue-212), [#213](ISSUES-AUDIT.md#issue-213), [#233](ISSUES-AUDIT.md#issue-233). Risk of three aggregation models and confusing result with work quantity. Common meanings and identification, control adapter, and one nonvisual aggregation.
- **Parallel work.** Own scope after meeting hard conditions. [S05 path](MASTER-PLAN.md#s05)

#### Issue 209

**[[ProgressBar] Optional segment labels, status icons and accessible tooltips](https://github.com/ProGraMajster/ModernFormsNext/issues/209)**

- **S05 / S05-c · P1 · M** · foundation · implement incrementally · milestone.
- **Code status.** ToolTip, glyph renderer, and existing progress range peer. Segment has no logical link to description or hit-test.
- **Remaining scope.** Use #207 geometry for label/icon/tooltip and accessibility data. For too small rects, fall back to descriptive alternative.
- **Hard dependencies** [#207](ISSUES-AUDIT.md#issue-207) · **Gates** — · **Soft dependencies** [#208](ISSUES-AUDIT.md#issue-208), [#378](ISSUES-AUDIT.md#issue-378) · **Hard / soft dependents** [#210](ISSUES-AUDIT.md#issue-210), [#221](ISSUES-AUDIT.md#issue-221), [#232](ISSUES-AUDIT.md#issue-232) / [#215](ISSUES-AUDIT.md#issue-215), [#230](ISSUES-AUDIT.md#issue-230).
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Narrow segment, keyboard, DPI/high contrast, UIA/TalkBack description, hit-test in both directions.
- **Shared components** [PROG](#kod-prog), [ACC](#kod-acc), [POP](#kod-pop), [TEXT](#kod-text). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs) · [PopupWindow.cs](../../../ModernFormsNext/PopupWindow.cs) · [FontResolutionDiagnostics.cs](../../../ModernFormsNext/FontResolutionDiagnostics.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Own scope after meeting hard conditions. [S05 path](MASTER-PLAN.md#s05)

#### Issue 210

**[[Designer] Support segmented ProgressBar editing and serialization](https://github.com/ProGraMajster/ModernFormsNext/issues/210)**

- **S05 / S05-c · P1 · L** · foundation · implement incrementally · milestone.
- **Code status.** DesignDocumentSerializer and transactions handle setting collections. ProgressBar has existing scalar properties.
- **Remaining scope.** Controlled collection editor and whitelisted values. Roundtrip independent of runtime tasks and delegates. Preserve defaults and anchoring of existing Designer.cs.
- **Hard dependencies** [#206](ISSUES-AUDIT.md#issue-206), [#209](ISSUES-AUDIT.md#issue-209) · **Gates** — · **Soft dependencies** [#194](ISSUES-AUDIT.md#issue-194) · **Hard / soft dependents** [#211](ISSUES-AUDIT.md#issue-211), [#222](ISSUES-AUDIT.md#issue-222), [#227](ISSUES-AUDIT.md#issue-227) / —.
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, tooling/CI/.NET.
- **Testing.** → C# → model, collection, and undo/redo, update/dirty, open and run the generated project.
- **Shared components** [PROG](#kod-prog), [DES](#kod-des). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [DesignDocumentSerializer.cs](../../../ModernFormsNext.Designing/Serialization/DesignDocumentSerializer.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Own scope after meeting hard conditions. [S05 path](MASTER-PLAN.md#s05)

#### Issue 211

**[[Demo/Docs] Segmented ProgressBar examples, tests and usage guidance](https://github.com/ProGraMajster/ModernFormsNext/issues/211)**

- **S05 / S05-c · P4 · S** · foundation · qualification · milestone.
- **Code status.** ControlGallery and docs support current ProgressBar, but lack demonstration of segmented scenarios.
- **Remaining scope.** Consistent examples of stages, partial and failed/retry, threading, and compatibility. Assign results of previous PRs without duplicating all scenarios.
- **Hard dependencies** [#208](ISSUES-AUDIT.md#issue-208), [#210](ISSUES-AUDIT.md#issue-210) · **Gates** — · **Soft dependencies** — · **Hard / soft dependents** [#222](ISSUES-AUDIT.md#issue-222) / —.
- **Regression risk** niski · **API impact** internal or qualification · **Performance impact** niski · **Platforms** Windows, Android Experimental, tooling/CI/.NET.
- **Testing.** Gallery, DPI/reduce motion checklist, proper test commit, and documented contract.
- **Shared components** [PROG](#kod-prog), [DES](#kod-des), [TEST](#kod-test). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [DesignDocumentSerializer.cs](../../../ModernFormsNext.Designing/Serialization/DesignDocumentSerializer.cs) · [Invoke-SelectiveTests.ps1](../../../scripts/Invoke-SelectiveTests.ps1)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Own scope after meeting hard conditions. [S05 path](MASTER-PLAN.md#s05)

#### Issue 223

**[[ProgressBar] Define animation architecture, preset taxonomy and extensibility](https://github.com/ProGraMajster/ModernFormsNext/issues/223)**

- **S05 / S05-d · P0 · M** · foundation · prototype or decision before API stabilization · milestone.
- **Code status.** Common AnimationScheduler has keys, easing, cancellation, visual state and composable recipes.
- **Remaining scope.** Align two independent transition/fill layers, ownership, pause/range change and opt-in result. No backward reference to full #215 as a condition of this project.
- **Hard dependencies** [#206](ISSUES-AUDIT.md#issue-206) · **Gates** — · **Soft dependencies** [#194](ISSUES-AUDIT.md#issue-194) · **Hard / soft dependents** [#214](ISSUES-AUDIT.md#issue-214), [#215](ISSUES-AUDIT.md#issue-215), [#224](ISSUES-AUDIT.md#issue-224), [#225](ISSUES-AUDIT.md#issue-225), [#226](ISSUES-AUDIT.md#issue-226) / [#116](ISSUES-AUDIT.md#issue-116), [#220](ISSUES-AUDIT.md#issue-220).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** Small deterministic sample, change ownership after reuse, comparison of human and bounded animation.
- **Shared components** [PROG](#kod-prog), [ANIM](#kod-anim), [STATE](#kod-state). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [AnimationScheduler.cs](../../../ModernFormsNext/Animations/AnimationScheduler.cs) · [PropertyStore.cs](../../../ModernFormsNext/Layout/PropertyStore.cs)
- **Scope binding** [#215](ISSUES-AUDIT.md#issue-215), [#224](ISSUES-AUDIT.md#issue-224), [#225](ISSUES-AUDIT.md#issue-225), [#226](ISSUES-AUDIT.md#issue-226), [#227](ISSUES-AUDIT.md#issue-227), [#234](ISSUES-AUDIT.md#issue-234), [#292](ISSUES-AUDIT.md#issue-292), [#220](ISSUES-AUDIT.md#issue-220)Multiple schedulers and duplicated presets/shimmer/arc. One scheduler, separate values and effects, same geometry primitives.
- **Parallel work.** Own scope after meeting hard conditions. [S05 path](MASTER-PLAN.md#s05)

#### Issue 215

**[[ProgressBar] Add smooth value transitions and customizable progress text](https://github.com/ProGraMajster/ModernFormsNext/issues/215)**

- **S05 / S05-d · P2 · M** · foundation · implement incrementally · milestone.
- **Code status.** Default Value is immediate, and text formatting/animation syntax have separate framework paths.
- **Remaining scope.** Isolate displayed value from actual Value. Establish formatting hook over snapshot and accessibility semantics. #224 extends presets without repeating smooth.
- **Hard dependencies** [#207](ISSUES-AUDIT.md#issue-207), [#223](ISSUES-AUDIT.md#issue-223) · **Gates** — · **Soft dependencies** [#209](ISSUES-AUDIT.md#issue-209), [#14](ISSUES-AUDIT.md#issue-14) · **Hard / soft dependents** [#224](ISSUES-AUDIT.md#issue-224), [#232](ISSUES-AUDIT.md#issue-232) / —.
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Interruptions, backwards, culture, overflow and reduce motion, distinction between logical/displayed value.
- **Shared components** [PROG](#kod-prog), [ANIM](#kod-anim), [TEXT](#kod-text). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [AnimationScheduler.cs](../../../ModernFormsNext/Animations/AnimationScheduler.cs) · [FontResolutionDiagnostics.cs](../../../ModernFormsNext/FontResolutionDiagnostics.cs)
- **Scope binding** [#223](ISSUES-AUDIT.md#issue-223), [#224](ISSUES-AUDIT.md#issue-224), [#225](ISSUES-AUDIT.md#issue-225), [#226](ISSUES-AUDIT.md#issue-226), [#227](ISSUES-AUDIT.md#issue-227), [#234](ISSUES-AUDIT.md#issue-234), [#292](ISSUES-AUDIT.md#issue-292), [#220](ISSUES-AUDIT.md#issue-220)Multiple schedulers and duplicated presets/shimmer/arc. One scheduler, separate values and effects, same geometry primitives.
- **Parallel work.** Own scope after meeting hard conditions. [S05 path](MASTER-PLAN.md#s05)

#### Issue 224

**[[ProgressBar] Implement built-in value-transition animations](https://github.com/ProGraMajster/ModernFormsNext/issues/224)**

- **S05 / S05-d · P2 · M** · foundation · implement incrementally · milestone.
- **Code status.** Easing and visual-state timeline exist, but no presets for ProgressBar.
- **Remaining scope.** Smooth as existing #215 path, Spring/Steps/Blocks described as value profiles and interruptions. Check if the bounded set is sufficient.
- **Hard dependencies** [#215](ISSUES-AUDIT.md#issue-215), [#223](ISSUES-AUDIT.md#issue-223) · **Gates** — · **Soft dependencies** — · **Hard / soft dependents** [#227](ISSUES-AUDIT.md#issue-227) / [#226](ISSUES-AUDIT.md#issue-226).
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Backward/retarget, monotonicity for selected profiles, high frequency value updates.
- **Shared components** [PROG](#kod-prog), [ANIM](#kod-anim), [RENDER](#kod-render). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [AnimationScheduler.cs](../../../ModernFormsNext/Animations/AnimationScheduler.cs) · [RenderManager.cs](../../../ModernFormsNext/Renderers/RenderManager.cs)
- **Scope binding** [#215](ISSUES-AUDIT.md#issue-215), [#223](ISSUES-AUDIT.md#issue-223), [#225](ISSUES-AUDIT.md#issue-225), [#226](ISSUES-AUDIT.md#issue-226), [#227](ISSUES-AUDIT.md#issue-227), [#234](ISSUES-AUDIT.md#issue-234), [#292](ISSUES-AUDIT.md#issue-292), [#220](ISSUES-AUDIT.md#issue-220)Multiple schedulers and duplicated presets/shimmer/arc. One scheduler, separate values and effects, same geometry primitives.
- **Parallel work.** Own scope after meeting hard conditions. [S05 path](MASTER-PLAN.md#s05)

#### Issue 225

**[[ProgressBar] Implement built-in animated fill effects](https://github.com/ProGraMajster/ModernFormsNext/issues/225)**

- **S05 / S05-d · P2 · L** · foundation · split into subsequent narrow PRs · milestone.
- **Code status.** Skia clip and shared effects can be used. The current renderer lacks a fill timeline.
- **Remaining scope.** Start with one effect with measurement and divide geometry/sampling primitives, then preset packs. Shared primitives for Skeleton without dependency on ProgressBar.
- **Hard dependencies** [#207](ISSUES-AUDIT.md#issue-207), [#223](ISSUES-AUDIT.md#issue-223) · **Gates** — · **Soft dependencies** — · **Hard / soft dependents** [#227](ISSUES-AUDIT.md#issue-227) / [#220](ISSUES-AUDIT.md#issue-220), [#226](ISSUES-AUDIT.md#issue-226), [#234](ISSUES-AUDIT.md#issue-234), [#292](ISSUES-AUDIT.md#issue-292).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** Shimmer/pulse itd. oddzielnie, round clip, idle/offscreen, high contrast, retarget i koszt CPU.
- **Shared components** [PROG](#kod-prog), [ANIM](#kod-anim), [RENDER](#kod-render). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [AnimationScheduler.cs](../../../ModernFormsNext/Animations/AnimationScheduler.cs) · [RenderManager.cs](../../../ModernFormsNext/Renderers/RenderManager.cs)
- **Scope binding** [#215](ISSUES-AUDIT.md#issue-215), [#223](ISSUES-AUDIT.md#issue-223), [#224](ISSUES-AUDIT.md#issue-224), [#226](ISSUES-AUDIT.md#issue-226), [#227](ISSUES-AUDIT.md#issue-227), [#234](ISSUES-AUDIT.md#issue-234), [#292](ISSUES-AUDIT.md#issue-292), [#220](ISSUES-AUDIT.md#issue-220)Multiple schedulers and duplicated presets/shimmer/arc. One scheduler, separate values and effects, same geometry primitives.
- **Parallel work.** Own scope after meeting hard conditions. [S05 path](MASTER-PLAN.md#s05)

#### Issue 226

**[[ProgressBar] Support developer-defined transition animations and fill effects](https://github.com/ProGraMajster/ModernFormsNext/issues/226)**

- **S05 / S05-d · P2 · L** · foundation · prototype or decision before API stabilization · milestone.
- **Code status.** Custom animation/easing exists in the general scheduler, lacking stable progress fill/value context.
- **Remaining scope.** Approve the seam before stabilizing public presets, after two confirmed implementations. Detach delegates from Designer and prevent leakage beyond the frame.
- **Hard dependencies** [#223](ISSUES-AUDIT.md#issue-223) · **Gates** — · **Soft dependencies** [#224](ISSUES-AUDIT.md#issue-224), [#225](ISSUES-AUDIT.md#issue-225) · **Hard / soft dependents** [#227](ISSUES-AUDIT.md#issue-227) / —.
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** Dwa custom samples, exceptions, resource lifetime, invalid configuration i retargeting.
- **Shared components** [PROG](#kod-prog), [ANIM](#kod-anim), [RENDER](#kod-render). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [AnimationScheduler.cs](../../../ModernFormsNext/Animations/AnimationScheduler.cs) · [RenderManager.cs](../../../ModernFormsNext/Renderers/RenderManager.cs)
- **Scope binding** [#215](ISSUES-AUDIT.md#issue-215), [#223](ISSUES-AUDIT.md#issue-223), [#224](ISSUES-AUDIT.md#issue-224), [#225](ISSUES-AUDIT.md#issue-225), [#227](ISSUES-AUDIT.md#issue-227), [#234](ISSUES-AUDIT.md#issue-234), [#292](ISSUES-AUDIT.md#issue-292), [#220](ISSUES-AUDIT.md#issue-220)Multiple schedulers and duplicated presets/shimmer/arc. One scheduler, separate values and effects, same geometry primitives.
- **Parallel work.** Own scope after meeting hard conditions. [S05 path](MASTER-PLAN.md#s05)

#### Issue 214

**[[ProgressBar] Add optional indeterminate per-segment rendering](https://github.com/ProGraMajster/ModernFormsNext/issues/214)**

- **S05 / S05-e · P2 · M** · foundation · implement incrementally · milestone.
- **Code status.** Current ProgressBar has no marquee segments. Use one existing schedule and clip geometry.
- **Remaining scope.** Indeterminate is a separate state from progress 0 and outcome. Opt-in static fallback, one active animation per owner and bounded work.
- **Hard dependencies** [#207](ISSUES-AUDIT.md#issue-207), [#223](ISSUES-AUDIT.md#issue-223) · **Gates** — · **Soft dependencies** [#208](ISSUES-AUDIT.md#issue-208) · **Hard / soft dependents** — / —.
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Multiple segments, offscreen, reduce motion, lifecycle on opt-out, zero narrow overflow.
- **Shared components** [PROG](#kod-prog), [ANIM](#kod-anim), [THEME](#kod-theme). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [AnimationScheduler.cs](../../../ModernFormsNext/Animations/AnimationScheduler.cs) · [ControlStyle.cs](../../../ModernFormsNext/ControlStyle.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Own scope after meeting hard conditions. [S05 path](MASTER-PLAN.md#s05)

#### Issue 216

**[[ProgressBar] Add buffered progress display](https://github.com/ProGraMajster/ModernFormsNext/issues/216)**

- **S05 / S05-e · P2 · M** · foundation · implement incrementally · milestone.
- **Code status.** One bar and range. No BufferValue nor prepared vs consumed layer.
- **Remaining scope.** Optional contrast layer with clearly defined range, clamp and coexistence with segments. Do not mix with #231 forecast.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#206](ISSUES-AUDIT.md#issue-206), [#207](ISSUES-AUDIT.md#issue-207) · **Hard / soft dependents** [#231](ISSUES-AUDIT.md#issue-231) / —.
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** When buffer < value, disabled, no data, high contrast and DPI in scalar and segment mode.
- **Shared components** [PROG](#kod-prog), [THEME](#kod-theme), [RENDER](#kod-render). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [ControlStyle.cs](../../../ModernFormsNext/ControlStyle.cs) · [RenderManager.cs](../../../ModernFormsNext/Renderers/RenderManager.cs)
- **Scope binding** [#219](ISSUES-AUDIT.md#issue-219), [#231](ISSUES-AUDIT.md#issue-231)The actual buffer and forecast may look identical. Separate actual/buffer/forecast and remove stale forecasts.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [S05 path](MASTER-PLAN.md#s05)

#### Issue 217

**[[ProgressBar] Support direction/orientation and threshold markers](https://github.com/ProGraMajster/ModernFormsNext/issues/217)**

- **S05 / S05-e · P2 · M** · foundation · implement incrementally · milestone.
- **Code status.** Renderer has physical X and width and one fill. No general axis/reverse and marker frame.
- **Remaining scope.** Establish mapping from logical axis and RTL. Common geometry for all markers for #230, no completely new threshold model.
- **Hard dependencies** [#207](ISSUES-AUDIT.md#issue-207) · **Gates** — · **Soft dependencies** — · **Hard / soft dependents** [#230](ISSUES-AUDIT.md#issue-230) / —.
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Orientations, units and automatic RTL, small width pixels, marker semantics and hit-box.
- **Shared components** [PROG](#kod-prog), [RENDER](#kod-render), [ACC](#kod-acc). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [RenderManager.cs](../../../ModernFormsNext/Renderers/RenderManager.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs)
- **Scope binding** [#230](ISSUES-AUDIT.md#issue-230)Two ways to represent thresholds and checkpoints. #217 geometry, #230 logical crossings and idempotency.
- **Parallel work.** Own scope after meeting hard conditions. [S05 path](MASTER-PLAN.md#s05)

#### Issue 219

**[[Progress] Add opt-in throughput and ETA estimator](https://github.com/ProGraMajster/ModernFormsNext/issues/219)**

- **S05 / S05-f · P2 · M** · foundation · implement incrementally · milestone.
- **Code status.** Stopwatch and TestClock exist. No domain estimator and speed assignment to work source.
- **Remaining scope.** Optionally sample monotonically, report no ETA on pause/stall/unknown, strict retry policy and timing. No renderer or system calls.
- **Hard dependencies** [#213](ISSUES-AUDIT.md#issue-213) · **Gates** — · **Soft dependencies** [#58](ISSUES-AUDIT.md#issue-58) · **Hard / soft dependents** [#228](ISSUES-AUDIT.md#issue-228), [#231](ISSUES-AUDIT.md#issue-231) / [#218](ISSUES-AUDIT.md#issue-218).
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Kontrolowany czas, pause/stall/unknown/retry, odrzucenie nieaktualnego estimatu.
- **Shared components** [PROG](#kod-prog), [ANIM](#kod-anim), [PERF](#kod-perf). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [AnimationScheduler.cs](../../../ModernFormsNext/Animations/AnimationScheduler.cs) · [PerformanceProfiler.cs](../../../ModernFormsNext/Diagnostics/PerformanceProfiler.cs)
- **Scope binding** [#216](ISSUES-AUDIT.md#issue-216), [#231](ISSUES-AUDIT.md#issue-231)The actual buffer and forecast may look identical. Separate actual/buffer/forecast and remove stale forecasts.
- **Parallel work.** Own scope after meeting hard conditions. [S05 path](MASTER-PLAN.md#s05)

#### Issue 228

**[[Progress] Add optional progress history and diagnostic sampling](https://github.com/ProGraMajster/ModernFormsNext/issues/228)**

- **S05 / S05-f · P3 · M** · foundation · implement incrementally · milestone.
- **Code status.** The framework has bounded profiler samples, lacking process semantics logging.
- **Remaining scope.** Opt-in bounded storage with privacy policy and minimal off work. Data serves as input for #229, with no UI dependencies.
- **Hard dependencies** [#213](ISSUES-AUDIT.md#issue-213), [#219](ISSUES-AUDIT.md#issue-219) · **Gates** — · **Soft dependencies** [#58](ISSUES-AUDIT.md#issue-58) · **Hard / soft dependents** [#229](ISSUES-AUDIT.md#issue-229) / —.
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Buffer saturation, zero work when off, monotonic stalls, reset/retry, and metadata revocation.
- **Shared components** [PROG](#kod-prog), [PERF](#kod-perf), [ANIM](#kod-anim). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [PerformanceProfiler.cs](../../../ModernFormsNext/Diagnostics/PerformanceProfiler.cs) · [AnimationScheduler.cs](../../../ModernFormsNext/Animations/AnimationScheduler.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Own scope after meeting hard conditions. [S05 path](MASTER-PLAN.md#s05)

#### Issue 229

**[[ProgressTimeline] Add optional progress history visualization control](https://github.com/ProGraMajster/ModernFormsNext/issues/229)**

- **S05 / S05-f · P3 · L** · foundation · implement incrementally · milestone.
- **Code status.** No progress axis. ToolTip exist, along with framework drawing and snapshots.
- **Remaining scope.** Separate time-ordered read-only view, decimation, and marker details. Share time-range conversion with #297 if applicable, maintaining a distinct input contract.
- **Hard dependencies** [#228](ISSUES-AUDIT.md#issue-228) · **Gates** — · **Soft dependencies** [#188](ISSUES-AUDIT.md#issue-188) · **Hard / soft dependents** — / [#222](ISSUES-AUDIT.md#issue-222), [#297](ISSUES-AUDIT.md#issue-297).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Stalls/retries, large history, zoom/marker keyboard, accessible time and bounds.
- **Shared components** [PROG](#kod-prog), [RENDER](#kod-render), [POP](#kod-pop), [ACC](#kod-acc). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [RenderManager.cs](../../../ModernFormsNext/Renderers/RenderManager.cs) · [PopupWindow.cs](../../../ModernFormsNext/PopupWindow.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs)
- **Scope binding** [#297](ISSUES-AUDIT.md#issue-297)Progress history and scrubber may duplicate the axis and markers. Common time conversion with different read and seek contracts.
- **Parallel work.** Own scope after meeting hard conditions. [S05 path](MASTER-PLAN.md#s05)

#### Issue 231

**[[Progress] Add opt-in forecast range visualization](https://github.com/ProGraMajster/ModernFormsNext/issues/231)**

- **S05 / S05-f · P3 · M** · foundation · implement incrementally · milestone.
- **Code status.** No prediction layer. Current range measures execution; forecast requires independent credibility from ETA.
- **Remaining scope.** Optional uncertainty layer with expiry. Explicit distinction of progress/buffer/forecast and hiding uncertain values.
- **Hard dependencies** [#216](ISSUES-AUDIT.md#issue-216), [#219](ISSUES-AUDIT.md#issue-219) · **Gates** — · **Soft dependencies** — · **Hard / soft dependents** [#222](ISSUES-AUDIT.md#issue-222) / —.
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Stale and stall/reset, predicted vs actual legend, contrast, memory when disabled.
- **Shared components** [PROG](#kod-prog), [THEME](#kod-theme), [ACC](#kod-acc). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [ControlStyle.cs](../../../ModernFormsNext/ControlStyle.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs)
- **Scope binding** [#216](ISSUES-AUDIT.md#issue-216), [#219](ISSUES-AUDIT.md#issue-219)The actual buffer and forecast may look identical. Separate actual/buffer/forecast and remove stale forecasts.
- **Parallel work.** Own scope after meeting hard conditions. [S05 path](MASTER-PLAN.md#s05)

#### Issue 233

**[[Progress] Bind multiple progress sources and semantic status colors](https://github.com/ProGraMajster/ModernFormsNext/issues/233)**

- **S05 / S05-g · P2 · L** · foundation · implement incrementally · milestone.
- **Code status.** ThemeManager and DataBinding exist, but lack a shared progress status mapping and source registry.
- **Remaining scope.** Reporting adapters for the same snapshot. Attach/detach and worker-to-UI coalescing. Semantic tokens with variant overrides and no per-view color table.
- **Hard dependencies** [#208](ISSUES-AUDIT.md#issue-208), [#213](ISSUES-AUDIT.md#issue-213) · **Gates** — · **Soft dependencies** [#14](ISSUES-AUDIT.md#issue-14), [#341](ISSUES-AUDIT.md#issue-341) · **Hard / soft dependents** [#222](ISSUES-AUDIT.md#issue-222) / [#218](ISSUES-AUDIT.md#issue-218), [#254](ISSUES-AUDIT.md#issue-254).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Three live sources, weighted errors, removal, stop, and cancellation, high contrast.
- **Shared components** [PROG](#kod-prog), [BIND](#kod-bind), [THEME](#kod-theme). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [Binding.cs](../../../ModernFormsNext/DataBinding/Binding.cs) · [ControlStyle.cs](../../../ModernFormsNext/ControlStyle.cs)
- **Scope binding** [#206](ISSUES-AUDIT.md#issue-206), [#212](ISSUES-AUDIT.md#issue-212), [#213](ISSUES-AUDIT.md#issue-213), [#208](ISSUES-AUDIT.md#issue-208). Risk of three aggregation models and confusing result with work quantity. Common meanings and identification, control adapter, and one nonvisual aggregation.
- **Parallel work.** Own scope after meeting hard conditions. [S05 path](MASTER-PLAN.md#s05)

#### Issue 218

**[[TaskProgressView] Introduce multi-task progress visualization](https://github.com/ProGraMajster/ModernFormsNext/issues/218)**

- **S05 / S05-g · P2 · L** · foundation · implement incrementally · milestone.
- **Code status.** CollectionView/ItemsControl supports logical selection and recycling, and ProgressBar renders a single value of the control model. No TaskProgressView.
- **Remaining scope.** Composition per-task row over the same model. Retry ownership via application command. No new list or new tracker.
- **Hard dependencies** [#213](ISSUES-AUDIT.md#issue-213), [#208](ISSUES-AUDIT.md#issue-208) · **Gates** — · **Soft dependencies** [#179](ISSUES-AUDIT.md#issue-179), [#219](ISSUES-AUDIT.md#issue-219), [#233](ISSUES-AUDIT.md#issue-233) · **Hard / soft dependents** [#222](ISSUES-AUDIT.md#issue-222) / —.
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** Parallel fetches, two errors, 10k historical items, focus/cancel and recycled binding.
- **Shared components** [PROG](#kod-prog), [ITEM](#kod-item), [ACC](#kod-acc). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [ItemsControl.Layout.cs](../../../ModernFormsNext/ItemsControl.Layout.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Own scope after meeting hard conditions. [S05 path](MASTER-PLAN.md#s05)

#### Issue 220

**[[ProgressRing] Evaluate and implement circular progress visualization](https://github.com/ProGraMajster/ModernFormsNext/issues/220)**

- **S05 / S05-g · P2 · M** · foundation · implement incrementally · milestone.
- **Code status.** Shape/Skia can do arcs, scheduler has animations. No dedicated ProgressRing.
- **Remaining scope.** Separate lightweight view, common statuses and lifecycle. Align geometry/indeterminate arc with #292. Do not inject another loop into the renderer.
- **Hard dependencies** [#212](ISSUES-AUDIT.md#issue-212) · **Gates** — · **Soft dependencies** [#223](ISSUES-AUDIT.md#issue-223), [#225](ISSUES-AUDIT.md#issue-225) · **Hard / soft dependents** [#222](ISSUES-AUDIT.md#issue-222) / [#292](ISSUES-AUDIT.md#issue-292).
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Determinate and indeterminate, extreme range, available value, contrast and pause hidden.
- **Shared components** [PROG](#kod-prog), [ANIM](#kod-anim), [RENDER](#kod-render), [ACC](#kod-acc). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [AnimationScheduler.cs](../../../ModernFormsNext/Animations/AnimationScheduler.cs) · [RenderManager.cs](../../../ModernFormsNext/Renderers/RenderManager.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs)
- **Scope binding** [#215](ISSUES-AUDIT.md#issue-215), [#223](ISSUES-AUDIT.md#issue-223), [#224](ISSUES-AUDIT.md#issue-224), [#225](ISSUES-AUDIT.md#issue-225), [#226](ISSUES-AUDIT.md#issue-226), [#227](ISSUES-AUDIT.md#issue-227), [#234](ISSUES-AUDIT.md#issue-234), [#292](ISSUES-AUDIT.md#issue-292)Multiple schedulers and duplicated presets/shimmer/arc. One scheduler, separate values and effects, same geometry primitives.
- **Parallel work.** Own scope after meeting hard conditions. [S05 path](MASTER-PLAN.md#s05)

#### Issue 221

**[[Progress] Optional segment interaction and details integration](https://github.com/ProGraMajster/ModernFormsNext/issues/221)**

- **S05 / S05-h · P3 · M** · foundation · implement incrementally · milestone.
- **Code status.** Framework has hit-test/capture and ContextMenu/Command, but no logical segment focus in ProgressBar.
- **Remaining scope.** Opt-in interaction on the same rects, correct logical peers and keyboard. No mutating domain process.
- **Hard dependencies** [#209](ISSUES-AUDIT.md#issue-209) · **Gates** — · **Soft dependencies** [#378](ISSUES-AUDIT.md#issue-378), [#181](ISSUES-AUDIT.md#issue-181) · **Hard / soft dependents** [#222](ISSUES-AUDIT.md#issue-222) / —.
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Narrow segments, navigation, Esc/cancel, contextual command, event order i screen reader.
- **Shared components** [PROG](#kod-prog), [INPUT](#kod-input), [CMD](#kod-cmd), [ACC](#kod-acc). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [SkiaControlSurface.cs](../../../ModernFormsNext/SkiaControlSurface.cs) · [CommandRouting.cs](../../../ModernFormsNext/DataBinding/CommandRouting.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Own scope after meeting hard conditions. [S05 path](MASTER-PLAN.md#s05)

#### Issue 230

**[[Progress] Add milestone/checkpoint model and ProgressBar markers](https://github.com/ProGraMajster/ModernFormsNext/issues/230)**

- **S05 / S05-h · P3 · M** · foundation · implement incrementally · milestone.
- **Code status.** ProgressBar does not model checkpoints, while #217 will have visual thresholds in a single geometry.
- **Remaining scope.** Domain checkpoint and idempotent crossing/retry policy. Visual markers use #217. No business logic in the control.
- **Hard dependencies** [#212](ISSUES-AUDIT.md#issue-212), [#217](ISSUES-AUDIT.md#issue-217) · **Gates** — · **Soft dependencies** [#209](ISSUES-AUDIT.md#issue-209) · **Hard / soft dependents** — / —.
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Crossing on jump, rollback, moving total, one-time notification, accessibility description.
- **Shared components** [PROG](#kod-prog), [ANIM](#kod-anim), [ACC](#kod-acc). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [AnimationScheduler.cs](../../../ModernFormsNext/Animations/AnimationScheduler.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs)
- **Scope binding** [#217](ISSUES-AUDIT.md#issue-217)Two ways to represent thresholds and checkpoints. #217 geometry, #230 logical crossings and idempotency.
- **Parallel work.** Own scope after meeting hard conditions. [S05 path](MASTER-PLAN.md#s05)

#### Issue 232

**[[ProgressBar] Add responsive density and compact presentation modes](https://github.com/ProGraMajster/ModernFormsNext/issues/232)**

- **S05 / S05-h · P3 · M** · foundation · implement incrementally · milestone.
- **Code status.** PaddedClientRectangle already defines space; lacking density and controlled label degradation.
- **Remaining scope.** Full/Compact/Minimal opt-in, preserving semantics and accessibility with hidden labels/markers. Hysteresis or deterministic threshold.
- **Hard dependencies** [#209](ISSUES-AUDIT.md#issue-209), [#215](ISSUES-AUDIT.md#issue-215) · **Gates** — · **Soft dependencies** [#340](ISSUES-AUDIT.md#issue-340) · **Hard / soft dependents** [#222](ISSUES-AUDIT.md#issue-222) / —.
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Resize within bounds, RTL, DPI, small target, constant legacy rendering, and no layout jitter.
- **Shared components** [PROG](#kod-prog), [LAY](#kod-lay), [ACC](#kod-acc). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [LayoutTransaction.cs](../../../ModernFormsNext/Layout/LayoutTransaction.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Own scope after meeting hard conditions. [S05 path](MASTER-PLAN.md#s05)

#### Issue 227

**[[Designer] Configure and preview ProgressBar animation presets and custom definitions](https://github.com/ProGraMajster/ModernFormsNext/issues/227)**

- **S05 / S05-i · P3 · L** · foundation · implement incrementally · milestone.
- **Code status.** Designer supports authoring existing recipes, but not progress configuration.
- **Remaining scope.** Serialize only data/identifiers and validate options in standard preview. Share PropertyGrid, Undo, and persistence.
- **Hard dependencies** [#210](ISSUES-AUDIT.md#issue-210), [#224](ISSUES-AUDIT.md#issue-224), [#225](ISSUES-AUDIT.md#issue-225), [#226](ISSUES-AUDIT.md#issue-226) · **Gates** — · **Soft dependencies** — · **Hard / soft dependents** [#222](ISSUES-AUDIT.md#issue-222) / —.
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, tooling/CI/.NET.
- **Testing.** Roundtrip, unsupported custom ref, dirty/undo, fallback preview, generated application.
- **Shared components** [PROG](#kod-prog), [DES](#kod-des), [ANIM](#kod-anim). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [DesignDocumentSerializer.cs](../../../ModernFormsNext.Designing/Serialization/DesignDocumentSerializer.cs) · [AnimationScheduler.cs](../../../ModernFormsNext/Animations/AnimationScheduler.cs)
- **Scope binding** [#215](ISSUES-AUDIT.md#issue-215), [#223](ISSUES-AUDIT.md#issue-223), [#224](ISSUES-AUDIT.md#issue-224), [#225](ISSUES-AUDIT.md#issue-225), [#226](ISSUES-AUDIT.md#issue-226), [#234](ISSUES-AUDIT.md#issue-234), [#292](ISSUES-AUDIT.md#issue-292), [#220](ISSUES-AUDIT.md#issue-220)Multiple schedulers and duplicated presets/shimmer/arc. One scheduler, separate values and effects, same geometry primitives.
- **Parallel work.** Own scope after meeting hard conditions. [S05 path](MASTER-PLAN.md#s05)

#### Issue 222

**[[Progress] Designer, documentation and demo coverage for advanced views](https://github.com/ProGraMajster/ModernFormsNext/issues/222)**

- **S05 / S05-i · P4 · M** · foundation · qualification · milestone.
- **Code status.** Documentation and Designer tests exist for old ProgressBar. Collection of advanced examples depends on progress of earlier PRs.
- **Remaining scope.** Separate per-type serialization templates and evidence aggregation. Merge into Gallery without adding functionality to DemoApp.
- **Hard dependencies** [#210](ISSUES-AUDIT.md#issue-210), [#211](ISSUES-AUDIT.md#issue-211), [#218](ISSUES-AUDIT.md#issue-218), [#220](ISSUES-AUDIT.md#issue-220), [#221](ISSUES-AUDIT.md#issue-221), [#227](ISSUES-AUDIT.md#issue-227), [#231](ISSUES-AUDIT.md#issue-231), [#232](ISSUES-AUDIT.md#issue-232), [#233](ISSUES-AUDIT.md#issue-233) · **Gates** — · **Soft dependencies** [#229](ISSUES-AUDIT.md#issue-229) · **Hard / soft dependents** — / —.
- **Regression risk** niski · **API impact** internal or qualification · **Performance impact** niski · **Platforms** Windows, Android Experimental, tooling/CI/.NET.
- **Testing.** Save/replay and generated code, keyboard/DPI/reduce motion, five representative workflows.
- **Shared components** [PROG](#kod-prog), [DES](#kod-des), [TEST](#kod-test). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [DesignDocumentSerializer.cs](../../../ModernFormsNext.Designing/Serialization/DesignDocumentSerializer.cs) · [Invoke-SelectiveTests.ps1](../../../scripts/Invoke-SelectiveTests.ps1)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Own scope after meeting hard conditions. [S05 path](MASTER-PLAN.md#s05)

#### Issue 234

**[Add reusable Skeleton Loading controls and loading-state presenter](https://github.com/ProGraMajster/ModernFormsNext/issues/234)**

- **S05 / S05-j · P2 · L** · foundation · split into subsequent narrow PRs · milestone.
- **Code status.** Scheduler, Layout, and Theme are ready for static placeholders. Lacking skeleton primitives/presenter.
- **Remaining scope.** First static shapes and busy state. #456 concerns common four-state presentation. Animated shimmer uses the shared primitive #225, not its renderers.
- **Hard dependencies** — · **Gates** `progress-effects` · **Soft dependencies** [#225](ISSUES-AUDIT.md#issue-225), [#179](ISSUES-AUDIT.md#issue-179) · **Hard / soft dependents** — / [#284](ISSUES-AUDIT.md#issue-284), [#292](ISSUES-AUDIT.md#issue-292).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Reduced motion and offscreen, focus on placeholder swap, recycle, not one timer per tile.
- **Shared components** [PROG](#kod-prog), [ANIM](#kod-anim), [LAY](#kod-lay), [ACC](#kod-acc). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [AnimationScheduler.cs](../../../ModernFormsNext/Animations/AnimationScheduler.cs) · [LayoutTransaction.cs](../../../ModernFormsNext/Layout/LayoutTransaction.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs)
- **Partial gate scope.** progress-effects includes animated phase. The static variant is independent.
- **Scope binding** [#215](ISSUES-AUDIT.md#issue-215), [#223](ISSUES-AUDIT.md#issue-223), [#224](ISSUES-AUDIT.md#issue-224), [#225](ISSUES-AUDIT.md#issue-225), [#226](ISSUES-AUDIT.md#issue-226), [#227](ISSUES-AUDIT.md#issue-227), [#292](ISSUES-AUDIT.md#issue-292), [#220](ISSUES-AUDIT.md#issue-220)Multiple schedulers and duplicated presets/shimmer/arc. One scheduler, separate values and effects, same geometry primitives.
- **Scope binding** [#456](https://github.com/ProGraMajster/ModernFormsNext/issues/456), [#341](ISSUES-AUDIT.md#issue-341). Parallel loading/empty/error presenters and content tree duplication. #234 skeletons, #456 general state host, #341 data and cancel.
- **Parallel work.** Own scope after meeting hard conditions. [S05 path](MASTER-PLAN.md#s05)

### S06 · Application composition, documents, and controls

#### Issue 116

**[Add in-app notification, Toast, Snackbar and InfoBar system](https://github.com/ProGraMajster/ModernFormsNext/issues/116)**

- **S06 / S06-a · P1 · L** · foundation · split into subsequent narrow PRs · milestone.
- **Code status.** PopupWindow, commands, announcements, animations, and external SystemNotifications exist. No token-based in-app queue or presenters.
- **Remaining scope.** Common per-window queue with stop/replacement and pause. Toast/Snackbar via overlay, InfoBar via normal layout. Timer life and alert announcement are shared.
- **Hard dependencies** [#378](ISSUES-AUDIT.md#issue-378) · **Gates** — · **Soft dependencies** [#59](ISSUES-AUDIT.md#issue-59), [#340](ISSUES-AUDIT.md#issue-340), [#223](ISSUES-AUDIT.md#issue-223) · **Hard / soft dependents** — / —.
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** Fake clock, dwie instancje okna, modal priority, keyboard/action/screen reader, timeout/reduce motion.
- **Shared components** [POP](#kod-pop), [CMD](#kod-cmd), [ACC](#kod-acc), [ANIM](#kod-anim). [PopupWindow.cs](../../../ModernFormsNext/PopupWindow.cs) · [CommandRouting.cs](../../../ModernFormsNext/DataBinding/CommandRouting.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs) · [AnimationScheduler.cs](../../../ModernFormsNext/Animations/AnimationScheduler.cs)
- **Scope binding** [#378](ISSUES-AUDIT.md#issue-378), [#277](ISSUES-AUDIT.md#issue-277), [#279](ISSUES-AUDIT.md#issue-279), [#494](https://github.com/ProGraMajster/ModernFormsNext/issues/494), [#360](https://github.com/ProGraMajster/ModernFormsNext/issues/360). Popover, modal, and messages may compete for focus and maintain their own stacking. One positioning policy and ownership over the popup/modal host.
- **Parallel work.** Own scope after meeting hard conditions. [Path S06](MASTER-PLAN.md#s06)

#### Issue 21

**[Add dockable workspace and document layout system](https://github.com/ProGraMajster/ModernFormsNext/issues/21)**

- **S06 / S06-a · P2 · XL** · foundation · split into subsequent narrow PRs · milestone.
- **Code status.** SplitContainer, TabControl, AppShell/Page, and the Designer's own shell provide primitives. There is no shared persistable docking workspace or drag transaction.
- **Remaining scope.** Opt-in package, tab/split tree model, and mutation batch, then dock targets and floating Windows only. Android layout is limited to one host, with no promise of float.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#378](ISSUES-AUDIT.md#issue-378), [#257](ISSUES-AUDIT.md#issue-257), [#340](ISSUES-AUDIT.md#issue-340), [#308](ISSUES-AUDIT.md#issue-308) · **Hard / soft dependents** — / [#256](ISSUES-AUDIT.md#issue-256).
- **Regression risk** wysoki · **API impact** risk of behavior or ABI change · **Performance impact** wysoki · **Platforms** Windows, Android Experimental · hardware/dedicated environment.
- **Testing.** Model, JSON schema migration, focus/document disposal, dual monitors, and native moving/transient fallback, Android Back.
- **Shared components** [NAV](#kod-nav), [WORK](#kod-work), [WIN](#kod-win), [DES](#kod-des). [AppShell.cs](../../../ModernFormsNext/AppShell.cs) · [SplitContainer.cs](../../../ModernFormsNext/SplitContainer.cs) · [Application.cs](../../../ModernFormsNext/Application.cs) · [DesignDocumentSerializer.cs](../../../ModernFormsNext.Designing/Serialization/DesignDocumentSerializer.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S06](MASTER-PLAN.md#s06)

#### Issue 20

**[Add cross-platform WebView control](https://github.com/ProGraMajster/ModernFormsNext/issues/20)**

- **S06 / S06-b · P1 · XL** · partial · coordination with separate repository · milestone.
- **Code status.** The separate WebView repository has working experimental implementations for Win WebView2 and Android WebView on NativeViewHost. There is no public release. The framework has ready #60, and the current extension pin is a separate contract.
- **Remaining scope.** After stabilizing the public host, confirm package compatibility and the Windows/Android matrix in the extension repository. Continue isolation, explicit messages, approvals, and privacy. Do not import runtime dependencies into Core.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#309](ISSUES-AUDIT.md#issue-309) · **Hard / soft dependents** — / —.
- **Regression risk** wysoki · **API impact** risk of behavior or ABI change · **Performance impact** wysoki · **Platforms** Windows, Android Experimental · hardware/dedicated environment.
- **Testing.** Real WebView2 and system WebView, two sessions, lifecycle/activity/DPI/focus, explicit opt-in, denial tests, and reuse #60.
- **Shared components** [NATIVE](#kod-native), [EXTWEB](#kod-extweb), [SERV](#kod-serv). [NativeViewHost.cs](../../../ModernFormsNext/NativeViewHost.cs) · [ModernFormsNext.WebView](https://github.com/ProGraMajster/ModernFormsNext.WebView/tree/4279bd00eb08f125c6a4440b57f0091ce7c87df6/src) · [Screens.cs](../../../ModernFormsNext.WindowKit/Screens.cs)
- **History.** [PR #197](https://github.com/ProGraMajster/ModernFormsNext/pull/197)
- **Scope binding** [#46](ISSUES-AUDIT.md#issue-46). GPU compositing and native child have different airspace and ownership. NativeViewHost is responsible for geometry, focus, and lifecycle. GPU documents composition boundaries.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S06](MASTER-PLAN.md#s06)

#### Issue 86

**[Complete the portable RichTextBox compatibility surface](https://github.com/ProGraMajster/ModernFormsNext/issues/86)**

- **S06 / S06-c · P2 · L** · partial · split into subsequent narrow PRs · milestone.
- **Code status.** Portable RichTextBox/RTF has formatting, shared text input, Unicode operations, and accessible text. Native object embedding, protected ranges, and full compatibility are separate requirements.
- **Remaining scope.** First paragraphs/tabs/URLs and editor ranges in one model. Agree upfront on fixed native/OLE non-goals rather than smuggling Windows API into shared Core.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#57](ISSUES-AUDIT.md#issue-57), [#59](ISSUES-AUDIT.md#issue-59), [#337](ISSUES-AUDIT.md#issue-337) · **Hard / soft dependents** — / —.
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental · hardware/dedicated environment.
- **Testing.** RTF roundtrip, selection/trailing text/URL, undo, and grapheme. IME device and UIA/TextRange separately.
- **Shared components** [DOC](#kod-doc), [TEXT](#kod-text), [IME](#kod-ime), [ACC](#kod-acc). [RichTextBox.cs](../../../ModernFormsNext/RichTextBox.cs) · [FontResolutionDiagnostics.cs](../../../ModernFormsNext/FontResolutionDiagnostics.cs) · [WindowBase.TextInput.cs](../../../ModernFormsNext/WindowBase.TextInput.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S06](MASTER-PLAN.md#s06)

#### Issue 87

**[Complete Markdown editing interactions and large-document support](https://github.com/ProGraMajster/ModernFormsNext/issues/87)**

- **S06 / S06-c · P2 · XL** · partial · split into subsequent narrow PRs · milestone.
- **Code status.** MarkdownEditor has formatting, preview, undo/history, scroll sync, keyboard, and insertion request for images. Full link accessibility, native selection, and large viewport are missing.
- **Remaining scope.** First improve focus/link/controlled insertion, then incremental layout benchmark. Use common viewport as inspiration; document has separate layout. WYSIWYG requires decision.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#57](ISSUES-AUDIT.md#issue-57), [#308](ISSUES-AUDIT.md#issue-308), [#353](ISSUES-AUDIT.md#issue-353), [#337](ISSUES-AUDIT.md#issue-337) · **Hard / soft dependents** — / —.
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental · hardware/dedicated environment.
- **Testing.** Clipboard/DnD external with privacy, link-by-link keyboard, touch selection, large files, and perf without persistent UI lock.
- **Shared components** [DOC](#kod-doc), [ITEM](#kod-item), [IME](#kod-ime), [ACC](#kod-acc). [RichTextBox.cs](../../../ModernFormsNext/RichTextBox.cs) · [ItemsControl.Layout.cs](../../../ModernFormsNext/ItemsControl.Layout.cs) · [WindowBase.TextInput.cs](../../../ModernFormsNext/WindowBase.TextInput.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S06](MASTER-PLAN.md#s06)

#### Issue 235

**[[ImageViewer] Design standalone image viewing control and core viewport API](https://github.com/ProGraMajster/ModernFormsNext/issues/235)**

- **S06 / S06-d · P2 · L** · foundation · split into subsequent narrow PRs · milestone.
- **Code status.** PictureBox contains private decoding, cache, and simple layout modes. Shapes have transforms. No independent image viewport model.
- **Remaining scope.** Pure viewport math and source property before UI. Extract shared decode only if it preserves PictureBox. Further tile/gestures/minimap #236–#240 after the base.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#181](ISSUES-AUDIT.md#issue-181), [#188](ISSUES-AUDIT.md#issue-188), [#337](ISSUES-AUDIT.md#issue-337) · **Hard / soft dependents** — / —.
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** Inverse transforms at scale/fill/100%, EXIF policy, DPI, large aspect ratio, image lifecycle, and Gallery snapshot.
- **Shared components** [IMAGE](#kod-image), [INPUT](#kod-input), [RENDER](#kod-render). [PictureBox.cs](../../../ModernFormsNext/PictureBox.cs) · [SkiaControlSurface.cs](../../../ModernFormsNext/SkiaControlSurface.cs) · [RenderManager.cs](../../../ModernFormsNext/Renderers/RenderManager.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S06](MASTER-PLAN.md#s06)

#### Issue 257

**[[ToolBar] Add responsive priority-based overflow menu](https://github.com/ProGraMajster/ModernFormsNext/issues/257)**

- **S06 / S06-e · P1 · M** · foundation · split into subsequent narrow PRs · milestone.
- **Code status.** ToolBar is MenuBase and lays out Items via HorizontalExpand, nested menu and commands already work.
- **Remaining scope.** Opt-in overflow helper with budget, priority, and groups. Share measurement logic with Ribbon/StatusBar, preserving their different semantics.
- **Hard dependencies** [#378](ISSUES-AUDIT.md#issue-378) · **Gates** — · **Soft dependencies** [#340](ISSUES-AUDIT.md#issue-340) · **Hard / soft dependents** [#256](ISSUES-AUDIT.md#issue-256) / [#21](ISSUES-AUDIT.md#issue-21), [#254](ISSUES-AUDIT.md#issue-254).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Always visible/priority, remaining items and order, min width, keyboard, and menu after resize.
- **Shared components** [CHROME](#kod-chrome), [POP](#kod-pop), [CMD](#kod-cmd), [LAY](#kod-lay). [ToolBar.cs](../../../ModernFormsNext/ToolBar.cs) · [PopupWindow.cs](../../../ModernFormsNext/PopupWindow.cs) · [CommandRouting.cs](../../../ModernFormsNext/DataBinding/CommandRouting.cs) · [LayoutTransaction.cs](../../../ModernFormsNext/Layout/LayoutTransaction.cs)
- **Scope binding** [#256](ISSUES-AUDIT.md#issue-256), [#254](ISSUES-AUDIT.md#issue-254)Different priorities and width measurements for controls. Common width-budget, different action and status semantics.
- **Parallel work.** Own scope after meeting hard conditions. [Path S06](MASTER-PLAN.md#s06)

#### Issue 256

**[[Ribbon] Add adaptive group layout, contextual tabs and compact presentation](https://github.com/ProGraMajster/ModernFormsNext/issues/256)**

- **S06 / S06-e · P2 · L** · foundation · implement incrementally · milestone.
- **Code status.** Ribbon has existing tab/group, ShowTabs, and classic renderer. No contextual lifecycle and priority compression.
- **Remaining scope.** Apply shared action measurement/behavior #257, separate policy group/tab and presentation. No independent menu or tab selection engine.
- **Hard dependencies** [#257](ISSUES-AUDIT.md#issue-257) · **Gates** — · **Soft dependencies** [#340](ISSUES-AUDIT.md#issue-340), [#179](ISSUES-AUDIT.md#issue-179), [#21](ISSUES-AUDIT.md#issue-21) · **Hard / soft dependents** — / —.
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** Shrink/expand and keyboard, contextual tab removal and focus, DPI/RTL/command geometry.
- **Shared components** [CHROME](#kod-chrome), [POP](#kod-pop), [CMD](#kod-cmd), [LAY](#kod-lay). [ToolBar.cs](../../../ModernFormsNext/ToolBar.cs) · [PopupWindow.cs](../../../ModernFormsNext/PopupWindow.cs) · [CommandRouting.cs](../../../ModernFormsNext/DataBinding/CommandRouting.cs) · [LayoutTransaction.cs](../../../ModernFormsNext/Layout/LayoutTransaction.cs)
- **Scope binding** [#257](ISSUES-AUDIT.md#issue-257), [#254](ISSUES-AUDIT.md#issue-254)Different priorities and width measurements for controls. Common width-budget, different action and status semantics.
- **Parallel work.** Own scope after meeting hard conditions. [Path S06](MASTER-PLAN.md#s06)

#### Issue 254

**[[StatusBar] Add optional multi-section status items, layout and overflow](https://github.com/ProGraMajster/ModernFormsNext/issues/254)**

- **S06 / S06-e · P2 · M** · foundation · implement incrementally · milestone.
- **Code status.** StatusBarRenderer draws one Text line. ToolBar/MenuBase have independent elements.
- **Remaining scope.** Opt-in sections with stable ID, width budget, and priority. Share later overflow helper #257 without coupling old Text to the model. Progress to consumer API.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#257](ISSUES-AUDIT.md#issue-257), [#233](ISSUES-AUDIT.md#issue-233) · **Hard / soft dependents** — / —.
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** No legacy changes, priority in narrow window, live updates, focus/tabbing, and DPI.
- **Shared components** [CHROME](#kod-chrome), [LAY](#kod-lay), [CMD](#kod-cmd), [PROG](#kod-prog). [ToolBar.cs](../../../ModernFormsNext/ToolBar.cs) · [LayoutTransaction.cs](../../../ModernFormsNext/Layout/LayoutTransaction.cs) · [CommandRouting.cs](../../../ModernFormsNext/DataBinding/CommandRouting.cs) · [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs)
- **Scope binding** [#257](ISSUES-AUDIT.md#issue-257), [#256](ISSUES-AUDIT.md#issue-256)Different priorities and width measurements for controls. Common width-budget, different action and status semantics.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S06](MASTER-PLAN.md#s06)

#### Issue 255

**[[NavigationPane] Add opt-in Expanded/Compact modes, groups and responsive behavior](https://github.com/ProGraMajster/ModernFormsNext/issues/255)**

- **S06 / S06-f · P2 · M** · foundation · implement incrementally · milestone.
- **Code status.** NavigationPane has item collection, selection, and text/icon drawing. AppShell has a separate route lifecycle.
- **Remaining scope.** Compact/expanded opt-in with semantic grouping and fallback. Size from container, not monitor. Badge only of common type #283, routing still at page level.
- **Hard dependencies** [#340](ISSUES-AUDIT.md#issue-340) · **Gates** — · **Soft dependencies** [#283](ISSUES-AUDIT.md#issue-283), [#194](ISSUES-AUDIT.md#issue-194) · **Hard / soft dependents** — / —.
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Selection retained during resize, keyboard/labels, RTL, DPI, and focus between groups.
- **Shared components** [CHROME](#kod-chrome), [NAV](#kod-nav), [STATE](#kod-state). [ToolBar.cs](../../../ModernFormsNext/ToolBar.cs) · [AppShell.cs](../../../ModernFormsNext/AppShell.cs) · [PropertyStore.cs](../../../ModernFormsNext/Layout/PropertyStore.cs)
- **Scope binding** [#283](ISSUES-AUDIT.md#issue-283), [#280](ISSUES-AUDIT.md#issue-280)Duplication of counting, symbols, and badge layout. One primitive, consumers exchange data and semantic role.
- **Parallel work.** Own scope after meeting hard conditions. [Path S06](MASTER-PLAN.md#s06)

#### Issue 267

**[[Wizard/Stepper] Add reusable multi-step workflow presenter and step indicator](https://github.com/ProGraMajster/ModernFormsNext/issues/267)**

- **S06 / S06-f · P2 · L** · foundation · implement incrementally · milestone.
- **Code status.** Page, NavigationPage/AppShell, and native validation keep current lifecycle. No wizard flow and step selection.
- **Remaining scope.** Sequence model and asynchronous validation with existing command and navigation host. Pure pointer as optional visual, no second route registry.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#340](ISSUES-AUDIT.md#issue-340), [#206](ISSUES-AUDIT.md#issue-206), [#179](ISSUES-AUDIT.md#issue-179) · **Hard / soft dependents** — / —.
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** Back/Next/Cancel/branch, invalid for focus, UI state at steady completion, a11y step progression.
- **Shared components** [NAV](#kod-nav), [PROG](#kod-prog), [LAY](#kod-lay), [CMD](#kod-cmd). [AppShell.cs](../../../ModernFormsNext/AppShell.cs) · [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [LayoutTransaction.cs](../../../ModernFormsNext/Layout/LayoutTransaction.cs) · [CommandRouting.cs](../../../ModernFormsNext/DataBinding/CommandRouting.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S06](MASTER-PLAN.md#s06)

#### Issue 277

**[[Control] Add standalone SplitButton with primary action and dropdown menu](https://github.com/ProGraMajster/ModernFormsNext/issues/277)**

- **S06 / S06-g · P2 · M** · foundation · implement incrementally · milestone.
- **Code status.** Button, ContextMenu, and command code are present. No control with two autonomous action areas.
- **Remaining scope.** Dedicated Control with two logical actions, same popup and command routing. No change to independent Button.
- **Hard dependencies** [#378](ISSUES-AUDIT.md#issue-378) · **Gates** — · **Soft dependencies** [#178](ISSUES-AUDIT.md#issue-178) · **Hard / soft dependents** — / —.
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Primary/secondary keyboard, drop focus and cancel, DPI/RTL and logical peer of both regions.
- **Shared components** [CHROME](#kod-chrome), [POP](#kod-pop), [CMD](#kod-cmd), [ACC](#kod-acc). [ToolBar.cs](../../../ModernFormsNext/ToolBar.cs) · [PopupWindow.cs](../../../ModernFormsNext/PopupWindow.cs) · [CommandRouting.cs](../../../ModernFormsNext/DataBinding/CommandRouting.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs)
- **Scope binding** [#378](ISSUES-AUDIT.md#issue-378), [#116](ISSUES-AUDIT.md#issue-116), [#279](ISSUES-AUDIT.md#issue-279), [#494](https://github.com/ProGraMajster/ModernFormsNext/issues/494), [#360](https://github.com/ProGraMajster/ModernFormsNext/issues/360). Popover, modal, and messages may compete for focus and maintain their own stacking. One positioning policy and ownership over the popup/modal host.
- **Parallel work.** Own scope after meeting hard conditions. [Path S06](MASTER-PLAN.md#s06)

#### Issue 278

**[[SegmentedControl] Add themed segmented selection control](https://github.com/ProGraMajster/ModernFormsNext/issues/278)**

- **S06 / S06-g · P2 · M** · foundation · implement incrementally · milestone.
- **Code status.** TabStrip, NavigationPane and RadioButton support logical selection but do not constitute a compact segmented select.
- **Remaining scope.** Preserve group selection and explicit IDs. Share hit-test/focus/selection state, without inheriting lifecycle of tab pages.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#178](ISSUES-AUDIT.md#issue-178), [#194](ISSUES-AUDIT.md#issue-194) · **Hard / soft dependents** — / —.
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Arrow/Space, dynamic item order, selected/unavailable, high contrast and logical accessibility.
- **Shared components** [CHROME](#kod-chrome), [NAV](#kod-nav), [STATE](#kod-state), [ACC](#kod-acc). [ToolBar.cs](../../../ModernFormsNext/ToolBar.cs) · [AppShell.cs](../../../ModernFormsNext/AppShell.cs) · [PropertyStore.cs](../../../ModernFormsNext/Layout/PropertyStore.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S06](MASTER-PLAN.md#s06)

#### Issue 279

**[[MultiSelectComboBox] Add dropdown control for selecting multiple items](https://github.com/ProGraMajster/ModernFormsNext/issues/279)**

- **S06 / S06-g · P2 · L** · foundation · implement incrementally · milestone.
- **Code status.** ComboBox uses PopupWindow and ListBox, which has MultiSimple/MultiExtended. ComboBox is single-selection itself.
- **Remaining scope.** Separate selection controller over existing multi-selection and one popup path. #249 editable single-select, #265 arbitrary tokens remain separate.
- **Hard dependencies** [#378](ISSUES-AUDIT.md#issue-378) · **Gates** — · **Soft dependencies** [#354](ISSUES-AUDIT.md#issue-354), [#179](ISSUES-AUDIT.md#issue-179) · **Hard / soft dependents** — / —.
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** Multi-selection keyboard/pointer, duplicate values, commit/cancel, large source and UIA status.
- **Shared components** [SUGGEST](#kod-suggest), [POP](#kod-pop), [ITEM](#kod-item), [ACC](#kod-acc). [SearchBar.Suggestions.cs](../../../ModernFormsNext/SearchBar.Suggestions.cs) · [PopupWindow.cs](../../../ModernFormsNext/PopupWindow.cs) · [ItemsControl.Layout.cs](../../../ModernFormsNext/ItemsControl.Layout.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs)
- **Scope binding** [#378](ISSUES-AUDIT.md#issue-378), [#116](ISSUES-AUDIT.md#issue-116), [#277](ISSUES-AUDIT.md#issue-277), [#494](https://github.com/ProGraMajster/ModernFormsNext/issues/494), [#360](https://github.com/ProGraMajster/ModernFormsNext/issues/360). Popover, modal, and messages may compete for focus and maintain their own stacking. One positioning policy and ownership over the popup/modal host.
- **Scope binding** [#249](https://github.com/ProGraMajster/ModernFormsNext/issues/249), [#265](https://github.com/ProGraMajster/ModernFormsNext/issues/265), [#354](ISSUES-AUDIT.md#issue-354). Suggestion controls may swap single/multi/model tokens. Common provider and popup. Each retains its own selection model.
- **Parallel work.** Own scope after meeting hard conditions. [Path S06](MASTER-PLAN.md#s06)

#### Issue 280

**[[AvatarView] Add reusable profile avatar with initials and presence indicator](https://github.com/ProGraMajster/ModernFormsNext/issues/280)**

- **S06 / S06-h · P3 · M** · foundation · implement incrementally · milestone.
- **Code status.** PictureBox, clipping Shape and text enable rendering. No calculation of initials/presence in runtime control.
- **Remaining scope.** Stable initials based on graphemes, role visual, lightweight image lifetime and separate Badge for presence if needed.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#283](ISSUES-AUDIT.md#issue-283), [#337](ISSUES-AUDIT.md#issue-337) · **Hard / soft dependents** — / —.
- **Regression risk** niski · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** No image/decode error, initials Unicode, clipping and high DPI, accessible name at decoration.
- **Shared components** [IMAGE](#kod-image), [THEME](#kod-theme), [TEXT](#kod-text), [ACC](#kod-acc). [PictureBox.cs](../../../ModernFormsNext/PictureBox.cs) · [ControlStyle.cs](../../../ModernFormsNext/ControlStyle.cs) · [FontResolutionDiagnostics.cs](../../../ModernFormsNext/FontResolutionDiagnostics.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs)
- **Scope binding** [#283](ISSUES-AUDIT.md#issue-283), [#255](ISSUES-AUDIT.md#issue-255)Duplication of counting, symbols, and badge layout. One primitive, consumers exchange data and semantic role.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S06](MASTER-PLAN.md#s06)

#### Issue 283

**[[Badge] Add status/count badge primitive and overlay presenter](https://github.com/ProGraMajster/ModernFormsNext/issues/283)**

- **S06 / S06-h · P3 · M** · foundation · implement incrementally · milestone.
- **Code status.** There are Shape, Text and dynamic colors. No shared badge count/status and placement for any control.
- **Remaining scope.** Separate lightweight primitive. Placement over element can use overlay helper without opening focusable popup. Align 0 and 99+.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#378](ISSUES-AUDIT.md#issue-378), [#174](ISSUES-AUDIT.md#issue-174), [#14](ISSUES-AUDIT.md#issue-14) · **Hard / soft dependents** — / [#255](ISSUES-AUDIT.md#issue-255), [#280](ISSUES-AUDIT.md#issue-280).
- **Regression risk** niski · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Count cap and location, contrast, decorative/descriptive semantics, resize on digit change.
- **Shared components** [CHROME](#kod-chrome), [LAY](#kod-lay), [STATE](#kod-state), [ACC](#kod-acc). [ToolBar.cs](../../../ModernFormsNext/ToolBar.cs) · [LayoutTransaction.cs](../../../ModernFormsNext/Layout/LayoutTransaction.cs) · [PropertyStore.cs](../../../ModernFormsNext/Layout/PropertyStore.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs)
- **Scope binding** [#280](ISSUES-AUDIT.md#issue-280), [#255](ISSUES-AUDIT.md#issue-255)Duplication of counting, symbols, and badge layout. One primitive, consumers exchange data and semantic role.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S06](MASTER-PLAN.md#s06)

#### Issue 284

**[[Card] Add general-purpose styled content card container with optional header/actions](https://github.com/ProGraMajster/ModernFormsNext/issues/284)**

- **S06 / S06-h · P3 · M** · foundation · implement incrementally · milestone.
- **Code status.** Panel/GroupBox provide containment, Control.Shadow and styles already provide decoration.
- **Remaining scope.** Thin optional composition of header/content/actions. No further property cascade, standard child property applies.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#234](ISSUES-AUDIT.md#issue-234), [#179](ISSUES-AUDIT.md#issue-179) · **Hard / soft dependents** — / —.
- **Regression risk** niski · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Dock/Anchor/AutoSize, shadow/RTL/high contrast, nested actions and accessibility.
- **Shared components** [WORK](#kod-work), [LAY](#kod-lay), [THEME](#kod-theme), [RENDER](#kod-render). [SplitContainer.cs](../../../ModernFormsNext/SplitContainer.cs) · [LayoutTransaction.cs](../../../ModernFormsNext/Layout/LayoutTransaction.cs) · [ControlStyle.cs](../../../ModernFormsNext/ControlStyle.cs) · [RenderManager.cs](../../../ModernFormsNext/Renderers/RenderManager.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S06](MASTER-PLAN.md#s06)

#### Issue 282

**[[Accordion] Add multi-section expandable/collapsible content container](https://github.com/ProGraMajster/ModernFormsNext/issues/282)**

- **S06 / S06-h · P2 · M** · foundation · implement incrementally · milestone.
- **Code status.** There are GroupBox, standard child hierarchy and geometry animation, no group expansion model.
- **Remaining scope.** Shared small collapse/focus policy with #259, Accordion has single/multi policy and section property. Forms retain standard children.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#340](ISSUES-AUDIT.md#issue-340), [#179](ISSUES-AUDIT.md#issue-179) · **Hard / soft dependents** — / —.
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Key nav, partial collapse and focus restoration, fast reverse animation, RTL and machine test after detach.
- **Shared components** [WORK](#kod-work), [LAY](#kod-lay), [NAV](#kod-nav), [ANIM](#kod-anim). [SplitContainer.cs](../../../ModernFormsNext/SplitContainer.cs) · [LayoutTransaction.cs](../../../ModernFormsNext/Layout/LayoutTransaction.cs) · [AppShell.cs](../../../ModernFormsNext/AppShell.cs) · [AnimationScheduler.cs](../../../ModernFormsNext/Animations/AnimationScheduler.cs)
- **Scope binding** [#259](https://github.com/ProGraMajster/ModernFormsNext/issues/259), [#253](https://github.com/ProGraMajster/ModernFormsNext/issues/253)Duplication of collapse and focus restoration. Common transition primitive and focus restoration. Accordion coordinates sections.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S06](MASTER-PLAN.md#s06)

#### Issue 288

**[[NumericUpDown] Add horizontal inline +/- input-stepper presentation](https://github.com/ProGraMajster/ModernFormsNext/issues/288)**

- **S06 / S06-i · P3 · M** · foundation · implement incrementally · milestone.
- **Code status.** NumericUpDown has existing decimal range, Step/edit/format and stacked buttons. No horizontal variant.
- **Remaining scope.** Opt-in alternative layout/renderer of the same model, difference only in geometry and descriptions. #267 concerns workflow.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#194](ISSUES-AUDIT.md#issue-194) · **Hard / soft dependents** — / —.
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Min/max, text edit/IME and keyboard/wheel, RTL button order, legacy layout unchanged.
- **Shared components** [NUM](#kod-num), [LAY](#kod-lay), [ACC](#kod-acc). [NumericUpDown.cs](../../../ModernFormsNext/NumericUpDown.cs) · [LayoutTransaction.cs](../../../ModernFormsNext/Layout/LayoutTransaction.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S06](MASTER-PLAN.md#s06)

#### Issue 289

**[[Knob] Add rotary value selector control with configurable angles and steps](https://github.com/ProGraMajster/ModernFormsNext/issues/289)**

- **S06 / S06-i · P3 · M** · foundation · implement incrementally · milestone.
- **Code status.** TrackBar and NumericUpDown have standard ranges. Gesture, arc rendering and stops are separate primitives, no rotary control.
- **Remaining scope.** Separate rotary presenter with shared ranges and accessibility. Arc +/- defines mapping, not loading/ring type.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#181](ISSUES-AUDIT.md#issue-181), [#188](ISSUES-AUDIT.md#issue-188) · **Hard / soft dependents** — / —.
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Angle wrap and dead zone, keyboard/wheel/finger, precision and accessibility range, DPI.
- **Shared components** [NUM](#kod-num), [INPUT](#kod-input), [RENDER](#kod-render), [ACC](#kod-acc). [NumericUpDown.cs](../../../ModernFormsNext/NumericUpDown.cs) · [SkiaControlSurface.cs](../../../ModernFormsNext/SkiaControlSurface.cs) · [RenderManager.cs](../../../ModernFormsNext/Renderers/RenderManager.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S06](MASTER-PLAN.md#s06)

#### Issue 292

**[[ActivityIndicator] Add reusable indeterminate loading animations (spinner variants)](https://github.com/ProGraMajster/ModernFormsNext/issues/292)**

- **S06 / S06-i · P3 · M** · foundation · implement incrementally · milestone.
- **Code status.** The scheduler and arc drawing exist, but the current ProgressBar lacks a dedicated spinner.
- **Remaining scope.** Indeterminate-only presenter, reuse arc #220 on overlay. Remaining variants opt-in, offscreen stop, no second animated work model.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#220](ISSUES-AUDIT.md#issue-220), [#225](ISSUES-AUDIT.md#issue-225), [#234](ISSUES-AUDIT.md#issue-234) · **Hard / soft dependents** — / —.
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Rest without active callback, pause/reduce motion, busy status and various sizes.
- **Shared components** [PROG](#kod-prog), [ANIM](#kod-anim), [ACC](#kod-acc). [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [AnimationScheduler.cs](../../../ModernFormsNext/Animations/AnimationScheduler.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs)
- **Scope binding** [#215](ISSUES-AUDIT.md#issue-215), [#223](ISSUES-AUDIT.md#issue-223), [#224](ISSUES-AUDIT.md#issue-224), [#225](ISSUES-AUDIT.md#issue-225), [#226](ISSUES-AUDIT.md#issue-226), [#227](ISSUES-AUDIT.md#issue-227), [#234](ISSUES-AUDIT.md#issue-234), [#220](ISSUES-AUDIT.md#issue-220)Multiple schedulers and duplicated presets/shimmer/arc. One scheduler, separate values and effects, same geometry primitives.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S06](MASTER-PLAN.md#s06)

### S07 · Tools, accessibility, and compatibility qualification

#### Issue 44

**[Add multi-targeting and compatibility for older supported .NET versions](https://github.com/ProGraMajster/ModernFormsNext/issues/44)**

- **S07 / S07-a · P0 · M** · partial · prototype or decision before API stabilization · milestone.
- **Code status.** Matrix of sources/Net10/11 and installed 18.12 qualified. Installability of VSIX 17.x adapter is a separate claim. No active older modern .NET in Microsoft policy.
- **Remaining scope.** Align supported IDE/SDK/Windows and explicitly defer unsupported TFMy. VS 2022 may remain eligibility-only, provided the owner approves a qualified target and host.
- **Hard dependencies** [#435](ISSUES-AUDIT.md#issue-435) · **Gates** — · **Soft dependencies** — · **Hard / soft dependents** [#486](ISSUES-AUDIT.md#issue-486) / [#40](ISSUES-AUDIT.md#issue-40), [#555](ISSUES-AUDIT.md#issue-555).
- **Regression risk** wysoki · **API impact** risk of behavior or ABI change · **Performance impact** niski · **Platforms** Windows, tooling/CI/.NET.
- **Testing.** Isolated profile, exact SDK evidence, .NET10/11 consumer assets and standard .mfdesign along with recovery. Recheck support policy.
- **Shared components** [SDK](#kod-sdk), [DES](#kod-des). [global.json](../../../global.json) · [DesignDocumentSerializer.cs](../../../ModernFormsNext.Designing/Serialization/DesignDocumentSerializer.cs)
- **History.** [PR #553](https://github.com/ProGraMajster/ModernFormsNext/pull/553) · [PR #533](https://github.com/ProGraMajster/ModernFormsNext/pull/533)
- **Scope binding** [#40](ISSUES-AUDIT.md#issue-40), [#486](ISSUES-AUDIT.md#issue-486), [#555](ISSUES-AUDIT.md#issue-555)VSIX installability, parser, and execution may be considered the same qualification. Separate matrices, #40 waits for #486. #555 concerns the standard parser.
- **Parallel work.** Own scope after meeting hard conditions. [Path S07](MASTER-PLAN.md#s07)

#### Issue 336

**[[Compatibility] Audit NativeAOT and trimming for ModernFormsNext applications](https://github.com/ProGraMajster/ModernFormsNext/issues/336)**

- **S07 / S07-a · P1 · L** · partial · qualification · milestone.
- **Code status.** Stage 1 performed limited resource trimming. Attempted .NET 11 Windows reached LNK1181 advapi32.lib. No full AOT publication, Android Experimental.
- **Remaining scope.** Repeat on dedicated toolchain after resource commit. Separate publish and launch, JIT trimmed and AOT modes, dynamic loading areas and Designer unsupported.
- **Hard dependencies** [#435](ISSUES-AUDIT.md#issue-435) · **Gates** — · **Soft dependencies** — · **Hard / soft dependents** — / [#174](ISSUES-AUDIT.md#issue-174), [#175](ISSUES-AUDIT.md#issue-175), [#335](ISSUES-AUDIT.md#issue-335), [#437](ISSUES-AUDIT.md#issue-437).
- **Regression risk** wysoki · **API impact** risk of behavior or ABI change · **Performance impact** wysoki · **Platforms** Windows, Android Experimental · hardware/dedicated environment.
- **Testing.** Fresh package trim/AOT Windows x64 and executable matrix Android, process/size/startup results and explicit warnings.
- **Shared components** [SDK](#kod-sdk), [BIND](#kod-bind), [RES](#kod-res), [DES](#kod-des). [global.json](../../../global.json) · [Binding.cs](../../../ModernFormsNext/DataBinding/Binding.cs) · [Control.Resources.cs](../../../ModernFormsNext/Control.Resources.cs) · [DesignDocumentSerializer.cs](../../../ModernFormsNext.Designing/Serialization/DesignDocumentSerializer.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Own scope after meeting hard conditions. [Path S07](MASTER-PLAN.md#s07)

#### Issue 59

**[Add accessibility and platform UI automation infrastructure](https://github.com/ProGraMajster/ModernFormsNext/issues/59)**

- **S07 / S07-b · P1 · L** · partial · fill in confirmed gaps · milestone.
- **Code status.** Phases 1–3 and a large part of Phase 4 implemented: AccessibleObject, UIA/MSAA, Android virtual nodes, grid, text, scroll, prefs, and Designer metadata. #119 is in the current baseline.
- **Remaining scope.** Separate missing patterns/roles per control from physical observations. Provide e.g., TalkBack reading of actual state and activation. inspector in #403.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#64](ISSUES-AUDIT.md#issue-64) · **Hard / soft dependents** — / [#61](ISSUES-AUDIT.md#issue-61), [#86](ISSUES-AUDIT.md#issue-86), [#116](ISSUES-AUDIT.md#issue-116), [#378](ISSUES-AUDIT.md#issue-378), [#403](ISSUES-AUDIT.md#issue-403).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental · hardware/dedicated environment.
- **Testing.** Attached semantics and privacy, separate HWND UIA, emulator and real TalkBack/Narrator, occlusion, and recycle.
- **Shared components** [ACC](#kod-acc), [TEST](#kod-test). [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs) · [Invoke-SelectiveTests.ps1](../../../scripts/Invoke-SelectiveTests.ps1)
- **History.** [PR #119](https://github.com/ProGraMajster/ModernFormsNext/pull/119)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S07](MASTER-PLAN.md#s07)

#### Issue 61

**[Add runtime Developer Tools and Visual Tree Inspector](https://github.com/ProGraMajster/ModernFormsNext/issues/61)**

- **S07 / S07-c · P1 · L** · partial · split into subsequent narrow PRs · milestone.
- **Code status.** AutomationSession snapshots and profiler provide trees, bounds, and runtime data. There is no full picker/overlay with resolved styles and interactive inspection.
- **Remaining scope.** First read-only detached view from existing semantics and limited off-work. Picker and optional editing separately, without a second tree or publishing internals.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#58](ISSUES-AUDIT.md#issue-58), [#59](ISSUES-AUDIT.md#issue-59), [#364](ISSUES-AUDIT.md#issue-364) · **Hard / soft dependents** [#403](ISSUES-AUDIT.md#issue-403) / [#97](ISSUES-AUDIT.md#issue-97).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** Readable a11y/layout/render identity, UI thread affinity, large tree, visual picker without changing focus.
- **Shared components** [DIAG](#kod-diag), [ACC](#kod-acc), [STATE](#kod-state), [PERF](#kod-perf). [AutomationSession.Queries.cs](../../../ModernFormsNext.Automation/AutomationSession.Queries.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs) · [PropertyStore.cs](../../../ModernFormsNext/Layout/PropertyStore.cs) · [PerformanceProfiler.cs](../../../ModernFormsNext/Diagnostics/PerformanceProfiler.cs)
- **Scope binding** [#364](ISSUES-AUDIT.md#issue-364), [#403](ISSUES-AUDIT.md#issue-403), [#97](ISSUES-AUDIT.md#issue-97), [#440](ISSUES-AUDIT.md#issue-440), [#410](ISSUES-AUDIT.md#issue-410), [#43](ISSUES-AUDIT.md#issue-43)Divergent diagnostic tree and runtime, Designer, and replay mutations. Read-only shared data. Design and runtime transactions within their boundaries, TestHost controls replay.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S07](MASTER-PLAN.md#s07)

#### Issue 364

**[[Controls] Extract reusable PropertyInspector from Designer property grid](https://github.com/ProGraMajster/ModernFormsNext/issues/364)**

- **S07 / S07-c · P2 · L** · foundation · prototype or decision before API stabilization · milestone.
- **Code status.** DesignerPropertyGrid has editor/selection/state and is coupled with DesignerSession. There is code usable after extracting pure descriptors.
- **Remaining scope.** First separate metadata and neutral edit/validation contracts, then read-only runtime prototype and go/no-go. Do not give runtime dependencies on Designer.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#335](ISSUES-AUDIT.md#issue-335), [#194](ISSUES-AUDIT.md#issue-194) · **Hard / soft dependents** — / [#61](ISSUES-AUDIT.md#issue-61).
- **Regression risk** wysoki · **API impact** risk of behavior or ABI change · **Performance impact** niski · **Platforms** Windows, Android Experimental, tooling/CI/.NET.
- **Testing.** Editable/read-only/null/enum, reentrancy, release subscriptions, AOT metadata and unchanged Designer roundtrip.
- **Shared components** [DES](#kod-des), [DIAG](#kod-diag), [BIND](#kod-bind). [DesignDocumentSerializer.cs](../../../ModernFormsNext.Designing/Serialization/DesignDocumentSerializer.cs) · [AutomationSession.Queries.cs](../../../ModernFormsNext.Automation/AutomationSession.Queries.cs) · [Binding.cs](../../../ModernFormsNext/DataBinding/Binding.cs)
- **Scope binding** [#61](ISSUES-AUDIT.md#issue-61), [#403](ISSUES-AUDIT.md#issue-403), [#97](ISSUES-AUDIT.md#issue-97), [#440](ISSUES-AUDIT.md#issue-440), [#410](ISSUES-AUDIT.md#issue-410), [#43](ISSUES-AUDIT.md#issue-43)Divergent diagnostic tree and runtime, Designer, and replay mutations. Read-only shared data. Design and runtime transactions within their boundaries, TestHost controls replay.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S07](MASTER-PLAN.md#s07)

#### Issue 403

**[[DevTools] Add accessibility tree inspector and automated audits](https://github.com/ProGraMajster/ModernFormsNext/issues/403)**

- **S07 / S07-c · P2 · M** · partial · implement incrementally · milestone.
- **Code status.** Existing AccessibilityDiagnostics and immutable captures in Automation. Missing UI and consistent test heuristics offered by DevTools.
- **Remaining scope.** Common snapshot + reporter in #61. Data limited, sensible missing labels and contrast as heuristics. Rule set without claims of full WCAG compliance.
- **Hard dependencies** [#61](ISSUES-AUDIT.md#issue-61) · **Gates** — · **Soft dependencies** [#59](ISSUES-AUDIT.md#issue-59), [#64](ISSUES-AUDIT.md#issue-64) · **Hard / soft dependents** — / [#97](ISSUES-AUDIT.md#issue-97).
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Fokus/roles/label heuristics and true/false cases, export redact, native comparison, bounded cost.
- **Shared components** [ACC](#kod-acc), [DIAG](#kod-diag), [TEST](#kod-test). [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs) · [AutomationSession.Queries.cs](../../../ModernFormsNext.Automation/AutomationSession.Queries.cs) · [Invoke-SelectiveTests.ps1](../../../scripts/Invoke-SelectiveTests.ps1)
- **Scope binding** [#61](ISSUES-AUDIT.md#issue-61), [#364](ISSUES-AUDIT.md#issue-364), [#97](ISSUES-AUDIT.md#issue-97), [#440](ISSUES-AUDIT.md#issue-440), [#410](ISSUES-AUDIT.md#issue-410), [#43](ISSUES-AUDIT.md#issue-43)Divergent diagnostic tree and runtime, Designer, and replay mutations. Read-only shared data. Design and runtime transactions within their boundaries, TestHost controls replay.
- **Parallel work.** Own scope after meeting hard conditions. [Path S07](MASTER-PLAN.md#s07)

#### Issue 97

**[Add agent automation bridge and optional MCP adapter for running applications](https://github.com/ProGraMajster/ModernFormsNext/issues/97)**

- **S07 / S07-d · P1 · L** · partial · split into subsequent narrow PRs · milestone.
- **Code status.** #111/#112 implemented in-process AutomationSession, authenticated Windows Named Pipe, client, and CLI. Explicit, limited actions, and snapshots are supported.
- **Remaining scope.** Optional MCP adapter as client of existing contract. Maintain opt-in, permissions, per-session scope, privacy, limits, and manual review of sensitive operations. Android separate decision.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#61](ISSUES-AUDIT.md#issue-61), [#403](ISSUES-AUDIT.md#issue-403), [#64](ISSUES-AUDIT.md#issue-64) · **Hard / soft dependents** — / [#410](ISSUES-AUDIT.md#issue-410).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows · hardware/dedicated environment.
- **Testing.** Default off, unauthorized client, no action permissions, lifetime/revoke, data minimization, own local sample.
- **Shared components** [AUTO](#kod-auto), [ACC](#kod-acc), [DIAG](#kod-diag). [AutomationSession.cs](../../../ModernFormsNext.Automation/AutomationSession.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs) · [AutomationSession.Queries.cs](../../../ModernFormsNext.Automation/AutomationSession.Queries.cs)
- **History.** [PR #111](https://github.com/ProGraMajster/ModernFormsNext/pull/111) · [PR #112](https://github.com/ProGraMajster/ModernFormsNext/pull/112)
- **Scope binding** [#61](ISSUES-AUDIT.md#issue-61), [#364](ISSUES-AUDIT.md#issue-364), [#403](ISSUES-AUDIT.md#issue-403), [#440](ISSUES-AUDIT.md#issue-440), [#410](ISSUES-AUDIT.md#issue-410), [#43](ISSUES-AUDIT.md#issue-43)Divergent diagnostic tree and runtime, Designer, and replay mutations. Read-only shared data. Design and runtime transactions within their boundaries, TestHost controls replay.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S07](MASTER-PLAN.md#s07)

#### Issue 410

**[[Testing] Add deterministic input recording and replay](https://github.com/ProGraMajster/ModernFormsNext/issues/410)**

- **S07 / S07-d · P2 · L** · partial · split into subsequent narrow PRs · milestone.
- **Code status.** TestInput and TestClock perform deterministic raw actions, and AutomationSession has separate semantic actions. No versioned recorder/portable input reproduction.
- **Remaining scope.** Opt-in record/replay in owned TestHost scope with data redaction and time metric. No global hooks. Record logical coordinates and allowed subset of IME.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#181](ISSUES-AUDIT.md#issue-181), [#64](ISSUES-AUDIT.md#issue-64), [#97](ISSUES-AUDIT.md#issue-97) · **Hard / soft dependents** — / —.
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, tooling/CI/.NET.
- **Testing.** Playback timing, redact allowed fields, different DPI, stale target/recycle and cancel, fixtures with synthetic data.
- **Shared components** [TEST](#kod-test), [INPUT](#kod-input), [IME](#kod-ime), [AUTO](#kod-auto). [Invoke-SelectiveTests.ps1](../../../scripts/Invoke-SelectiveTests.ps1) · [SkiaControlSurface.cs](../../../ModernFormsNext/SkiaControlSurface.cs) · [WindowBase.TextInput.cs](../../../ModernFormsNext/WindowBase.TextInput.cs) · [AutomationSession.cs](../../../ModernFormsNext.Automation/AutomationSession.cs)
- **Scope binding** [#61](ISSUES-AUDIT.md#issue-61), [#364](ISSUES-AUDIT.md#issue-364), [#403](ISSUES-AUDIT.md#issue-403), [#97](ISSUES-AUDIT.md#issue-97), [#440](ISSUES-AUDIT.md#issue-440), [#43](ISSUES-AUDIT.md#issue-43)Divergent diagnostic tree and runtime, Designer, and replay mutations. Read-only shared data. Design and runtime transactions within their boundaries, TestHost controls replay.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S07](MASTER-PLAN.md#s07)

#### Issue 440

**[[Designer / AI] Expose semantic design-document operations for agent-driven UI editing](https://github.com/ProGraMajster/ModernFormsNext/issues/440)**

- **S07 / S07-e · P1 · L** · partial · split into subsequent narrow PRs · milestone.
- **Code status.** DesignDocument has nodes/ID, validator, migration, undo and persistence transactions with generated code protection. No versioned command/query API agent.
- **Remaining scope.** First read-only inspect and preview the data. Then perform typed validated edits via Designer transactions with dry-run and explicit write consent, project scope, and no runtime bridge import.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#194](ISSUES-AUDIT.md#issue-194), [#64](ISSUES-AUDIT.md#issue-64) · **Hard / soft dependents** [#43](ISSUES-AUDIT.md#issue-43) / —.
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, tooling/CI/.NET.
- **Testing.** Atomicity/undo/redo, invalid ID/type, cancellation, idempotency, concurrency, C# roundtrip, and denial.
- **Shared components** [DES](#kod-des), [DIAG](#kod-diag), [TEST](#kod-test). [DesignDocumentSerializer.cs](../../../ModernFormsNext.Designing/Serialization/DesignDocumentSerializer.cs) · [AutomationSession.Queries.cs](../../../ModernFormsNext.Automation/AutomationSession.Queries.cs) · [Invoke-SelectiveTests.ps1](../../../scripts/Invoke-SelectiveTests.ps1)
- **History.** [PR #414](https://github.com/ProGraMajster/ModernFormsNext/pull/414) · [PR #553](https://github.com/ProGraMajster/ModernFormsNext/pull/553)
- **Scope binding** [#61](ISSUES-AUDIT.md#issue-61), [#364](ISSUES-AUDIT.md#issue-364), [#403](ISSUES-AUDIT.md#issue-403), [#97](ISSUES-AUDIT.md#issue-97), [#410](ISSUES-AUDIT.md#issue-410), [#43](ISSUES-AUDIT.md#issue-43)Divergent diagnostic tree and runtime, Designer, and replay mutations. Read-only shared data. Design and runtime transactions within their boundaries, TestHost controls replay.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S07](MASTER-PLAN.md#s07)

#### Issue 43

**[Add Hot Reload for ModernFormsNext UI and .mfdesign documents](https://github.com/ProGraMajster/ModernFormsNext/issues/43)**

- **S07 / S07-e · P2 · XL** · foundation · split into subsequent narrow PRs · milestone.
- **Code status.** Designer has .mfdesign/C# reverse sync, transactions, and reload design-time. There is no controlled transaction runtime Hot Reload UI.
- **Remaining scope.** Separate standard .NET Hot Reload from custom model changes. First safe compatible property patch, then structural patch, dirty/session/lifetime and restart fallback. Disabled by default.
- **Hard dependencies** [#440](ISSUES-AUDIT.md#issue-440) · **Gates** — · **Soft dependencies** [#194](ISSUES-AUDIT.md#issue-194), [#438](ISSUES-AUDIT.md#issue-438) · **Hard / soft dependents** — / —.
- **Regression risk** wysoki · **API impact** risk of behavior or ABI change · **Performance impact** wysoki · **Platforms** Windows, Android Experimental, tooling/CI/.NET.
- **Testing.** Live state preservation, user code preservation, focus/selection/IME, callback rollback, restrictive scope, Windows and Android separately.
- **Shared components** [DES](#kod-des), [CTRL](#kod-ctrl), [LAY](#kod-lay), [WIN](#kod-win). [DesignDocumentSerializer.cs](../../../ModernFormsNext.Designing/Serialization/DesignDocumentSerializer.cs) · [Control.cs](../../../ModernFormsNext/Control.cs) · [LayoutTransaction.cs](../../../ModernFormsNext/Layout/LayoutTransaction.cs) · [Application.cs](../../../ModernFormsNext/Application.cs)
- **Scope binding** [#61](ISSUES-AUDIT.md#issue-61), [#364](ISSUES-AUDIT.md#issue-364), [#403](ISSUES-AUDIT.md#issue-403), [#97](ISSUES-AUDIT.md#issue-97), [#440](ISSUES-AUDIT.md#issue-440), [#410](ISSUES-AUDIT.md#issue-410)Divergent diagnostic tree and runtime, Designer, and replay mutations. Read-only shared data. Design and runtime transactions within their boundaries, TestHost controls replay.
- **Parallel work.** Own scope after meeting hard conditions. [Path S07](MASTER-PLAN.md#s07)

#### Issue 486

**[Qualify the Designer LPAC policy before enabling executable previews](https://github.com/ProGraMajster/ModernFormsNext/issues/486)**

- **S07 / S07-f · P0 · XL** · partial · qualification · milestone.
- **Code status.** PR #485/#499/#510/#533 in history. Private worker and part of the evidence matrix exist. In the description #486 #533 appears as a draft on an old checkpoint, currently merged.
- **Remaining scope.** Complete matrix of approved OS/VS pair and go/no-go decision. Use existing protocol and controlled qualification on own environment. With incomplete evidence standard VSIX retains data preview.
- **Hard dependencies** [#44](ISSUES-AUDIT.md#issue-44) · **Gates** `designer-support-matrix` · **Soft dependencies** — · **Hard / soft dependents** [#40](ISSUES-AUDIT.md#issue-40) / —.
- **Regression risk** wysoki · **API impact** internal or qualification · **Performance impact** niski · **Platforms** Windows · hardware/dedicated environment.
- **Testing.** Isolated IDE profile, legal canary, measure resource limits, teardown and recovery, record package/environment identity.
- **Shared components** [DES](#kod-des), [ISO](#kod-iso), [SDK](#kod-sdk). [DesignDocumentSerializer.cs](../../../ModernFormsNext.Designing/Serialization/DesignDocumentSerializer.cs) · [ModernFormsNext.DesignerPreviewWorker.csproj](../../../ModernFormsNext.DesignerPreviewWorker/ModernFormsNext.DesignerPreviewWorker.csproj) · [global.json](../../../global.json)
- **History.** [PR #485](https://github.com/ProGraMajster/ModernFormsNext/pull/485) · [PR #499](https://github.com/ProGraMajster/ModernFormsNext/pull/499) · [PR #510](https://github.com/ProGraMajster/ModernFormsNext/pull/510) · [PR #533](https://github.com/ProGraMajster/ModernFormsNext/pull/533)
- **Relacje GitHub.** Rodzic [#40](https://github.com/ProGraMajster/ModernFormsNext/issues/40). Podzadania —.
- **Scope binding** [#40](ISSUES-AUDIT.md#issue-40), [#44](ISSUES-AUDIT.md#issue-44), [#555](ISSUES-AUDIT.md#issue-555)VSIX installability, parser, and execution may be considered the same qualification. Separate matrices, #40 waits for #486. #555 concerns the standard parser.
- **Parallel work.** Own scope after meeting hard conditions. [Path S07](MASTER-PLAN.md#s07)

#### Issue 40

**[Add safe design-time execution and control isolation](https://github.com/ProGraMajster/ModernFormsNext/issues/40)**

- **S07 / S07-f · P0 · L** · partial · qualification · milestone.
- **Code status.** Standard data Designer and separate process with placeholders are released. The opt-in worker is behind the qualification gate; its standard VSIX does not include it.
- **Remaining scope.** After #486, evaluate product approval for execution and error fallback. Close end-to-end owner/session/save and data protection. Scope decisions deviate from standard data Designer #535.
- **Hard dependencies** [#486](ISSUES-AUDIT.md#issue-486) · **Gates** `designer-support-matrix` · **Soft dependencies** [#44](ISSUES-AUDIT.md#issue-44) · **Hard / soft dependents** — / —.
- **Regression risk** wysoki · **API impact** risk of behavior or ABI change · **Performance impact** niski · **Platforms** Windows · hardware/dedicated environment.
- **Testing.** Supported IDE/SDK, approval/revoke, stage exceptions, recovery, forced termination, and normal file opening.
- **Shared components** [DES](#kod-des), [ISO](#kod-iso). [DesignDocumentSerializer.cs](../../../ModernFormsNext.Designing/Serialization/DesignDocumentSerializer.cs) · [ModernFormsNext.DesignerPreviewWorker.csproj](../../../ModernFormsNext.DesignerPreviewWorker/ModernFormsNext.DesignerPreviewWorker.csproj)
- **History.** [PR #468](https://github.com/ProGraMajster/ModernFormsNext/pull/468) · [PR #485](https://github.com/ProGraMajster/ModernFormsNext/pull/485) · [PR #499](https://github.com/ProGraMajster/ModernFormsNext/pull/499) · [PR #510](https://github.com/ProGraMajster/ModernFormsNext/pull/510) · [PR #533](https://github.com/ProGraMajster/ModernFormsNext/pull/533)
- **Relacje GitHub.** Rodzic —. Podzadania [#486](https://github.com/ProGraMajster/ModernFormsNext/issues/486).
- **Scope binding** [#486](ISSUES-AUDIT.md#issue-486), [#44](ISSUES-AUDIT.md#issue-44), [#555](ISSUES-AUDIT.md#issue-555)VSIX installability, parser, and execution may be considered the same qualification. Separate matrices, #40 waits for #486. #555 concerns the standard parser.
- **Parallel work.** Own scope after meeting hard conditions. [Path S07](MASTER-PLAN.md#s07)

#### Issue 555

**[[Designer] Qualify C# 15 syntax in the standard data Designer](https://github.com/ProGraMajster/ModernFormsNext/issues/555)**

- **S07 / S07-g · P2 · L** · partial · qualification · outside milestone.
- **Code status.** SDK 11 handled union example, Roslyn 4.14.0 in standard Designer rejected it also in Preview.
- **Remaining scope.** Evaluate compatible Roslyn version and protected reverse sync paths, event binding and generation. Qualify independently of #336 and #486.
- **Hard dependencies** [#435](ISSUES-AUDIT.md#issue-435) · **Gates** — · **Soft dependencies** [#44](ISSUES-AUDIT.md#issue-44) · **Hard / soft dependents** — / —.
- **Regression risk** wysoki · **API impact** internal or qualification · **Performance impact** average · **Platforms** Windows, tooling/CI/.NET · hardware/dedicated environment.
- **Testing.** .NET 10 and 11 project, Roslyn, read/rewrite in Integrated and Separate, clear diagnostics and preserved source.
- **Shared components** [DES](#kod-des), [SDK](#kod-sdk). [DesignDocumentSerializer.cs](../../../ModernFormsNext.Designing/Serialization/DesignDocumentSerializer.cs) · [global.json](../../../global.json)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Own scope after meeting hard conditions. [Path S07](MASTER-PLAN.md#s07)

### S08 · Data visualization and diagrams

#### Issue 188

**[Add reusable custom drawing surface API](https://github.com/ProGraMajster/ModernFormsNext/issues/188)**

- **S08 / S08-a · P1 · M** · foundation · implement incrementally · milestone.
- **Code status.** Stable OnPaint/PaintEventArgs, geometry and native scopes exist. No public lightweight DrawingView directing this contract.
- **Remaining scope.** Thin adapter without second renderer tree, logical coordinates, scoped canvas, clipping and passing input/a11y. Does not require #46.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#419](ISSUES-AUDIT.md#issue-419), [#194](ISSUES-AUDIT.md#issue-194) · **Hard / soft dependents** [#16](ISSUES-AUDIT.md#issue-16) / [#229](ISSUES-AUDIT.md#issue-229), [#235](ISSUES-AUDIT.md#issue-235), [#281](ISSUES-AUDIT.md#issue-281), [#289](ISSUES-AUDIT.md#issue-289), [#296](ISSUES-AUDIT.md#issue-296), [#297](ISSUES-AUDIT.md#issue-297).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Dispose resources, repaint/damage, DPI transform, snapshot, embed and input.
- **Shared components** [RENDER](#kod-render), [INPUT](#kod-input), [ACC](#kod-acc), [FRAME](#kod-frame). [RenderManager.cs](../../../ModernFormsNext/Renderers/RenderManager.cs) · [SkiaControlSurface.cs](../../../ModernFormsNext/SkiaControlSurface.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs) · [IRenderFrame.cs](../../../ModernFormsNext/Rendering/IRenderFrame.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S08](MASTER-PLAN.md#s08)

#### Issue 16

**[Add charts, diagrams and data visualization](https://github.com/ProGraMajster/ModernFormsNext/issues/16)**

- **S08 / S08-b · P2 · XL** · foundation · split into subsequent narrow PRs · milestone.
- **Code status.** Shape/path, Brush, ThemeManager, and scheduler are already available. There is no chart module or diagram layout. The issue must simultaneously have the 2.0.0 and 2.2.0 labels.
- **Remaining scope.** Shared model, data, series, scales, and geometry. In order: Line/Area, Bar/Column, and Pie/Donut. Legend, tooltip, selection, themes, animation, text, and keyboard reachability. Next: diagram primitives, connectors, advanced visualizations, and export. Version-to-version scope is agreed upon by the owner.
- **Hard dependencies** [#188](ISSUES-AUDIT.md#issue-188) · **Gates** — · **Soft dependencies** [#179](ISSUES-AUDIT.md#issue-179), [#337](ISSUES-AUDIT.md#issue-337), [#378](ISSUES-AUDIT.md#issue-378) · **Hard / soft dependents** — / [#281](ISSUES-AUDIT.md#issue-281), [#296](ISSUES-AUDIT.md#issue-296).
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** Axes and scales, zero/negative/missing data, decimation, time/memory for large series, animations with motion reduction, themes, accessibility, Windows/Android tests, demo, export, and optional package compatibility.
- **Shared components** [RENDER](#kod-render), [ANIM](#kod-anim), [THEME](#kod-theme), [ACC](#kod-acc). [RenderManager.cs](../../../ModernFormsNext/Renderers/RenderManager.cs) · [AnimationScheduler.cs](../../../ModernFormsNext/Animations/AnimationScheduler.cs) · [ControlStyle.cs](../../../ModernFormsNext/ControlStyle.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Own scope after meeting hard conditions. [Path S08](MASTER-PLAN.md#s08)

#### Issue 281

**[[CurveEditor] Add interactive 2D curve/transfer-function editor with optional histogram](https://github.com/ProGraMajster/ModernFormsNext/issues/281)**

- **S08 / S08-d · P3 · L** · foundation · implement incrementally · milestone.
- **Code status.** Path handles segments and Designer has geometry editing overlay. No domain-specific curve/histogram points for runtime editing.
- **Remaining scope.** Curve model and constrained input before paint. Share transform and axis primitives, but do not depend on the entire chart module or Designer session.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#188](ISSUES-AUDIT.md#issue-188), [#181](ISSUES-AUDIT.md#issue-181), [#16](ISSUES-AUDIT.md#issue-16) · **Hard / soft dependents** — / —.
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** Ordered knots, clamping/interpolation, keyboard and touch, snapping/DPI, fast dragging with large histogram.
- **Shared components** [RENDER](#kod-render), [INPUT](#kod-input), [ACC](#kod-acc). [RenderManager.cs](../../../ModernFormsNext/Renderers/RenderManager.cs) · [SkiaControlSurface.cs](../../../ModernFormsNext/SkiaControlSurface.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S08](MASTER-PLAN.md#s08)

#### Issue 296

**[[CalendarHeatmap] Add GitHub-style daily activity heatmap control](https://github.com/ProGraMajster/ModernFormsNext/issues/296)**

- **S08 / S08-d · P3 · M** · foundation · implement incrementally · milestone.
- **Code status.** DateTimePickerCalendar provides date primitives and semantic navigation. Currently does not model a yearly intensity grid.
- **Remaining scope.** DateOnly and calendar body as model. Shared palette/legend and semantic navigation. Aggregation remains on the client side.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#188](ISSUES-AUDIT.md#issue-188), [#16](ISSUES-AUDIT.md#issue-16), [#14](ISSUES-AUDIT.md#issue-14) · **Hard / soft dependents** — / —.
- **Regression risk** average · **API impact** addytywne opt-in · **Performance impact** average · **Platforms** Windows, Android Experimental.
- **Testing.** Leap year and localized week start, density, DayOnly semantics, high contrast, no-data and keyboard.
- **Shared components** [RENDER](#kod-render), [THEME](#kod-theme), [ACC](#kod-acc), [NUM](#kod-num). [RenderManager.cs](../../../ModernFormsNext/Renderers/RenderManager.cs) · [ControlStyle.cs](../../../ModernFormsNext/ControlStyle.cs) · [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs) · [NumericUpDown.cs](../../../ModernFormsNext/NumericUpDown.cs)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S08](MASTER-PLAN.md#s08)

#### Issue 297

**[[TimelineScrubber] Add reusable seekable timeline with markers and range selection](https://github.com/ProGraMajster/ModernFormsNext/issues/297)**

- **S08 / S08-d · P3 · L** · foundation · implement incrementally · milestone.
- **Code status.** TrackBar has range and input events, and separate Media is a skeleton without playback. No TimeSpan, marker/range and seek UI.
- **Remaining scope.** Neutral time API, separate drag preview/seek commit. Optionally share #229 geometry, no dependency on media pipeline.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#188](ISSUES-AUDIT.md#issue-188), [#229](ISSUES-AUDIT.md#issue-229), [#181](ISSUES-AUDIT.md#issue-181) · **Hard / soft dependents** — / —.
- **Regression risk** wysoki · **API impact** addytywne opt-in · **Performance impact** wysoki · **Platforms** Windows, Android Experimental.
- **Testing.** 0/long durations, marker overlap, keyboard/drag cancel and reduce motion, fake media consumer.
- **Shared components** [NUM](#kod-num), [RENDER](#kod-render), [INPUT](#kod-input), [EXTMEDIA](#kod-extmedia). [NumericUpDown.cs](../../../ModernFormsNext/NumericUpDown.cs) · [RenderManager.cs](../../../ModernFormsNext/Renderers/RenderManager.cs) · [SkiaControlSurface.cs](../../../ModernFormsNext/SkiaControlSurface.cs) · [ModernFormsNext.Media](https://github.com/ProGraMajster/ModernFormsNext.Media/tree/b1eac321cfe0d3853163309d330258c584edda2f/src)
- **Scope binding** [#229](ISSUES-AUDIT.md#issue-229)Progress history and scrubber may duplicate the axis and markers. Common time conversion with different read and seek contracts.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S08](MASTER-PLAN.md#s08)

### S09 · Aggregate Android qualification and release decision

#### Issue 537

**[Qualify CJK IMEs, candidate placement and additional keyboard layouts](https://github.com/ProGraMajster/ModernFormsNext/issues/537)**

- **S09 / S09-a · P1 · M** · partial · qualification · outside milestone.
- **Code status.** Existing Windows IMM32/HWND, InputConnection tests and real Gboard Latin on NX769J. No evidence for CJK on both platforms.
- **Remaining scope.** Separate CJK composition, candidates, commit/cancel, focus, caret and DPI. Additional Windows layout. Android hardware shortcuts covers #109.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#109](ISSUES-AUDIT.md#issue-109), [#337](ISSUES-AUDIT.md#issue-337) · **Hard / soft dependents** — / —.
- **Regression risk** wysoki · **API impact** internal or qualification · **Performance impact** average · **Platforms** Windows, Android Experimental · hardware/dedicated environment.
- **Testing.** Windows and Android with physical system and selected CJK IME implementation. TextBox, RichTextBox and MarkdownEditor. Record device/OS/IME and result with constraints.
- **Shared components** [IME](#kod-ime), [INPUT](#kod-input), [DOC](#kod-doc). [WindowBase.TextInput.cs](../../../ModernFormsNext/WindowBase.TextInput.cs) · [SkiaControlSurface.cs](../../../ModernFormsNext/SkiaControlSurface.cs) · [RichTextBox.cs](../../../ModernFormsNext/RichTextBox.cs)
- **History.** [PR #539](https://github.com/ProGraMajster/ModernFormsNext/pull/539)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S09](MASTER-PLAN.md#s09)

#### Issue 538

**[Qualify Android high refresh and extended physical-device behavior](https://github.com/ProGraMajster/ModernFormsNext/issues/538)**

- **S09 / S09-a · P1 · L** · partial · qualification · outside milestone.
- **Code status.** NX769J passed earlier attempt of 90 s and 36 recreation cycles. Two attempts showed active 60 Hz despite selecting 120 Hz mode. Previous MotionEvent were injected.
- **Remaining scope.** Actual 90 and 120 Hz during movement, second model/OS, multi-touch with physical fingers and soak lifecycle/memory/temperature. Link traces to #454 and GPU backend.
- **Hard dependencies** — · **Gates** — · **Soft dependencies** [#454](ISSUES-AUDIT.md#issue-454), [#46](ISSUES-AUDIT.md#issue-46), [#338](ISSUES-AUDIT.md#issue-338) · **Hard / soft dependents** — / —.
- **Regression risk** wysoki · **API impact** internal or qualification · **Performance impact** wysoki · **Platforms** Windows, Android Experimental · hardware/dedicated environment.
- **Testing.** Physical devices, active refresh, frame intervals and CPU paint, PSS, power, thermal and resource release. Emulator and synthetic input report separately.
- **Shared components** [PERF](#kod-perf), [INPUT](#kod-input), [FRAME](#kod-frame), [SERV](#kod-serv). [PerformanceProfiler.cs](../../../ModernFormsNext/Diagnostics/PerformanceProfiler.cs) · [SkiaControlSurface.cs](../../../ModernFormsNext/SkiaControlSurface.cs) · [IRenderFrame.cs](../../../ModernFormsNext/Rendering/IRenderFrame.cs) · [Screens.cs](../../../ModernFormsNext.WindowKit/Screens.cs)
- **History.** [PR #539](https://github.com/ProGraMajster/ModernFormsNext/pull/539)
- **Conflicts.** No additional scope conflict in the studied database.
- **Parallel work.** Independent cross-section after reviewing own soft dependencies. [Path S09](MASTER-PLAN.md#s09)

## Related items outside milestone

The list shows items influencing technical decisions. Textual references and timeline per issue are recorded in `relatedIssueNumbers` in JSON.

| Issue | Status | Impact on plan |
| --- | --- | --- |
| [#12](https://github.com/ProGraMajster/ModernFormsNext/issues/12) Add pages, navigation and AppShell | closed | Completed Page/AppShell navigation. #21 and #267 do not require new application navigation. |
| [#13](https://github.com/ProGraMajster/ModernFormsNext/issues/13) Add collection and utility controls | closed | CollectionView, Carousel, Refresh and SearchBar are present. Link new features to their sources. |
| [#55](https://github.com/ProGraMajster/ModernFormsNext/issues/55) Add reusable virtualization and item recycling infrastructure | closed | Implemented metrics, recycling and logical identifiers. Share in #179, #353 and #454. |
| [#60](https://github.com/ProGraMajster/ModernFormsNext/issues/60) Add native view hosting abstraction for platform controls | closed | Canonical host of native views. Remains a requirement for architecture WebView and future Media. |
| [#62](https://github.com/ProGraMajster/ModernFormsNext/issues/62) Add IME and advanced text input composition infrastructure | closed | Common clients and IME lifecycle, Windows IMM32 and Android InputConnection. Font fallback separately. |
| [#69](https://github.com/ProGraMajster/ModernFormsNext/issues/69) Establish Android device, performance, and reliability validation matrix | closed | Historical physical matrix has limited validity. Devices for new declarations in #454 and #109 separately. |
| [#72](https://github.com/ProGraMajster/ModernFormsNext/issues/72) Complete the Android application and windowing host | closed | Android Form/modal/popup host. Limits scope of multi-window and floating docking. |
| [#77](https://github.com/ProGraMajster/ModernFormsNext/issues/77) Add Android system appearance provider and automatic theme reapplication | closed | Android theme appearance adapter. Use the same ThemeManager in #45. |
| [#168](https://github.com/ProGraMajster/ModernFormsNext/issues/168) Investigate intermittent allocations in the profiler recording-only regression test | open | Maintain existing threshold 0 B and trace historical deviations. New regression requires analysis. |
| [#170](https://github.com/ProGraMajster/ModernFormsNext/issues/170) Extract rendering backend abstraction with software renderer | closed | Closed software renderer within scope #46. No basis for acceleration promise. |
| [#180](https://github.com/ProGraMajster/ModernFormsNext/issues/180) Investigate ControlTemplate and templated-control architecture | open | Project ControlTemplate for control composition. DataTemplate #179 has separate data and recycling. |
| [#184](https://github.com/ProGraMajster/ModernFormsNext/issues/184) Add framework permission-request abstraction | open | Description of new permissions API requires comparison with existing public facade and Android backend. |
| [#192](https://github.com/ProGraMajster/ModernFormsNext/issues/192) Add official ModernFormsNext.Toolkit package/repository strategy | open | Open strategy for optional Toolkit, coordinate packages instead of duplication. |
| [#193](https://github.com/ProGraMajster/ModernFormsNext/issues/193) Add official ModernFormsNext.Toolkit package/repository strategy | closed | Historical duplicate Toolkit strategy, closed by GitHub as duplicate. |
| [#202](https://github.com/ProGraMajster/ModernFormsNext/issues/202) Integrate reusable ItemsControl and virtualized ListView runtime | closed | ListView retains legacy mode, and opt-in ItemsControl was delivered. Example reuse. |
| [#203](https://github.com/ProGraMajster/ModernFormsNext/issues/203) Certify shared virtualization in Designer and native Windows Android hosts | closed | Designer qualification and native virtualization, evidence within bounds of past tests. |
| [#249](https://github.com/ProGraMajster/ModernFormsNext/issues/249) [ComboBox] Add optional editable search and filtered dropdown mode | open | Searchable single-select and text. #354 shares provider, #279 remains multi-select. |
| [#252](https://github.com/ProGraMajster/ModernFormsNext/issues/252) [TrackBar] Add optional dual-thumb value range selection | open | Range selection, sharing of basic ranges. Target label without milestone. |
| [#253](https://github.com/ProGraMajster/ModernFormsNext/issues/253) [SplitContainer] Add collapsible panels and restore previous splitter position | open | Collapse SplitContainer, potential shared focus/lifetime with #21/#282. |
| [#258](https://github.com/ProGraMajster/ModernFormsNext/issues/258) [TreeView] Add three-state checkbox selection and propagation policies | open | TreeView check propagation has a logical model independent of layout and implementation in #353. |
| [#259](https://github.com/ProGraMajster/ModernFormsNext/issues/259) [GroupBox] Add optional collapsible content with safe focus and layout restoration | open | Single collapse in GroupBox, shares reentry/restore with #282, other aggregation APIs. |
| [#260](https://github.com/ProGraMajster/ModernFormsNext/issues/260) [ScrollBar] Add optional annotation markers and navigation | open | Scrollbar annotations, int viewport and a separate range relative to #401. |
| [#263](https://github.com/ProGraMajster/ModernFormsNext/issues/263) [DateRangePicker] Add start/end date selection control using existing calendar infrastructure | open | DateRangePicker based on an existing calendar, optional location consumer #14. |
| [#265](https://github.com/ProGraMajster/ModernFormsNext/issues/265) [TokenBox] Add multi-token TagInput with optional suggestions and validation | open | TokenBox with its own entries, sharing provider and popup, different contract from #279. |
| [#346](https://github.com/ProGraMajster/ModernFormsNext/issues/346) [Scrolling] Add viewport scroll anchoring for dynamic content | open | General anchor for dynamic content. ItemsControl has a local anchor under the scope of this code. |
| [#456](https://github.com/ProGraMajster/ModernFormsNext/issues/456) [Controls] Add general-purpose ContentStatePresenter for Content, Loading, Empty and Error | open | General loading/empty/error presenter. #234 focuses on skeleton visuals. |
| [#457](https://github.com/ProGraMajster/ModernFormsNext/issues/457) [Scrolling] Add reusable opt-in sticky/pinned header behavior for scrollable viewports | open | Sticky viewport/header should receive state from a single committed viewport. |
| [#494](https://github.com/ProGraMajster/ModernFormsNext/issues/494) [Overlay] Add reusable ContentDialog and adaptive BottomSheet using existing popup/modal hosts | open | ContentDialog/BottomSheet on existing owner, popup and lifecycle. Coordination of #378. |
| [#502](https://github.com/ProGraMajster/ModernFormsNext/issues/502) [DataGridView] Expose reliable data-source application and binding-settled notifications | open | Events of stabilized data-source, shared generation with #341 and #251. |
| [#503](https://github.com/ProGraMajster/ModernFormsNext/issues/503) [DataGridView] Add stable opt-in multi-column sorting with ordered descriptors | open | Multi-column sort and stable logical/source row mapping. Shared contract with #250/#251. |
| [#508](https://github.com/ProGraMajster/ModernFormsNext/issues/508) [Threading] Add optional Control-scoped InvokeAsync/PostAsync convenience and lifetime-safe dispatcher calls | open | Related to lifetime dispatcher and stale result. Runtime does not require a second service container. |
| [#511](https://github.com/ProGraMajster/ModernFormsNext/issues/511) [Text Input] Add opt-in IdleTextChanged and debounced text snapshot for editors | open | Debouncing input from #354 does not need a separate queue for the same text snapshot. |
| [#515](https://github.com/ProGraMajster/ModernFormsNext/issues/515) [RichTextBox] Support genuine paragraph-level Justified alignment and RTF round-trip | open | Justified in RichTextBox coordinate with paragraphs/RTF #86 and shaping #337. |
| [#516](https://github.com/ProGraMajster/ModernFormsNext/issues/516) [DataGridView] Add optional true VirtualMode for on-demand row/cell data without row materialization | open | True VirtualMode grid requires shared view/source mapping. Does not burden MVP by moving the entire grid. |
| [#524](https://github.com/ProGraMajster/ModernFormsNext/issues/524) [Accessibility][Platform] Respect system reduced-motion and animation-scale preferences | open | Use existing reduce motion, define broader behavior cases after settings change. |
| [#535](https://github.com/ProGraMajster/ModernFormsNext/issues/535) Qualify the standard data Designer for ModernFormsNext 1.12.0 | closed | Standard Designer release of 1.12.0. #40/#486 concerns a different execution scope. |
| [#543](https://github.com/ProGraMajster/ModernFormsNext/issues/543) [Windows tests] Investigate intermittent BrushMorph source pixel read in Debug | open | Historical sampling error of BrushMorph remains an observation for renderer change. |
| [#551](https://github.com/ProGraMajster/ModernFormsNext/issues/551) Investigate intermittent Designer snapshot cleanup timeout in Release CI | open | Intermittent Designer snapshot cleanup. Preserve exact head and independent evidence at CI. |

## Proposals to supplement foundations

Drafts of criteria and responsibility areas are for review before creating an issue or changing the existing scope.

### GAP-01 · Repeatable contract for performance tests and metadata

Start as a subtask of #114. Add an issue if an independent owner of artifacts is needed. Fixed scenarios, revision, hardware, DPI/Hz, Skia/RID. Raw trace and separate paint/present; warmup, comparable percentiles, and regression criteria after measurement. [#58](ISSUES-AUDIT.md#issue-58), [#114](ISSUES-AUDIT.md#issue-114), [#419](ISSUES-AUDIT.md#issue-419), [#338](ISSUES-AUDIT.md#issue-338), [#454](ISSUES-AUDIT.md#issue-454)

### GAP-02 · Viewport transaction: source, anchor, and completion

Append to #453 and coordinate with #346. Full #346 does not block the first gesture. Layout order → extent → anchor → committed offset → reveal/focus. Interrupt on detach, stale source, nested owner, and stable ID. [#346](https://github.com/ProGraMajster/ModernFormsNext/issues/346), [#453](ISSUES-AUDIT.md#issue-453), [#452](ISSUES-AUDIT.md#issue-452), [#353](ISSUES-AUDIT.md#issue-353), [#402](ISSUES-AUDIT.md#issue-402)

### GAP-03 · Kontrakt projekcji i geometrii gridu

Short design PR before features. Separate issue only if the existing scope does not cover it. Stable row/column IDs, view↔source mapping, and one layout snapshot for paint/edit/hit-test/UIA. Cover freeze, schema change, and external source. [#250](ISSUES-AUDIT.md#issue-250), [#251](ISSUES-AUDIT.md#issue-251), [#351](ISSUES-AUDIT.md#issue-351), [#503](https://github.com/ProGraMajster/ModernFormsNext/issues/503), [#516](https://github.com/ProGraMajster/ModernFormsNext/issues/516)

### GAP-04 · Maintained evidence matrix for branch 2.0.0

In existing release qualification, to be agreed upon before version freeze. CI and package identifier, OS, IDE/SDK, backend/driver/refresh, manual result, and unavailable. Applies to review of disabled features, GPU, and opt-in preview. [#44](ISSUES-AUDIT.md#issue-44), [#336](ISSUES-AUDIT.md#issue-336), [#419](ISSUES-AUDIT.md#issue-419), [#454](ISSUES-AUDIT.md#issue-454), [#486](ISSUES-AUDIT.md#issue-486)


## Code and test index

### Kod SDK

SDK, TFM, NuGet i CI. [global.json](../../../global.json) · [Directory.Build.props](../../../Directory.Build.props) · [dotnet.yml](../../../.github/workflows/dotnet.yml) · [dotnet-compatibility.md](../../../docs/development/dotnet-compatibility.md) · [README.md](../../../ModernFormsNext.Templates/README.md) · [ModernFormsNext.csproj](../../../ModernFormsNext/ModernFormsNext.csproj)

### Kod TEST

VSTest, headless host, and controlled input. [Invoke-SelectiveTests.ps1](../../../scripts/Invoke-SelectiveTests.ps1) · [selective-testing.md](../../../docs/development/selective-testing.md) · [ModernFormsTestHost.cs](../../../ModernFormsNext.Testing/ModernFormsTestHost.cs) · [ModernFormsTestHostTests.cs](../../../ModernFormsNext.Testing.Tests/ModernFormsTestHostTests.cs) · [testhost.md](../../../docs/testing/testhost.md)

### Kod FRAME

software backend, scoped frame, and presentation. [IRenderFrame.cs](../../../ModernFormsNext/Rendering/IRenderFrame.cs) · [SoftwareRenderingBackend.cs](../../../ModernFormsNext/Rendering/SoftwareRenderingBackend.cs) · [IWindowRenderSurface.cs](../../../ModernFormsNext/Rendering/IWindowRenderSurface.cs) · [WindowBase.cs](../../../ModernFormsNext/WindowBase.cs) · [rendering-backends.md](../../../docs/architecture/rendering-backends.md)

### Kod PERF

profiling and performance scenarios. [PerformanceProfiler.cs](../../../ModernFormsNext/Diagnostics/PerformanceProfiler.cs) · [PerformanceProfilerTests.cs](../../../ModernFormsNext.Tests/PerformanceProfilerTests.cs) · [performance-diagnostics.md](../../../docs/performance-diagnostics.md) · [ControlGallery.csproj](../../../samples/ControlGallery/ControlGallery.csproj)

### Kod ANIM

shared scheduling, render effects, and motion reduction. [AnimationScheduler.cs](../../../ModernFormsNext/Animations/AnimationScheduler.cs) · [AnimationScheduler.Lifecycle.cs](../../../ModernFormsNext/Animations/AnimationScheduler.Lifecycle.cs) · [AndroidChoreographerAnimationFrameSource.cs](../../../ModernFormsNext.WindowKit.Backend.Android/Platform/Animation/AndroidChoreographerAnimationFrameSource.cs) · [ADR-UI-Animation-Scheduler.md](../../../docs/architecture/decisions/ADR-UI-Animation-Scheduler.md)

### Kod RENDER

paint primitives, renderers, geometry, and corruption. [RenderManager.cs](../../../ModernFormsNext/Renderers/RenderManager.cs) · [Control.RenderingDamage.cs](../../../ModernFormsNext/Control.RenderingDamage.cs) · [Shape.cs](../../../ModernFormsNext/Shape.cs) · [Path.cs](../../../ModernFormsNext/Path.cs) · [shapes-and-vector-geometry.md](../../../docs/shapes-and-vector-geometry.md)

### Kod TEXT

fonts, metrics, shaping, and typography. [FontResolutionDiagnostics.cs](../../../ModernFormsNext/FontResolutionDiagnostics.cs) · [SkiaTextExtensions.cs](../../../ModernFormsNext/Extensions/SkiaTextExtensions.cs) · [Font.cs](../../../ModernFormsNext/Font.cs) · [shadows-and-typography.md](../../../docs/shadows-and-typography.md)

### Kod THEME

themes, ControlStyle, and platform preferences. [ControlStyle.cs](../../../ModernFormsNext/ControlStyle.cs) · [ThemeManager.cs](../../../ModernFormsNext/Theming/ThemeManager.cs) · [ThemeApplyContracts.cs](../../../ModernFormsNext/Theming/ThemeApplyContracts.cs) · [ADR-Theme-System.md](../../../docs/architecture/decisions/ADR-Theme-System.md)

### Kod RES

resource scope and recommended values. [Control.Resources.cs](../../../ModernFormsNext/Control.Resources.cs) · [WindowBase.Resources.cs](../../../ModernFormsNext/WindowBase.Resources.cs) · [dynamic-resources.md](../../../docs/dynamic-resources.md) · [ADR-Dynamic-Resources.md](../../../docs/architecture/decisions/ADR-Dynamic-Resources.md)

### Kod STATE

PropertyStore, Visual States, and presentation styles. [PropertyStore.cs](../../../ModernFormsNext/Layout/PropertyStore.cs) · [Control.VisualStates.cs](../../../ModernFormsNext/Control.VisualStates.cs) · [VisualState.cs](../../../ModernFormsNext/Animations/VisualState.cs) · [layout-aware-visual-state-metrics.md](../../../docs/architecture/layout-aware-visual-state-metrics.md)

### Kod LAY

transactions, UI layout, and animated bounds. [LayoutTransaction.cs](../../../ModernFormsNext/Layout/LayoutTransaction.cs) · [FlowLayoutPanel.cs](../../../ModernFormsNext/FlowLayoutPanel.cs) · [TableLayoutPanel.cs](../../../ModernFormsNext/TableLayoutPanel.cs) · [right-to-left-layout.md](../../../docs/right-to-left-layout.md) · [designer-runtime-layout-parity.md](../../../docs/architecture/designer-runtime-layout-parity.md)

### Kod CTRL

control tree, parent/child, and lifecycle rules. [Control.cs](../../../ModernFormsNext/Control.cs) · [ControlCollection.cs](../../../ModernFormsNext/ControlCollection.cs) · [ControlAdapter.cs](../../../ModernFormsNext/ControlAdapter.cs) · [architecture.md](../../../docs/architecture.md)

### Kod BIND

binding, conversion, currency, and validation. [Binding.cs](../../../ModernFormsNext/DataBinding/Binding.cs) · [BindingContext.cs](../../../ModernFormsNext/DataBinding/BindingContext.cs) · [CurrencyManager.cs](../../../ModernFormsNext/DataBinding/CurrencyManager.cs) · [WindowBase.Validation.cs](../../../ModernFormsNext/WindowBase.Validation.cs) · [data-binding.md](../../../docs/data-binding.md)

### Kod ITEM

ItemsControl, recycling, logical identity, and metrics. [ItemsControl.Layout.cs](../../../ModernFormsNext/ItemsControl.Layout.cs) · [ItemContainerGenerator.cs](../../../ModernFormsNext/Virtualization/ItemContainerGenerator.cs) · [IItemContainerFactory.cs](../../../ModernFormsNext/Virtualization/IItemContainerFactory.cs) · [CollectionView.cs](../../../ModernFormsNext/CollectionView.cs) · [virtualization.md](../../../docs/virtualization.md)

### Kod INPUT

canonical pointer/wheel routing and backends. [SkiaControlSurface.cs](../../../ModernFormsNext/SkiaControlSurface.cs) · [RawPointerEventArgs.cs](../../../ModernFormsNext.WindowKit/RawPointerEventArgs.cs) · [WindowImpl.AppWndProc.cs](../../../ModernFormsNext.WindowKit.Backend.Windows/Avalonia.Win32/WindowImpl.AppWndProc.cs) · [AndroidSkiaHostView.Keyboard.cs](../../../ModernFormsNext.WindowKit.Backend.Android/Platform/Rendering/AndroidSkiaHostView.Keyboard.cs)

### Kod IME

shared text composition and backends. [WindowBase.TextInput.cs](../../../ModernFormsNext/WindowBase.TextInput.cs) · [Imm32TextInputMethod.cs](../../../ModernFormsNext.WindowKit.Backend.Windows/Input/Imm32TextInputMethod.cs) · [AndroidSkiaHostView.InputConnection.cs](../../../ModernFormsNext.WindowKit.Backend.Android/Platform/Rendering/AndroidSkiaHostView.InputConnection.cs) · [text-input.md](../../../docs/text-input.md) · [android-hardware-input.md](../../../docs/android-hardware-input.md)

### Kod SCROLL

canonical offset, gestures, reveal, axes, and scrollbars. [ScrollableControl.cs](../../../ModernFormsNext/ScrollableControl.cs) · [ScrollableControl.Touch.cs](../../../ModernFormsNext/ScrollableControl.Touch.cs) · [ScrollBar.cs](../../../ModernFormsNext/ScrollBar.cs) · [CarouselView.cs](../../../ModernFormsNext/CarouselView.cs) · [scroll-events.md](../../../docs/development/scroll-events.md)

### Kod CMD

commands and key resolution. [CommandRouting.cs](../../../ModernFormsNext/DataBinding/CommandRouting.cs) · [InputBindingResolver.cs](../../../ModernFormsNext/DataBinding/InputBindingResolver.cs) · [WindowBase.InputBindings.cs](../../../ModernFormsNext/WindowBase.InputBindings.cs) · [commands.md](../../../docs/commands.md)

### Kod SERV

registry, lifecycle, WindowKit, and permissions. [Screens.cs](../../../ModernFormsNext.WindowKit/Screens.cs) · [UnsupportedPlatformServices.cs](../../../ModernFormsNext.WindowKit/Platform/Services/UnsupportedPlatformServices.cs) · [AndroidPermissionService.cs](../../../ModernFormsNext.WindowKit.Backend.Android/Platform/Permissions/AndroidPermissionService.cs) · [IWindowInsetsProvider.cs](../../../ModernFormsNext.WindowKit/Platform/IWindowInsetsProvider.cs) · [Win32PlatformSettings.cs](../../../ModernFormsNext.WindowKit.Backend.Windows/Avalonia.Win32/Win32PlatformSettings.cs) · [platform-specific-features.md](../../../docs/platform-specific-features.md)

### Kod CLIP

clipboard, data transfer, and native OLE. [Clipboard.cs](../../../ModernFormsNext/Clipboard.cs) · [IDataObject.cs](../../../ModernFormsNext.WindowKit/IDataObject.cs) · [OleDataObject.cs](../../../ModernFormsNext.WindowKit.Backend.Windows/Avalonia.Win32/OleDataObject.cs) · [WindowsClipboardService.cs](../../../ModernFormsNext.WindowKit.Backend.Windows/WindowsClipboardService.cs)

### Kod WIN

Application, form, and window lifecycle. [Application.cs](../../../ModernFormsNext/Application.cs) · [Form.cs](../../../ModernFormsNext/Form.cs) · [WindowBase.Lifecycle.cs](../../../ModernFormsNext/WindowBase.Lifecycle.cs) · [application-lifecycle.md](../../../docs/application-lifecycle.md)

### Kod NATIVE

NativeViewHost, sites Windows i Android i airspace. [NativeViewHost.cs](../../../ModernFormsNext/NativeViewHost.cs) · [NativeViewHosting.cs](../../../ModernFormsNext.WindowKit/NativeViewHosting.cs) · [WindowsNativeViewHostProvider.cs](../../../ModernFormsNext.WindowKit.Backend.Windows/NativeViews/WindowsNativeViewHostProvider.cs) · [AndroidNativeViewHostProvider.cs](../../../ModernFormsNext.WindowKit.Backend.Android/Windowing/AndroidNativeViewHostProvider.cs) · [native-view-hosting.md](../../../docs/native-view-hosting.md)

### Kod POP

popup, positioning, menu, and ToolTip. [PopupWindow.cs](../../../ModernFormsNext/PopupWindow.cs) · [MenuBase.cs](../../../ModernFormsNext/MenuBase.cs) · [ToolTip.cs](../../../ModernFormsNext/ToolTip.cs) · [ManagedPopupPositioner.cs](../../../ModernFormsNext.WindowKit/ManagedPopupPositioner.cs) · [tooltips.md](../../../docs/tooltips.md)

### Kod ACC

semantics, UIA/MSAA, Android, and text accessibility. [AccessibleObject.cs](../../../ModernFormsNext/Accessibility/AccessibleObject.cs) · [PlatformAccessibleObjectAdapter.cs](../../../ModernFormsNext/Accessibility/PlatformAccessibleObjectAdapter.cs) · [AccessibilitySemanticTests.cs](../../../ModernFormsNext.Tests/AccessibilitySemanticTests.cs) · [AndroidAccessibilityProviderTests.cs](../../../ModernFormsNext.WindowKit.Backend.Android.Tests/AndroidAccessibilityProviderTests.cs) · [semantic-model.md](../../../docs/accessibility/semantic-model.md)

### Kod GRID

logical table, editing, selection, and UIA. [DataGridView.cs](../../../ModernFormsNext/DataGridView.cs) · [DataGridView.Editing.cs](../../../ModernFormsNext/DataGridView.Editing.cs) · [DataGridView.Scroll.cs](../../../ModernFormsNext/DataGridView.Scroll.cs) · [DataGridView.Accessibility.cs](../../../ModernFormsNext/DataGridView.Accessibility.cs) · [DataGridViewColumn.cs](../../../ModernFormsNext/DataGridViewColumn.cs)

### Kod TREE

TreeView, visible nodes, and selection path. [TreeView.cs](../../../ModernFormsNext/TreeView.cs) · [TreeViewItem.cs](../../../ModernFormsNext/TreeViewItem.cs) · [TreeViewRenderer.cs](../../../ModernFormsNext/Renderers/TreeViewRenderer.cs) · [ItemsControl.Layout.cs](../../../ModernFormsNext/ItemsControl.Layout.cs)

### Kod SUGGEST

SearchBar suggestions, ComboBox i ListBox. [SearchBar.Suggestions.cs](../../../ModernFormsNext/SearchBar.Suggestions.cs) · [ComboBox.cs](../../../ModernFormsNext/ComboBox.cs) · [ListBox.cs](../../../ModernFormsNext/ListBox.cs) · [search-and-time.md](../../../docs/search-and-time.md)

### Kod PROG

ProgressBar, its renderer, accessibility, and samples. [ProgressBar.cs](../../../ModernFormsNext/ProgressBar.cs) · [ProgressBarRenderer.cs](../../../ModernFormsNext/Renderers/ProgressBarRenderer.cs) · [progress-bar.md](../../../docs/controls/progress-bar.md) · [AnimationScheduler.cs](../../../ModernFormsNext/Animations/AnimationScheduler.cs)

### Kod DES

.mfdesign model, Roslyn, generator, and persistence. [DesignDocumentSerializer.cs](../../../ModernFormsNext.Designing/Serialization/DesignDocumentSerializer.cs) · [DesignDocumentValidator.cs](../../../ModernFormsNext.Designing/Validation/DesignDocumentValidator.cs) · [DesignerPersistenceCoordinator.cs](../../../ModernFormsNext.Designer/Services/DesignerPersistenceCoordinator.cs) · [ModernFormsNext.CodeGeneration.csproj](../../../ModernFormsNext.CodeGeneration/ModernFormsNext.CodeGeneration.csproj) · [designer-architecture.md](../../../docs/designer-architecture.md)

### Kod ISO

standard VSIX, qualification execution, and isolation. [ModernFormsNext.DesignerPreviewWorker.csproj](../../../ModernFormsNext.DesignerPreviewWorker/ModernFormsNext.DesignerPreviewWorker.csproj) · [ModernFormsNext.VisualStudioExtension.Vsix.csproj](../../../ModernFormsNext.VisualStudioExtension.Vsix/ModernFormsNext.VisualStudioExtension.Vsix.csproj) · [designer-executable-preview-isolation.md](../../../docs/development/designer-executable-preview-isolation.md) · [designer-executable-preview-qualification.md](../../../docs/development/designer-executable-preview-qualification.md) · [visual-studio-designer-host.md](../../../docs/visual-studio-designer-host.md)

### Kod DIAG

inspection, snapshots, and edit descriptors. [AutomationSession.Queries.cs](../../../ModernFormsNext.Automation/AutomationSession.Queries.cs) · [DesignerPropertyGridController.cs](../../../ModernFormsNext.Designer/Properties/DesignerPropertyGridController.cs) · [DesignerPropertyGrid.cs](../../../ModernFormsNext.Designer/Properties/DesignerPropertyGrid.cs) · [AccessibilityDiagnosticsTests.cs](../../../ModernFormsNext.Automation.Tests/AccessibilityDiagnosticsTests.cs)

### Kod AUTO

AutomationSession, bridge Windows i transport. [AutomationSession.cs](../../../ModernFormsNext.Automation/AutomationSession.cs) · [ModernFormsNext.Automation.Windows.csproj](../../../ModernFormsNext.Automation.Windows/ModernFormsNext.Automation.Windows.csproj) · [ModernFormsNext.Automation.Windows.Tests.csproj](../../../ModernFormsNext.Automation.Windows.Tests/ModernFormsNext.Automation.Windows.Tests.csproj) · [automation-live-bridge.md](../../../docs/automation-live-bridge.md)

### Kod NAV

Page/AppShell, nawigacja i fokus. [AppShell.cs](../../../ModernFormsNext/AppShell.cs) · [AppShellLifecycleBinding.cs](../../../ModernFormsNext/AppShellLifecycleBinding.cs) · [NavigationPage.cs](../../../ModernFormsNext/NavigationPage.cs) · [NavigationPane.cs](../../../ModernFormsNext/NavigationPane.cs) · [pages-and-navigation.md](../../../docs/pages-and-navigation.md)

### Kod WORK

splits, tabs, containers, and decoration. [SplitContainer.cs](../../../ModernFormsNext/SplitContainer.cs) · [TabStrip.cs](../../../ModernFormsNext/TabStrip.cs) · [GroupBox.cs](../../../ModernFormsNext/GroupBox.cs) · [Control.Shadow.cs](../../../ModernFormsNext/Control.Shadow.cs) · [animated-layout.md](../../../docs/architecture/animated-layout.md)

### Kod CHROME

toolbars, menu, status, and adaptive chrome. [ToolBar.cs](../../../ModernFormsNext/ToolBar.cs) · [Ribbon.cs](../../../ModernFormsNext/Ribbon.cs) · [StatusBar.cs](../../../ModernFormsNext/StatusBar.cs) · [StatusBarRenderer.cs](../../../ModernFormsNext/Renderers/StatusBarRenderer.cs) · [NavigationPane.cs](../../../ModernFormsNext/NavigationPane.cs)

### Kod DOC

portable rich text, Markdown, and document layout. [RichTextBox.cs](../../../ModernFormsNext/RichTextBox.cs) · [MarkdownEditor.cs](../../../ModernFormsNext/MarkdownEditor.cs) · [MarkdownEditor.Preview.cs](../../../ModernFormsNext/MarkdownEditor.Preview.cs) · [DocumentViewer.cs](../../../ModernFormsNext/DocumentViewer.cs) · [markdown-editor.md](../../../docs/markdown-editor.md)

### Kod IMAGE

PictureBox, dekodowanie i grafika. [PictureBox.cs](../../../ModernFormsNext/PictureBox.cs) · [PictureBoxRenderer.cs](../../../ModernFormsNext/Renderers/PictureBoxRenderer.cs) · [Shape.cs](../../../ModernFormsNext/Shape.cs)

### Kod NUM

numeric range, track, calendar, and accessibility. [NumericUpDown.cs](../../../ModernFormsNext/NumericUpDown.cs) · [TrackBar.cs](../../../ModernFormsNext/TrackBar.cs) · [DateTimePickerCalendar.cs](../../../ModernFormsNext/DateTimePickerCalendar.cs) · [grids-and-calendars.md](../../../docs/accessibility/grids-and-calendars.md)

### Kod EXTWEB

oddzielne repo WebView. [ModernFormsNext.WebView](https://github.com/ProGraMajster/ModernFormsNext.WebView/tree/4279bd00eb08f125c6a4440b57f0091ce7c87df6/src)

### Kod EXTMEDIA

oddzielne repo Media. [ModernFormsNext.Media](https://github.com/ProGraMajster/ModernFormsNext.Media/tree/b1eac321cfe0d3853163309d330258c584edda2f/src)
