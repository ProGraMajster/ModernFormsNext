# Ganesh Vulkan presentation API reproducer

This standalone managed contract audit uses only the released SkiaSharp package.
Run it on Windows from this directory. The explicit package version can be
changed to another stable release without editing the project.

```powershell
dotnet run -c Release -p:AuditSkiaVersion=4.158.1
dotnet run -c Release -p:AuditSkiaVersion=4.159.0
```

The output should show a Vulkan context factory and ordinary flush and submit
overloads. Inspect it for a public Vulkan semaphore input/output, a presentation
layout and queue-family handoff, and an observable submit result. It also
prints the loaded Skia version. This reproducer does not make a swapchain or
attempt to present. The separate contributor test plan covers physical
acquire, render, present, and retirement after a binding is implemented.
