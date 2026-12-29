# Releasing ModernFormsNext

This repository prepares release candidates from version tags and publishes after owner approval.

PRs targeting `master` always report the required `build` check. Code/build changes
run the full Release solution build and tests; allowlisted Markdown-only changes
run source-documentation and script checks in the same job. Ordinary master pushes
do not repeat the PR build under the existing strict, non-bypassable PR protection.
See [CI policy](docs/ci.md) for exact paths, cache/concurrency behavior and the audit.
The tag workflow runs an independent full preparation gate with a fresh build and no PR cache.

> [!WARNING]
> Pushing a tag that matches `v*.*.*` starts release preparation. Publication requires the verified
> owner approval and a separate workflow dispatch on the same tag.

## Release versions

NuGet package versions use SemVer without a `v` prefix. The shared value is stored in
`Directory.Build.props`:

```xml
<ModernFormsNextPackageVersion>1.12.0</ModernFormsNextPackageVersion>
```

Git tags use the same version with a `v` prefix:

```text
v1.12.0
```

The Visual Studio extension version is stored separately so an emergency extension-only patch
remains possible:

```xml
<ModernFormsNextVisualStudioExtensionVersion>1.12.0</ModernFormsNextVisualStudioExtensionVersion>
```

For coordinated framework minor/major releases, the VSIX version must match the framework release.
An intentionally independent VSIX patch is permitted only when it is documented in the changelog
and does not imply a mismatched framework compatibility claim.

Keep the VSIX value synchronized with:

- `ModernFormsNext.VisualStudioExtension.Vsix/source.extension.vsixmanifest`;
- `InstalledProductRegistration` in `ModernFormsNext.VisualStudioExtension/ModernFormsDesignerPackage.cs`;
- `InstalledProductRegistration` in `ModernFormsNext.VisualStudioExtension.Vsix/ModernFormsDesignerPackage.cs`.

The VSIX packaging project derives `Version`, `AssemblyVersion`, and `FileVersion` from the central
property and validates the final archive against it. Do not change the VSIX Identity, Product ID,
publisher, Package ID, or Marketplace identity during an ordinary release.

## Assembly version strategy

Package `Version` and `FileVersion` follow the release; `InformationalVersion` may also include
source revision information. `ModernFormsNextAssemblyVersion` in `Directory.Build.props` stays at
`major.minor.0.0` for compatible patch releases (`1.11.0.0` for the 1.11.x line).
`Directory.Build.targets` applies it only to published library projects, overriding the SDK's
package-derived assembly version to avoid unnecessary binary binding breaks. Update this value
deliberately for a new minor/major release. The VSIX assembly/file versions use the four-part form
`major.minor.patch.0`; apps, tests and content-only templates retain their own defaults.

## Choose the next version

Use SemVer:

- `1.0.0 -> 1.0.1` for a compatible bug or documentation fix;
- `1.0.0 -> 1.1.0` for backward-compatible features or public API additions;
- `1.0.0 -> 2.0.0` for intentional breaking public API changes;
- `1.1.0 -> 1.2.0-preview.1` for a prerelease following the repository's existing convention.

NuGet versions cannot be republished. Confirm that the intended version is unused before creating
the tag.

## Prepare the release commit

1. Set `ModernFormsNextPackageVersion` and the coordinated VSIX version.
2. Synchronize the application template package reference and any versioned installation examples.
3. Write the release section in `CHANGELOG.md` from the last release tag to the intended release
   commit. Keep it `Unreleased` until a publication date is deliberately chosen.
4. Confirm package metadata, license, README/icon inclusion, Source Link, XML documentation, and
   symbol-package policy.
5. Confirm the VSIX manifest, registration attributes, assets, prerequisites, and Visual Studio
   installation targets.
6. Review platform claims. For 1.12.0, Android remains **Experimental**. Describe the bounded Activity/Form host
   and supported services using the [Android support matrix](docs/platforms/android.md).
7. Review `git diff`, stage only the intended files, and create focused commits. Do not use
   `git add .` without auditing the entire worktree.

## Local validation

Use `ModernFormsNext.slnx`:

```powershell
dotnet restore .\ModernFormsNext.slnx
dotnet build .\ModernFormsNext.slnx --configuration Debug --no-restore -m:1 /p:UseSharedCompilation=false /p:EnableWindowsTargeting=true
dotnet build .\ModernFormsNext.slnx --configuration Release --no-restore --verbosity normal -m:1 /p:UseSharedCompilation=false
dotnet test .\ModernFormsNext.slnx --configuration Debug --no-build --no-restore -m:1 /p:UseSharedCompilation=false
```

Repository-level structure and version tests use Git-tracked files when available and a bounded
filesystem fallback for source archives. Generated directories and nested worktrees are not release
inputs; see [Repository validation inputs](docs/repository-validation.md) before adding a new
repository-wide traversal. A clean external exact-SHA worktree remains recommended for provenance,
while `-m:1 /p:UseSharedCompilation=false` remains the release policy. The
[MSBuild architecture follow-up](docs/development/msbuild-build-architecture.md) repairs the known
shared writers, but repeated parallel-build/test qualification is not fully green. Local timing
improvements do not qualify publication builds for parallel execution.

Additionally validate:

- `net10.0-windows` framework and samples;
- the `net10.0-android` backend, cross-platform sample, and Android backend tests when the workload
  is installed;
- designer and dynamic-resource test suites;
- VSIX Debug and Release builds and the embedded manifest version;
- all intended `.nupkg` and `.snupkg` outputs;
- package IDs/versions, README, icon, XML documentation, Source Link metadata, and the absence of
  `bin`, `obj`, IDE state, and temporary files;
- the Windows template output and, when a device is available, Android touch/IME/lifecycle behavior.

Package into a clean, ignored output directory:

```powershell
dotnet pack .\ModernFormsNext.slnx --configuration Release --no-build --output .\.codex-pack
.\scripts\Validate-ReleasePackages.ps1 -PackageDirectory .\.codex-pack
```

The template package intentionally has no `.snupkg`; published library packages should have one.

The current inventory is 14 `.nupkg` and 13 `.snupkg`, derived from the validator's package specs.
This includes the optional Windows App SDK and WinRT notification backends and
`ModernFormsNext.WindowKit.Backend.Android`, **Experimental**, with `net10.0` and
`net10.0-android` assets and minimum API 23. Windows remains the primary stable backend.
The notification backend packages and Android backend package have new NuGet IDs for 1.12.0.
The release and full PR jobs explicitly install JDK 21, Android platform/build-tools 36, and
workload set 10.0.401.1 (Android 36.1.69). No emulator or separate publisher is added.

Validate the package as an isolated consumer after packing:

```powershell
.\scripts\Test-AndroidPackageConsumer.ps1 -PackageDirectory .\.codex-pack `
    -OutputDirectory .\artifacts\android-backend-nuget\consumers
```

The script checks both TFMs, exact internal versions, manifest contributions, and standalone
Debug APK / Release APK and AAB with AOT/trimming, using only local/public feeds and fresh caches.
Inspect the packaged portable PDB SourceLink records as well as the nuspec.
Use the [offline comparison](#compare-packed-api-surfaces-offline) for both Android TFMs. DocFX selects the native
Android surface once to avoid duplicate pages.

Before first publication, the maintainer must confirm that the nuget.org Trusted Publishing policy
permits creation of `ModernFormsNext.SystemNotifications.AppSdk`,
`ModernFormsNext.SystemNotifications.WinRT` and `ModernFormsNext.WindowKit.Backend.Android`
by the `Release` publication job on the version tag.

Versioned documentation and sample artifacts are also mandatory release inputs. Restore the pinned
DocFX tool, run the script tests, build the four ZIP files from the Release outputs, and validate
them before creating a tag:

```powershell
dotnet tool restore
$commit = (git rev-parse HEAD).Trim()
.\scripts\Test-ControlDocumentation.ps1
.\scripts\tests\Test-ReleaseDocumentation.ps1
.\scripts\Build-ReleaseDocumentation.ps1 `
    -Version 1.12.0 `
    -Tag local `
    -Commit $commit `
    -OutputDirectory .\artifacts\release-docs
.\scripts\Validate-ReleaseDocumentation.ps1 `
    -ArtifactDirectory .\artifacts\release-docs `
    -ExpectedVersion 1.12.0 `
    -ExpectedCommit $commit `
    -ExpectedTag local
```

For a prerelease dry-run before its matching release-notes file exists, use the explicit local-only
`-ReleaseNotesPath` override documented in
[`docs/releasing/versioned-documentation-artifacts.md`](docs/releasing/versioned-documentation-artifacts.md).
The tag workflow never uses that override: it requires `docs/<version>-release-notes.md`, confirms
the tag resolves to `github.sha`, and validates every archive before publication.

### Compare packed API surfaces offline

For each compatible release branch, have the maintainer select the last published
version whose binary contract the branch promises to preserve **per package**.
Retain the exact version, trusted package source and archive checksum with the
reviewed release plan. Keep that baseline fixed through candidate rebuilds.
Review an advance explicitly after publication. Never resolve a floating version,
use candidate output as the baseline or infer first publication from a missing file.

The opt-in [comparison plan](scripts/PackageApiCompat/example.json) illustrates
1.12.0 to 1.12.1. From the repository root, supply the two published archives
under `artifacts/api/baseline/` and both newly packed archives under
`artifacts/api/candidate/`. Copy the plan once, then edit its exact versions and
file names for the branch. Paths are relative to the plan. The tool checks each
nuspec ID and version. Verify provenance and checksums before running it.

```powershell
Copy-Item scripts/PackageApiCompat/example.json artifacts/api/plan.json
```

The comparison needs no feed, device or Android workload. The repository's
`global.json` allows roll-forward. The tool accepts stable SDKs 10.0.401 through
10.0.499, uses their copies of NuGet and ApiCompat with a local restore source
and records the build SDK in `sdkVersion`. Pin the selected SDK in the release
environment alongside the archives and check `dotnet --version` before repeating
a run. Recheck the API and fixtures before expanding the supported range.

```powershell
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = 'true'
dotnet run -c Release --project scripts/PackageApiCompat -- artifacts/api/plan.json artifacts/api/report.json
if ($LASTEXITCODE -ne 0) { throw "Review the package API result (exit $LASTEXITCODE)." }
```

Read the console summary and retain the JSON with the [release handoff](https://github.com/ProGraMajster/ModernFormsNext/issues/82).
Inspect `packages`, `checks` (selected paths), `findings` and `unusedExceptions`.
Only accept a fresh report whose `exitCode` agrees with the process. Treat a missing
report or failed SDK invocation as incomplete.

| Exit | Status | Action |
| --- | --- | --- |
| 0 | compatible | Review any accepted findings and continue other checks. |
| 2 | breaking | Restore the missing group, assembly or API, or review a major change. |
| 3 | incomplete | Fix inputs, unused exceptions, tool errors or output paths and rerun. |
| 4 | firstRelease | Record the absence of a predecessor and review the initial surface manually. |

For a genuinely new package only, set `"firstRelease": true, "baseline": null`
on its entry. Its candidate still needs both target families. The other package
is still checked. Incomplete comparisons and breaks take precedence.

For an intentional major change, review the break, migration path and reason
with the maintainer. Copy one exact finding key into `exceptions` for each
approved surface. For example, a fixture removal might require this entry:

```json
{
  "package": "ModernFormsNext", "tfm": "net10.0-windows7.0",
  "surface": "compile", "assembly": "ModernFormsNext.dll",
  "rule": "CP0002", "member": "M:Widget.Open(System.Int32)",
  "reason": "Major redesign replaces Open(int) with Open(Options)."
}
```

Matching is case-sensitive and consumes one finding. Each accepted finding
retains its reason. A runtime break needs separate approval even for the same
DLL. Remove stale entries when advancing the baseline. Duplicate, unused or
blank approvals fail validation. No wildcard, asset-loss or tool-error bypass exists.

Both package IDs are required. The core baseline needs portable and Windows
.NET 10 assets, and the Android backend needs portable and Android .NET 10 assets.
Every baseline lib TFM and explicit ref group must remain present. A distinct
new TFM cannot replace one. For each baseline TFM, NuGet selects compile
assets (compatible ref before lib, including empty `_._` groups) and runtime
lib assets independently. Each selected assembly gets a directional SDK
ApiCompat check for public and protected binary API differences. Additions
are allowed subject to those rules. RID groups, unmatched ref targets, custom
nuspec references and type forwarders are unsupported and fail closed.

The comparison reads assembly metadata without resolving external dependencies
or running code. It excludes Android AAR contents, templates and VSIX. It does
not prove behavior, runtime loading or source compatibility. For example, a
parameter rename can break a named C# argument while retaining the binary
signature. The optional parameter-name rule is disabled. Keep package layout
checks and isolated consumer builds.

## Publication workflow

After the release PR is reviewed and its required `.NET` / `build` check is green:

1. Replace `Unreleased` with the actual release date in `CHANGELOG.md` and update the 1.11.1 link
   from a comparison URL to the final tag URL.
2. Commit that final release-note change and push it through the normal review path.
3. Create the annotated or lightweight `vX.Y.Z` tag on the exact reviewed commit.
4. Push the tag to prepare the candidate. Wait for preparation to succeed and download its evidence.
5. Record the Visual Studio, Android and Marketplace evidence. Follow the [release handoff guide](docs/releasing/release-smoke-and-handoff.md)
   to approve the exact candidate and dispatch publication. Wait for GitHub Release creation and every NuGet push to succeed.
6. Verify the matching docs, offline HTML, samples, and SDK ZIP files are attached to the GitHub
   Release and contain the expected tag/commit metadata.
7. Attach the matching `ModernFormsNextDesigner.vsix` to the GitHub Release. The current workflow
   uploads NuGet packages and symbols but does not upload the VSIX automatically.
8. Verify the public NuGet indexes, package contents, GitHub assets, and VSIX version after
   publication.

There is no second `.NET` run on the ordinary merge push. A green docs-only PR
check covers source documentation and release script contracts. Preparation performs its own
restore/build/tests/package/documentation validation on the tagged source. Its test step uses
`--no-build --no-restore` against those outputs. Publication uses the verified prepared artifacts.

Example commands are intentionally explicit:

```powershell
git status
git log --oneline --decorate -n 20
git tag v1.11.1
git push origin v1.11.1
```

Do not run the tag or push commands until the release is approved. Never force-push or move a
published release tag. If publication fails after a package reaches NuGet, prepare a new patch
version rather than trying to reuse the published version.

## Diagnostics

List local tags:

```powershell
git tag --list
```

List tags on GitHub:

```powershell
git ls-remote --tags origin
```

If preparation did not start, verify that the tag exists on `origin` and matches `v*.*.*`. When
investigating an unexpected run, check which job ran and whether the provider recorded publication.
