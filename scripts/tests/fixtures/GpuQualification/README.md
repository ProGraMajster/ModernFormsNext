# GPU qualification fixtures

S02-e uses one versioned Skia canvas workload for raster and hardware on each
platform. Windows runs inside PerformanceLab. Android uses a separate
non-packable ARM64 application. It stays on the Android main Looper with
Choreographer and owns an EGL window surface from a SurfaceView. Each run
records a pixel readback before native submission, renderer/driver metadata,
CPU stages and raw frame samples.

Build and install with the repository's .NET 10 SDK and the Android workload:

```powershell
dotnet build scripts/tests/fixtures/GpuQualification/Android/GpuQualification.Android.csproj -c Release -m:1 -p:UseSharedCompilation=false
$apk = Get-ChildItem scripts/tests/fixtures/GpuQualification/Android/bin/Release -Recurse -Filter '*-Signed.apk' | Select-Object -First 1
adb install --no-incremental $apk.FullName

$pkg = 'com.modernformsnext.gpuqualification'
adb shell am force-stop $pkg
adb shell am start -W -n "$pkg/.QualificationActivity" --es renderer software --es trial raster-01
adb logcat -d -s MfnGpuQualification:I
adb pull "/sdcard/Android/data/$pkg/files" artifacts/gpu/android
```

Wait for `complete` before pulling results. Start a fresh process for each
trial, use unique trial names, and alternate `software` and `egl`. Add
`--ez rotate true` to an EGL-only lifecycle trial to request landscape after
the portrait sample is written. The second result and logs identify the new
surface generation. Use the fixture's own app entry to return from the
background and check another generation. The Android raster reference
includes SKBitmap-to-Canvas copies in its presentation call. Callback and
present-call times describe different stages from compositor presentation.

See the [measurement report](../../../../docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-S02-E-REPORT.md)
for the package, driver and device matrix and raw evidence.
