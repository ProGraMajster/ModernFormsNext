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
