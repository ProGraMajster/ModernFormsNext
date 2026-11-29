# Android production rendering qualification

Build with the repository SDK and Android workload. The fixture uses a dedicated
package ID and a fresh process for each software/GLES trial.

```powershell
dotnet build ./AndroidProduction.csproj -c Release -r android-arm64 -m:1 -p:UseSharedCompilation=false -p:RunAOTCompilation=false
adb install -r ./bin/Release/net10.0-android/android-arm64/com.modernformsnext.renderingqualification-Signed.apk
$id = 'com.modernformsnext.renderingqualification'
adb shell am force-stop $id
adb shell am start -W -n "$id/.ProductionActivity" --es renderer gles --es scenario mixed --es trial arm64-mixed-gles-1
$output = New-Item -ItemType Directory -Force ../../../../../artifacts/s02-f2-repro
adb pull "/sdcard/Android/data/$id/files/arm64-mixed-gles-1.json" $output.FullName
adb shell am instrument -w -e renderer gles "$id/$id.NativeViewValidationInstrumentation"
```

Use `software` for the raster series, `hardware` for automatic technology
selection in Hardware mode, and `fallback` or `strict` for an unsupported
desktop OpenGL request on Android. Run `gles-fallback` on a software GL
environment to qualify rejection of that implementation and raster recovery.
Use `mixed`, `idle`, or `resize` for the paired scenarios. The lifecycle
scenario and instrumentation qualify the native view hierarchy and input.
Use a unique trial ID and preserve raw data outside Git.

[S02-f2 report](../../../../../docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-S02-F2-REPORT.md)
