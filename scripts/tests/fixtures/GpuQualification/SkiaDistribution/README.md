# SkiaSharp distribution qualification

The fixture uses the reviewed m159 managed/native pair and a local feed. It
creates experimental packages with the standard IDs for the mapped profile and
distinct `ModernFormsNext.Experimental.SkiaSharp` IDs for the rewritten profile. Both profiles supply a companion
SkiaSharp.HarfBuzz package. The rewritten profile redirects the RichTextKit
dependency to that companion.

Copy the fixture to an isolated build directory. Supply the verified native and
managed inputs, original SkiaSharp and Skia license files and a local reference
feed with the signed RichTextKit, HarfBuzzSharp and required .NET runtime packs.
Use a fresh package cache for each profile.

```powershell
python ./prepare_profiles.py --pair $pair --reference $reference --skiasharp-license $managedLicense --skia-license $nativeLicense --output .
$profile = "rewritten"
$env:NUGET_PACKAGES = Join-Path $PWD "$profile/cache"
dotnet restore ./WindowsConsumer.csproj --configfile "$profile/NuGet.Config" "-p:Profile=$profile"
dotnet restore ./WindowsConsumer.csproj --locked-mode --configfile "$profile/NuGet.Config" "-p:Profile=$profile"
dotnet publish ./WindowsConsumer.csproj --no-restore -c Release "-p:Profile=$profile" -o ./out
./out/WindowsConsumer.exe
```

Repeat with the mapped profile in a fresh build directory. Separate the
intermediate folders and lock files for every profile, publish shape and target.
An Android build needs the .NET Android workload. Build each Android profile
from a fresh project directory because the Android tooling caches imported native
assets in its Java intermediates. After packaging, verify the ARM64 asset with
`python ./pair_gate.py apk $apk "$profile/pair.json" android-arm64`.

The MSBuild gate checks restored package hashes and the selected managed and
native asset paths. The ordinary Windows publish gate rejects a missing,
modified or duplicate native DLL. For embedded single-file qualification, set
`DOTNET_BUNDLE_EXTRACT_BASE_DIR` to an isolated directory and run the smoke
program. It reports the actual loaded DLL path and digest. Validate the extracted
directory with `python ./pair_gate.py deploy $extract "$profile/pair.json" win-x64`.

The mapped profile carries a dependency-only SkiaSharp Linux package for the
unmodified RichTextKit dependency graph. This fixture qualifies only Windows x64
and Android ARM64. The reference and candidate feeds, package cache, lock output,
published files and evidence remain in local storage.

On Android, the `MfnSkiaRestore` log records text ink coverage, the Skia native
milestone and the hashes of the libraries resolved by loaded symbols. The probe
checks `dlopen` with `RTLD_NOLOAD` before reading any library bytes. Validate the
reported hashes against the selected APK entries. To replay rollback, use the
same project with `-p:Profile=official`, an official-only restore source and a
separate cache and lock. Install the resulting APK over the test app, recheck
the digest, and collect a new runtime receipt.

## Verify an unsigned private candidate

Qualify the final rewritten IDs in five isolated Windows x64 directories.
Use the same publish properties during the first and locked restores.

| Receipt directory | Publish properties |
| --- | --- |
| `dependent` | `SelfContained=false` |
| `self-contained` | `SelfContained=true` |
| `trimmed` | `SelfContained=true`, `PublishTrimmed=true` |
| `single-file` | `SelfContained=true`, `PublishSingleFile=true`, `IncludeNativeLibrariesForSelfExtract=true` |
| `native-aot` | `SelfContained=true`, `PublishAot=true`, `RuntimeFrameworkVersion=10.0.12` |

Retain each `packages.lock.json` and the executable's JSON stdout as
`runtime.json` in the corresponding receipt directory. Verify the app-local
or single-file extracted native payload with the existing publish gate.
The NativeAOT reference feed and Windows compiler/sysroot need the pinned SDK
and CRT from the approved qualification environment.

Run the owner-local automation with approved input files and a new output
directory outside Git.

```powershell
python ./build_private_candidate.py --pair $pair --reference $reference `
    --skiasharp-license $managedLicense --skia-license $nativeLicense `
    --qualified-windows $receipts --output $output
```

The script assembles the unsigned payloads twice, checks deterministic
package and RID asset hashes, validates the five locked graphs and runtime
receipts, and writes the verified feed, manifest and Windows CycloneDX
inventory. The SBOM describes the consumer NuGet graph. Full upstream and
native component provenance is a separate build input.
