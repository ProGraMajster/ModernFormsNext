# Windows x64 native Ganesh Direct3D 12 qualification

This non-packable fixture selects the high-performance physical DXGI adapter,
creates a native D3D12 device and renders through the official SkiaSharp Ganesh
binding into a private GPU resource. It checks queue retirement, actual texture
readback, an exact marker, and the loaded system libraries. The result file
records native package identity, renderer and runtime. Generated files stay in
ignored evidence storage.

Build with the repository .NET 10 SDK. To test .NET 11, invoke its SDK from a
directory configured for 11.0.100 and pass
`-p:QualificationTargetFramework=net11.0-windows` to the same project.

```powershell
dotnet build scripts/tests/fixtures/GpuQualification/Direct3D12/Windows/Direct3D12Qualification.csproj -c Release -m:1 -o $fixture
& "$fixture/Direct3D12Qualification.exe" $resultsPath
& "$fixture/Direct3D12Qualification.exe" $debugResultsPath --debug
& "$fixture/Direct3D12Qualification.exe" $gpuValidationResultsPath --gpu-validation
```

Supply a fresh local path for each result. A missing D3D12 Debug Layer exits
with code 3 and records its HRESULT. A successful offscreen trial demonstrates
private GPU drawing and readback. DXGI presentation depends on a supported
Ganesh-to-DXGI resource-state handoff. [Feasibility report](../../../../../../docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-DIRECT3D12-FEASIBILITY.md)