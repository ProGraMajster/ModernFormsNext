# Native Direct3D 12 in a ModernFormsNext Form

S02-f8, 2026-12-05. The Windows x64 RTX 5090 experiment qualifies a real ModernFormsNext Form with the pinned Ganesh m159 pair. The adapter remains an internal qualification target. A supported binding, distribution decision and broader Windows matrix are prerequisites for public Direct3D 12 support. [Issue #578](https://github.com/ProGraMajster/ModernFormsNext/issues/578)

## Integration and source

[#581](https://github.com/ProGraMajster/ModernFormsNext/pull/581) merged into `develop/2.0.0` as `90cb99a6ce7aebb97dd8ba30e01c56dad669fe53` after the required build succeeded on `4119e98cd1e614b150c891041e6da31382aaca88`. That PR contains the separate standalone DXGI proof and pinned source patches. The Form implementation is `19a6b881929ed5b73e26acd4573cac6e8f2d3601`. [Required build](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/47552111541/job/145773990882) · [Standalone qualification](MODERNFORMSNEXT-2.0.0-DIRECT3D12-PRESENTATION.md)

The fixture verifies the app-local managed `2902fc0708df6ea9fa88e4d735233f6229caf6dd` and native `ed0e77d69fa1feb2672f5776085f4e7f2f37d1a4` assets before use. Their SHA-256 values are `ac85ce96b323c18ec5c5b93a909d27bc0051e5511550bdfd2f1c72edb49180d3` and `8e47413425d46eb3207ff6c75a46e4aa012c7faa93bc554da4f6421e052ab112`. The app verifies the loaded native module path. It reuses the already built assets. Framework and companion assemblies were built or copied from the stable dependency graph. The fixture references that framework output and uses Vortice 3.5.0 and the matching local Skia pair only in its own build and runtime directory. [Fixture instructions](../../../scripts/tests/fixtures/GpuQualification/Direct3D12/Framework/README.md)

## Architecture and synchronization

- The Form supplies a window-scoped `ExperimentalGpuSelection(Ganesh, Direct3D12, provider)` to `GpuRenderingBackend`. The new technology is internal. The public defaults and dependency versions are preserved.
- `WindowBase` uses its usual `IRenderingBackend`, `IWindowRenderSurface` and `IRenderFrame`. The existing control tree draws and handles layout and input through `PaintEventArgs` and `SKCanvas`. The platform adapter implements `IGpuRenderTargetProvider` and `IGpuRenderTarget` on an opaque child HWND while the parent keeps native input and GDI. The Form scenario is shared with the Windows Graphite fixture.
- The adapter owns the hardware adapter, device, direct queue, two-buffer flip-discard swapchain, Ganesh context, backbuffer wraps and queue fence. It waits on the acquired slot's last use only when outstanding. It checks tracked state at acquire, present flush, tracked state after flush, checked submit and DXGI `S_OK`, then signals the slot fence. An occluded DXGI status is excluded from successful presentation evidence.
- `PRESENT` and `COMMON` share numeric value zero. Evidence also depends on the native `kPresent` transition, same-queue ordering, checked return values and independent composed pixels. D3D supplies no semaphore signal, so a successful flush with `SemaphoresScheduled=false` is expected.
- Actual resize and DPI changes update the client-sized child and retire submitted work, drop surface, target and resource references, and replace the DXGI buffers. A frame invalidated by resize, hidden state or closing can be submitted and fenced without presenting it. At teardown, the queue fence protects pending references. If retirement times out on a still-live device, the fixture retains the session until process exit and records a failed qualification. This bounded experiment uses no process termination on fence timeout.
- Direct3D removal and reset map to the existing context-loss handling with one recreation attempt. Present, initialization, resize and drawable failures enter the existing Software fallback when enabled. A confirmed device removal queries DRED and abandons Ganesh before discarding the dead device's resources.

## Physical qualification

Windows build 26300, RTX 5090 driver 621.47, x64, .NET 10.0.15. The short runs used the interactive desktop. A dedicated `--probe-debug` returned `S_OK` without creating a window. DRED settings also returned `S_OK` in the Form runs.

| Run | Checked DXGI presents | Initialized / retired sessions | Injected failures | Debug errors | Sampler warnings |
| --- | ---: | ---: | ---: | ---: | ---: |
| Standard | 9 | 1 / 1 | 0 | Debug capture disabled | Debug capture disabled |
| Debug Layer | 9 | 1 / 1 | 0 | 0 | 1 |
| GPU-based validation | 9 | 1 / 1 | 0 | 0 | 1 |
| Initialization failure | 0 | 0 / 0 | 1 | Debug capture disabled | Debug capture disabled |
| Present failure | 9 | 1 / 1 | 1 | 0 | 1 |
| Resize failure | 9 | 1 / 1 | 1 | 0 | 1 |
| Drawable loss | 9 | 1 / 1 | 1 | 0 | 1 |
| Simulated device removal | 9 | 2 / 2 | 2 | 0 | 2 |
| Close inside an active frame lease | 9 | 1 / 1 | 0 | 0 | 1 |

All nine runs passed and produced JSON. Native Windows input exercised Button click and TextBox focus and character entry. Composed pixels verified the Form marker, PictureBox, Panel and moved animation Panel. A desktop capture verified that the Label pixels changed after click. CollectionView used the canonical `ScrollToItem` and verified a bounded realized range. Other checks covered three animation steps, resize from 500 × 368 to 560 × 410 physical pixels, synthetic `WM_DPICHANGED` at 150%, and correct content after minimize/restore and hide/show. This is pixel and lifecycle evidence. It does not measure scanout timing or physical input latency.

In the initialization case, the injection occurs before creating the session. In the resize case, it occurs after retiring and releasing the old buffers and immediately before `ResizeBuffers`. Drawable and present injections occur on the presentation path after real drawing was submitted. All five injected-failure runs verified composed Software pixels, and the live transitions retained the text and click state. The removal simulation caused two target attempts and two safe retirements. No physical device removal or reset occurred. DRED capture on actual driver loss and timeout quarantine were not exercised. The active-frame close path retired the unpresented work and cleared the renderer.

The sampler diagnostic is emitted when pinned Ganesh `GrD3DCpuDescriptorManager::createSampler` assigns `D3D12_COMPARISON_FUNC_ALWAYS` together with a non-comparison `D3D12_FILTER_MIN_MAG_MIP_POINT`. The runtime ignores the comparison field for that filter and emits `CreateSamplerComparisonFuncIgnored`. All messages were retained. No filter or sampler behavior changed. [Pinned sampler source](https://github.com/mono/skia/blob/324024938fc25799c3eb57f9665106c1d96a1a6f/src/gpu/ganesh/d3d/GrD3DCpuDescriptorManager.cpp#L93-L113)

The 14-file owner receipt is `2.0.0/S02-f8-direct3d12-framework/19a6b881929ed5b73e26acd4573cac6e8f2d3601`. Manifest SHA-256 is `48657fabd880ec3d5b2059e3b30d4fa18e734d3a5b307f9b494fb0a47ce93c63`. It covers the raw results, scoped build and test output, and a hash list of the executable and loaded inputs. The 29 selected renderer tests passed. The stable Windows PerformanceLab build, Direct3D Form fixture and reused Graphite Form fixture compiled. Graphite physical evidence was carried forward from its prior qualification.

## Upstream and next gates

- [SkiaSharp #5988](https://github.com/mono/SkiaSharp/issues/5988) proposes the Direct3D presentation API with the standalone fixture. The [update on #5977](https://github.com/mono/SkiaSharp/issues/5977#issuecomment-7443615703) records the shared flush and submit findings and separate Vulkan obligations.
- The descriptor-heap guard applies to both [Skia main](https://github.com/google/skia/blob/c893f1402d38e3b8838d71ce75f38f8de1957285/src/gpu/ganesh/d3d/GrD3DDescriptorHeap.cpp) and [mono/skia](https://github.com/mono/skia/blob/7ee3cab48b7b1a8324625988fcefea4eb23a8b92/src/gpu/ganesh/d3d/GrD3DDescriptorHeap.cpp). The defect report and source patch are ready for review. The official tracker form is filled and awaits its human verification challenge before submission. The code review route is Skia Gerrit after owner review. [Skia contribution route](https://skia.org/docs/dev/contrib/)
- S02-g3 needs a supported pair, independent DRED/device loss and timeout evidence, physical per-monitor DPI, a broader driver/hardware matrix, native-host and popup interoperability where applicable, and matched workloads for any comparative benchmark claims. [Distribution proposal](MODERNFORMSNEXT-2.0.0-SKIASHARP-EXPERIMENTAL-DISTRIBUTION.md)

## S02-g3 adapter and lifetime qualification

The fixture at `f6a2088686bfaed7c868b59b82b6a2cc2b4d5209` explicitly selected the RTX 5090 (621.47) and Intel UHD Graphics 770 (32.0.101.7088). Both hardware adapters were available to DXGI with feature level 12_0 and the same pinned Ganesh pair. No display or adapter settings were changed.

| Headless Debug Layer observation | RTX 5090 | Intel UHD 770 |
| --- | ---: | ---: |
| Unsignalled fence wait, 120 ms target | 127.96 ms | 134.39 ms |
| Healthy queue completion and subsequent held-fence completion | Pass | Pass |
| DXGI local usage with Ganesh target alive | 53.89 MiB | 37.41 MiB |
| DXGI non-local usage with target alive | 63.35 MiB | 0 MiB |
| DXGI accounted usage after device disposal | 0 MiB | 0 MiB |

Ganesh offscreen readback matched on both adapters. The deliberate wait uses a real but unsignalled test fence without blocking GPU work. Its lifetime lasts through successful late completion while the same device completes an independent queue signal. It exercises the real session wait, but a full window session held in quarantine still needs an independent retirement witness and native-owner qualification. DRED settings succeeded and the device removal reason stayed S_OK in both runs. A genuine device loss and its postmortem DRED data remain unobserved. DXGI data is process-budget accounting. The Intel local segment is integrated memory and its non-local segment reported no budget. [Microsoft DRED](https://learn.microsoft.com/en-us/windows/win32/direct3d12/use-dred) · [DXGI budget query](https://learn.microsoft.com/en-us/windows/win32/api/dxgi1_4/nf-dxgi1_4-idxgiadapter3-queryvideomemoryinfo)

Each adapter passed two live D3D12 Forms, both resize generations, a white HWND NativeViewHost over the D3D drawable, a popup over that HWND, and restored native pixels after the popup closed. The surviving Form presented after its peer closed, and all four sessions retired. The observed window DPI was 96. A physical per-monitor DPI change remains open.

The offscreen clears generated one `ClearRenderTargetViewMismatchingClearValue` warning per run. Each composition run retained four `CreateSamplerComparisonFuncIgnored` warnings and returned zero Debug Layer errors. The non-comparison filter ignores the comparison field per the runtime diagnostic. The experiments exercised offscreen color readback and composed pixels at both extents with the existing sampler behavior. A candidate sampler change would need separate point, linear, mipmap and comparison-filter coverage.

SkiaSharp #5988 remains open without a maintainer comment. The separate descriptor heap report waits for the official Skia tracker human verification step. [SkiaSharp #5988](https://github.com/mono/SkiaSharp/issues/5988) · [Skia issue tracker](https://skia.org/docs/user/issue-tracker/)

The owner store contains ten checked files in `2.0.0/S02-g3-d3d12-adapter-retirement/f6a2088686bfaed7c868b59b82b6a2cc2b4d5209`. The `SHA256SUMS` digest is `888161b3d7fdd56ec986516bbb614fa6e073f09b063b03c094aa703588b054bc`.
