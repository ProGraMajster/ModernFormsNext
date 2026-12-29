# Run from the repository root after a Release build of ModernFormsNext.
# Keep each local package restore isolated, even when reusing the repository version.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$work = Join-Path $root "artifacts/layout-analyzer/$([guid]::NewGuid().ToString('N'))"
$feed = New-Item -ItemType Directory -Path "$work/feed" -Force
dotnet pack $PSScriptRoot -c Release -p:PackLayoutAnalyzer=true -o $feed.FullName
if ($LASTEXITCODE) { throw 'Could not pack the layout analyzer.' }
$package = Get-ChildItem $feed.FullName -Filter '*.nupkg'
$version = $package.BaseName.Substring('ModernFormsNext.Analyzers.'.Length)
$zip = [IO.Compression.ZipFile]::OpenRead($package.FullName)
try {
    foreach ($name in 'ModernFormsNext.Analyzers', 'ModernFormsNext.Analyzers.CodeFixes') {
        if (!$zip.GetEntry("analyzers/dotnet/cs/$name.dll")) { throw "Missing $name" }
    }
    if ($zip.Entries.FullName -match '^(lib|ref|runtimes)/') { throw 'Unexpected runtime asset.' }
} finally {
    $zip.Dispose()
}

function Test-Compilation([string]$Case, [string]$Body, [string]$Severity, [bool]$ExpectError) {
    Set-Content "$work/.editorconfig" "root = true`n[*.cs]`ndotnet_diagnostic.MFN0001.severity = $Severity"
    Set-Content "$work/Consumer.cs" "using ModernFormsNext; class LayoutBatchExample { void Batch(Control c, bool skip) { $Body } }"
    $output = dotnet build "$work/Consumer.csproj" -c Release --no-restore -p:UseSharedCompilation=false 2>&1
    $exit = $LASTEXITCODE
    $output | Set-Content "$work/$tfm-$Case.log"
    if ($output -match 'AD0001|CS8032|CS8034|CS9057|CS878[45]' -or
        ($ExpectError -and (!$exit -or !($output -match 'Consumer.cs\(1,\d+\).*error MFN0001') -or
            ($output -match 'error (?!MFN0001)\w+\d+'))) -or
        (!$ExpectError -and ($exit -or ($output -match 'MFN0001')))) {
        throw "$tfm $Case failed:`n$($output -join [Environment]::NewLine)"
    }
    Write-Host "PASS $tfm $Case (exit $exit)"
}

foreach ($tfm in 'net10.0-windows', 'net10.0-android') {
    $reference = if ($tfm -eq 'net10.0-windows') { $tfm } else { 'net10.0' }
    $assembly = Resolve-Path "$root/ModernFormsNext/obj/Release/$reference/ref/ModernFormsNext.dll"
    $bad = 'c.SuspendLayout(); if (skip) return; c.Enabled = true; c.ResumeLayout(false);'
    foreach ($optIn in $false, $true) {
        $dependency = if ($optIn) {
            "<PackageReference Include='ModernFormsNext.Analyzers' Version='$version' PrivateAssets='all' />"
        }
        Set-Content "$work/Consumer.csproj" @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>$tfm</TargetFramework>
    <EnableWindowsTargeting>true</EnableWindowsTargeting>
    <RestoreAdditionalProjectSources>$($feed.FullName)</RestoreAdditionalProjectSources>
    <RestorePackagesPath>$work/packages</RestorePackagesPath>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include="ModernFormsNext" HintPath="$assembly" Private="false" />
    $dependency
  </ItemGroup>
</Project>
"@
        dotnet restore "$work/Consumer.csproj"
        if ($LASTEXITCODE) { throw "Restore failed for $tfm." }
        if (!$optIn) {
            Test-Compilation 'without-package' $bad 'error' $false
            continue
        }
        Test-Compilation 'unbalanced' $bad 'error' $true
        Test-Compilation 'suppressed' $bad 'none' $false
        Test-Compilation 'balanced' 'c.SuspendLayout(); try { if (skip) return; c.Enabled = true; } finally { c.ResumeLayout(false); }' 'error' $false
    }
}
