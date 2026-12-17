#requires -Version 7.0
<# .SYNOPSIS
Captures native CPU, GPU and presentation evidence for the ANGLE composition comparison.
.DESCRIPTION
Run from an elevated PowerShell session with an idle desktop. Supply an existing
PerformanceLab Release executable and the PresentMon console application.
Arm bits are mixed composition, adaptive snapshots and retained damage, in order.
IncludeTextureCacheControl repeats 111 with explicit GPU image realization disabled.
FrameMatrix crosses three request clocks with two Win32 paint routes. Untraced
runs use the same plan and record phase counters without starting ETW.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$LabExecutable,
    [string]$PresentMonExecutable,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [ValidatePattern('^[01]{3}$')][string[]]$Arms = @('000', '100', '111'),
    [ValidateRange(1,64)][int]$SnapshotEntryLimit = 8,
    [ValidateRange(0,64)][int]$SnapshotObserverLimit = 0,
    [switch]$IncludeTextureCacheControl,
    [switch]$CollectCompositionDetail,
    [ValidateRange(0,8000)][int]$WarmupMs = 0,
    [switch]$FrameMatrix,
    [switch]$AnimationMatrix,
    [ValidateSet('scheduler-default','scheduler-native','lab-vblank','dispatcher','throughput')]
    [string[]]$AnimationClocks = @('scheduler-default','scheduler-native','lab-vblank','dispatcher','throughput'),
    [ValidateSet(1,2)][int[]]$AnimationWindows = @(1,2),
    [ValidateSet('fixed-speed','fixed-step')][string[]]$ScrollWorkloads = @('fixed-speed', 'fixed-step'),
    [ValidateRange(1,12)][int]$Repetitions = 1,
    [switch]$Untraced,
    [switch]$PlanOnly
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$lab = (Resolve-Path -LiteralPath $LabExecutable).Path
$output = [IO.Path]::GetFullPath($OutputDirectory)
$presentMon = $null
$wpr = $null
if (!$Untraced) {
    if (!$PresentMonExecutable) { throw 'Supply the PresentMon console executable for native tracing.' }
    $presentMon = (Resolve-Path -LiteralPath $PresentMonExecutable).Path
    $wpr = (Get-Command wpr.exe -CommandType Application).Source
}
if ($FrameMatrix -and $AnimationMatrix) { throw 'Choose one matrix per capture.' }
if (($FrameMatrix -or $AnimationMatrix) -and !$PSBoundParameters.ContainsKey('Arms')) { $Arms = @('101') }
if (!$FrameMatrix -and $PSBoundParameters.ContainsKey('ScrollWorkloads')) { throw 'Scroll workloads require FrameMatrix.' }
if (!$AnimationMatrix -and ($PSBoundParameters.ContainsKey('AnimationClocks') -or $PSBoundParameters.ContainsKey('AnimationWindows'))) {
    throw 'Animation clocks and window counts require AnimationMatrix.'
}
if (@($AnimationClocks | Sort-Object -Unique).Count -ne $AnimationClocks.Count -or
    @($AnimationWindows | Sort-Object -Unique).Count -ne $AnimationWindows.Count) { throw 'Specify each animation arm parameter once.' }
if (@($ScrollWorkloads | Sort-Object -Unique).Count -ne $ScrollWorkloads.Count) { throw 'Specify each scroll workload once.' }
if (Test-Path -LiteralPath $output) { throw 'Choose a new output directory.' }
if (@($Arms | Sort-Object -Unique).Count -ne $Arms.Count) { throw 'Specify each arm once.' }

if ($IncludeTextureCacheControl -and '111' -notin $Arms) { throw 'Include 111 when requesting its texture-cache control.' }
$variants = @($Arms)
if ($IncludeTextureCacheControl) { $variants += '111-no-b' }
$basePlan = foreach ($arm in $variants) {
    $mixed = if ($arm[0] -eq '1') { 'enabled' } else { 'disabled' }
    $retained = if ($arm[2] -eq '1') { 'enabled' } else { 'disabled' }
    $textureCache = if ($arm -eq '111-no-b') { 'disabled' } else { 'enabled' }
    $arguments = @('--backend', 'angle',
        '--mixed-composition', $mixed, '--retained-damage', $retained,
        '--gpu-texture-cache', $textureCache, '--snapshot-entry-limit', ([string]$SnapshotEntryLimit),
        '--warmup-ms', ([string]$WarmupMs))
    if ($arm[1] -eq '1') {
        $arguments += @('--composition', 'adaptive-snapshots')
        if ($SnapshotObserverLimit -gt 0) { $arguments += @('--snapshot-observer-limit', ([string]$SnapshotObserverLimit)) }
    }
    if ($FrameMatrix) {
        foreach ($workload in $ScrollWorkloads) {
            foreach ($clock in 'dispatcher','vblank','throughput') {
                foreach ($paint in 'invalidate','update-window') {
                    [pscustomobject]@{ Arm = "$arm-$workload-$clock-$paint"
                        Arguments = $arguments + @('--scenario','virtualized-cache-frame-matrix','--frame-clock',$clock,
                            '--paint-mode',$paint,'--scroll-workload',$workload) }
                }
            }
        }
    }
    elseif ($AnimationMatrix) {
        foreach ($windows in $AnimationWindows) {
            foreach ($clock in $AnimationClocks) {
                [pscustomobject]@{ Arm = "$arm-animation-$windows-$clock"
                    Arguments = $arguments + @('--scenario','animation-clock-matrix','--animation-clock',$clock,
                        '--animation-windows',([string]$windows)) }
            }
        }
    }
    else {
        [pscustomobject]@{ Arm = $arm; Arguments = $arguments + @('--scenario','virtualized-cache-changing') }
    }
}
$basePlan = @($basePlan)
$plan = foreach ($repeat in 0..($Repetitions - 1)) {
    for ($index = 0; $index -lt $basePlan.Count; $index++) {
        $offset = $repeat -shr 1
        $rotated = if ($repeat % 2 -eq 0) { ($index + $offset) % $basePlan.Count }
            else { ($basePlan.Count - 1 - $index + $offset) % $basePlan.Count }
        $item = $basePlan[$rotated]
        $name = if ($Repetitions -eq 1) { $item.Arm } else { '{0:D2}-{1}' -f ($repeat + 1), $item.Arm }
        $armPath = Join-Path $output $name
        [pscustomobject]@{ Arm = $name; Path = $armPath; Arguments = $item.Arguments + @('--output', (Join-Path $armPath 'report')) }
    }
}
if ($PlanOnly) { ConvertTo-Json -InputObject @($plan) -Depth 4; return }

$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = [Security.Principal.WindowsPrincipal]::new($identity)
if (!$Untraced -and !$principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Open PowerShell with Run as administrator to start the WPR session.'
}

New-Item -ItemType Directory -Path $output | Out-Null
$inputPaths = @($lab)
if ($presentMon) { $inputPaths += $presentMon }
Get-FileHash -LiteralPath $inputPaths | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $output 'inputs.json')
ConvertTo-Json -InputObject @($plan) -Depth 4 | Set-Content -LiteralPath (Join-Path $output 'plan.json')
$priorPhaseOutput = $env:MFN_LAB_PHASE_OUTPUT
$priorDetail = $env:MFN_LAB_COMPOSITION_DETAIL
if ($CollectCompositionDetail) { $env:MFN_LAB_COMPOSITION_DETAIL = '1' }
else { $env:MFN_LAB_COMPOSITION_DETAIL = $null }
try {
    foreach ($item in $plan) {
        New-Item -ItemType Directory -Path $item.Path | Out-Null
        $phasePath = Join-Path $item.Path 'phase.json'
        $etl = Join-Path $item.Path 'native.etl'
        $env:MFN_LAB_PHASE_OUTPUT = $phasePath
        if (!$Untraced) {
            & $wpr -start CPU -start GPU -start DesktopComposition -filemode
            if ($LASTEXITCODE -ne 0) { throw 'WPR could not start the diagnostic recording.' }
        }

        try {
            $labArguments = $item.Arguments
            & $lab @labArguments *> (Join-Path $item.Path 'lab.log')
            $labExit = $LASTEXITCODE
        }
        finally {
            if (!$Untraced) {
                & $wpr -stop $etl
                if ($LASTEXITCODE -ne 0) { throw "WPR could not save the trace for $($item.Arm)." }
            }
        }

        if ($labExit -ne 0 -or !(Test-Path -LiteralPath $phasePath)) {
            throw "PerformanceLab did not complete arm $($item.Arm). See the lab log and any saved ETL."
        }

        if ($Untraced) { continue }

        $phase = Get-Content -LiteralPath $phasePath -Raw | ConvertFrom-Json
        $csv = Join-Path $item.Path 'presentmon.csv'
        & $presentMon --etl_file $etl --process_id $phase.ProcessId --output_file $csv --qpc_time --v2_metrics --no_track_input *> (Join-Path $item.Path 'presentmon.log')
        if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $csv)) {
            Write-Warning "PresentMon did not produce a CSV for arm $($item.Arm). The native ETL remains available."
            continue
        }

        # Preserve the raw CSV and select frames whose CPU start was inside the measured workload.
        $measuredRows = @(Import-Csv -LiteralPath $csv | Where-Object {
            $frameStart = 0L
            [long]::TryParse($_.PSObject.Properties['CPUStartQPC']?.Value, [ref]$frameStart) -and
                $_.PSObject.Properties['ProcessID']?.Value -eq [string]$phase.ProcessId -and
                $frameStart -ge $phase.StartQpc -and $frameStart -lt $phase.EndQpc
        })
        if ($measuredRows.Count -eq 0) {
            Write-Warning "PresentMon reported no matching in-phase frames for arm $($item.Arm). The raw CSV and native ETL remain available."
            continue
        }
        $measuredRows | Export-Csv -LiteralPath (Join-Path $item.Path 'presentmon-measurement.csv') -NoTypeInformation
    }
}
finally {
    $env:MFN_LAB_PHASE_OUTPUT = $priorPhaseOutput
    $env:MFN_LAB_COMPOSITION_DETAIL = $priorDetail
    Get-ChildItem -LiteralPath $output -Recurse -File | Sort-Object FullName | ForEach-Object {
        $hash = (Get-FileHash -LiteralPath $_.FullName).Hash.ToLowerInvariant()
        $relative = [IO.Path]::GetRelativePath($output, $_.FullName).Replace('\', '/')
        "$hash  $relative"
    } | Set-Content -LiteralPath (Join-Path $output 'SHA256SUMS') -Encoding ascii
}
