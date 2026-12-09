# One experimental SkiaSharp m159 build line

Use one managed source baseline, one exact native gitlink and one reviewed patch inventory. Build native assets per RID from that line with explicit platform options. The stable dependency graph remains SkiaSharp 4.158.1 and HarfBuzzSharp 15.0.0.1. The experimental sources and companion binaries are local qualification inputs. Distributing packages later requires owner review, supported upstream interop and separate qualification.

## Source and patch inventory

| Layer | Provenance and disposition |
| --- | --- |
| Common managed and native baseline | SkiaSharp `58b5ae4d17cc995b35a4596d8e99bd920baeb41c` from [SkiaSharp #5810](https://github.com/mono/SkiaSharp/pull/5810) with Skia `324024938fc25799c3eb57f9665106c1d96a1a6f` from [mono/skia #466](https://github.com/mono/skia/pull/466). These open PRs carry the Graphite insertion ABI and associated dependencies. Treat changes to their heads as new source revisions. |
| Common native present and D3D state exports | `0001-skia-ganesh-presentation.patch` adds scoped Ganesh present flush results and guarded D3D state read. Keep symbols and result semantics explicit across RID builds. |
| D3D compiler-guarded bug fix | `0002-skia-d3d-descriptor-heap.patch` gates GPU handle lookup by heap visibility. Submit independently and drop the local patch once an upstream fix reaches the pin. |
| Common managed API facade | `0003-skiasharp-ganesh-presentation.patch` adds a checked submit and exposes the C exports without changing existing signatures. The managed gitlink pins the exact native revision that was built. |
| Vulkan handoff | S02-f4b adds native borrowed wait, checked present and state flush, state query, and matching managed bindings. The separate WSI wait-scope correction preserves ordinary Ganesh waits. [Windows and Android qualification](MODERNFORMSNEXT-2.0.0-GANESH-VULKAN-PRESENTATION.md) |

The existing Graphite m159 proof uses the unmodified base pair. The Windows D3D12 Form uses managed `2902fc0708df6ea9fa88e4d735233f6229caf6dd` and native `ed0e77d69fa1feb2672f5776085f4e7f2f37d1a4`. Its source branch descends from the exact Graphite pins. Existing qualification receipts remain attached to their own binaries. S02-f4b
built the incremental native line at `9528003892307e6234e05b8c38ba99dc0e7bb39d` with managed gitlink
`cfa4c32a895edc253a6c5864a9fefcfc79b40934`. The two per-RID assets passed the planned smoke cases in their
respective environments. [Combined receipt](MODERNFORMSNEXT-2.0.0-GANESH-VULKAN-PRESENTATION.md) [Graphite provenance](MODERNFORMSNEXT-2.0.0-GRAPHITE-EXPERIMENTAL-BUILD.md) · [Ganesh patches](../../../scripts/tests/fixtures/GpuQualification/Direct3D12/Presentation/README.md)

## Native configuration and qualification

| RID | Candidate options and inputs | Required qualification |
| --- | --- | --- |
| `win-x64` | `target_os="win"`, x64, Ganesh, GL, Vulkan, Graphite and Direct3D. Preserve Windows GL loading for WGL. The framework host supplies proc lookup for external ANGLE/EGL/GLES with its own optional native binaries. Pinned GN selects different native GL libraries if built-in `skia_use_angle` or `skia_use_egl` is enabled. Verify the assembled ANGLE/GLES interface using the candidate asset before considering a GN override. Use the existing MSVC 14.52 and Windows SDK 10.0.28000 toolchain. | WGL OpenGL, Windows ANGLE/D3D11, Ganesh D3D12, Ganesh Vulkan and Graphite Vulkan. Test compatibility of the resolved GL/EGL entry points and separate WSI and synchronization for both Vulkan engines. |
| `android-arm64` | `target_os="android"`, ARM64, Ganesh GLES/EGL, Vulkan and Graphite. Keep Direct3D off. Use the existing NDK r27c, native API 21 for this build profile and 16 KiB ELF load alignment. The runtime Android/Vulkan API level and loader support remain separate platform requirements. | EGL/GLES on physical phones, Vulkan and Graphite on accepted devices, Android lifecycle, 4 KiB and 16 KiB page configurations, packaging and actual APK-extracted native asset hashes. |
| Other RIDs | Establish targets only after the supported matrix and owner approval. | Native compilation, ABI inspection, startup, fallback and a physical backend proof for each accepted target. |

The pinned GN build enables Ganesh and GL by default. Graphite, Vulkan and Direct3D require explicit feature choices. The Windows Direct3D-qualified config includes Ganesh GL, Vulkan and Graphite at compile time. The unified successor was exercised for all six Windows configurations on RTX 5090
and all four Android configurations on Adreno 750. The initial local matrix
is narrower than the future supported release matrix. [Pinned GN options](https://github.com/mono/skia/blob/324024938fc25799c3eb57f9665106c1d96a1a6f/gn/skia.gni) · [Pinned native GL selection](https://github.com/mono/skia/blob/324024938fc25799c3eb57f9665106c1d96a1a6f/BUILD.gn#L982-L1017)

## Verified initial RID assets

| Input | SHA-256 |
| --- | --- |
| Common managed input | `efb2b1956a41f4588d74adcc40705083e4530725aeed8e69793729802a6d72f1` |
| Windows x64 native | `e70758f087da790b60cd8ad5778acfcc082df492d48517375d2d2bad544bede9` |
| Android ARM64 native | `62696b86782cd1f577817c85668f82fbe25c96cf488eda452b56051a82d300d1` |
| Android APK with linked managed store | `315a95141de3d11ea59e467d5d6f597390bcaa8e4e269a7b00398090746a11f7` |

The Windows app-local processes compare the loaded native and managed SHA-256.
Android records the loaded native module hash and the same source revision
embedded through its runtime assembly store. Its signed APK, native input,
stored libraries and driver identity are retained in the owner receipt. The
APK and ELF validation is separate from the 4 KiB physical Android run.

## Reproduction, licensing and maintenance

1. Starting with the existing checkouts and toolchain cache, verify the managed and native commits and gitlink. Sync the pinned Skia `DEPS`, verify the patch set and capture compiler, SDK, GN, Ninja, CRT and NDK identities, native arguments, downloaded dependencies, and output hashes. Use a private NuGet cache and separate RID output directories. Never copy a native library between different source pins.
2. Keep the native companion assets of SkiaSharp, HarfBuzz and ANGLE as explicit manifest inputs. Validate exported symbols and loaded module paths, not just version strings. Make an isolated non-packable smoke project run against each exact artifact hash. Verify .NET 10 and 11 before considering distribution.
3. Retain the MIT license for SkiaSharp and BSD-style notices for Skia. Capture actual compiled third-party inputs and their notices, including Vulkan headers, D3D12 Memory Allocator, VMA and codec/font dependencies. Record provenance and review redistribution rights for MSVC/SDK, NDK, ANGLE, HarfBuzz and optional debug layers. Pin licenses with source revisions and emit an SBOM for each candidate RID.
4. Track upstream Skia/SkiaSharp releases and advisories for the precise compiled components. Triage affected RIDs, roll the managed/native gitlink together, rebase or drop accepted patches, and qualify affected renderer, image, text and packaging paths. Record unavailable fixes and remove unsafe experimental artifacts from the approved feed when appropriate. Maintain a revocation and rollback record by exact hash.
5. Seek owner approval for package identities, signing and provenance, feed and install policy, maintenance responsibility, and compatibility matrix before publishing. Release users should continue receiving the stable supported dependency through the existing pipeline.

[SkiaSharp MIT license](https://github.com/mono/SkiaSharp/blob/58b5ae4d17cc995b35a4596d8e99bd920baeb41c/LICENSE.md) · [Skia license and notices](https://github.com/mono/skia/blob/324024938fc25799c3eb57f9665106c1d96a1a6f/LICENSE)

## Proposed private package identity

If distribution is approved, use a dedicated experimental package identity
such as `ModernFormsNext.Experimental.SkiaSharp` with RID-specific
`ModernFormsNext.Experimental.SkiaSharp.NativeAssets.Windows` and
`ModernFormsNext.Experimental.SkiaSharp.NativeAssets.Android` companions.
Reserve the identities for one candidate manifest with exact managed and
native build pins. A consumer chooses one pair for its process. Add a restore
and package-contents audit that rejects mixed official and experimental Skia
assets in any consuming experimental fixture. Keep release consumers on their
existing official package IDs.

A separate private build-infrastructure repository may simplify reproducible
RID builds, signed provenance records and patch review if the matrix grows.
Keep source pins, patch inventories, qualification scripts and the actual
framework integration reviewable from the current repository until that
decision is made.

## Distribution options for 2.0.0

| Decision | A. Official SkiaSharp release | B. Maintained ModernFormsNext distribution |
| --- | --- | --- |
| Package and assembly identity | Keep official `SkiaSharp`, `SkiaSharp.NativeAssets.*` and compatible companion packages. Preserve upstream assembly identities and versions under its compatibility policy. | Propose `ModernFormsNext.Experimental.SkiaSharp` and explicit RID companions on an isolated feed for qualification. Before a public decision, preserve the `SkiaSharp` assembly name and public-key token only if signing rights and compatibility are proven. A token or assembly-name change requires rebuilding and qualifying consumers such as SkiaSharp.HarfBuzz and RichTextKit. |
| Runtime compatibility | Verify each released managed/native combination actually exports and exercises the required handoff. Test existing consumers and third-party packages against the chosen official version. | Resolve one managed/native pair per process. NuGet package IDs alone cannot substitute an assembly or satisfy third-party `SkiaSharp` dependencies. Audit each restore graph and publish output for duplicate assemblies and native libraries. Any supported replacement requires an explicit migration path and third-party compatibility tests. |
| RIDs and size | Restore and measure actual compressed package, installed and self-contained output sizes for the supported RIDs. Qualify Windows x64, Windows x86/ARM64 and Android native ABIs where the release supports them. | Start from the verified Windows x64 and Android ARM64 manifests. Qualify every additional supported RID, including 16 KiB execution where required. Keep native assets RID-scoped and measure both package and app growth before approval. |
| Signing and reproducibility | Record upstream NuGet signatures and provenance, source revisions, release asset hashes and exact restore locks. Reproduce the framework restore and workload against those artifacts. | Use approved package signing, assembly-signing policy and attestations. Pin compiler, SDK, NDK, DEPS and GN for each RID. Use two clean runners to verify reproducibility or record the exact deterministic differences. Archive content hashes and provenance. |
| Licenses and SBOM | Retain official notices and generate a consumer SBOM that incorporates the released native asset and companion dependency versions. | Generate per-RID SBOMs and complete notices from compiled inputs. Review codec, dependencies, redistribution permissions and signing keys before sharing a candidate. |
| Updates and rollback | Monitor upstream releases and advisories and qualify the updated official pair. Keep the last signed, qualified dependency lock available for a revert. | Assign an owner and review cadence for Skia advisories, patch rebases, toolchain updates and RID qualification. Keep a last-known-good signed manifest. Roll back managed and native assets together. Document revocation and upstream patch retirement. |
| Installation | Upgrade the regular ModernFormsNext package and restore its supported official dependencies. Select a qualified hardware backend explicitly. | Require an explicit, approved distribution profile and documented restore source, package lock, optional RID assets, compatibility check and rollback instructions. A package reference can coexist with other SkiaSharp-based libraries only after the actual graph has passed the compatibility gate. |

Prefer option A when upstream has shipped and qualified the required handoff.
Review option B separately when release needs exceed upstream availability and
the project can own signing, security response, compatibility and support. The
private package names above are proposals. No production graph or default has
changed, and no new distribution repository or package has been created.

The Vulkan WSI wait-scope patch `0005` and the Direct3D descriptor heap patch
`0002` solve independent native problems and can be reviewed and removed
independently. The submitted update records the verified `0004` through `0006`
Vulkan handoff. [SkiaSharp #5977 update](https://github.com/mono/SkiaSharp/issues/5977#issuecomment-7460707758)

## Local distribution proof of concept

The owner approved developing both options with official SkiaSharp preferred.
The local trial used the existing unified m159 binaries and a private restore
source. It also packaged a previously qualified Windows pair under a different
prerelease version to test rollback. No candidate was sent to a public feed.

| Check | Result and boundary |
| --- | --- |
| Local package resolution | The proposed managed and Windows native IDs restored together under a single exact version. Android ARM64 restored the matching `runtimes/android-arm64/native/libSkiaSharp.so`. Android execution of the NuGet PoC remains pending. The separate framework APK used direct verified inputs. |
| Identity and companions | Experimental `SkiaSharp` assembly version `4.159.0.0` preserves public-key token `0738eb9f132ed756`, also observed on official assembly version `4.158.0.0`. Isolated processes successfully exercised direct SkiaSharp APIs, SkiaSharp.HarfBuzz, HarfBuzzSharp and RichTextKit and loaded the expected app-local native bytes. |
| Mixed restore | Adding official `SkiaSharp.HarfBuzz 4.158.1` brought in official `SkiaSharp 4.158.1` and its native assets alongside both custom package IDs. The restore resolves both IDs. A distribution profile must enforce a single assembly/native pair before it can support third-party packages. The mixed graph was inspected without launching it. |
| Deployment | Win-x64 framework-dependent, self-contained, trimmed and NativeAOT consumers ran against the candidate. NativeAOT used .NET 10.0.12 with the known Windows sysroot and produced missing-PDB linker warnings. This tests the isolated SkiaSharp consumer, with Android NativeAOT and framework-wide deployment left for separate qualification. |
| Rollback and reproducibility | An exact-version restore of the preceding Windows pair loaded both matching managed and native revisions. Two local package assemblies with fixed timestamps and ordered entries reproduced the same package hashes. Native compilation reproducibility remains a separate requirement. |
| Signing, SBOM and security | NuGet signature verification reported the deliberate unsigned state. The partial CycloneDX inventory records the three candidate package hashes. The local packages carry source license notices. A public release still needs author and package signing approval, complete native dependency notices and SBOM, security update ownership and validated rollback. |
| Package footprint | Compressed local package sizes were 207,858 bytes managed, 4,731,535 bytes Windows x64 native and 5,069,915 bytes Android ARM64 native. These figures describe the candidate contents only. |

Plan A requires released upstream bindings and platform qualification. Plan B
requires an explicit consumer restore policy, third-party graph and published
artifact checks, supported RIDs, provenance and security maintenance approval.
Keep the production SkiaSharp 4.158.1 and HarfBuzzSharp 15.0.0.1 graph until
the owner selects a delivery option. [S02-f6 and private evidence receipt](MODERNFORMSNEXT-2.0.0-GANESH-VULKAN-ANDROID-FRAMEWORK.md)


### Mixed-restore work item

Evaluate a single curated NuGet source mapped to the pinned IDs against explicitly rebuilt companion packages for distinct IDs. Require an unambiguous restored graph plus verification of deployed managed and RID-specific native bytes. The next task covers both dependency resolution and the MSBuild restore/publish gate. Plan A retains preference for qualified official artifacts. [Work item and acceptance](MODERNFORMSNEXT-2.0.0-VULKAN-SHARED-LIFECYCLE.md#separate-work-item-for-mixed-restore)

### Mixed-restore qualification

The consumer fixture at `51486a8138ed49404a33452f01569c0b4f49b10c` creates local unsigned packages from the reviewed m159 pair. It verifies source hashes before packing, writes an exact version and SHA-256 manifest and performs locked restores in isolated caches. The mapped profile keeps the standard SkiaSharp IDs with an exclusive source mapping and uses signed RichTextKit 0.6.175. The rewritten profile uses distinct experimental IDs, a pinned SkiaSharp.HarfBuzz companion and a RichTextKit package that retains the signed upstream assembly bytes, original manifest and Apache-2.0 attribution. Both profiles use official HarfBuzzSharp 15.0.0.1. [Consumer fixture](../../../scripts/tests/fixtures/GpuQualification/SkiaDistribution/README.md) · [NuGet source mapping](https://learn.microsoft.com/en-us/nuget/consume-packages/package-source-mapping)

| Qualification | Mapped IDs | Rewritten IDs |
| --- | --- | --- |
| Windows x64 framework-dependent and self-contained | Restore, publish and smoke passed | Restore, publish and smoke passed |
| Windows x64 trimmed, embedded single-file and NativeAOT | Publish and smoke passed | Publish and smoke passed |
| Android ARM64 | Locked restore, APK build, native asset checks and 16 KiB APK alignment passed | Locked restore, APK build, native asset checks and 16 KiB APK alignment passed |

The Windows consumers ran direct SkiaSharp drawing, SkiaSharp.HarfBuzz shaping and RichTextKit rendering. Their loaded native library matched `e70758f087da790b60cd8ad5778acfcc082df492d48517375d2d2bad544bede9`. Single-file verification used a fresh extraction directory for each run. NativeAOT used .NET 10.0.12 and the validated Windows sysroot. The linker logged missing debug PDB warnings and produced runnable executables. The Android package inspections found one ARM64 SkiaSharp library and one ARM64 HarfBuzz library. Android execution is a follow-up.

The mixed-ID negative case restored both sets and the MSBuild gate rejected the official SkiaSharp package before execution. The deploy check rejected a modified DLL and a duplicate DLL. The source mapping rejected an identical package offered only by an unmapped feed. The rollback trial restored the official 4.158.1 package set in a clean cache and loaded the official native asset.

**Recommendation.** Prefer Plan A when released SkiaSharp includes the required interop and passes the framework matrix. For a narrowly scoped internal Plan B, use the rewritten companion graph with explicitly selected IDs, mapping, locked restore and publish validation. The mapped profile is viable for the tested closed graph. It retains RichTextKit's Linux dependencies, introduces a dependency-only SkiaSharp Linux package and required the Android profile to exclude Linux HarfBuzz assets. Keeping those accommodations in arbitrary consumer graphs would be fragile. Give both profiles strict RID support. A production decision still needs physical 16 KiB Android execution, more downstream consumers, exact signing and source custody, complete dependency notices and SBOM, and a maintenance owner. The next section records the Android rollback evidence.

The owner evidence store contains 69 verified files in `2.0.0/S02-skia-distribution-restore/51486a8138ed49404a33452f01569c0b4f49b10c`. The `SHA256SUMS` digest is `7159dcdacee4b18d28971f5b6555c841ef89a98d48d005064dce925b1d76d7b2`.

### Physical Android qualification

NX769J (Android 16, Adreno 750) and M2003J15SC (Android 12, Mali-G52) completed the mapped profile, the renamed `ModernFormsNext.Experimental.SkiaSharp` companion profile, and rollback over the same test app to official SkiaSharp 4.158.1. Both phones use 4 KiB pages. Each APK came from an isolated locked restore. The fixture shaped text with SkiaSharp.HarfBuzz, rendered RichTextKit into a raster surface, checked the resulting ink and sampled Skia and HarfBuzz symbols from modules already loaded by the process. Both devices returned identical native hashes for each profile. The receipt includes the exact application digests, lock graphs and PID-scoped output. [Fixture source](../../../scripts/tests/fixtures/GpuQualification/SkiaDistribution/README.md)

| Profile | Signed APK SHA-256 | Native Skia version | Physical result |
| --- | --- | --- | --- |
| Mapped | `0cc38ba278a24769c690ed34def0a9b770a5ceacfe789b4e0911b06b123d335e` | `159.0` | Both devices passed |
| Rewritten with distinct IDs | `5efcbe4c1c3e3141e032cdeef66f8d751879dc4a5cac22a7c2250e2f0393bc27` | `159.0` | Both devices passed |
| Official rollback | `959c71e4a9161818e4af5120fea6670b737a0c44adc77084f688dc6ff13bf71a` | `158.0` | Both devices passed |

- Both experimental profiles loaded `libSkiaSharp.so` SHA-256 `62696b86782cd1f577817c85668f82fbe25c96cf488eda452b56051a82d300d1`.
- Official rollback loaded `libSkiaSharp.so` SHA-256 `1e2ec7981729c9fbc5a1d605bd27212d5688569b50cf18c3bf074a58e6d874a9`.
- The three profiles loaded `libHarfBuzzSharp.so` SHA-256 `764dac6f49b03086aee7f43c83f2c24266d0766685cc63600c5e2c462ce7f0e7`.

The fixture source is `0d628f2edac83c8380b984cfa2ee822067d51f25`. The physical archive contains 62 verified files in `2.0.0/S02-skia-distribution-android/0d628f2edac83c8380b984cfa2ee822067d51f25/physical-20261208`. The `SHA256SUMS` digest is `ebd77f2bd7f2c4d8b88ac21cda9e6ae83c5a1beb1892d0651cf68adb2c6f1e53`. The earlier five-mode Windows results apply to the previous qualification package IDs. The new IDs passed a fresh Windows x64 locked restore, framework-dependent publish and runtime test with the same native SHA-256. At that checkpoint, the remaining Windows publish shapes still used the earlier evidence. No physical 16 KiB runtime is represented.

### Private distribution build plan

1. Keep official SkiaSharp as the default. Start the optional workflow from an explicitly dispatched review candidate. Verify the approved SkiaSharp commit, native gitlink, patch hashes, source signatures where available, and exact SDK, compiler, Windows SDK, NDK, GN, Ninja and DEPS. Build the managed assembly once and the RID matrix independently on clean pinned workers. Archive toolchain fingerprints and cache only checksum-verified inputs.
2. Start the candidate matrix with `win-x64` and `android-arm64` (ABI `arm64-v8a`). Inspect ELF load segments and APK alignment for 16 KiB compatibility, then run on physical 4 KiB and 16 KiB devices before declaring both supported. Windows x86/ARM64 and Android x86_64/armeabi-v7a require their own drivers, ABI/interop checks, and signed qualification. Fail explicitly on an unsupported RID.
3. Build twice on independent clean workers. Normalize archive ordering, entry timestamps and managed source paths, lock all inputs, and compare unsigned payloads and symbols by hash. Document any native toolchain variance before accepting a candidate. Sign NuGet packages only after review with a protected signing identity and timestamp service. Publish neither unsigned payloads nor signing keys. Record package, native asset and symbol hashes, source pins, build parameters and runner identity in signed provenance.
4. Generate a CycloneDX or SPDX SBOM per RID from both managed dependencies and the native components actually built. Retain the MIT/BSD/Apache notices, review redistribution rights for each input, and account for Vulkan headers, image codecs, text libraries and optional ANGLE. Attach the SBOM and resolved license inventory to the candidate manifest. Keep signing and SBOM jobs independent of consumers.
5. Keep unique `ModernFormsNext.Experimental.SkiaSharp` and companion IDs and exact versions mapped to a curated private source. Validate both the package graph and deployed output. Reject mixed official/experimental graphs, unknown transitive companions, duplicates, incompatible assembly identity or ABI, and mismatches between APK contents and loaded libraries. Qualify consumers for locked restore, Windows deployment shapes, Android ARM64, SkiaSharp.HarfBuzz and RichTextKit. Renew physical and compatibility evidence for payload, signing or dependency changes.
6. Assign a maintainer and backup for security advisories, inventory affected package hashes and RIDs, and gate an updated pin on targeted qualification. Record bundle revocation, expired credentials and security triage in the candidate ledger. Keep patch review, build automation, credentials and any feed publication subject to the owner's distribution approval.
7. Roll back by restoring the last known-good official lock and approved source mapping in a clean cache, removing experimental managed and native packages together, and republishing the consumer with unchanged application identity. Verify APK digests, native library origins, text and pixels on physical devices. Preserve a documented package lock and supported renderer matrix for the official fallback.

The owner-local assembly and verification workflow is qualified below. Clean native source rebuilds, full native SBOM and signing still require qualification and approval. The production package graph continues to use its existing official dependencies.

### Final Windows package identities and owner-local automation

The Windows x64 consumer fixture from `ef86a58edcfbf80f4fea8037529ec5881077032c` passed locked restore, publish and runtime checks in five fresh profiles with the final rewritten package IDs. Each mode shaped text and rendered the raster and RichTextKit fixture. The loaded native DLL SHA-256 was `e70758f087da790b60cd8ad5778acfcc082df492d48517375d2d2bad544bede9` in every mode.

| Publish shape | Runtime observed | Result |
| --- | --- | --- |
| Framework-dependent | .NET 10.0.15 | Pass |
| Self-contained | .NET 10.0.15 | Pass |
| Trimmed | .NET 10.0.15 | Pass |
| Single-file with native extraction | .NET 10.0.15 | Pass |
| NativeAOT | .NET 10.0.12 | Pass, with missing native debug PDB warnings |

Owner-local automation assembled the five unsigned packages twice from the same
verified inputs and matched all package hashes. It validated the .NET lock
payload hashes, managed identity and source revision, runtime native digest and
text companions. The Windows NuGet CycloneDX 1.5 inventory records dependency
edges and hashes. The 11 components and dependency references passed the
CycloneDX 1.5 schema and graph checks. A deliberately altered native digest
in a trimmed runtime receipt was rejected before assembly output was accepted.
The native compiler build, per-RID native dependency
inventory, signing, support policy and publication remain separate gates.
[Reproduction](../../../scripts/tests/fixtures/GpuQualification/SkiaDistribution/README.md#verify-an-unsigned-private-candidate)

The package manifest SHA-256 is `94129d3a03c7da42d17905e4d52d8efd6a0f268eb4539f1fffa89dc792e68ac2` and the SBOM SHA-256 is `780277dabd6dc9cec31b34ddbe2afe9b993ef3bfbcdb6740e49ef1e2c93f8dcc`. The owner store contains 33 verified files in `2.0.0/S02-skia-private-distribution/ef86a58edcfbf80f4fea8037529ec5881077032c/windows-20261209`. Its `SHA256SUMS` digest is `d8b07082914dbf4766fd1bfc998c10aa1295d417f78ba9297a58288aed92c4ee`.

Upstream tracks remain open for [Ganesh Vulkan](https://github.com/mono/SkiaSharp/issues/5977), [Ganesh Direct3D 12](https://github.com/mono/SkiaSharp/issues/5988) and [Graphite Vulkan bindings](https://github.com/mono/SkiaSharp/pull/5810).
