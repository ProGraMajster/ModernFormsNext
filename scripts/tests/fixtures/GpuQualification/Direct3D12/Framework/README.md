# Experimental Direct3D 12 Form qualification

This Windows-only project uses the existing experimental GPU selection and the same control scenario as the Graphite Form test. The Direct3D adapter belongs only to this fixture. It needs the qualified Ganesh m159 Windows x64 pair from the [DXGI presentation fixture](../Presentation/README.md). It verifies the hashes of both SkiaSharp binaries from that proof at startup.

From the repository root, build the stable Windows framework and its shaping companions, then build the isolated qualification project. Supply an absolute local path to the exact pair through `MFN_EXPERIMENTAL_GANESH_PAIR`.

```powershell
$pair = (Resolve-Path $env:MFN_EXPERIMENTAL_GANESH_PAIR).Path
$out = (New-Item -ItemType Directory -Force artifacts/s02-f8-local).FullName
dotnet build samples/ModernFormsNext.PerformanceLab -c Release -o "$out/framework" -m:1 /p:UseSharedCompilation=false /p:GeneratePackageOnBuild=false
$project = 'scripts/tests/fixtures/GpuQualification/Direct3D12/Framework/Direct3D12FrameworkQualification.csproj'
dotnet build $project -c Release -o "$out/app" "-p:FrameworkOutput=$out/framework" "-p:ExperimentalGaneshPair=$pair" -m:1 /p:UseSharedCompilation=false
$exe = Join-Path $out 'app/ModernFormsNext.Tests.exe'
& $exe (Join-Path $out 'debug-probe.json') --probe-debug
& $exe (Join-Path $out 'standard.json')
& $exe (Join-Path $out 'debug.json') --debug
& $exe (Join-Path $out 'gpu-validation.json') --gpu-validation
```

The probe queries Debug Layer without opening a window. Use an unobstructed interactive Windows desktop with RTX 5090 for visible runs. Pass unused evidence paths. `--fault-initialize`, `--fault-present`, `--fault-resize`, `--fault-drawable` and `--fault-removal` verify Software pixels after controlled faults. The removal scenario exercises a single reinitialization and terminal fallback without resetting the driver. `--close-during-paint` closes the native Form while its last GPU frame lease is active. The shared scenario changes DPI via a synthetic Win32 message. Debug modes retain all InfoQueue messages and fail on error or corruption.

[Qualification report](../../../../../../docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-DIRECT3D12-FRAMEWORK.md)
