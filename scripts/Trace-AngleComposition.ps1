#requires -Version 7.0
<# .SYNOPSIS
Captures native CPU, GPU and presentation evidence for the ANGLE composition comparison.
.DESCRIPTION
Run from an elevated PowerShell session with an idle desktop. Supply an existing
PerformanceLab Release executable and the PresentMon console application.
Arm bits are mixed composition, adaptive snapshots and retained damage, in order.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$LabExecutable,
    [Parameter(Mandatory)][string]$PresentMonExecutable,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [ValidatePattern('^[01]{3}$')][string[]]$Arms = @('000', '100', '111'),
    [switch]$PlanOnly
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$lab = (Resolve-Path -LiteralPath $LabExecutable).Path
$presentMon = (Resolve-Path -LiteralPath $PresentMonExecutable).Path
$output = [IO.Path]::GetFullPath($OutputDirectory)
$wpr = (Get-Command wpr.exe -CommandType Application).Source
if (Test-Path -LiteralPath $output) { throw 'Choose a new output directory.' }
if (@($Arms | Sort-Object -Unique).Count -ne $Arms.Count) { throw 'Specify each arm once.' }

$plan = foreach ($arm in $Arms) {
    $mixed = if ($arm[0] -eq '1') { 'enabled' } else { 'disabled' }
    $retained = if ($arm[2] -eq '1') { 'enabled' } else { 'disabled' }
    $armPath = Join-Path $output $arm
    $arguments = @('--scenario', 'virtualized-cache-changing', '--backend', 'angle',
        '--mixed-composition', $mixed, '--retained-damage', $retained,
        '--output', (Join-Path $armPath 'report'))
    if ($arm[1] -eq '1') { $arguments += @('--composition', 'adaptive-snapshots') }
    [pscustomobject]@{ Arm = $arm; Path = $armPath; Arguments = $arguments }
}
if ($PlanOnly) { $plan | ConvertTo-Json -Depth 4; return }

$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = [Security.Principal.WindowsPrincipal]::new($identity)
if (!$principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Open PowerShell with Run as administrator to start the WPR session.'
}

New-Item -ItemType Directory -Path $output | Out-Null
Get-FileHash -LiteralPath $lab, $presentMon | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $output 'inputs.json')
$priorPhaseOutput = $env:MFN_LAB_PHASE_OUTPUT
try {
    foreach ($item in $plan) {
        New-Item -ItemType Directory -Path $item.Path | Out-Null
        $phasePath = Join-Path $item.Path 'phase.json'
        $etl = Join-Path $item.Path 'native.etl'
        $env:MFN_LAB_PHASE_OUTPUT = $phasePath
        & $wpr -start CPU -start GPU -start DesktopComposition -filemode
        if ($LASTEXITCODE -ne 0) { throw 'WPR could not start the diagnostic recording.' }

        try {
            $labArguments = $item.Arguments
            & $lab @labArguments *> (Join-Path $item.Path 'lab.log')
            $labExit = $LASTEXITCODE
        }
        finally {
            & $wpr -stop $etl
            if ($LASTEXITCODE -ne 0) { throw "WPR could not save the trace for $($item.Arm)." }
        }

        if ($labExit -ne 0 -or !(Test-Path -LiteralPath $phasePath)) {
            throw "PerformanceLab did not complete arm $($item.Arm). See the saved ETL and lab log."
        }

        $phase = Get-Content -LiteralPath $phasePath -Raw | ConvertFrom-Json
        $csv = Join-Path $item.Path 'presentmon.csv'
        & $presentMon --etl_file $etl --process_id $phase.ProcessId --output_file $csv --qpc_time --v2_metrics --no_track_input *> (Join-Path $item.Path 'presentmon.log')
        $hasRows = (Test-Path -LiteralPath $csv) -and @(Get-Content -LiteralPath $csv -TotalCount 2).Count -eq 2
        if ($LASTEXITCODE -ne 0 -or !$hasRows) {
            Write-Warning "PresentMon did not report presentation rows for arm $($item.Arm). The native ETL remains available."
        }
    }
}
finally {
    $env:MFN_LAB_PHASE_OUTPUT = $priorPhaseOutput
    Get-ChildItem -LiteralPath $output -Recurse -File | Sort-Object FullName | ForEach-Object {
        $hash = (Get-FileHash -LiteralPath $_.FullName).Hash.ToLowerInvariant()
        $relative = [IO.Path]::GetRelativePath($output, $_.FullName).Replace('\', '/')
        "$hash  $relative"
    } | Set-Content -LiteralPath (Join-Path $output 'SHA256SUMS') -Encoding ascii
}
