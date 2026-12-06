# Experimental Graphite Vulkan qualification

This fixture consumes a separately built managed/native pair from
[SkiaSharp #5810](https://github.com/mono/SkiaSharp/pull/5810) and
[Skia #466](https://github.com/mono/skia/pull/466). Keep its assets and
captures outside Git. The stable Vulkan fixtures continue to use their
published package versions.

## Inputs

- Put the exact managed SkiaSharp assembly in a separate pair directory.
  For Windows, add the matching `runtimes/win-x64/native/libSkiaSharp.dll`.
- Use verified HarfBuzz and RichTextKit companion assemblies. Place the
  x64 `libHarfBuzzSharp.dll` beside the Windows native asset. Android
  accepts the two native library paths explicitly.
- Use Khronos Vulkan validation layers appropriate to the target architecture.
  The fixture enables synchronization validation and reports errors.
- Use a separate NuGet package directory for the experimental build. Keep the
  pinned SkiaSharp and Skia revisions together. A 4.159.0 version string alone
  does not identify a compatible native ABI.

## Windows

From this directory, set `$pair` to an absolute path and build the Windows
fixture. Set `VK_LAYER_PATH` to the verified layer directory in that process.

```powershell
dotnet build Windows/GraphitePresentQualification.csproj -c Release -m:1 -p:UseSharedCompilation=false "-p:ExperimentalSkiaPair=$pair"
dotnet Windows/bin/Release/net10.0-windows/GraphitePresentQualification.dll preflight.json --preflight
dotnet Windows/bin/Release/net10.0-windows/GraphitePresentQualification.dll windows-present.json
```

Preflight uses a hidden window and reports device and surface capabilities. The
presentation run opens a visible window, checks two marker colors across a real
resize, and verifies that the closed HWND presents a lost surface. Use a new
result path for each run. These are bounded correctness probes with one frame
in flight. Collect callback and presentation-fence outcomes independently.

For the control cache probe, set `$framework` to the output of an ordinary
ModernFormsNext Windows build. The fixture uses the existing internal frame
interface and paint pipeline. A detached visible root provides the fixture
scope for the two real controls.

```powershell
dotnet build Controls/GraphiteControlQualification.csproj -c Release -m:1 -p:UseSharedCompilation=false "-p:ExperimentalSkiaPair=$pair" "-p:FrameworkOutput=$framework"
dotnet Controls/bin/Release/net10.0-windows/ModernFormsNext.Tests.dll controls.json
```

## Windows framework qualification

Build the Windows target of the framework into an isolated output directory.
Reference that output and the verified local Skia pair from the qualification
project. Start the resulting non-packable app only on the interactive test
desktop. The app opens its own visible form and closes it after the trial.

```powershell
dotnet build ModernFormsNext/ModernFormsNext.csproj -f net10.0-windows -c Release -m:1 -p:UseSharedCompilation=false -p:GeneratePackageOnBuild=false -o $framework
dotnet build scripts/tests/fixtures/GpuQualification/Vulkan/Experimental/Framework/GraphiteFrameworkQualification.csproj -c Release -m:1 -p:UseSharedCompilation=false "-p:ExperimentalSkiaPair=$pair" "-p:FrameworkOutput=$framework" -o $fixture
& "$fixture/ModernFormsNext.Tests.exe" $resultsPath
```

Set `VK_LAYER_PATH` to the verified Windows validation layer directory before
running. The fixture checks composed pixels, the framework input path, layout
and scrolling, resize, a synthetic DPI change, and normal teardown. Retain the
results outside Git. [Framework evidence](../../../../../../docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-GRAPHITE-FRAMEWORK.md)

## Android ARM64

Build `Android/GraphitePresentQualification.Android.csproj` with the Android
SDK and workload on an isolated build host. Pass `ExperimentalSkiaPair`,
`ExperimentalSkiaNative`, `ExperimentalHarfBuzzNative` and
`ValidationLayerPath` as MSBuild properties. Use the Android ARM64 native
asset from the same Skia revision and the matching ARM64 validation layer.
Install the signed diagnostic APK on the dedicated test device.

```powershell
adb shell am start -W -n com.modernformsnext.graphitepresentation/.GraphitePresentationActivity
adb logcat -s MfnGraphitePresent:V DOTNET:I skia:W
```

Each log entry reports surface dimensions, screen coordinates, frame indices
and retirement. Verify the actual composed pixel at `(x + 8, y + 8)` on the
foreground fixture. The first generation marker is RGB (238, 70, 32).
Choose **Resize surface** (or send KEYCODE_R while the fixture is focused). The marker changes to RGB (38, 208, 120).
Press Home, relaunch the same task and verify a new native surface and another 560 × 440 generation. Choose **Finish trial** (or send KEYCODE_F) and verify native window release, surface destruction and Activity destruction. Capture the fixture only while its Activity is resumed and focused. Keep captures on the test host.

[Build provenance](../../../../../../docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-GRAPHITE-EXPERIMENTAL-BUILD.md) ·
[Hardware qualification](../../../../../../docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-GRAPHITE-PRESENTATION.md)

## Unified Ganesh and Graphite pair

Apply the [separate Vulkan source patches](Interop/README.md) to the exact
Ganesh/D3D pair. Rebuild only Windows x64, then Android ARM64 after Windows WSI
passes. Preserve the previous native and managed assets before refreshing a
scratch build directory. Use the existing toolchain and a private restore cache.
The [qualification report](../../../../../../docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-GANESH-VULKAN-PRESENTATION.md)
records the exact revisions, build inputs, asset hashes and results.

### Windows x64

Supply a local directory with the matching `SkiaSharp.dll` and
`libSkiaSharp.dll`, plus the existing managed SkiaSharp.HarfBuzz,
HarfBuzzSharp and RichTextKit companions and a matching native HarfBuzz.
Set `VK_LAYER_PATH` to a verified validation layer manifest directory and use
unused output paths on an interactive desktop.

```powershell
$pair = (Resolve-Path $env:MFN_EXPERIMENTAL_GANESH_PAIR).Path
$out = (New-Item -ItemType Directory -Force artifacts/s02-f4b-local).FullName
$project = 'scripts/tests/fixtures/GpuQualification/Vulkan/Experimental/GaneshWindows/GaneshPresentQualification.csproj'
dotnet build $project -c Release -o "$out/vulkan" "-p:ExperimentalSkiaPair=$pair" -m:1 /p:UseSharedCompilation=false
$exe = Join-Path $out 'vulkan/GaneshPresentQualification.exe'
& $exe (Join-Path $out 'ganesh.json')
& $exe (Join-Path $out 'graphite.json') --graphite
```

Use the [Direct3D 12 DXGI fixture](../../Direct3D12/Presentation/README.md) with
the same pair and verify the loaded DLL hashes in its JSON. For WGL, ANGLE and
Software, build the existing PerformanceLab with `EnableAngleQualification=true`,
copy its Windows x64 runtime into a dedicated scratch directory and substitute
only the managed Skia assembly and Windows x64 native Skia file. Run the
`startup` scenario in a fresh process for each backend. Build
`WindowsSmoke/WindowsSmokeReceipt.csproj`, set `DOTNET_STARTUP_HOOKS` to its
output DLL and set `MFN_SMOKE_MODULE_RECEIPT` to a new JSON path per run. Check
the actual loaded hashes and reset the variables after the run.

### Android ARM64

Build the existing presentation project with
`-p:UnifiedVulkanQualification=true` to produce the separate
`com.modernformsnext.unifiedvulkan` APK. Supply `ExperimentalSkiaPair`,
`ExperimentalSkiaNative`, `ExperimentalHarfBuzzNative` and
`ValidationLayerPath` from the matched asset directory and verified companion
locations. This profile stores native libraries and the .NET assembly store
uncompressed. Check `zipalign -c -P 16 4`, ELF load alignment and the packaged
`libSkiaSharp.so` hash. On the device, compare the installed APK hash against
the build and read the module receipt from the `MfnUnifiedInput` log tag.

The Vulkan activity defaults to Ganesh. Use the `renderer=graphite` string
extra for Graphite. Use the existing `com.modernformsnext.gpuqualification.QualificationActivity`
with `renderer=software` or `renderer=egl` in the same APK for those smoke
checks. For Ganesh, capture the initial marker, use the resize action, go to
Home and resume, and capture the recreated surface and its marker. Finish
the trial and inspect validation messages and resource release events.

## Windows Ganesh Vulkan framework qualification

Build `GaneshFramework/GaneshVulkanFrameworkQualification.csproj` against a
Release Windows framework output and the exact unified Windows x64 pair from
S02-f4b. Supply their directories with `FrameworkOutput` and
`ExperimentalSkiaPair`. Set `VK_LAYER_PATH` to the qualified local Khronos layer
directory. The fixture verifies the app-local SkiaSharp asset hashes on startup
and the native module after use.

```powershell
dotnet build .\GaneshFramework\GaneshVulkanFrameworkQualification.csproj -c Release -o $output "-p:FrameworkOutput=$framework" "-p:ExperimentalSkiaPair=$pair" -m:1 /p:UseSharedCompilation=false
dotnet "$output/ModernFormsNext.Tests.dll" "$evidence/normal.json"
dotnet "$output/ModernFormsNext.Tests.dll" "$evidence/submit-denied.json" Submit --deny-fallback
```

Run each case with a new JSON path. Supported cases are `None`, `Initialize`,
`Acquire`, `Submit`, `Present`, `Recreate`, `DeviceLost`, `SurfaceLost`,
`OutOfDate` and `Suboptimal`. Keep the desktop available for visible composed
pixel checks. The injected status paths preserve the distinction between
software policy and actual driver failures. The same Win32 target and WSI
session are used by the existing Graphite Framework fixture.
[Windows Ganesh Form report](../../../../../../docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-GANESH-VULKAN-FRAMEWORK.md)

## Android Ganesh Vulkan framework qualification

Build `AndroidFramework/GaneshVulkanAndroidFramework.csproj` with the repository's
Android workload. Supply a Release output of the real framework through
`FrameworkOutput`, the official SkiaSharp Views Android assembly through
`OfficialAndroidViews` and the pinned app-local pair through `ExperimentalSkiaPair`.
Provide `ExperimentalHarfBuzzNative` and `ValidationLayerPath` for Android ARM64.

Use a separate test installation and target only the agreed physical device.
The built-in instrumentation runs the actual Form, takes composed screenshots
for pixel checks and writes an app-scoped receipt. A run uses one process for
each policy. Use a unique `trial` on every invocation.

```powershell
$fixturePackage = 'com.modernformsnext.ganeshvulkanframework'
adb -s $serial install --no-streaming --no-incremental -r $apk
adb -s $serial shell am instrument -w -e trial lifecycle -e fault None "$fixturePackage/$fixturePackage.Runner"
adb -s $serial shell am instrument -w -e trial submit-disabled -e fault Submit -e deny true "$fixturePackage/$fixturePackage.Runner"
```

The fault names are `Initialize`, `Acquire`, `Submit`, `Present`, `Recreate`,
`SurfaceLost` and `DeviceLost`. Repeat with `deny` false and true. Start a fresh
fixture process for each trial, retaining its receipt and loaded-module log.
Surface and device loss are deliberately simulated. The `None` run exercises
lifecycle and requires retirement when the Form closes inside painting.
[Android host report](../../../../../../docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-GANESH-VULKAN-ANDROID-FRAMEWORK.md)


### Shared Windows Vulkan retirement

Run the deterministic policy checks with `dotnet "$output/ModernFormsNext.Tests.dll" --retirement-policy ./policy.json`. This command opens no windows and uses simulated completion.

The existing Ganesh framework qualification executable also runs Ganesh or
Graphite with one or two accepted frames using the unified Windows x64 pair.
The same native session verifies acquisition, engine completion, graphics
fences and maintenance1 present fences while the normal window dispatcher
owns Canvas painting. The initial mode uses a single live swapchain.

```powershell
$env:VK_LAYER_PATH = $validationLayer
dotnet "$output/ModernFormsNext.Tests.dll" --retirement ./ganesh-one.json ganesh 1 lifecycle
dotnet "$output/ModernFormsNext.Tests.dll" --retirement ./ganesh-two.json ganesh 2 lifecycle
dotnet "$output/ModernFormsNext.Tests.dll" --retirement ./graphite-one.json graphite 1 lifecycle
dotnet "$output/ModernFormsNext.Tests.dll" --retirement ./graphite-two.json graphite 2 lifecycle
```

Use a fresh JSON path for every process. Run the fixed `burst` workload with
each limit only after the native lifecycle checks pass. The receipts distinguish
accepted queue operations and CPU Canvas timing from physical presentation.
[Shared lifecycle and qualification](../../../../../../docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-VULKAN-SHARED-LIFECYCLE.md)
