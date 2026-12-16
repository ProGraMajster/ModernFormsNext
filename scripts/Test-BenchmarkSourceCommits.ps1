<# .SYNOPSIS
Validates exact commit references used as benchmark provenance.
#>
[CmdletBinding()]
param(
    [string]$RegistryPath = 'docs/development/2.0.0/performance-benchmarks.json',
    [string]$GitHubRepository = 'ProGraMajster/ModernFormsNext'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = Split-Path -Parent $PSScriptRoot
$registry = Get-Content -LiteralPath (Join-Path $root $RegistryPath) -Raw | ConvertFrom-Json -AsHashtable
$sourceKeys = @(
    'sourceCommit', 'binarySource', 'evidenceCommit', 'benchmarkImplementationCommit', 'fixtureCommit',
    'commit', 'baselineCommit', 'candidateCommit', 'developmentCommit', 'implementationCommit', 'mergeCommit', 'prototypeCommit'
)
$issues = [Collections.Generic.List[string]]::new()
$verified = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)

function Test-SourceReferences($Node, [string]$Path) {
    if ($Node -is [Collections.IDictionary]) {
        foreach ($key in $Node.Keys) {
            $value = $Node[$key]
            $location = "$Path.$key"
            if ($key -in $sourceKeys -and $null -ne $value) {
                if ($value -isnot [string] -or $value -cnotmatch '^[0-9a-f]{40}$') {
                    $issues.Add("$location must contain a complete lowercase commit SHA.")
                }
                elseif ($key -eq 'sourceCommit' -and $Node['sourceCommitVisibility'] -eq 'owner-archive') {
                    if ($Node['ownerReceipt'] -isnot [string] -or
                        !$Node['ownerReceipt'].EndsWith("/$value", [StringComparison]::Ordinal) -or
                        $Node['manifestSha256'] -cnotmatch '^[0-9a-f]{64}$') {
                        $issues.Add("$location needs a commit-addressed owner receipt and a full receipt digest.")
                    }
                }
                elseif (!$verified.Contains($value)) {
                    $kind = git -C $root cat-file -t $value 2>$null
                    if ($LASTEXITCODE -eq 0 -and $kind -ceq 'commit') {
                        [void]$verified.Add($value)
                    }
                    else {
                        $resolved = gh api "repos/$GitHubRepository/commits/$value" --jq .sha 2>$null
                        if ($LASTEXITCODE -ne 0 -or $resolved -cne $value) {
                            $issues.Add("$location references an unavailable Git commit $value.")
                        }
                        else {
                            [void]$verified.Add($value)
                        }
                    }
                }
            }
            Test-SourceReferences $value $location
        }
    }
    elseif ($Node -is [array]) {
        for ($index = 0; $index -lt $Node.Count; $index++) {
            Test-SourceReferences $Node[$index] "$Path[$index]"
        }
    }
}

Test-SourceReferences $registry '$'
if ($issues.Count) {
    throw ($issues -join [Environment]::NewLine)
}

Write-Host "Validated $($verified.Count) distinct benchmark source commits and any owner-archive receipts."
