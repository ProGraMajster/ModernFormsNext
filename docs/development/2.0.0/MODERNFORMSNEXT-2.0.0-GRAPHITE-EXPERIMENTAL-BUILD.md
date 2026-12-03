# ModernFormsNext 2.0.0 — Experimental Graphite build provenance

The local bundle `4.159.0-mfn.graphite.5810` contains one managed assembly and native assets built from its exact Skia gitlink. The managed assembly retains the upstream informational version `4.159.0+58b5ae4d17cc995b35a4596d8e99bd920baeb41c`. The local bundle name and the hashes identify the experiment.

| Layer | Exact source and scope |
| --- | --- |
| Managed | SkiaSharp `58b5ae4d17cc995b35a4596d8e99bd920baeb41c` from [#5810](https://github.com/mono/SkiaSharp/pull/5810). Contains its stacked prerequisites and generated bindings. Build the `net10.0` assembly with SDK 10.0.404.|
| Native | Skia `324024938fc25799c3eb57f9665106c1d96a1a6f` from [#466](https://github.com/mono/skia/pull/466). The commit matches the managed gitlink. Both targets build this same native source revision and its pinned `DEPS`. |
| ABI | The descriptor-based insertion call carries the target, mutable image state, wait/signal spans and a finished callback. Both binaries export it, the full-width Vulkan texture constructor, and the semaphore and mutable-state constructors. The source preserves full-width non-dispatchable handles. Actual runtime coverage is 64-bit Windows x64 and Android ARM64. |

The alternative stack [SkiaSharp #4729](https://github.com/mono/SkiaSharp/pull/4729) and [Skia #345](https://github.com/mono/skia/pull/345) has different managed and native heads and a different multi-argument insertion export. The experiment selects the descriptor-based #5810/#466 pair. Its native patch also uses thread-safe VMA. Recorder use in this experiment is still serialized on the UI owner.

## Native build sequence

1. Check out the exact two PR commits in an ignored directory. Verify the managed gitlink with `git ls-tree HEAD externals/skia` and the native commit with `git rev-parse HEAD`. Use `tools/git-sync-deps` and the GN fetch script in the pinned native checkout.
2. Build the `SkiaSharp` Ninja target for Windows x64 only. The build used GN 2599 at `dc390672c2b7`, Ninja 1.12.1, MSVC 14.52.37025, and local MSVC CRT 14.52 and Windows SDK 10.0.28000 headers and libraries. SDK/CRT were extracted into a local sysroot. Vulkan and Graphite were enabled and Direct3D was disabled for this candidate. The process uses the native x64 outputs directly.
3. Build the matching managed `binding/SkiaSharp/SkiaSharp.csproj` in Release with `-f net10.0 -p:AllTargetFrameworks=net10.0 -p:BuildingInsideVisualStudio=true -p:UseSharedCompilation=false`. Build output and restored packages are isolated. Use the paired library with the existing fixture and verify a GPU offscreen frame before the presentation attempt.
4. After the Windows presentation proof, build the same `SkiaSharp` target for Android ARM64 with NDK r27c (27.2.12479018), minimum native API 21 and 16 KiB ELF load alignment. Verify the official NDK archive checksum before extraction. Inspection confirmed the AArch64 `LOAD` alignments at `0x4000`. The Android APK embeds the exact local native binary. Physical execution covers the attached device configuration.

The initial Windows disk audit found approximately 919 GiB free. The local build reused the verified compiler, Android SDK and other dependency artifacts already available. SkiaSharp source is MIT and Skia carries its BSD-style license. The pinned checkout includes third-party notices for the compiled dependencies. Retain the notices and the SDK/CRT and Vulkan layer provenance with any later redistribution decision. HarfBuzz and RichTextKit companion inputs came from the previously verified 4.159.0 fixture. [SkiaSharp license](https://github.com/mono/SkiaSharp/blob/58b5ae4d17cc995b35a4596d8e99bd920baeb41c/LICENSE.md) · [Skia license](https://github.com/mono/skia/blob/324024938fc25799c3eb57f9665106c1d96a1a6f/LICENSE)

| Asset | SHA-256 |
| --- | --- |
| Managed `SkiaSharp.dll` | `253e6fe4503b421c9e27fe448803713e34cfdd06327bb7a7543f9ca1e34a0ca6` |
| Windows x64 `libSkiaSharp.dll` | `3d29ddf79f6dc04b309eb1ee4a4c097951c70dd89f1ccee5fa2258c914c365cd` |
| Android ARM64 `libSkiaSharp.so` | `2d169cda6a605814e1cdc82a868f76d8fc0d4639d7e4ef8078df67f6dff3d561` |

The isolated pair passed an offscreen run on RTX 5090 before its first presentation attempt. It remains scoped to local diagnostic fixtures. [Presentation results](MODERNFORMSNEXT-2.0.0-GRAPHITE-PRESENTATION.md)
