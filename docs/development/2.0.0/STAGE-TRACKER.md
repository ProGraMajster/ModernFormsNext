# Stage status ModernFormsNext 2.0.0

The last closed stage is S01. S02-f10 is the latest experimental integration in [#586](https://github.com/ProGraMajster/ModernFormsNext/pull/586). **S02-a is integrated** and meets the gate `baseline-perf` for Windows software 3.x. **S02-b is integrated** as ad10f5a. **S02-c is integrated** as `e366302` via PR #560. **S02-d was integrated** in #562 as `e2f3040`. The UI-thread schedule remains the default and the experimental cap stays opt-in. The evidence for `pacing-contract` remains partial. **S02-e integrated** in [#563](https://github.com/ProGraMajster/ModernFormsNext/pull/563) as `1a618ed` after policy PR #564. The owner approved WGL and EGL/GLES as the first candidates, with software fallback. **S02-f1 integrated** in [#565](https://github.com/ProGraMajster/ModernFormsNext/pull/565) as `9d9d98e`. **S02-f2 integrated** in [#567](https://github.com/ProGraMajster/ModernFormsNext/pull/567) as `2f71b08`, with [Android EGL evidence](MODERNFORMSNEXT-2.0.0-S02-F2-REPORT.md). **S02-f3 integrated** in [#568](https://github.com/ProGraMajster/ModernFormsNext/pull/568) as `777b528`. [Windows ANGLE evidence](MODERNFORMSNEXT-2.0.0-S02-F3-REPORT.md) **S02-f4 integrated** in [#569](https://github.com/ProGraMajster/ModernFormsNext/pull/569) as `b3c5120`. The owner accepted the technical blocker, and production Vulkan remains blocked on both platforms. Strategy #573 integrated as `834a69d`. Windows resize [#572](https://github.com/ProGraMajster/ModernFormsNext/pull/572) integrated as `fe6b0c2`. Experimental Graphite [#575](https://github.com/ProGraMajster/ModernFormsNext/pull/575), Android lifecycle [#576](https://github.com/ProGraMajster/ModernFormsNext/pull/576) and Windows frame lease [#577](https://github.com/ProGraMajster/ModernFormsNext/pull/577) are integrated. The post-sync Android lifecycle replay passed. [Feasibility evidence](MODERNFORMSNEXT-2.0.0-S02-F4-REPORT.md) · [Interop strategy](MODERNFORMSNEXT-2.0.0-VULKAN-INTEROP-STRATEGY.md) · [Graphite research](MODERNFORMSNEXT-2.0.0-GRAPHITE-RESEARCH.md) #46 and #338 remain open. [S02-d report](MODERNFORMSNEXT-2.0.0-S02-D-REPORT.md) · [S02-e report](MODERNFORMSNEXT-2.0.0-S02-E-REPORT.md). The software-4x gate owner conditionally accepted for `develop/2.0.0`. Glyph first-use cost in Windows is subject to re-evaluation before publication in [#561](https://github.com/ProGraMajster/ModernFormsNext/issues/561). Android remains Experimental. Physical ARM64 result concerns 4 KiB pages. Earlier CPU increase during scrolling and p99 did not repeat at this scale. Issues #114, #58, #64, #337, and #419 remain open. [Report S02-c](MODERNFORMSNEXT-2.0.0-S02-C-REPORT.md) · [PR #560](https://github.com/ProGraMajster/ModernFormsNext/pull/560) [Measurement program](PERFORMANCE-BENCHMARKS.md) [Report S02-a](MODERNFORMSNEXT-2.0.0-S02-A-REPORT.md) · [PR S02-a](https://github.com/ProGraMajster/ModernFormsNext/pull/557) · [Report S02-b](MODERNFORMSNEXT-2.0.0-S02-B-REPORT.md) [Main plan](MASTER-PLAN.md) · [Plan data](implementation-plan.json)

| Stage | Status | Issue completed / all |
| --- | --- | ---: |
| [S01](#s01) | completed | 2 / 2 |
| [S02](#s02) | in progress, S02-f10 integrated, production Vulkan gate blocked | 0 / 9 |
| [S03](#s03) | proposed | 0 / 20 |
| [S04](#s04) | proposed | 0 / 20 |
| [S05](#s05) | proposed | 0 / 29 |
| [S06](#s06) | proposed | 0 / 21 |
| [S07](#s07) | proposed | 0 / 13 |
| [S08](#s08) | proposed | 0 / 5 |
| [S09](#s09) | proposed | 0 / 2 |

## S01

.NET compatibility and selective validation.

| Task | Issue | Priority | Audit status | GitHub Project | Target version |
| --- | --- | --- | --- | --- | --- |
| S01-a | [#436](ISSUES-AUDIT.md#issue-436) | P0 | completed | Done | — |
| S01-b | [#435](ISSUES-AUDIT.md#issue-435) | P0 | completed | Done | 2.0.0 |

## S02

Baseline measurements, software migration and GPU acceleration.

| Task | Issue | Priority | Audit status | GitHub Project | Target version |
| --- | --- | --- | --- | --- | --- |
| S02-a | [#114](ISSUES-AUDIT.md#issue-114) | P0 | plan · partial | Backlog | 2.0.0 |
| S02-a | [#58](ISSUES-AUDIT.md#issue-58) | P0 | plan · partial | Backlog | 2.0.0 |
| S02-b | [#64](ISSUES-AUDIT.md#issue-64) | P0 | plan · partial | Backlog | 2.0.0 |
| S02-c | [#337](ISSUES-AUDIT.md#issue-337) | P1 | plan · partial | Backlog | 2.0.0 |
| S02-c | [#419](ISSUES-AUDIT.md#issue-419) | P0 | plan · foundation | Backlog | 2.0.0 |
| S02-d | [#338](ISSUES-AUDIT.md#issue-338) | P0 | plan · foundation | Backlog | 2.0.0 |
| S02-e–g | [#46](ISSUES-AUDIT.md#issue-46) | P0 | partial · experimental WSI integrated, production support blocked | Backlog | 2.0.0 |
| S02-h | [#438](ISSUES-AUDIT.md#issue-438) | P1 | plan · partial | Backlog | — |
| S02-h | [#439](ISSUES-AUDIT.md#issue-439) | P1 | plan · foundation | Backlog | — |

### Proposed GPU follow-ups

| Step | Dependency | Evidence required |
| --- | --- | --- |
| S02-f4 | Integrated in #569 | Physical Ganesh rendering and WSI capability verified. Public presentation remains blocked on released interop. |
| Graphite experiment | Independent local experiment in [#574](https://github.com/ProGraMajster/ModernFormsNext/issues/574) | Native Windows `Form` passed. The separate Android fixture presented after resize and surface recreation. Production remains blocked. [Windows evidence](MODERNFORMSNEXT-2.0.0-GRAPHITE-FRAMEWORK.md) · [Android evidence](https://github.com/ProGraMajster/ModernFormsNext/pull/576) |
| S02-f4b | Integrated in [#583](https://github.com/ProGraMajster/ModernFormsNext/pull/583) | Windows RTX 5090 and Android Adreno 750 passed isolated Ganesh presentation and unified asset smoke qualification. Supported production adoption remains blocked. [Report](MODERNFORMSNEXT-2.0.0-GANESH-VULKAN-PRESENTATION.md) |
| S02-f5 | Integrated in [#584](https://github.com/ProGraMajster/ModernFormsNext/pull/584) | Experimental Windows Form passed with one live generation, six native resizes, synthetic DPI, zero extent and the fault matrix. [Form report](MODERNFORMSNEXT-2.0.0-GANESH-VULKAN-FRAMEWORK.md) |
| S02-f6 | Integrated in [#585](https://github.com/ProGraMajster/ModernFormsNext/pull/585) | NX769J closed the Form and all three host configurations during paint and passed the exact APK fault matrix. [Report](MODERNFORMSNEXT-2.0.0-GANESH-VULKAN-ANDROID-FRAMEWORK.md) |
| S02-g1-a | S02-f3 and owner approval for #566 | [#572](https://github.com/ProGraMajster/ModernFormsNext/pull/572) integrated after focused WGL and ANGLE invalidation and loss/recovery qualification. The original variants and CI allocation failure remain historical. |
| S02-f7 | [#579](https://github.com/ProGraMajster/ModernFormsNext/pull/579) and [#580](https://github.com/ProGraMajster/ModernFormsNext/pull/580) integrated | Released offscreen proof passed on .NET 10/11. Local DXGI passed standard, Debug Layer and GPU-based validation on RTX 5090. A supported release handoff remains open under [#578](https://github.com/ProGraMajster/ModernFormsNext/issues/578). [Presentation](MODERNFORMSNEXT-2.0.0-DIRECT3D12-PRESENTATION.md) |
| S02-f8 | #581 integrated and owner authorized the Form experiment | RTX 5090 passed standard, Debug Layer, GPU-based validation, lifecycle and Software fallback faults. [Form report](MODERNFORMSNEXT-2.0.0-DIRECT3D12-FRAMEWORK.md) |
| S02-f9 | Windows and physical Android checks passed in [#629](https://github.com/ProGraMajster/ModernFormsNext/pull/629) | NX769J passed lifecycle, NativeViewHost, popup, IME, fallback and bounded image churn. Long-soak GPU memory and broader driver qualification remain open. |
| S02-f10 | Integrated in [#586](https://github.com/ProGraMajster/ModernFormsNext/pull/586) | Four Windows lifecycle cases and twelve diagnostic trials passed. #631 confirmed Android core WSI and previous-swapchain retirement on Mali-G52 and Adreno 750. Direct core-only terminal retirement has a technical NO-GO. Maintenance1-backed work can proceed independently. [#633](https://github.com/ProGraMajster/ModernFormsNext/pull/633) passed the controlled Windows multiwindow timeout and peer tests. [Report](MODERNFORMSNEXT-2.0.0-VULKAN-SHARED-LIFECYCLE.md) · [Android WSI](MODERNFORMSNEXT-2.0.0-VULKAN-CORE-WSI.md) |
| S02-g3 | Accepted S02-f8 integration | Proposed matched hardware and compatibility qualification. |
| S02-g1 | Approved incremental architecture and targeted qualification on integrated backends | Rendering & Composition Engine 2.0 is in progress. See [the slice tracker](#rendering-composition-slice-tracker). #566 and #571 retain independent evidence gates. |
| S02-g2 | #566, S02-g1, and agreed Vulkan/other backend integrations | Cross-hardware compatibility and comparative evidence including software fallback. |

| Path | Current checkpoint | Next evidence |
| --- | --- | --- |
| A. Ganesh Vulkan | Existing upstream proposal, shared flush candidate audited | Acquire wait, render-complete signal, layout and ownership, separate graphics and present retirement. [Interop](MODERNFORMSNEXT-2.0.0-GANESH-PRESENTATION-INTEROP.md) |
| B. Graphite Vulkan | Bounded physical Android host and fallback passed | Review resource lifetime for longer image churn, actual device loss, supported binding and distribution. |
| C. Native Ganesh Direct3D 12 | Experimental Form passed on current pinned pair | Supported binding via [#5988](https://github.com/mono/SkiaSharp/issues/5988), actual device removal, broader Windows compatibility and distribution review. |
| D. Shared GPU performance optimization | #570 initial stable WGL and ANGLE observations recorded | Instrument transfer counts and bytes, residency and retirement. Keep #566 and #571 independent. |

Both experimental SkiaSharp profiles and official rollback passed on two Android devices in [#630](https://github.com/ProGraMajster/ModernFormsNext/pull/630). Supported distribution, signing and physical 16 KiB evidence remain open.

[Technical dependencies](DEPENDENCY-GRAPH.md#proposed-gpu-substeps)

### Rendering composition slice tracker

| Scope | Current status | Next evidence |
| --- | --- | --- |
| [#644](https://github.com/ProGraMajster/ModernFormsNext/pull/644) Diagnostics | Integrated | Reuse glyph and collection in-process instrumentation. Keep first-use requalification in #561. |
| [#645](https://github.com/ProGraMajster/ModernFormsNext/pull/645) Bitmap recycling | Historical opt-in experiment | Preserve the successful pixel checks, allocation results and observed CPU spread. Any production recycler needs the #652 budget and controlled evidence. |
| [#646](https://github.com/ProGraMajster/ModernFormsNext/pull/646) Geometry | Integrated | Keep the exact native-peer and popup evidence. Physical mixed-display DPI remains open. |
| [#649](https://github.com/ProGraMajster/ModernFormsNext/pull/649) Upload prototypes | Integrated experimental diagnostics | Use matched offscreen experiments and separate real-window WGL attribution to plan real Form changes. |
| [#650](https://github.com/ProGraMajster/ModernFormsNext/issues/650) Revisions and snapshots | [Draft #656](https://github.com/ProGraMajster/ModernFormsNext/pull/656) | Focused tests and matched real-Form diagnostics. Tune admission for frequently changing layers. |
| [#651](https://github.com/ProGraMajster/ModernFormsNext/issues/651) Partial damage | [Draft #657](https://github.com/ProGraMajster/ModernFormsNext/pull/657) | WGL and ANGLE retained paths passed visible grow and shrink after surface recreation. The production split has its own gate in #662. |
| [#652](https://github.com/ProGraMajster/ModernFormsNext/issues/652) Resource ownership | Policy and API study | Establish native completion, generation retirement and multiwindow teardown. [Ownership study](MODERNFORMSNEXT-2.0.0-S02-G1-RESOURCE-OWNERSHIP.md) |
| [#653](https://github.com/ProGraMajster/ModernFormsNext/issues/653) Adaptive composition | [Draft #655](https://github.com/ProGraMajster/ModernFormsNext/pull/655) | Mixed opaque panels and raster glyph leaves passed exact native crops. Direct text quality is a separate review. The headless CollectionView slice in #663 needs visible qualification. |
| [#338](https://github.com/ProGraMajster/ModernFormsNext/issues/338) and [#46](https://github.com/ProGraMajster/ModernFormsNext/issues/46) Research and hardware gates | Open | Measure command handoff and pacing on the qualified contracts. Keep production backend-specific gates open pending comparable evidence. |

[Architecture and migration plan](MODERNFORMSNEXT-2.0.0-RENDERING-ENGINE-2.md) · [Performance registry](performance-benchmarks.json)

### Composition and independent qualification evidence

| Pull request | Recorded evidence | Current gate |
| --- | --- | --- |
| [#658](https://github.com/ProGraMajster/ModernFormsNext/pull/658) | Separate production revision foundation. 171 focused tests. | Integrated. The required same-head rerun passed after the prior Designer timeout. The case passed 10/10 and its class 98/98 on both the base and candidate. |
| [#656](https://github.com/ProGraMajster/ModernFormsNext/pull/656) | Adaptive admission passed 61 focused tests and ten real-window counter runs. | Controlled timings and attributed native transfers. |
| [#657](https://github.com/ProGraMajster/ModernFormsNext/pull/657) | WGL retained, ANGLE retained and ANGLE direct each passed eleven owned-pixel samples with native grow and shrink. | Android logical transport has a Draft in #666. Android EGL, D3D12 and Vulkan retained lifetimes keep separate gates. |
| [#655](https://github.com/ProGraMajster/ModernFormsNext/pull/655) | Mixed WGL and ANGLE each passed four exact-crop phases. Button, PictureBox and nested panels retain headless evidence. | More native control and effect cases, retained layer metadata and real large-control rollout. |
| [#659](https://github.com/ProGraMajster/ModernFormsNext/pull/659) | Independent CPU and GPU caps with actual Ganesh fence checks. | Live loss, backend integration and checked teardown. |
| [#635](https://github.com/ProGraMajster/ModernFormsNext/pull/635) | 61 focused precedence checks. | Accepted and integrated. The independent typed-metadata implementation remains in #665. |
| [#636](https://github.com/ProGraMajster/ModernFormsNext/pull/636) | Scoped bulk update integrated as `17bfab6`. The current code passed 48 focused checks, with prior evidence from 12 native or synthetic-DPI Form cases. | Physical DPI and controlled timing in #438. |
| [#637](https://github.com/ProGraMajster/ModernFormsNext/pull/637) | Existing headless show preparation and reveal characterization integrated as `8896b3d` after 173 focused checks and required CI. | Native first-reveal implementation and compositor proof in #439. |
| [#647](https://github.com/ProGraMajster/ModernFormsNext/pull/647) | 57 focused checks and signed ARM64 test APK. | Physical keyboard and device qualification. |
| [#648](https://github.com/ProGraMajster/ModernFormsNext/pull/648) | Fixture and four eligible controlled repeats integrated as `fb3a154`. | Two load-gated attempts were retained. Matched unbound attribution and wider qualification remain open. |

## S03

Value, data, layout and platform contracts.

| Task | Issue | Priority | Audit status | GitHub Project | Target version |
| --- | --- | --- | --- | --- | --- |
| S03-a | [#194](ISSUES-AUDIT.md#issue-194) | P0 | current behavior documented and integrated | Backlog | 2.0.0 |
| S03-a | [#174](ISSUES-AUDIT.md#issue-174) | P0 | plan · foundation | Backlog | 2.0.0 |
| S03-b | [#335](ISSUES-AUDIT.md#issue-335) | P0 | plan · foundation | Backlog | 2.0.0 |
| S03-b | [#175](ISSUES-AUDIT.md#issue-175) | P1 | plan · foundation | Backlog | 2.0.0 |
| S03-b | [#176](ISSUES-AUDIT.md#issue-176) | P1 | plan · foundation | Backlog | 2.0.0 |
| S03-c | [#341](ISSUES-AUDIT.md#issue-341) | P1 | plan · foundation | Backlog | 2.0.0 |
| S03-d | [#179](ISSUES-AUDIT.md#issue-179) | P0 | plan · partial | Backlog | 2.0.0 |
| S03-d | [#191](ISSUES-AUDIT.md#issue-191) | P2 | plan · foundation | Backlog | 2.0.0 |
| S03-e | [#177](ISSUES-AUDIT.md#issue-177) | P1 | plan · foundation | Backlog | 2.0.0 |
| S03-e | [#178](ISSUES-AUDIT.md#issue-178) | P1 | plan · foundation | Backlog | 2.0.0 |
| S03-e | [#404](ISSUES-AUDIT.md#issue-404) | P1 | plan · foundation | Backlog | — |
| S03-f | [#173](ISSUES-AUDIT.md#issue-173) | P2 | plan · foundation | Backlog | 2.0.0 |
| S03-f | [#172](ISSUES-AUDIT.md#issue-172) | P3 | plan · foundation | Backlog | 2.0.0 |
| S03-g | [#14](ISSUES-AUDIT.md#issue-14) | P1 | plan · foundation | Backlog | 2.0.0 |
| S03-h | [#183](ISSUES-AUDIT.md#issue-183) | P0 | plan · partial | Backlog | 2.0.0 |
| S03-h | [#309](ISSUES-AUDIT.md#issue-309) | P0 | plan · partial | Backlog | 2.0.0 |
| S03-h | [#437](ISSUES-AUDIT.md#issue-437) | P2 | plan · foundation | Backlog | — |
| S03-i | [#340](ISSUES-AUDIT.md#issue-340) | P1 | plan · foundation | Backlog | 2.0.0 |
| S03-i | [#189](ISSUES-AUDIT.md#issue-189) | P2 | plan · foundation | Backlog | 2.0.0 |
| S03-j | [#182](ISSUES-AUDIT.md#issue-182) | P2 | plan · foundation | Backlog | 2.0.0 |

## S04

Input, scrolling, integrations and large data.

| Task | Issue | Priority | Audit status | GitHub Project | Target version |
| --- | --- | --- | --- | --- | --- |
| S04-a | [#181](ISSUES-AUDIT.md#issue-181) | P0 | plan · partial | Backlog | 2.0.0 |
| S04-b | [#408](ISSUES-AUDIT.md#issue-408) | P0 | plan · foundation | Backlog | — |
| S04-b | [#453](ISSUES-AUDIT.md#issue-453) | P0 | plan · partial | Backlog | — |
| S04-c | [#450](ISSUES-AUDIT.md#issue-450) | P1 | plan · partial | Backlog | — |
| S04-c | [#451](ISSUES-AUDIT.md#issue-451) | P1 | plan · partial | Backlog | — |
| S04-d | [#452](ISSUES-AUDIT.md#issue-452) | P1 | plan · partial | Backlog | — |
| S04-d | [#401](ISSUES-AUDIT.md#issue-401) | P2 | plan · foundation | Backlog | — |
| S04-e | [#454](ISSUES-AUDIT.md#issue-454) | P0 | plan · foundation | Backlog | — |
| S04-e | [#449](ISSUES-AUDIT.md#issue-449) | P0 | plan · tracking | Backlog | — |
| S04-f | [#109](ISSUES-AUDIT.md#issue-109) | P2 | plan · partial | Backlog | — |
| S04-f | [#402](ISSUES-AUDIT.md#issue-402) | P1 | plan · partial | Backlog | 2.0.0 |
| S04-f | [#45](ISSUES-AUDIT.md#issue-45) | P2 | plan · partial | Backlog | 2.0.0 |
| S04-g | [#57](ISSUES-AUDIT.md#issue-57) | P1 | plan · partial | Backlog | 2.0.0 |
| S04-g | [#308](ISSUES-AUDIT.md#issue-308) | P1 | plan · foundation | Backlog | 2.0.0 |
| S04-h | [#378](ISSUES-AUDIT.md#issue-378) | P1 | plan · partial | Backlog | 2.0.0 |
| S04-h | [#354](ISSUES-AUDIT.md#issue-354) | P2 | plan · partial | Backlog | 2.0.0 |
| S04-i | [#250](ISSUES-AUDIT.md#issue-250) | P1 | plan · foundation | Backlog | 2.0.0 |
| S04-i | [#251](ISSUES-AUDIT.md#issue-251) | P1 | plan · foundation | Backlog | 2.0.0 |
| S04-i | [#351](ISSUES-AUDIT.md#issue-351) | P2 | plan · foundation | Backlog | 2.0.0 |
| S04-j | [#353](ISSUES-AUDIT.md#issue-353) | P1 | plan · partial | Backlog | 2.0.0 |

## S05

Progress model and progress controls.

| Task | Issue | Priority | Audit status | GitHub Project | Target version |
| --- | --- | --- | --- | --- | --- |
| S05-a | [#212](ISSUES-AUDIT.md#issue-212) | P0 | plan · foundation | Backlog | — |
| S05-a | [#213](ISSUES-AUDIT.md#issue-213) | P1 | plan · foundation | Backlog | — |
| S05-b | [#206](ISSUES-AUDIT.md#issue-206) | P0 | plan · foundation | Backlog | 2.0.0 |
| S05-b | [#207](ISSUES-AUDIT.md#issue-207) | P1 | plan · foundation | Backlog | 2.0.0 |
| S05-b | [#208](ISSUES-AUDIT.md#issue-208) | P1 | plan · foundation | Backlog | 2.0.0 |
| S05-c | [#209](ISSUES-AUDIT.md#issue-209) | P1 | plan · foundation | Backlog | 2.0.0 |
| S05-c | [#210](ISSUES-AUDIT.md#issue-210) | P1 | plan · foundation | Backlog | 2.0.0 |
| S05-c | [#211](ISSUES-AUDIT.md#issue-211) | P4 | plan · foundation | Backlog | 2.0.0 |
| S05-d | [#223](ISSUES-AUDIT.md#issue-223) | P0 | plan · foundation | Backlog | — |
| S05-d | [#215](ISSUES-AUDIT.md#issue-215) | P2 | plan · foundation | Backlog | — |
| S05-d | [#224](ISSUES-AUDIT.md#issue-224) | P2 | plan · foundation | Backlog | — |
| S05-d | [#225](ISSUES-AUDIT.md#issue-225) | P2 | plan · foundation | Backlog | — |
| S05-d | [#226](ISSUES-AUDIT.md#issue-226) | P2 | plan · foundation | Backlog | — |
| S05-e | [#214](ISSUES-AUDIT.md#issue-214) | P2 | plan · foundation | Backlog | — |
| S05-e | [#216](ISSUES-AUDIT.md#issue-216) | P2 | plan · foundation | Backlog | — |
| S05-e | [#217](ISSUES-AUDIT.md#issue-217) | P2 | plan · foundation | Backlog | — |
| S05-f | [#219](ISSUES-AUDIT.md#issue-219) | P2 | plan · foundation | Backlog | — |
| S05-f | [#228](ISSUES-AUDIT.md#issue-228) | P3 | plan · foundation | Backlog | — |
| S05-f | [#229](ISSUES-AUDIT.md#issue-229) | P3 | plan · foundation | Backlog | — |
| S05-f | [#231](ISSUES-AUDIT.md#issue-231) | P3 | plan · foundation | Backlog | — |
| S05-g | [#233](ISSUES-AUDIT.md#issue-233) | P2 | plan · foundation | Backlog | — |
| S05-g | [#218](ISSUES-AUDIT.md#issue-218) | P2 | plan · foundation | Backlog | — |
| S05-g | [#220](ISSUES-AUDIT.md#issue-220) | P2 | plan · foundation | Backlog | 2.0.0 |
| S05-h | [#221](ISSUES-AUDIT.md#issue-221) | P3 | plan · foundation | Backlog | — |
| S05-h | [#230](ISSUES-AUDIT.md#issue-230) | P3 | plan · foundation | Backlog | — |
| S05-h | [#232](ISSUES-AUDIT.md#issue-232) | P3 | plan · foundation | Backlog | — |
| S05-i | [#227](ISSUES-AUDIT.md#issue-227) | P3 | plan · foundation | Backlog | — |
| S05-i | [#222](ISSUES-AUDIT.md#issue-222) | P4 | plan · foundation | Backlog | — |
| S05-j | [#234](ISSUES-AUDIT.md#issue-234) | P2 | plan · foundation | Backlog | 2.0.0 |

## S06

App composition, documents, and controls.

| Task | Issue | Priority | Audit status | GitHub Project | Target version |
| --- | --- | --- | --- | --- | --- |
| S06-a | [#116](ISSUES-AUDIT.md#issue-116) | P1 | plan · foundation | Backlog | 2.0.0 |
| S06-a | [#21](ISSUES-AUDIT.md#issue-21) | P2 | plan · foundation | Backlog | 2.0.0 |
| S06-b | [#20](ISSUES-AUDIT.md#issue-20) | P1 | plan · partial | Backlog | 2.0.0 |
| S06-c | [#86](ISSUES-AUDIT.md#issue-86) | P2 | plan · partial | Backlog | 2.0.0 |
| S06-c | [#87](ISSUES-AUDIT.md#issue-87) | P2 | plan · partial | Backlog | 2.0.0 |
| S06-d | [#235](ISSUES-AUDIT.md#issue-235) | P2 | plan · foundation | Backlog | 2.0.0 |
| S06-e | [#257](ISSUES-AUDIT.md#issue-257) | P1 | plan · foundation | Backlog | 2.0.0 |
| S06-e | [#256](ISSUES-AUDIT.md#issue-256) | P2 | plan · foundation | Backlog | 2.0.0 |
| S06-e | [#254](ISSUES-AUDIT.md#issue-254) | P2 | plan · foundation | Backlog | 2.0.0 |
| S06-f | [#255](ISSUES-AUDIT.md#issue-255) | P2 | plan · foundation | Backlog | 2.0.0 |
| S06-f | [#267](ISSUES-AUDIT.md#issue-267) | P2 | plan · foundation | Backlog | — |
| S06-g | [#277](ISSUES-AUDIT.md#issue-277) | P2 | plan · foundation | Backlog | 2.0.0 |
| S06-g | [#278](ISSUES-AUDIT.md#issue-278) | P2 | plan · foundation | Backlog | 2.0.0 |
| S06-g | [#279](ISSUES-AUDIT.md#issue-279) | P2 | plan · foundation | Backlog | 2.0.0 |
| S06-h | [#280](ISSUES-AUDIT.md#issue-280) | P3 | plan · foundation | Backlog | 2.0.0 |
| S06-h | [#283](ISSUES-AUDIT.md#issue-283) | P3 | plan · foundation | Backlog | 2.0.0 |
| S06-h | [#284](ISSUES-AUDIT.md#issue-284) | P3 | plan · foundation | Backlog | 2.0.0 |
| S06-h | [#282](ISSUES-AUDIT.md#issue-282) | P2 | plan · foundation | Backlog | 2.0.0 |
| S06-i | [#288](ISSUES-AUDIT.md#issue-288) | P3 | plan · foundation | Backlog | 2.0.0 |
| S06-i | [#289](ISSUES-AUDIT.md#issue-289) | P3 | plan · foundation | Backlog | — |
| S06-i | [#292](ISSUES-AUDIT.md#issue-292) | P3 | plan · foundation | Backlog | — |

## S07

Tools, accessibility and compatibility qualification.

| Task | Issue | Priority | Audit status | GitHub Project | Target version |
| --- | --- | --- | --- | --- | --- |
| S07-a | [#44](ISSUES-AUDIT.md#issue-44) | P0 | plan · partial | Backlog | 2.0.0 |
| S07-a | [#336](ISSUES-AUDIT.md#issue-336) | P1 | plan · partial | Backlog | 2.0.0 |
| S07-b | [#59](ISSUES-AUDIT.md#issue-59) | P1 | plan · partial | Backlog | 2.0.0 |
| S07-c | [#61](ISSUES-AUDIT.md#issue-61) | P1 | plan · partial | Backlog | 2.0.0 |
| S07-c | [#364](ISSUES-AUDIT.md#issue-364) | P2 | plan · foundation | Backlog | 2.0.0 |
| S07-c | [#403](ISSUES-AUDIT.md#issue-403) | P2 | plan · partial | Backlog | 2.0.0 |
| S07-d | [#97](ISSUES-AUDIT.md#issue-97) | P1 | plan · partial | Backlog | 2.0.0 |
| S07-d | [#410](ISSUES-AUDIT.md#issue-410) | P2 | plan · partial | Backlog | 2.0.0 |
| S07-e | [#440](ISSUES-AUDIT.md#issue-440) | P1 | plan · partial | Backlog | — |
| S07-e | [#43](ISSUES-AUDIT.md#issue-43) | P2 | plan · foundation | Backlog | 2.0.0 |
| S07-f | [#486](ISSUES-AUDIT.md#issue-486) | P0 | plan · partial | Blocked | 2.0.0 |
| S07-f | [#40](ISSUES-AUDIT.md#issue-40) | P0 | plan · partial | Blocked | 2.0.0 |
| S07-g | [#555](ISSUES-AUDIT.md#issue-555) | P2 | plan · partial | Backlog | — |

## S08

Data visualization and diagrams.

| Task | Issue | Priority | Audit status | GitHub Project | Target version |
| --- | --- | --- | --- | --- | --- |
| S08-a | [#188](ISSUES-AUDIT.md#issue-188) | P1 | plan · foundation | Backlog | 2.0.0 |
| S08-b | [#16](ISSUES-AUDIT.md#issue-16) | P2 | plan · foundation | Backlog | 2.0.0 |
| S08-d | [#281](ISSUES-AUDIT.md#issue-281) | P3 | plan · foundation | Backlog | 2.0.0 |
| S08-d | [#296](ISSUES-AUDIT.md#issue-296) | P3 | plan · foundation | Backlog | — |
| S08-d | [#297](ISSUES-AUDIT.md#issue-297) | P3 | plan · foundation | Backlog | — |

## S09

Aggregate Android qualification and release decision.

| Task | Issue | Priority | Audit status | GitHub Project | Target version |
| --- | --- | --- | --- | --- | --- |
| S09-a | [#537](ISSUES-AUDIT.md#issue-537) | P1 | plan · partial | Backlog | — |
| S09-a | [#538](ISSUES-AUDIT.md#issue-538) | P1 | plan · partial | Backlog | — |

### December 17 Windows frame clock qualification

The [#692 evidence update](https://github.com/ProGraMajster/ModernFormsNext/pull/692) integrated as `19cb5309358afbfbe9fa317664e3e13e1cf0a44d`. The [#691 dispatcher correction](https://github.com/ProGraMajster/ModernFormsNext/pull/691) integrated as `3df6b9ec26b12d5c24bf20b79fc41f439332d94f` after exact-head CI. The new [#338 matrix](PERFORMANCE-BENCHMARKS.md#december-17-angle-frame-clock-and-paint-matrix) preserves the earlier workload and adds fixed-speed and fixed-step controls across three clocks and two paint routes. #664 remains Draft. The isolated Windows native animation source is in [#693](https://github.com/ProGraMajster/ModernFormsNext/pull/693). [#694](https://github.com/ProGraMajster/ModernFormsNext/pull/694) integrated as `f8b77ba6d2fd71035a81533dd0cfd46dd7cbd4dd`. The [post-#691 matrix](PERFORMANCE-BENCHMARKS.md#post-dispatcher-angle-matrix) covers all twelve traced and twenty-four untraced scroll runs. The [animation and warm-window study](PERFORMANCE-BENCHMARKS.md#native-animation-and-warm-window-startup) covers five clocks in one and two same-output windows and three warm-window launches. Animation-specific presentation, physical mixed-refresh and teardown qualification remain open.

[#695](https://github.com/ProGraMajster/ModernFormsNext/pull/695) integrated as `54b2aafdf747b8c5bb1c9abc2c8e5d8cc39a201b`. It reproduces the Designer pipe race separately and arms asynchronous accept before advertising the PID. Twelve fresh local runs preserved the original acceptance and rejection assertions. [The required build](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/50101074712/job/154472550554) passed for the reviewed head. [#689](https://github.com/ProGraMajster/ModernFormsNext/pull/689) needs the required build on the source that contains the integrated change. [#656](https://github.com/ProGraMajster/ModernFormsNext/pull/656) and [#663](https://github.com/ProGraMajster/ModernFormsNext/pull/663) were refreshed separately. The [binding delegate-reuse evidence](PERFORMANCE-BENCHMARKS.md#binding-notification-delegate-reuse) retains the descriptor and teardown contracts.

### December 16 evidence integration and ANGLE isolation

The canonical plan reconciliation [#660](https://github.com/ProGraMajster/ModernFormsNext/pull/660) and the dedicated Designer test dispatcher [#690](https://github.com/ProGraMajster/ModernFormsNext/pull/690) integrated after exact-head CI. Merge commits are `9eec612986a08993ee2aaf98d0a4b034dd22fde4` and `9bca5964cfae9cdf18f3dad6060839bf78ce9226`.

[#664](https://github.com/ProGraMajster/ModernFormsNext/pull/664) remains Draft while the four mechanisms are compared independently. The Desktop trace now includes both A+B+C+D and A+C+D with GPU image realization disabled. The candidate retains the existing admission policy for non-unit DPI and custom templates. The headless qualification covers raster parity at the additional scales and typed-template recycling.

[#688](https://github.com/ProGraMajster/ModernFormsNext/pull/688) adds an opt-in classic context comparison and documents the generated endpoints. [#689](https://github.com/ProGraMajster/ModernFormsNext/pull/689) continues state-specific CSS through the existing visual-state mechanism. [#684](https://github.com/ProGraMajster/ModernFormsNext/pull/684) keeps the physical terminal-coordinate gate independent. The integrated window capabilities from [#681](https://github.com/ProGraMajster/ModernFormsNext/pull/681) supply actual display metrics for platform qualification.

The separate Windows dispatcher deadline candidate [#691](https://github.com/ProGraMajster/ModernFormsNext/pull/691) passed 13 focused tests, including a real hidden Win32 message window. The long-timer control went from 28 early native wakes to zero in 450 ms. The matched ANGLE control still observed a median near 30 ms in the scheduled workload after the fix. Both additional frame clocks completed 120 paints. Six steady-state runs reached the JIT quiet-window gate with residual measured compilation. Keep warm-window startup and before-and-after compositor presentation as separate gates. [Frame-clock and dispatcher evidence](PERFORMANCE-BENCHMARKS.md#windows-dispatcher-and-frame-clock-controls)

### December 16 independent qualification

[#681](https://github.com/ProGraMajster/ModernFormsNext/pull/681) and [#665](https://github.com/ProGraMajster/ModernFormsNext/pull/665) integrated after the required builds on their reviewed heads. [#684](https://github.com/ProGraMajster/ModernFormsNext/pull/684) passed the refreshed touch suites. The manual Android fixture recorded 63 physical releases on the NX769J, including 62 with viewport movement. The last Move and Up coordinates matched in every physical trial. The terminal-position difference retains the independent synthetic witness.

[#664](https://github.com/ProGraMajster/ModernFormsNext/pull/664) remains Draft and has timing and activity evidence for every factorial arm. [#656](https://github.com/ProGraMajster/ModernFormsNext/pull/656) and [#663](https://github.com/ProGraMajster/ModernFormsNext/pull/663) retain independent results. [ANGLE factorial](PERFORMANCE-BENCHMARKS.md#angle-factorial-on-the-updated-development-base)

[#688](https://github.com/ProGraMajster/ModernFormsNext/pull/688) measures context sweeps separately and prototypes coalescing for typed bindings. [#689](https://github.com/ProGraMajster/ModernFormsNext/pull/689) qualifies Focused and Disabled through shared selector ordering and the visual-state scheduler. [Binding lifecycle](PERFORMANCE-BENCHMARKS.md#binding-lifecycle-attribution)

[#687](https://github.com/ProGraMajster/ModernFormsNext/pull/687) changes only scheduler test code. The [first hosted attempt on `e57982f`](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/49852296515/attempts/1) timed out in Designer recovery persistence. The exact case passed five fresh runs on both the candidate and the unchanged production base. The 98-case coordinator cohort also passed on the candidate. The [second hosted attempt on the same head](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/49852296515/attempts/2) recorded 4,760 bytes against the zero-allocation requirement in `WarmedNormalScrollingAndStableRequestsAllocateNothing`. Both the test and its generator match the development base. Eight fresh focused runs passed all 53 scheduler and virtualization tests on the exact candidate. The hosted allocation source remains unresolved. The [third required build](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/49852296515/job/153645038549) passed on the same head, and #687 integrated as `9059bcfa4ccaa45046bdad0b3fec629eef044e29`.

[#690](https://github.com/ProGraMajster/ModernFormsNext/pull/690) addresses a separately reproduced test-harness dependency from the first attempt and the previous #689 build. A single-worker harness recreated both Designer timeouts when the fake UI dispatcher occupied the sole pool worker. Both cases passed when the test used a dedicated dispatcher owner. This preserves application queueing, time limits, and assertions. The hosted runner's actual worker state remains unverified. The [required build for #690](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/49859914239/job/153641714894) passed on `888f568`.

### December 15 composition qualification

The benchmark registry preserves the first exact-head checks for #656, #662, #663 and #664. The later standalone ANGLE resize qualification and merge are recorded below. [Benchmark receipt](PERFORMANCE-BENCHMARKS.md#december-15-composition-qualification)

The [text quality corpus](https://github.com/ProGraMajster/ModernFormsNext/blob/c1273add30db79f4aa57417379a1947929ed6c7a/docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-S02-G1-TEXT-QUALITY-CORPUS.md) is a Draft offscreen qualification fixture. The [animation test change](https://github.com/ProGraMajster/ModernFormsNext/pull/683) removes the scheduling dependency from the #664 failing test with its same time limits. [Touch release #684](https://github.com/ProGraMajster/ModernFormsNext/pull/684) applies the final position of an already-owned drag and needs independent physical qualification.

[#656](https://github.com/ProGraMajster/ModernFormsNext/pull/656) was refreshed onto the current development branch at `80017f0`. Six focused cache tests passed. The earlier logical copy counters retain their original source identity.

[#665](https://github.com/ProGraMajster/ModernFormsNext/pull/665) was refreshed without changing the attached-property contract. [#679](https://github.com/ProGraMajster/ModernFormsNext/pull/679) now discards the owned row if initialization fails before the generator takes ownership. [#681](https://github.com/ProGraMajster/ModernFormsNext/pull/681) invalidates cached monitor information before Windows DPI observers. Its hidden-window check defers physical display qualification. [#680](https://github.com/ProGraMajster/ModernFormsNext/pull/680) preserves both failures if an observer and a provider cancellation callback throw during the same cancellation.

### December 15 owner review follow-up

[#683](https://github.com/ProGraMajster/ModernFormsNext/pull/683) integrated the lifecycle handshake correction after its exact required build. [#686](https://github.com/ProGraMajster/ModernFormsNext/pull/686) integrated the first color selector scope after 35 local tests and its exact required build. The shared style ordering now precedes future CSS parsing work.

The [visible Windows follow-up](PERFORMANCE-BENCHMARKS.md#follow-up-on-the-available-windows-station) records controlled #656 and #664 results, and visible #662 qualification. ANGLE process CPU for the combined candidate remains open.

The standalone ANGLE fix [#662](https://github.com/ProGraMajster/ModernFormsNext/pull/662) and typed CollectionView template [#679](https://github.com/ProGraMajster/ModernFormsNext/pull/679) are integrated. Current #656 and #663 heads passed 11 and 12 focused checks independently. [#664](https://github.com/ProGraMajster/ModernFormsNext/pull/664) remains Draft with real-window native CPU, GPU and presentation attribution open. [Phase evidence](PERFORMANCE-BENCHMARKS.md#angle-phase-attribution-and-offscreen-transfers)

The [#688](https://github.com/ProGraMajster/ModernFormsNext/pull/688) getter experiment adds an update and recycling comparison to the binding baseline. [#665](https://github.com/ProGraMajster/ModernFormsNext/pull/665) qualifies attached metadata when equality executes application callbacks. [#689](https://github.com/ProGraMajster/ModernFormsNext/pull/689) compiles a bounded CSS color subset through the shared selector model. State selectors still need their own interruption and precedence qualification.

The exact [#681](https://github.com/ProGraMajster/ModernFormsNext/pull/681) build matched Windows native monitor resolution and scale from a hidden HWND. On NX769J, it matched Android display metrics in portrait and landscape, and after returning from the launcher. The exact [#684](https://github.com/ProGraMajster/ModernFormsNext/pull/684) build accepted the last sample of an owned drag on NX769J through Activity dispatch of synthetic MotionEvents. Scroll position moved from 33 after Move to 60 after Up, stayed 33 on Cancel, and stayed zero on an unowned release. Physical touch remains open.

### December 11 composition follow-up

| Work | Evidence | Gate |
| --- | --- | --- |
| [#658](https://github.com/ProGraMajster/ModernFormsNext/pull/658) | Integrated as `1877fc7`. Exact required build passed. | Adaptive admission stays opt-in in #656. |
| [#659](https://github.com/ProGraMajster/ModernFormsNext/pull/659) | Integrated as `8065cab` after exact required build. | Live ownership and retention stay in the opt-in #664 candidate. |
| [#662](https://github.com/ProGraMajster/ModernFormsNext/pull/662) | Standalone production ANGLE resize fix. Sixteen single-window and 64 alternating two-window hidden recreations retained both EGL context identities. Safe missing-HWND and incorrect-extent checks passed. | Exact required build passed. Visible rapid resize, multiple windows, minimize/restore, DPI and controlled cost remain open. |
| [#663](https://github.com/ProGraMajster/ModernFormsNext/pull/663) | Twelve exact pixel pairs across changing and constant 100,000-item CollectionView workloads. | Native timing, upload, lifecycle and actual memory qualification. |
| [#664](https://github.com/ProGraMajster/ModernFormsNext/pull/664) | WGL and ANGLE offscreen texture reuse, 16,384 exact blended and clipped pixels per backend, and completion accounting. | Visible multiwindow, idle retirement, DPI and loss checks. Separate contracts on Android EGL, D3D12 and Vulkan. |
| [#661](https://github.com/ProGraMajster/ModernFormsNext/issues/661) | Exact 568 B reproduced on base and tested merge with a parallel neighbor cohort. | Call path attribution at 0 B. |

[#635](https://github.com/ProGraMajster/ModernFormsNext/pull/635) integrated the accepted #194 property precedence contract as `3032882`. Typed metadata in #174 remains a separate implementation and selector rules retain their own gates.

Android logical damage is transported through the activity's presentation epoch in [#666](https://github.com/ProGraMajster/ModernFormsNext/pull/666). The native Software and EGL paths still paint the whole client area. Partial presentation requires an independently qualified backing lifetime. Attached metadata is implemented in [#665](https://github.com/ProGraMajster/ModernFormsNext/pull/665). [#668](https://github.com/ProGraMajster/ModernFormsNext/pull/668) adds paired bound and unbound activation workloads for DataBinding attribution.

[#679](https://github.com/ProGraMajster/ModernFormsNext/pull/679) exercises typed templates on the existing CollectionView generator. Heterogeneous templates and implicit binding context remain separate. [#680](https://github.com/ProGraMajster/ModernFormsNext/pull/680) adds an opt-in one-way asynchronous binding source using the existing binding path. Automatic Task properties, throttle policy and virtualization remain separate. Selector matching in #177 needs an explicit order relative to CLR values, resources, state and transitions.

[#681](https://github.com/ProGraMajster/ModernFormsNext/pull/681) projects existing WindowKit display facts into a window capability snapshot. Hardware input, refresh and narrower form factors remain open. [#682](https://github.com/ProGraMajster/ModernFormsNext/pull/682) applies the existing tap threshold on release when the platform coalesces intermediate movement. Gesture recognizer API, velocity and platform arbitration remain separate.

The first required run on #636 at `8191b26` reported 1,096 B in the warmed shared-shadow assertion against its 0 B limit. The current base and candidate each passed twelve fresh isolated processes and three mixed cohorts with the existing assertion. These observations leave the allocation source open. [Failed CI attempt](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/48845684581/job/150197296872)

The first required run on #679 timed out before the cancellation callback started in the existing AnimationScheduler suite. The five local replay processes on each tree passed the matching test cohort. The failure and replay are preserved as CI diagnostics. The same-head required rerun passed. [Successful rerun](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/48845904558/job/150214175343) · [First hosted attempt](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/48845904558/job/150198086798)
