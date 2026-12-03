param(
    [Parameter(Mandatory)][string] $Baseline,
    [Parameter(Mandatory)][string] $Candidate,
    [Parameter(Mandatory)][string] $Output
)

$ErrorActionPreference = 'Stop'
$originalProfile = $env:ZEUS_UI_SMOKE_PROFILE
$originalCapture = $env:ZEUS_UI_SMOKE_CAPTURES
$env:ZEUS_UI_SMOKE_CAPTURES = $null
$samples = @()
try {
    foreach ($target in @(@{ Name = '0.7.3'; Path = $Baseline }, @{ Name = '0.8'; Path = $Candidate })) {
        $env:ZEUS_UI_SMOKE_PROFILE = Join-Path $env:RUNNER_TEMP ('zeus-idle-' + $target.Name)
        $process = Start-Process -FilePath (Resolve-Path $target.Path).Path -PassThru -WindowStyle Hidden
        try {
            Start-Sleep -Seconds 5
            $process.Refresh()
            if ($process.HasExited) { throw "ZEUS $($target.Name) exited before the idle measurement" }
            $clock = [Diagnostics.Stopwatch]::StartNew()
            $previousCpu = $process.TotalProcessorTime.TotalSeconds
            $previousElapsed = $clock.Elapsed.TotalSeconds
            foreach ($sample in 1..6) {
                Start-Sleep -Seconds 2
                $process.Refresh()
                if ($process.HasExited) { throw "ZEUS $($target.Name) exited during the idle measurement" }
                $cpu = $process.TotalProcessorTime.TotalSeconds
                $elapsed = $clock.Elapsed.TotalSeconds
                $usage = 100 * ($cpu - $previousCpu) / ($elapsed - $previousElapsed) / [Environment]::ProcessorCount
                $samples += [pscustomobject]@{
                    Version = $target.Name
                    Sample = $sample
                    ElapsedSeconds = [Math]::Round($elapsed, 3)
                    CpuPercentOfMachine = [Math]::Round($usage, 3)
                    WorkingSetMiB = [Math]::Round($process.WorkingSet64 / 1MB, 2)
                    LogicalProcessors = [Environment]::ProcessorCount
                }
                $previousCpu = $cpu
                $previousElapsed = $elapsed
            }
        }
        finally {
            if (!$process.HasExited) { Stop-Process -Id $process.Id }
            $process.Dispose()
        }
    }
    $samples | Export-Csv -LiteralPath $Output -NoTypeInformation
    $samples | Format-Table -AutoSize | Out-String -Width 160 | Write-Host
}
finally {
    $env:ZEUS_UI_SMOKE_PROFILE = $originalProfile
    $env:ZEUS_UI_SMOKE_CAPTURES = $originalCapture
}
