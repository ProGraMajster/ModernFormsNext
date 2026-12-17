# Dependencies ModernFormsNext 2.0.0

Arrow leads from condition to work that uses it. All hard edges of issues and required gates are shown. Soft edges are in audit and JSON so that graphs remain readable. The hard graph has 109 edges between issues and 16 gates. Topological check detected no cycle.

## Stages and parallel paths

```mermaid
flowchart LR
  S01["S01 · .NET and VSTest ✓"]
  S02["S02 · Measurements, software, and GPU"]
  S03["S03 · Values, data, and layout"]
  S04["S04 · Input, viewport, and grid"]
  S05["S05 · Progress and views"]
  S06["S06 · Controls and applications"]
  S07["S07 · Designer and tools"]
  S08["S08 · Visualization and diagrams"]
  S09["S09 · Qualification"]
  S01 --> S02
  S01 --> S03
  S02 --> S04
  S03 --> S04
  S01 --> S05
  S03 --> S05
  S03 --> S06
  S04 --> S06
  S05 --> S06
  S01 --> S07
  S03 --> S07
  S02 --> S08
  S03 --> S08
  S02 --> S09
  S03 --> S09
  S04 --> S09
  S05 --> S09
  S06 --> S09
  S07 --> S09
  S08 --> S09
```

The chart pertains to the qualification of entire stages. Independent PRs may begin after satisfying their own issue conditions and gate.

## Proposed GPU substeps

```mermaid
flowchart LR
  F3["S02-f3 · Windows ANGLE/D3D11 integrated"]
  F4["S02-f4 · Integrated prototypes and blocker"]
  Interop["Supported interop, broader retirement and deployment qualification"]
  Shared["Additive Ganesh flush and checked submit"]
  Ganesh["A · S02-f4b · Windows and Android WSI proof integrated in #583"]
  GR["B · Graphite Vulkan · #574"]
  Local["Pinned local presentation evidence · #575 integrated"]
  Framework["Windows native form and shared Graphite frame lease"]
  GraphiteNext["S02-f9 · #629 · Windows and physical Android passed"]
  E["S02-e · Integrated GPU prototypes"]
  D3DProof["C · S02-f7 · Native Ganesh Direct3D 12 offscreen"]
  D3DPresent["Local DXGI HWND and debug evidence"]
  D3DIntegration["S02-f8 · Experimental Form and Software recovery proof"]
  D3DRelease["Supported binding and distribution · SkiaSharp #5988"]
  D3DMatrix["S02-g3 · Native D3D12 hardware qualification"]
  AndroidLife["Android SurfaceView lifecycle · #576"]
  GraphiteCache["Graphite provider and content revision diagnostics"]
  Gate["vulkan-feasibility · blocked pending supported interop and owner decision"]
  F5["S02-f5 · Windows experimental Form integrated in #584"]
  F6["S02-f6 · Android host and exact APK replay integrated in #585"]
  F10["S02-f10 · Windows x64 shared retirement integrated in #586"]
  CoreWsi["#631 · Physical Android core WSI and maintenance1 control"]
  CoreProof["Direct Android core-only WSI terminal NO-GO"]
  PairProof["#630 · Physical Android profiles and rollback passed"]
  FApproved["Approved Windows and Android production integration"]
  Windows["#566 · #634 · Windows two-window diagnostic smoke"]
  Multiple["#633 · Bounded Windows multiwindow timeout evidence"]
  Resize["#572 · Resize correction integrated"]
  Stable["#579 · Stable SkiaSharp 4.158.1"]
  Cache["D · #570 · Shared caches and uploads"]
  Egl["#571 · Android surface and retention"]
  G1["S02-g1 · Rendering and Composition Engine 2.0"]
  HReq["#435 or #436 plus baseline-perf, as applicable"]
  H["S02-h · Independent PRs"]
  S3Req["S01 and specific issue prerequisites"]
  S3["S03 · Independent PRs"]
  G1Done["S02-g1 · Final validation on all accepted backends"]
  G2["S02-g2 · Hardware qualification and compatibility"]
  F3 --> F4 --> Ganesh --> Interop --> Gate
  Shared -.->|Common operations| Ganesh
  F4 --> GR --> Local
  Local --> Framework
  Local --> AndroidLife
  Framework -.->|Evidence for a supported path| Interop
  AndroidLife -.->|Lifecycle evidence| Interop
  Framework --> GraphiteCache
  Framework --> GraphiteNext
  AndroidLife --> GraphiteNext
  E --> D3DProof --> D3DPresent
  Shared --> D3DPresent
  D3DPresent -->|Owner-approved local pair| D3DIntegration --> D3DMatrix
  D3DRelease --> D3DMatrix
  Ganesh --> F5 --> F6
  F6 --> F10
  F10 -.->|Separate compatibility experiment| CoreWsi
  CoreWsi --> CoreProof
  CoreProof -.->|Blocks only the core-only Android profile| Interop
  PairProof -.->|Supported distribution review| Interop
  F10 -->|Review shared retirement before Graphite-specific qualification| GraphiteNext
  F10 --> Multiple
  Multiple -.->|Bounded Windows ownership evidence| Interop
  F5 -.->|Windows experimental evidence| Interop
  F6 -.->|Android host evidence| Interop
  Gate --> FApproved --> G1Done
  F3 --> Windows --> G1
  F3 --> G1 --> G1Done --> G2
  Cache -.->|Attribution and workload evidence| G1
  Windows --> Resize --> Cache
  Stable --> Cache
  G1 -.->|Independent follow-up| Egl
  Windows --> G2
  HReq --> H
  S3Req --> S3
```

S02-f5 integrated after #583. S02-f6 integrated after exact physical Android host and teardown replay. #586 integrated the Windows x64 S02-f10 slice. #631 confirmed physical Android core WSI and the NX769J maintenance1 control. The direct core-only profile has a technical NO-GO for terminal retirement. This limits the available Android configurations. The physical maintenance1-backed Graphite and Android profile checks passed and their implementation evidence is integrated. Windows multiwindow retirement and #566 diagnostics contribute independent evidence. [Android scope](MODERNFORMSNEXT-2.0.0-VULKAN-CORE-WSI.md) [Shared lifecycle and compatibility](MODERNFORMSNEXT-2.0.0-VULKAN-SHARED-LIFECYCLE.md) Production adoption on each platform requires a passing decision from `vulkan-feasibility`. [Form qualification and Android scope](MODERNFORMSNEXT-2.0.0-GANESH-VULKAN-FRAMEWORK.md) Early S02-g1, S02-h and S03 can follow their own issue dependencies and owner approvals in parallel. The local Graphite experiments cover an actual Windows form and the separate Android SurfaceView lifecycle. The production Vulkan gate stays blocked. Graphite image-provider diagnostics can proceed independently. Record the exact resize revision for production #570 comparisons. [Experimental framework integration](MODERNFORMSNEXT-2.0.0-GRAPHITE-FRAMEWORK.md) S02-g2 requires #566, the approved integrations, and validated common optimizations on every accepted backend. Removing Vulkan from either platform requires technical evidence and separate owner approval. [GPU delivery](MASTER-PLAN.md#gpu-delivery-in-s02) · [Vulkan interop](MODERNFORMSNEXT-2.0.0-VULKAN-INTEROP-STRATEGY.md) · [Graphite research](MODERNFORMSNEXT-2.0.0-GRAPHITE-RESEARCH.md)

The Ganesh tracks share the candidate flush and submit operations. Vulkan release synchronization and DXGI retirement have separate proof requirements. S02-f9 covers Graphite. #570 initial stable Windows diagnostics are independent of new backend integration. [Ganesh interop](MODERNFORMSNEXT-2.0.0-GANESH-PRESENTATION-INTEROP.md) · [DXGI presentation](MODERNFORMSNEXT-2.0.0-DIRECT3D12-PRESENTATION.md)

### Rendering composition dependencies

```mermaid
flowchart LR
  Starting["#570 · Attribution and prototype evidence"]
  Revisions["#650 · Visual revisions"]
  Snapshots["#650 · Immutable CPU snapshots"]
  Damage["#651 · Real Form damage"]
  Budget["#652 · Ownership and CPU/GPU budgets"]
  Direct["#653 · GPU-native direct drawing"]
  Layers["#653 · Adaptive retained composition"]
  Large["#653 · Large-control rollout"]
  Recording["#338 · Immutable packets and pacing decision"]
  Matrix["#46 · Accepted backend evidence in S02-g2/g3"]
  Starting -.-> Revisions
  Revisions --> Snapshots
  Snapshots --> Damage
  Snapshots --> Budget
  Damage --> Direct
  Budget --> Direct
  Direct --> Layers --> Large
  Budget --> Recording
  Recording --> Matrix
  Large --> Matrix
```

The graph orders the production contract tests and the dependent recording decision. After shared lifecycle boundaries are verified, guarded frame-packet research can proceed alongside real-control work. Existing #338 presentation measurement, #566 Windows overhead and #571 Android EGL work can continue independently. S02-g2/g3 retain their backend-specific prerequisites. Targeted early qualification can use currently integrated renderers.

[Architecture and migration plan](MODERNFORMSNEXT-2.0.0-RENDERING-ENGINE-2.md) · [S02-g1 direction](MASTER-PLAN.md#rendering--composition-engine-20)

### Shared composition implementation dependencies

| Surface | Dependency and integration boundary |
| --- | --- |
| Control content and backing revisions | The shared revision foundation landed in [#658](https://github.com/ProGraMajster/ModernFormsNext/pull/658). [#656](https://github.com/ProGraMajster/ModernFormsNext/pull/656) consumes the completed bitmap revision. Preserve remaining paint work from reentrant invalidation. |
| WindowBase and PaintEventArgs | Combine damage selection from [#657](https://github.com/ProGraMajster/ModernFormsNext/pull/657) with the final-canvas snapshot scope from [#656](https://github.com/ProGraMajster/ModernFormsNext/pull/656). Pass a frame snapshot capability only to drawing on that same final canvas. Isolated raster children own their own pixel lifetime. |
| Mixed composition | [#655](https://github.com/ProGraMajster/ModernFormsNext/pull/655) shares child order and painters. A directly drawn opaque panel can coexist with isolated raster leaves. Groups requiring isolation keep the flattened fallback until equivalent behavior is qualified. |
| Resource ownership | The WindowKit ledger can supply independent caps to snapshots, retained backings and promoted textures. Connect it to backend-specific context ownership and completion before returning GPU credits. [Native GL evidence](https://github.com/ProGraMajster/ModernFormsNext/blob/17147dc6b972123a64118f7cd48cb443b85b029b/docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-S02-G1-GL-RESOURCE-RETIREMENT.md) |
| Rendering and presentation | Android needs canonical damage ingress scoped to a native host epoch. DXGI flip-discard and Vulkan image reacquisition continue to require a complete image or independently proven repair. |
| Large controls and recording | Gate collection promotion on stable retained layers and ownership. Measure #338 on immutable inputs and real completion once those contracts can supply them. |

The pairwise merge previews for #655, #656, and #657 find overlapping lab CLI entries, lab documentation and benchmark registry additions. Preserve both metrics branches and all probe entry points when composing them. The preview combines the shared production source paths without a textual conflict.

Experimental prototypes can proceed in parallel under their gates. Production candidates still need a merged-base test of shared Control, WindowBase, damage, and PaintEventArgs paths.

The local A, C and D integration proof passed 79 Headless and 26 core tests. A raster Button below a directly drawn Panel created and reused a snapshot on the final canvas. A separate child bitmap pass did not receive that cache. The verified proof combines the lab CLI and preserves all benchmark records. GPU budget integration remains a separate consumer change.

## Technical critical paths

Software and scroll paths converge in #454. GPU and Android are separate release conditions. The Experimental status changes after the full matrix and owner acceptance.

```mermaid
flowchart LR
  G_baseline_perf["Baseline software measurement 3.x"]
  I181["#181"]
  I401["#401"]
  I408["#408"]
  I419["#419"]
  I450["#450"]
  I451["#451"]
  I452["#452"]
  I453["#453"]
  I454["#454"]
  G_pacing_contract["Presentation and backpressure measurement"]
  G_release_qualification["2.0.0 candidate for owner decision"]
  G_scroll_qualified["Common scroll path qualification"]
  G_software_4x["Software migration qualification"]
  G_stage1_integrated[".NET and VSTest compatibility"]
  G_baseline_perf ==> I419
  I181 ==> I408
  I401 ==> I454
  I408 ==> I453
  I419 ==> G_software_4x
  I450 ==> I454
  I451 ==> I454
  I452 ==> I401
  I453 ==> I450
  I453 ==> I451
  I453 ==> I452
  I454 ==> G_scroll_qualified
  G_pacing_contract ==> I454
  G_scroll_qualified ==> G_release_qualification
  G_software_4x ==> G_pacing_contract
  G_stage1_integrated ==> G_baseline_perf
```

Other important branches revalidate properties, progress, and execution in the Designer. The owner chose and integrated WGL, ANGLE/D3D11, and Android EGL/GLES. Vulkan platform decisions use the formal feasibility gate.

- [#194](ISSUES-AUDIT.md#issue-194) → `style-precedence` → [#177](ISSUES-AUDIT.md#issue-177) → [#178](ISSUES-AUDIT.md#issue-178).
- [#212](ISSUES-AUDIT.md#issue-212) → [#206](ISSUES-AUDIT.md#issue-206) → [#207](ISSUES-AUDIT.md#issue-207) → [#215](ISSUES-AUDIT.md#issue-215) → [#224](ISSUES-AUDIT.md#issue-224) → [#227](ISSUES-AUDIT.md#issue-227) → [#222](ISSUES-AUDIT.md#issue-222).
- [#44](ISSUES-AUDIT.md#issue-44) → `designer-support-matrix` → [#486](ISSUES-AUDIT.md#issue-486) → [#40](ISSUES-AUDIT.md#issue-40).
- `software-4x` → `gpu-prototypes` → `gpu-selection` → [#46](ISSUES-AUDIT.md#issue-46) → `gpu-qualified` → `release-qualification`.
- `software-4x` → `pacing-contract` → `gpu-selection` → [#46](ISSUES-AUDIT.md#issue-46) → `gpu-qualified` → `android-qualification` → `release-qualification`.

`software-4x` is conditionally accepted for development. The
`pacing-contract` evidence remains partial after the S02-d merge.
S02-e added hardware measurements. The owner approved `gpu-selection`, and the first three opt-in backends are integrated. The Vulkan gate remains separate.
Swap timing alone cannot establish Windows VSync, compositor presentation,
physical scanout, or input-to-display latency.
[S02-e report](MODERNFORMSNEXT-2.0.0-S02-E-REPORT.md)
- [#194](ISSUES-AUDIT.md#issue-194) → [#177](ISSUES-AUDIT.md#issue-177) → [#178](ISSUES-AUDIT.md#issue-178) → [#404](ISSUES-AUDIT.md#issue-404).
- [#538](ISSUES-AUDIT.md#issue-538) → `android-qualification` → `release-qualification`.
- [#537](ISSUES-AUDIT.md#issue-537) → `android-qualification` → `release-qualification`.

## How we resolve apparent cycles

- Descriptions of #212 and #206 cross-reference each other. The common #212 model is the contract for the #206 adapter and #213 tracker. The model does not depend on UI.
- #223 analyzes #215 but must precede its target API. #224 uses a single implementation of the base transition. #226 coordinates parameters and ownership without delaying initial private trials.
- #401, #408, #450–#453, and #449 describe related phases. First establish physics and owner, then integrations and settle. #449 accounts for #454 evidence and does not impose a condition before completing remaining work.
- #61 and #364 can exchange descriptors through a read-only seam, while public editing remains a separate resolution. #403 utilizes DevTools and uses existing AccessibleObject.
- CSS #404 remains without a milestone, but the plan includes it after #194, #177, and #178. ControlTemplate is separate. #419 waits for baseline measurement, while full #114 may continue developing.

## Removed planning cycles

In the working queue, there were six cycles involving soft dependencies. These arose from equating re-checking or reuse with deployment order. Their resolution is below.

- [#174](ISSUES-AUDIT.md#issue-174), [#335](ISSUES-AUDIT.md#issue-335), [#336](ISSUES-AUDIT.md#issue-336). Baseline trim/AOT may emerge independently. Re-qualification after metadata changes does not block the start of #336.
- [#207](ISSUES-AUDIT.md#issue-207), [#217](ISSUES-AUDIT.md#issue-217). #207 establishes geometry. #217 extends it with orientations and markers.
- [#208](ISSUES-AUDIT.md#issue-208), [#233](ISSUES-AUDIT.md#issue-233). #208 defines rendering outcome. #233 maps new sources and tokens to this contract.
- [#229](ISSUES-AUDIT.md#issue-229), [#297](ISSUES-AUDIT.md#issue-297). Read-only history may extract time geometry. The Scrubber may share it later.
- [#337](ISSUES-AUDIT.md#issue-337), [#419](ISSUES-AUDIT.md#issue-419). Corpus and measurement of 3.x may precede migration. Comparison of 4.x becomes the migration criterion.
- [#452](ISSUES-AUDIT.md#issue-452), [#453](ISSUES-AUDIT.md#issue-453). Owner/cancel contract is based on scroll-to-visibility #163. Animated API #452 uses the established owner.

## Gates and partial cases

```mermaid
flowchart LR
  G_android_qualification["Android aggregate qualification"]
  G_baseline_perf["Baseline software measurement 3.x"]
  G_designer_support_matrix["IDE, OS, SDK, and host types matrix"]
  G_gpu_prototypes["Early GPU prototypes"]
  G_gpu_qualified["Qualification of the accepted GPU scope"]
  G_vulkan_feasibility["Physical Vulkan feasibility and safe Skia presentation handoff"]
  G_gpu_selection["Selection of backends and presentation contract"]
  G_grid_view_contract["Common geometry contract and row identity"]
  I109["#109"]
  I194["#194"]
  I223["#223"]
  I402["#402"]
  I419["#419"]
  I44["#44"]
  I454["#454"]
  I46["#46"]
  I537["#537"]
  I538["#538"]
  G_pacing_contract["Presentation and backpressure measurement"]
  G_progress_effects["Phase primitives and clip effects"]
  G_release_qualification["2.0.0 candidate for owner decision"]
  G_scroll_anchor_policy["Anchor and viewport position rules"]
  G_scroll_qualified["Common scroll path qualification"]
  G_software_4x["Software migration qualification"]
  G_stage1_integrated[".NET and VSTest compatibility"]
  G_style_precedence["Value and invalidation matrix"]
  G_android_qualification --> G_release_qualification
  G_baseline_perf --> G_software_4x
  G_designer_support_matrix --> G_release_qualification
  G_gpu_prototypes --> G_gpu_selection
  G_gpu_qualified --> G_android_qualification
  G_gpu_qualified --> G_release_qualification
  G_gpu_selection --> G_gpu_qualified
  G_gpu_selection --> G_vulkan_feasibility --> G_gpu_qualified
  I109 --> G_android_qualification
  I194 --> G_style_precedence
  I223 --> G_progress_effects
  I402 --> G_android_qualification
  I419 --> G_software_4x
  I44 --> G_designer_support_matrix
  I454 --> G_scroll_qualified
  I46 --> G_gpu_qualified
  I537 --> G_android_qualification
  I538 --> G_android_qualification
  G_pacing_contract --> G_gpu_selection
  G_pacing_contract --> G_scroll_qualified
  G_scroll_qualified --> G_android_qualification
  G_scroll_qualified --> G_release_qualification
  G_software_4x --> G_gpu_prototypes
  G_software_4x --> G_pacing_contract
  G_software_4x --> G_release_qualification
  G_stage1_integrated --> G_baseline_perf
  G_stage1_integrated --> G_designer_support_matrix
  G_stage1_integrated --> G_grid_view_contract
  G_stage1_integrated --> G_scroll_anchor_policy
  G_style_precedence --> G_release_qualification
```

| Gate | Requirement | Evidence |
| --- | --- | --- |
| `stage1-integrated` | base | Merged, required CI and .NET consumers 10/11, Designer in a real project. |
| `baseline-perf` | `stage1-integrated` | Satisfied for Windows software 3.x after PR integration #557. Metadata and versioned data are in [the S02 report](MODERNFORMSNEXT-2.0.0-S02-A-REPORT.md). Full PerformanceLab continues to develop. |
| `software-4x` | `baseline-perf`, [#419](ISSUES-AUDIT.md#issue-419) | Comparison of 3.x/4.x, NuGet/RID, toolchain, runtime, and Designer with unchanged renderer type. |
| `pacing-contract` | `software-4x` | Accepted method for separating tick, paint, and present, and the decision on UI-thread vs. experiment. A separate render thread requires evidence of benefit. |
| `style-precedence` | [#194](ISSUES-AUDIT.md#issue-194) | Documented resolution of effective value and repaint/layout scope before expanding selectors. |
| `scroll-anchor-policy` | `stage1-integrated` | Distinguish the active anchor ItemsControl from #346 and establish offset/extent/anchor transaction before dynamic scroll matrix. |
| `grid-view-contract` | `stage1-integrated` | One index scheme and clip/frozen, source/view and event mapping. Allows separate implementations for filtering, layout, and selection. |
| `progress-effects` | [#223](ISSUES-AUDIT.md#issue-223) | Confirm renderer-independent primitive before common shimmer/arc. Static skeleton has its own input. |
| `designer-support-matrix` | `stage1-integrated`, [#44](ISSUES-AUDIT.md#issue-44) | Explicit boundary between standard data VSIX and executable preview qualification, separate TFM and installation evidence. |
| `scroll-qualified` | `pacing-contract`, [#454](ISSUES-AUDIT.md#issue-454) | Windows and Android report under versioned conditions, declaration of only measured combinations. |
| `release-qualification` | `software-4x`, `scroll-qualified`, `style-precedence`, `designer-support-matrix`, `gpu-qualified`, `android-qualification` | Each accepted feature and deviation has an explicit disposition. Strict CI and separate approval for final integration and publication. If Android remains Experimental, a gap report and accepted release scope are required. Stable Android requires the full matrix. |
| `gpu-prototypes` | `software-4x` | Comparison of Windows Direct3D/ANGLE/OpenGL/Vulkan and Android GLES/Vulkan. Criteria: availability, native/RID resources, driver, lifecycle, and footprint. Metal and other platforms as future extensions. |
| `gpu-selection` | `gpu-prototypes`, `pacing-contract` | Owner accepts the set of backends or provides a justified exception. The current UI-thread is the base. A separate render thread is conditional. |
| `vulkan-feasibility` | `gpu-selection`, integrated S02-f3 | Hardware Skia, safe acquire/render/submit/present, lifecycle and device/surface evidence, deployment and fallback, separate platform decisions by the owner. Blocked on a supported handoff and release qualification. #583 and S02-f5 contribute integrated experimental evidence. S02-f6 contributes prior Android host results and tracks a pending exact-candidate replay. [Form report](MODERNFORMSNEXT-2.0.0-GANESH-VULKAN-FRAMEWORK.md) |
| `gpu-qualified` | `gpu-selection`, `vulkan-feasibility`, [#46](ISSUES-AUDIT.md#issue-46), [#566](https://github.com/ProGraMajster/ModernFormsNext/issues/566) before S02-g2 | Hardware results and safe software fallback, precise declaration of supported combinations. Total no-go with evidence and owner approval constitutes a documented exception, not automatic satisfaction. |
| `android-qualification` | `scroll-qualified`, `gpu-qualified`, [#537](ISSUES-AUDIT.md#issue-537), [#538](ISSUES-AUDIT.md#issue-538), [#109](ISSUES-AUDIT.md#issue-109), [#402](ISSUES-AUDIT.md#issue-402) | Android evidence from devices and compatible APKs, covering every matrix entry. Change to Experimental only after scope and evidence approval by the owner. With gaps, it remains Experimental. |

`progress-effects` gate includes the animated part of #234. Static placeholder has its own independent scope.

## Area graphs

Nodes without edges have justification and soft dependencies in the audit. Numbers refer to [audytu](ISSUES-AUDIT.md).

### S01 · .NET compatibility and selective validation

```mermaid
flowchart TB
  subgraph W_S01_a[S01-a]
    I436["#436 (Testing) Evaluate .NET 11 test runner improvements and…"]
  end
  subgraph W_S01_b[S01-b]
    I435["#435 Add .NET 11 support while preserving .NET 10 LTS compatibility"]
  end
```

Historical dependencies are closed.

### S02 · Base measurements, software migration, and GPU acceleration

```mermaid
flowchart TB
  subgraph W_S02_a[S02-a]
    I114["#114 Add dedicated PerformanceLab benchmark and stress-test…"]
    I58["#58 Add runtime performance overlay, profiling counters and…"]
  end
  subgraph W_S02_b[S02-b]
    I64["#64 Add headless TestHost and application UI testing infrastructure"]
  end
  subgraph W_S02_c[S02-c]
    I337["#337 (Text) Audit glyph fallback, emoji and multilingual font shaping"]
    I419["#419 (Rendering) Upgrade SkiaSharp 3.x to latest stable 4.x"]
  end
  subgraph W_S02_d[S02-d]
    I338["#338 (Rendering) Evaluate dedicated render thread and frame…"]
  end
  subgraph W_S02_e[S02-e]
    I46["#46 GPU Accelerated support like Avalonia.OpenGL,Avalonia.Vulkan…"]
  end
  subgraph W_S02_h[S02-h]
    I438["#438 (Rendering) Add scoped bulk UI mutation with layout and…"]
    I439["#439 (Windowing) Add optional deferred first reveal after initial…"]
  end
  G_baseline_perf["Baseline software measurement 3.x"]
  G_gpu_selection["Selection of backends and presentation contract"]
  I435["#435"]
  I436["#436"]
  G_software_4x["Software migration qualification"]
  G_baseline_perf --> I419
  G_baseline_perf --> I438
  G_baseline_perf --> I439
  G_gpu_selection --> I46
  I419 --> I338
  I419 --> I46
  I435 --> I337
  I435 --> I419
  I435 --> I439
  I436 --> I114
  I436 --> I438
  I436 --> I58
  I436 --> I64
  G_software_4x --> I338
```

Based on 4.x, backends and pacing can be investigated independently on a common scenario. Integrate UI thread, surface, and fallback contracts sequentially.

### S03 · Value, data, layout, and platform contracts

```mermaid
flowchart TB
  subgraph W_S03_a[S03-a]
    I194["#194 Audit and formalize style/property value precedence"]
    I174["#174 Add attached-property infrastructure for cross-cutting…"]
  end
  subgraph W_S03_b[S03-b]
    I335["#335 (Performance) Investigate typed/compiled binding fast paths…"]
    I175["#175 Add strongly typed expression-based data binding API"]
    I176["#176 Add MultiBinding and value-converter composition"]
  end
  subgraph W_S03_c[S03-c]
    I341["#341 (DataBinding) Add asynchronous source bindings with…"]
  end
  subgraph W_S03_d[S03-d]
    I179["#179 Add reusable DataTemplate and template-selection infrastructure"]
    I191["#191 Add BindableLayout-style item generation for ordinary layout…"]
  end
  subgraph W_S03_e[S03-e]
    I177["#177 Add style classes and selector-based style matching"]
    I178["#178 Add pseudo-state selectors integrated with existing Visual…"]
    I404["#404 (Styling) Investigate optional CSS-compatible stylesheet…"]
  end
  subgraph W_S03_f[S03-f]
    I173["#173 Add extensible Behavior<T> attachment system"]
    I172["#172 Proposal: Optional code-first declarative UI API"]
  end
  subgraph W_S03_g[S03-g]
    I14["#14 Add JSON-based localization system"]
  end
  subgraph W_S03_h[S03-h]
    I183["#183 Add device capability and form-factor abstraction"]
    I309["#309 (Platform Services) Define cross-platform hardware service…"]
    I437["#437 (API Design) Evaluate C# 15 union types and closed…"]
  end
  subgraph W_S03_i[S03-i]
    I340["#340 (Layout) Add adaptive layout triggers and responsive breakpoints"]
    I189["#189 Add FlexLayout container"]
  end
  subgraph W_S03_j[S03-j]
    I182["#182 Add optional application builder and…"]
  end
  I435["#435"]
  I436["#436"]
  G_style_precedence["Value and invalidation matrix"]
  I175 --> I176
  I177 --> I178
  I177 --> I404
  I178 --> I404
  I179 --> I172
  I179 --> I191
  I183 --> I309
  I183 --> I340
  I194 --> I174
  I194 --> I177
  I194 --> I179
  I194 --> I340
  I194 --> I404
  I309 --> I437
  I335 --> I175
  I435 --> I437
  I436 --> I194
  I436 --> I335
  G_style_precedence --> I177
  G_style_precedence --> I178
  G_style_precedence --> I340
```

Binding, values, layout, and device facts have separate streams. Change the canonical resolver in one PR at a time.

### S04 · Input, scrolling, integrations, and large data

```mermaid
flowchart TB
  subgraph W_S04_a[S04-a]
    I181["#181 Add unified pointer/touch gesture recognizers"]
  end
  subgraph W_S04_b[S04-b]
    I408["#408 (Scrolling) Investigate configurable inertial physics and…"]
    I453["#453 (Scrolling) Define nested scroll ownership, edge handoff and…"]
  end
  subgraph W_S04_c[S04-c]
    I450["#450 (Android)(Scrolling) Implement touch fling and optional…"]
    I451["#451 (Windows)(Scrolling) Add smooth high-resolution wheel and…"]
  end
  subgraph W_S04_d[S04-d]
    I452["#452 (Scrolling) Add cancellable animated ScrollTo and…"]
    I401["#401 (Scrolling) Add configurable snap points and snap alignment"]
  end
  subgraph W_S04_e[S04-e]
    I454["#454 (Scrolling)(Testing) Qualify 60–144 Hz smooth scrolling,…"]
    I449["#449 (Scrolling) Smooth Scrolling 2.0 — cross-platform motion and…"]
  end
  subgraph W_S04_f[S04-f]
    I109["#109 Complete Android hardware shortcut forwarding and modifier…"]
    I402["#402 (Platform Services) Add software keyboard visibility and…"]
    I45["#45 Add dynamic Windows 11 accent color and system theme integration"]
  end
  subgraph W_S04_g[S04-g]
    I57["#57 Add cross-platform Clipboard and runtime Drag & Drop…"]
    I308["#308 (Windows) Implement native OS Drag & Drop for files, images…"]
  end
  subgraph W_S04_h[S04-h]
    I378["#378 (Overlay) Investigate shared overlay and popup placement manager"]
    I354["#354 (Input) Add reusable autocomplete/suggestion provider…"]
  end
  subgraph W_S04_i[S04-i]
    I250["#250 (DataGridView) Add frozen columns with independent…"]
    I251["#251 (DataGridView) Add optional column header filtering and…"]
    I351["#351 (DataGridView) Add column chooser and persisted column layouts"]
  end
  subgraph W_S04_j[S04-j]
    I353["#353 (TreeView) Add viewport virtualization and recycling for…"]
  end
  G_grid_view_contract["Common geometry contract and row identity"]
  I309["#309"]
  G_pacing_contract["Presentation and backpressure measurement"]
  G_scroll_anchor_policy["Anchor and viewport position rules"]
  G_scroll_qualified["Common scroll path qualification"]
  G_grid_view_contract --> I250
  G_grid_view_contract --> I251
  G_grid_view_contract --> I351
  I181 --> I408
  I181 --> I453
  I250 --> I351
  I309 --> I402
  I401 --> I454
  I408 --> I450
  I408 --> I451
  I408 --> I453
  I450 --> I454
  I451 --> I454
  I452 --> I401
  I452 --> I454
  I453 --> I401
  I453 --> I450
  I453 --> I451
  I453 --> I452
  I453 --> I454
  I454 --> I449
  I57 --> I308
  G_pacing_contract --> I454
  G_scroll_anchor_policy --> I453
  G_scroll_anchor_policy --> I454
  G_scroll_qualified --> I449
```

Once backend boundaries are established, the grid model and popup can be developed in parallel. Change the viewport owner sequentially.

### S05 · Progress model and progress controls

```mermaid
flowchart TB
  subgraph W_S05_a[S05-a]
    I212["#212 (Progress) Design shared task progress model and reporting…"]
    I213["#213 (Progress) Implement optional ProgressTracker with weighted…"]
  end
  subgraph W_S05_b[S05-b]
    I206["#206 (ProgressBar) Add segmented progress model and…"]
    I207["#207 (ProgressBar) Render weighted multicolor segments and…"]
    I208["#208 (ProgressBar) Visualize per-segment outcome statuses and…"]
  end
  subgraph W_S05_c[S05-c]
    I209["#209 (ProgressBar) Optional segment labels, status icons and…"]
    I210["#210 (Designer) Support segmented ProgressBar editing and…"]
    I211["#211 (Demo/Docs) Segmented ProgressBar examples, tests and usage…"]
  end
  subgraph W_S05_d[S05-d]
    I223["#223 (ProgressBar) Define animation architecture, preset taxonomy…"]
    I215["#215 (ProgressBar) Add smooth value transitions and customizable…"]
    I224["#224 (ProgressBar) Implement built-in value-transition animations"]
    I225["#225 (ProgressBar) Implement built-in animated fill effects"]
    I226["#226 (ProgressBar) Support developer-defined transition…"]
  end
  subgraph W_S05_e[S05-e]
    I214["#214 (ProgressBar) Add optional indeterminate per-segment rendering"]
    I216["#216 (ProgressBar) Add buffered progress display"]
    I217["#217 (ProgressBar) Support direction/orientation and threshold…"]
  end
  subgraph W_S05_f[S05-f]
    I219["#219 (Progress) Add opt-in throughput and ETA estimator"]
    I228["#228 (Progress) Add optional progress history and diagnostic sampling"]
    I229["#229 (ProgressTimeline) Add optional progress history…"]
    I231["#231 (Progress) Add opt-in forecast range visualization"]
  end
  subgraph W_S05_g[S05-g]
    I233["#233 (Progress) Bind multiple progress sources and semantic…"]
    I218["#218 (TaskProgressView) Introduce multi-task progress visualization"]
    I220["#220 (ProgressRing) Evaluate and implement circular progress…"]
  end
  subgraph W_S05_h[S05-h]
    I221["#221 (Progress) Optional segment interaction and details integration"]
    I230["#230 (Progress) Add milestone/checkpoint model and ProgressBar…"]
    I232["#232 (ProgressBar) Add responsive density and compact…"]
  end
  subgraph W_S05_i[S05-i]
    I227["#227 (Designer) Configure and preview ProgressBar animation…"]
    I222["#222 (Progress) Designer, documentation and demo coverage for…"]
  end
  subgraph W_S05_j[S05-j]
    I234["#234 Add reusable Skeleton Loading controls and loading-state…"]
  end
  G_progress_effects["Phase primitives and clip effects"]
  I206 --> I207
  I206 --> I210
  I206 --> I223
  I207 --> I208
  I207 --> I209
  I207 --> I214
  I207 --> I215
  I207 --> I217
  I207 --> I225
  I208 --> I211
  I208 --> I218
  I208 --> I233
  I209 --> I210
  I209 --> I221
  I209 --> I232
  I210 --> I211
  I210 --> I222
  I210 --> I227
  I211 --> I222
  I212 --> I206
  I212 --> I213
  I212 --> I220
  I212 --> I230
  I213 --> I218
  I213 --> I219
  I213 --> I228
  I213 --> I233
  I215 --> I224
  I215 --> I232
  I216 --> I231
  I217 --> I230
  I218 --> I222
  I219 --> I228
  I219 --> I231
  I220 --> I222
  I221 --> I222
  I223 --> I214
  I223 --> I215
  I223 --> I224
  I223 --> I225
  I223 --> I226
  I224 --> I227
  I225 --> I227
  I226 --> I227
  I227 --> I222
  I228 --> I229
  I231 --> I222
  I232 --> I222
  I233 --> I222
  G_progress_effects --> I234
```

The model and renderer have a defined order. Tracker, history, and read-only visualizations can run alongside Designer on agreed-upon snapshots.

### S06 · Application composition, documents, and controls

```mermaid
flowchart TB
  subgraph W_S06_a[S06-a]
    I116["#116 Add in-app notification, Toast, Snackbar and InfoBar system"]
    I21["#21 Add dockable workspace and document layout system"]
  end
  subgraph W_S06_b[S06-b]
    I20["#20 Add cross-platform WebView control"]
  end
  subgraph W_S06_c[S06-c]
    I86["#86 Complete the portable RichTextBox compatibility surface"]
    I87["#87 Complete Markdown editing interactions and large-document…"]
  end
  subgraph W_S06_d[S06-d]
    I235["#235 (ImageViewer) Design standalone image viewing control and…"]
  end
  subgraph W_S06_e[S06-e]
    I257["#257 (ToolBar) Add responsive priority-based overflow menu"]
    I256["#256 (Ribbon) Add adaptive group layout, contextual tabs and…"]
    I254["#254 (StatusBar) Add optional multi-section status items, layout…"]
  end
  subgraph W_S06_f[S06-f]
    I255["#255 (NavigationPane) Add opt-in Expanded/Compact modes, groups…"]
    I267["#267 (Wizard/Stepper) Add reusable multi-step workflow presenter…"]
  end
  subgraph W_S06_g[S06-g]
    I277["#277 (Control) Add standalone SplitButton with primary action and…"]
    I278["#278 (SegmentedControl) Add themed segmented selection control"]
    I279["#279 (MultiSelectComboBox) Add dropdown control for selecting…"]
  end
  subgraph W_S06_h[S06-h]
    I280["#280 (AvatarView) Add reusable profile avatar with initials and…"]
    I283["#283 (Badge) Add status/count badge primitive and overlay presenter"]
    I284["#284 (Card) Add general-purpose styled content card container…"]
    I282["#282 (Accordion) Add multi-section expandable/collapsible content…"]
  end
  subgraph W_S06_i[S06-i]
    I288["#288 (NumericUpDown) Add horizontal inline +/- input-stepper…"]
    I289["#289 (Knob) Add rotary value selector control with configurable…"]
    I292["#292 (ActivityIndicator) Add reusable indeterminate loading…"]
  end
  I340["#340"]
  I378["#378"]
  I257 --> I256
  I340 --> I255
  I378 --> I116
  I378 --> I257
  I378 --> I277
  I378 --> I279
```

Various families, documents, and WebView can proceed independently. Common overflow and popup are created earlier respectively.

### S07 · Tools, accessibility, and compatibility qualification

```mermaid
flowchart TB
  subgraph W_S07_a[S07-a]
    I44["#44 Add multi-targeting and compatibility for older supported…"]
    I336["#336 (Compatibility) Audit NativeAOT and trimming for…"]
  end
  subgraph W_S07_b[S07-b]
    I59["#59 Add accessibility and platform UI automation infrastructure"]
  end
  subgraph W_S07_c[S07-c]
    I61["#61 Add runtime Developer Tools and Visual Tree Inspector"]
    I364["#364 (Controls) Extract reusable PropertyInspector from Designer…"]
    I403["#403 (DevTools) Add accessibility tree inspector and automated audits"]
  end
  subgraph W_S07_d[S07-d]
    I97["#97 Add agent automation bridge and optional MCP adapter for…"]
    I410["#410 (Testing) Add deterministic input recording and replay"]
  end
  subgraph W_S07_e[S07-e]
    I440["#440 (Designer / AI) Expose semantic design-document operations…"]
    I43["#43 Add Hot Reload for ModernFormsNext UI and .mfdesign documents"]
  end
  subgraph W_S07_f[S07-f]
    I486["#486 Qualify the Designer LPAC policy before enabling executable…"]
    I40["#40 Add safe design-time execution and control isolation"]
  end
  subgraph W_S07_g[S07-g]
    I555["#555 (Designer) Qualify C# 15 syntax in the standard data Designer"]
  end
  G_designer_support_matrix["IDE, OS, SDK, and host types matrix"]
  I435["#435"]
  G_designer_support_matrix --> I40
  G_designer_support_matrix --> I486
  I435 --> I336
  I435 --> I44
  I435 --> I555
  I44 --> I486
  I440 --> I43
  I486 --> I40
  I61 --> I403
```

Standard Designer, accessibility, and compatibility have independent paths. Security evidence precedes enabling execution.

### S08 · Data visualization and diagrams

```mermaid
flowchart TB
  subgraph W_S08_a[S08-a]
    I188["#188 Add reusable custom drawing surface API"]
  end
  subgraph W_S08_b[S08-b]
    I16["#16 Add charts, diagrams and data visualization"]
  end
  subgraph W_S08_d[S08-d]
    I281["#281 (CurveEditor) Add interactive 2D curve/transfer-function…"]
    I296["#296 (CalendarHeatmap) Add GitHub-style daily activity heatmap…"]
    I297["#297 (TimelineScrubber) Add reusable seekable timeline with…"]
  end
  I188 --> I16
```

After the data contract is established, separate chart family renderers are created. CPU and GPU hardware qualification are performed independently.

### S09 · Aggregate Android qualification and release decision

```mermaid
flowchart TB
  subgraph W_S09_a[S09-a]
    I537["#537 Qualify CJK IMEs, candidate placement and additional…"]
    I538["#538 Qualify Android high refresh and extended physical-device…"]
  end
```

Hardware stations can work in parallel on a single candidate identifier.

### Composition qualification dependencies

- Integrated [#662](https://github.com/ProGraMajster/ModernFormsNext/pull/662) supplies the Windows ANGLE resize baseline for independent [#656](https://github.com/ProGraMajster/ModernFormsNext/pull/656) and [#663](https://github.com/ProGraMajster/ModernFormsNext/pull/663) qualification and retained paint in [#657](https://github.com/ProGraMajster/ModernFormsNext/pull/657).
- [#664](https://github.com/ProGraMajster/ModernFormsNext/pull/664) uses [#659](https://github.com/ProGraMajster/ModernFormsNext/pull/659) ownership and the [#656](https://github.com/ProGraMajster/ModernFormsNext/pull/656) and #657 opt-in paths. Retained visual recording in #338 needs completed per-backend lifetime and retirement contracts.
- [#663](https://github.com/ProGraMajster/ModernFormsNext/pull/663) extends [#655](https://github.com/ProGraMajster/ModernFormsNext/pull/655) to the stock CollectionView viewport. Real-window qualification precedes rollout to DataGridView and TreeView.
- The [text quality corpus](https://github.com/ProGraMajster/ModernFormsNext/blob/c1273add30db79f4aa57417379a1947929ed6c7a/docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-S02-G1-TEXT-QUALITY-CORPUS.md) precedes visible native text, interactive caret, accessibility and target-backend qualification. The raster leaf stays active until those gates pass.
- Android retained paint needs epoch-scoped damage transport and a backend preservation lease before partial damage controls the render extent.

The ANGLE changing-collection comparison depends on #664's explicit realization switch and an unchanged stock Form workload. A supplies immutable images to B. C preserves the backing independently of B, and D can render with or without A and C. Texture atlas and partial texture updates depend on consistent occurrence identity, byte-budget accounting, and confirmed retirement. Higher-DPI and custom-template composition retain their own pixel and behavior gates.

The Windows frame-clock decision uses the [clock and paint matrix](PERFORMANCE-BENCHMARKS.md#december-17-angle-frame-clock-and-paint-matrix) before choosing a compositor pacing policy. The opt-in animation frame source uses the shared scheduler. A per-window render-thread decision remains downstream of lifetime-safe command and presentation evidence.

The [post-#691 repeat](PERFORMANCE-BENCHMARKS.md#post-dispatcher-angle-matrix) precedes a scheduling policy decision. [#693](https://github.com/ProGraMajster/ModernFormsNext/pull/693) can qualify fallback and ownership independently. Physical output changes and presentation matching follow the single-monitor animation study. For row texture reuse, completion and size/format compatibility precede native ANGLE trials, then in-place updates, dirty regions, batching, an atlas and direct row painting.

### Independent binding, styling and input dependencies

- The [ANGLE factorial](PERFORMANCE-BENCHMARKS.md#angle-factorial-on-the-updated-development-base) separates mixed clients, snapshot admission and backing retention. Qualify visible CPU and presentation with native traces before combined rollout. Direct Composition at fractional DPI and typed CollectionView template admission have separate pixel, behavior and lifetime gates.

- [#668](https://github.com/ProGraMajster/ModernFormsNext/pull/668) → [#688](https://github.com/ProGraMajster/ModernFormsNext/pull/688) → [#175](ISSUES-AUDIT.md#issue-175). The typed getter prototype uses the existing Binding lifecycle. Descriptor and subscription attribution precedes API expansion.
- [#194](ISSUES-AUDIT.md#issue-194) → [#665](https://github.com/ProGraMajster/ModernFormsNext/pull/665) for attached metadata. The shared value precedence contract also governs [#177](ISSUES-AUDIT.md#issue-177) → [#178](ISSUES-AUDIT.md#issue-178) → [#404](ISSUES-AUDIT.md#issue-404). The [#689](https://github.com/ProGraMajster/ModernFormsNext/pull/689) syntax probe targets the integrated color rules. CSS pseudo-states depend on qualified Visual State resolution and transition interruption.
- The [#683](https://github.com/ProGraMajster/ModernFormsNext/pull/683) scheduler test correction is in the reviewed [#679](https://github.com/ProGraMajster/ModernFormsNext/pull/679) base. The integrated typed template slice continues through canonical item recycling and binding cleanup.
- [#681](https://github.com/ProGraMajster/ModernFormsNext/pull/681) and [#684](https://github.com/ProGraMajster/ModernFormsNext/pull/684) have independent device evidence. Physical Windows touch still qualifies gesture ownership for #684.
