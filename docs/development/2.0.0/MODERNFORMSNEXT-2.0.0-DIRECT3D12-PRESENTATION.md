# Native Direct3D 12 presentation qualification

S02-f7 follow-up, 2026-12-05. The isolated Windows x64 fixture passed the DXGI handoff with the patched Ganesh m159 pair. The released SkiaSharp 4.158.1 evidence remains a hardware offscreen proof. [Feasibility](MODERNFORMSNEXT-2.0.0-DIRECT3D12-FEASIBILITY.md) · [Shared interop audit](MODERNFORMSNEXT-2.0.0-GANESH-PRESENTATION-INTEROP.md)

## Qualified pair and environment

| Field | Value |
| --- | --- |
| GPU | NVIDIA GeForce RTX 5090, PCI 10DE:2B85, driver 621.47 |
| Host | Windows 10.0.26300, x64, .NET 10.0.15, 1920 × 1080 at 144 Hz |
| Fixture | Vortice.Direct3D12 and Vortice.DXGI 3.5.0, hardware device at feature level 12_0 |
| Native base and local revision | `324024938fc25799c3eb57f9665106c1d96a1a6f` → `ed0e77d69fa1feb2672f5776085f4e7f2f37d1a4` |
| Managed base and local revision | `58b5ae4d17cc995b35a4596d8e99bd920baeb41c` → `2902fc0708df6ea9fa88e4d735233f6229caf6dd` |
| Native SHA-256 | `8e47413425d46eb3207ff6c75a46e4aa012c7faa93bc554da4f6421e052ab112` |
| Managed SHA-256 | `ac85ce96b323c18ec5c5b93a909d27bc0051e5511550bdfd2f1c72edb49180d3` |

The managed gitlink pins the exact patched native commit. The build reuses the prior Skia source checkout, Graphite toolchain, GN and Ninja, MSVC 14.52, SDK 10.0.28000 and separate native output. The native config enables Direct3D. The managed and native assets load app-locally in the non-packable fixture. [Build, pins and source patches](../../../scripts/tests/fixtures/GpuQualification/Direct3D12/Presentation/README.md)

## HWND and swapchain

The fixture creates a direct command queue and an RGBA8 two-buffer DXGI flip-discard swapchain. It borrows the current buffer, wraps it as Ganesh, draws via the shared qualification scene and adds two generation-specific markers. Each frame checks the borrowed state, flush success, the tracked PRESENT value, checked submit and DXGI `S_OK`. The results record a successful no-semaphore flush on each frame. `PRESENT` has the same numeric value as `COMMON`. The positive evidence combines the native transition path, tracker snapshot, checked submission, DXGI return and composed markers. The fixture rejects a raster surface sent to the present flush.

Each backbuffer slot records a fence value after its present. Before reusing that slot, the fixture waits only if its earlier work has not completed. It retires the command queue at the end of each generation, releases Ganesh surfaces, render targets and buffer references, then calls `ResizeBuffers`. It rechecks the client extent and both buffer resources and repeats the cycle before disposal. The DWM/GDI screen samples verify HWND ownership of the sampled points and compare the two points in the last rendered frame of each generation. [Source](../../../scripts/tests/fixtures/GpuQualification/Direct3D12/Presentation/Program.cs)

| Run | 448 × 336 | 560 × 400 | Error or corruption messages | Warnings |
| --- | --- | --- | ---: | ---: |
| Standard | 4 presents, 2 composed markers | 4 presents, 2 composed markers | Debug capture disabled | Debug capture disabled |
| Debug Layer | 4 presents, 2 composed markers | 4 presents, 2 composed markers | 0 | 1 |
| Debug Layer + GPU-based validation | 4 presents, 2 composed markers | 4 presents, 2 composed markers | 0 | 1 |

All three runs returned exit 0. Both buffer indices were used in each generation. Graphics fences from frames 1–4 and 6–9 retired, with generation fences 5 and 10. The first generation showed `0x002097BE` and `0x00C3AC21` at the two sample points. The resized generation showed `0x00649778` and `0x00C3AC65`. These are composed desktop pixels and establish neither hardware scanout timestamps nor every frame's display time. [Microsoft presentation and resource-state guidance](https://learn.microsoft.com/en-us/windows/win32/direct3d12/swap-chains) · [DXGI ResizeBuffers](https://learn.microsoft.com/en-us/windows/win32/api/dxgi/nf-dxgi-idxgiswapchain-resizebuffers)

## Debug Layer finding

The Windows capability inventory command required elevation. A dedicated `D3D12GetDebugInterface` runtime probe returned `S_OK`, and both debug modes ran. The earlier `0x887A002D` result remains historical. This qualification installed no Windows optional feature.

The signed m158 offscreen fixture and uncorrected m159 DXGI fixture each returned exit 1 in both debug modes after four `DescriptorHeapNotShaderVisible` errors. Offscreen readback and composed markers respectively still matched. Ganesh's heap constructor queried a GPU handle from CPU-only heaps. The separate local patch gates that call on the shader-visible heap flag. The final pair removed those errors. Its remaining `CreateSamplerComparisonFuncIgnored` warning concerned a non-comparison filter configured with `D3D12_COMPARISON_FUNC_ALWAYS`. [Pinned Skia descriptor source](https://github.com/mono/skia/blob/324024938fc25799c3eb57f9665106c1d96a1a6f/src/gpu/ganesh/d3d/GrD3DDescriptorHeap.cpp#L37-L44) · [Microsoft descriptor handle contract](https://learn.microsoft.com/en-us/windows/win32/api/d3d12/nf-d3d12-id3d12descriptorheap-getgpudescriptorhandleforheapstart)

The owner evidence store contains the raw JSON, two app-local binaries, native rebuild log and stable cache captures under `2.0.0/S02-ganesh-presentation/ed0e77d69fa1feb2672f5776085f4e7f2f37d1a4`. Its 20 files were verified against manifest SHA-256 `7c3e1503fe5c503c37e366c50d9876f3b1c8f33f2d524c966a90ef22a2da3c21`.

## Next approval

A separately approved S02-f8 experiment should connect this handoff to an actual ModernFormsNext `Form` through the existing Windows window target and scoped frame lease. Qualify redraw, input, DPI, minimized and occluded windows, repeated resize, device loss, DRED and explicit Software fallback. Production S02-f8 still requires a supported binding and a broader device matrix. Keep [#578](https://github.com/ProGraMajster/ModernFormsNext/issues/578) open. Vulkan synchronization and the separate Graphite experimental integration retain their own gates.
