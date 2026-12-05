# Experimental Ganesh DXGI presentation fixture

This fixture extends the [official-package offscreen qualification](../Windows/README.md) with a real HWND and DXGI flip-discard swapchain. It requires the matching patched Windows x64 pair described below. The standard offscreen project continues to load released packages. The experimental project is outside the solution and package graph.

## Build the local pair

Reuse an existing SkiaSharp/Skia source checkout and the Graphite toolchain. Pin the managed base to SkiaSharp `58b5ae4d17cc995b35a4596d8e99bd920baeb41c` and its native gitlink to Skia `324024938fc25799c3eb57f9665106c1d96a1a6f`. The native dependency sync must retain the pinned D3D12 Memory Allocator `169895d529dfce00390a20e69c2f516066fe7a3b`. Use local experiment branches and a fresh output directory to preserve existing Graphite outputs.

1. Apply `interop/0001-skia-ganesh-presentation.patch` and `interop/0002-skia-d3d-descriptor-heap.patch` from the exact native base with `git apply --unidiff-zero --check` then `git apply --unidiff-zero`. Commit locally and record the native revision. Patch 2 is independently reviewable.
2. From the exact managed base, apply `interop/0003-skiasharp-ganesh-presentation.patch` with the same checks. Pin `externals/skia` to the new native revision with `git update-index --cacheinfo 160000,<native-revision>,externals/skia`, then record the managed commit.
3. Use the established GN/Ninja Windows x64 compiler environment with MSVC 14.52 and Windows SDK 10.0.28000. Set the toolchain paths in [the GN options](interop/windows-x64.args.gn.template). Run `gn gen out/mfn-ganesh-present-win-x64` and `ninja -C out/mfn-ganesh-present-win-x64 SkiaSharp` in the native source. Keep Windows x64, Ganesh, the C DLL and Direct3D enabled. Retain the output native DLL, git pins and build settings.
4. Use a private `NUGET_PACKAGES` directory and build `binding/SkiaSharp/SkiaSharp.csproj` from the patched managed checkout with `-c Release -o <managed-output> -p:TargetFrameworks=net10.0 -p:BuildingInsideVisualStudio=true -m:1 -p:UseSharedCompilation=false`. Copy the managed `SkiaSharp.dll` and native `libSkiaSharp.dll` to the same isolated pair directory. Record SHA-256 values for both files and verify that the managed gitlink matches the exact native build.

## Run

Build from the ModernFormsNext checkout using the absolute pair directory and an unused evidence destination outside version control.

```powershell
$pair = (Resolve-Path $env:MFN_EXPERIMENTAL_GANESH_PAIR).Path
$fixture = './scripts/tests/fixtures/GpuQualification/Direct3D12/Presentation/Direct3D12PresentationQualification.csproj'
$out = Join-Path (Split-Path $pair) 'fixture'
dotnet build $fixture -c Release -o $out "-p:ExperimentalGaneshPair=$pair" -m:1 -p:UseSharedCompilation=false
$exe = Join-Path $out 'Direct3D12PresentationQualification.exe'
& $exe (Join-Path $out 'capability.json') --probe-debug
& $exe (Join-Path $out 'presentation.json')
& $exe (Join-Path $out 'presentation-debug.json') --debug
& $exe (Join-Path $out 'presentation-gpu-validation.json') --gpu-validation
```

`--probe-debug` queries the Debug Layer without opening a window. The other modes require an interactive, unobstructed Windows desktop and the RTX 5090. The debug runs report InfoQueue messages and fail on corruption or errors. A missing runtime layer returns exit 3 with its HRESULT. A result JSON from a nonzero exit remains diagnostic evidence. The default run observes tracked state and desktop pixels without debug diagnostics.

[Presentation results](../../../../../../docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-DIRECT3D12-PRESENTATION.md)
