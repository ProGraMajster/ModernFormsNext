# One experimental SkiaSharp m159 build line

Use one managed source baseline, one exact native gitlink and one reviewed patch inventory. Build native assets per RID from that line with explicit platform options. The stable dependency graph remains SkiaSharp 4.158.1 and HarfBuzzSharp 15.0.0.1. The experimental sources and companion binaries are local qualification inputs. Distributing packages later requires owner review, supported upstream interop and separate qualification.

## Source and patch inventory

| Layer | Provenance and disposition |
| --- | --- |
| Common managed and native baseline | SkiaSharp `58b5ae4d17cc995b35a4596d8e99bd920baeb41c` from [SkiaSharp #5810](https://github.com/mono/SkiaSharp/pull/5810) with Skia `324024938fc25799c3eb57f9665106c1d96a1a6f` from [mono/skia #466](https://github.com/mono/skia/pull/466). These open PRs carry the Graphite insertion ABI and associated dependencies. Treat changes to their heads as new source revisions. |
| Common native present and D3D state exports | `0001-skia-ganesh-presentation.patch` adds scoped Ganesh present flush results and guarded D3D state read. Keep symbols and result semantics explicit across RID builds. |
| D3D compiler-guarded bug fix | `0002-skia-d3d-descriptor-heap.patch` gates GPU handle lookup by heap visibility. Submit independently and drop the local patch once an upstream fix reaches the pin. |
| Common managed API facade | `0003-skiasharp-ganesh-presentation.patch` adds a checked submit and exposes the C exports without changing existing signatures. The managed gitlink pins the exact native revision that was built. |
| Vulkan-specific candidate | S02-f4b will add the borrowed acquire wait, render-complete signal and explicit image state operations as a separate patch and qualification. Reuse shared present and submit results. [Binding contract](MODERNFORMSNEXT-2.0.0-GANESH-PRESENTATION-INTEROP.md#s02-f4b-vulkan-binding-candidate) |

The existing Graphite m159 proof uses the unmodified base pair. The Windows D3D12 Form uses managed `2902fc0708df6ea9fa88e4d735233f6229caf6dd` and native `ed0e77d69fa1feb2672f5776085f4e7f2f37d1a4`. Its source branch descends from the exact Graphite pins. Existing qualification receipts remain attached to their own binaries. Re-run the affected backend and cross-backend smoke tests before accepting a unified asset. [Graphite provenance](MODERNFORMSNEXT-2.0.0-GRAPHITE-EXPERIMENTAL-BUILD.md) · [Ganesh patches](../../../scripts/tests/fixtures/GpuQualification/Direct3D12/Presentation/README.md)

## Native configuration and qualification

| RID | Candidate options and inputs | Required qualification |
| --- | --- | --- |
| `win-x64` | `target_os="win"`, x64, Ganesh, GL, Vulkan, Graphite and Direct3D. Preserve Windows GL loading for WGL. The framework host supplies proc lookup for external ANGLE/EGL/GLES with its own optional native binaries. Pinned GN selects different native GL libraries if built-in `skia_use_angle` or `skia_use_egl` is enabled. Verify the assembled ANGLE/GLES interface using the candidate asset before considering a GN override. Use the existing MSVC 14.52 and Windows SDK 10.0.28000 toolchain. | WGL OpenGL, Windows ANGLE/D3D11, Ganesh D3D12, Ganesh Vulkan and Graphite Vulkan. Test compatibility of the resolved GL/EGL entry points and separate WSI and synchronization for both Vulkan engines. |
| `android-arm64` | `target_os="android"`, ARM64, Ganesh GLES/EGL, Vulkan and Graphite. Keep Direct3D off. Use the existing NDK r27c, native API 21 for this build profile and 16 KiB ELF load alignment. The runtime Android/Vulkan API level and loader support remain separate platform requirements. | EGL/GLES on physical phones, Vulkan and Graphite on accepted devices, Android lifecycle, 4 KiB and 16 KiB page configurations, packaging and actual APK-extracted native asset hashes. |
| Other RIDs | Establish targets only after the supported matrix and owner approval. | Native compilation, ABI inspection, startup, fallback and a physical backend proof for each accepted target. |

The pinned GN build enables Ganesh and GL by default. Graphite, Vulkan and Direct3D require explicit feature choices. The Windows Direct3D-qualified config includes Ganesh GL, Vulkan and Graphite at compile time. Runtime qualification of those other backends on the very same binary remains open. [Pinned GN options](https://github.com/mono/skia/blob/324024938fc25799c3eb57f9665106c1d96a1a6f/gn/skia.gni) · [Pinned native GL selection](https://github.com/mono/skia/blob/324024938fc25799c3eb57f9665106c1d96a1a6f/BUILD.gn#L982-L1017)

## Reproduction, licensing and maintenance

1. Starting with the existing checkouts and toolchain cache, verify the managed and native commits and gitlink. Sync the pinned Skia `DEPS`, verify the patch set and capture compiler, SDK, GN, Ninja, CRT and NDK identities, native arguments, downloaded dependencies, and output hashes. Use a private NuGet cache and separate RID output directories. Never copy a native library between different source pins.
2. Keep the native companion assets of SkiaSharp, HarfBuzz and ANGLE as explicit manifest inputs. Validate exported symbols and loaded module paths, not just version strings. Make an isolated non-packable smoke project run against each exact artifact hash. Verify .NET 10 and 11 before considering distribution.
3. Retain the MIT license for SkiaSharp and BSD-style notices for Skia. Capture actual compiled third-party inputs and their notices, including Vulkan headers, D3D12 Memory Allocator, VMA and codec/font dependencies. Record provenance and review redistribution rights for MSVC/SDK, NDK, ANGLE, HarfBuzz and optional debug layers. Pin licenses with source revisions and emit an SBOM for each candidate RID.
4. Track upstream Skia/SkiaSharp releases and advisories for the precise compiled components. Triage affected RIDs, roll the managed/native gitlink together, rebase or drop accepted patches, and qualify affected renderer, image, text and packaging paths. Record unavailable fixes and remove unsafe experimental artifacts from the approved feed when appropriate. Maintain a revocation and rollback record by exact hash.
5. Seek owner approval for package identities, signing and provenance, feed and install policy, maintenance responsibility, and compatibility matrix before publishing. Release users should continue receiving the stable supported dependency through the existing pipeline.

[SkiaSharp MIT license](https://github.com/mono/SkiaSharp/blob/58b5ae4d17cc995b35a4596d8e99bd920baeb41c/LICENSE.md) · [Skia license and notices](https://github.com/mono/skia/blob/324024938fc25799c3eb57f9665106c1d96a1a6f/LICENSE)
