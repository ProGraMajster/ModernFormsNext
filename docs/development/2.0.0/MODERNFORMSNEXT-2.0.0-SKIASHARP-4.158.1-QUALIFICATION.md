# ModernFormsNext 2.0.0 — Stable SkiaSharp 4.158.1 qualification

The candidate updates SkiaSharp 4.158.0 to 4.158.1 and aligns HarfBuzzSharp 15.0.0 to 15.0.0.1. The released `SkiaSharp.HarfBuzz` wrapper requires that HarfBuzzSharp patch version. The released HarfBuzz source version is the same. No Direct3D prototype or local experimental Graphite package enters the framework dependency graph.

## Provenance and deployment

The SkiaSharp and HarfBuzzSharp packages were downloaded from NuGet, verified with `dotnet nuget verify --all`, and identify official release commit `4688bfed95637af9e0e4e5b3bf43da6459601aae`. The resolved Windows, core and Android graphs contain coherent 4.158.1 and 15.0.0.1 managed and native assets. The native inventory covers Windows x86, x64 and ARM64, Android arm, arm64, x86 and x64, and the package-provided Linux and macOS RIDs. Observed Windows x64 DLLs and contents of the physical ARM64 APK match the corresponding published packages by SHA-256. Linux and macOS have asset inventory coverage. [Release notes](https://mono.github.io/SkiaSharp/docs/releases/4.158.1.html)

The release fixes Windows x64 image decoder recovery, snapshot isolation, transformed sampling and pending Ganesh callbacks on clean teardown or abandonment. It refreshes bundled Brotli, Expat, libpng and zlib. These are upstream corrections with distribution and execution scopes described in the release notes. The targeted checks below do not claim independent CVE coverage.

## Focused evidence

| Area | Result |
| --- | --- |
| Software rendering, text, layout-adjacent image cache and shadow | 92 focused Release tests covering rendering selection, Unicode text, rich text, image cache and shadows passed. |
| Decoder, snapshot and sampling | The controlled incomplete JPEG returned `IncompleteInput` and the process continued. Deferred PNG decode, transformed sampling and snapshot isolation passed exact marker checks. |
| WGL and ANGLE hardware | Both real RTX 5090 hardware paths passed native lifecycle scenarios covering composed markers, resize, 225% synthetic DPI, close, drawable replacement and GDI fallback. |
| Android Software and EGL/GLES | Two physical NX769J mixed-workload trials completed 140 frames each. The app reported Software and Hardware/OpenGLES in the corresponding trials. The initial streaming install timed out, and a non-streaming install of the same verified APK succeeded. |

Stable package source revision `97a1a7d95b836a172c2d083f84aef4f96fd12e37`. The owner evidence store 2.0.0/S02-skiasharp-4.158.1/97a1a7d95b836a172c2d083f84aef4f96fd12e37 contains 19 verified files. SHA256SUMS SHA-256 is 42855b3f5c62fae43626b59e0ada417e26dfec6a9b815cad8915b8531ff5a4a4.

Public Vulkan presentation remains blocked on the shipped interop contract. Stable dependency integration requires separate review and the required CI on the current PR head.
