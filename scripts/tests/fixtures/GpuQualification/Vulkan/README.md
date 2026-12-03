# Vulkan feasibility fixture

The Windows and Android fixtures use SkiaSharp 4.158.0 and Silk.NET 2.23.0.
They query a real platform surface and verify Ganesh drawing on an allocated GPU
surface and a borrowed private VkImage. The result combines two independent
checks. Presentable image handoff remains a separate feasibility requirement.

## Windows

From the repository root:

```powershell
dotnet build scripts/tests/fixtures/GpuQualification/Vulkan/Windows/VulkanQualification.Windows.csproj -c Release -m:1 -p:UseSharedCompilation=false
dotnet scripts/tests/fixtures/GpuQualification/Vulkan/Windows/bin/Release/net10.0-windows/VulkanQualification.Windows.dll artifacts/vulkan-windows
```

Choose a new results directory for each run. A compatible installed .NET 11 runtime
can run the same assembly using `dotnet exec --fx-version 11.0.0`. Add
`--validation` after the output directory to request an available Khronos validation
layer. To use a portable layer, set `VK_ADD_LAYER_PATH` to the verified layer
manifest's directory in the test shell.

## Android

Build the separate `VulkanQualification.Android.csproj` with the .NET Android workload
and an Android SDK. For a diagnostic APK you can pass
`-p:ValidationLayerPath=<arm64-v8a/libVkLayer_khronos_validation.so>` from a verified
Khronos release. Use the signed fixture APK for com.modernformsnext.vulkanqualification
on an available ARM64 test device. These extras affect only the test Activity:
`recreate` checks Activity recreation, `landscape` sets its orientation, and
`validation` requests the packaged layer. Read the `MfnVulkanProbe` log tag
for surface generations, offscreen render checks, and WSI capabilities.
The test APK allows `adb run-as` to retrieve its private `cache/ganesh-*.png`
captures. Keep those, generated packages, and validation binaries outside Git.

## Graphite Vulkan offscreen mode

Set `-p:QualificationSkiaVersion=4.158.0` or `-p:QualificationSkiaVersion=4.159.0`
when building either project. On Windows, append `--graphite` to the command
above. On Android, build with `-p:QualificationGraphite=true` to use the
separate test application ID. Launch it on the target test device:

```powershell
adb shell am start -W -n com.modernformsnext.graphitequalification/com.modernformsnext.vulkanqualification.ProbeActivity --ez graphite true
```

The `MfnGraphiteProbe` log includes the resolved version, device, memory budgets,
and per-region raster differences. The fixture keeps the same scene for the direct
and image-provider paths. Collect `graphite-direct`, `graphite-uploaded`, and
`raster` captures from the results directory or the Android application cache.
The private surface readback drains diagnostic GPU work. These results cover
offscreen commands and image compatibility. A presentable image, swapchain, and
controlled PerformanceLab timing are outside this run.

[Graphite research](../../../../../docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-GRAPHITE-RESEARCH.md) · [Feasibility report and current gate](../../../../../docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-S02-F4-REPORT.md)
