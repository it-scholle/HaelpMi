# Quiet gate for a test VM after the reset, before the first test. Read only and waiting only: it changes no setting
# and kills nothing except its own short-lived probe processes (settings are changed by the step before it, vm-updates-pause.ps1).
# Calm means, at the same time:
#  (a) CIM (winmgmt) answers Win32_OperatingSystem in under CimMaxSeconds,
#  (b) CPU load averaged over WindowSeconds is under CpuMaxPercent,
#  (c) none of the watched processes (TrustedInstaller, TiWorker, CompatTelRunner, MsMpEng) averages over ProcessMaxPercent
#      of the whole machine CPU in that window,
#  (e) no Windows Update process (TiWorker, TrustedInstaller, WaaSMedicAgent, MoUsoCoreWorker) and no Store install process
#      (WinStore.App, AppInstaller, WinGet) exists for UpdateQuietSeconds in a row (existence, not CPU),
#  (d) "netsh advfirewall firewall show rule" (the rule query the installer runs first; a stall of 60 s there left VM A without firewall rules) finishes in under NetshMaxSeconds.
# Runs under PowerShell 7 (Environment.TickCount64 is missing in Windows PowerShell 5.1). CPU load is derived from process CPU times (no WMI), so the measurement still works while winmgmt is overloaded.
# On timeout it continues (exit code 0) and says so loudly, so flaky runs stay recognisable.
param(
    [Parameter(Mandatory)][string]$OutFile,
    [int]$MaxMinutes = 20,
    [int]$WindowSeconds = 60,
    [int]$SampleSeconds = 10,
    [double]$CpuMaxPercent = 25,
    [double]$ProcessMaxPercent = 15,
    [double]$CimMaxSeconds = 5,
    [double]$NetshMaxSeconds = 3,
    [int]$ProbeHardLimitSeconds = 30,
    [int]$UpdateQuietSeconds = 120,
    [string[]]$UpdateProcesses = @('TiWorker', 'TrustedInstaller', 'WaaSMedicAgent', 'MoUsoCoreWorker', 'usocoreworker', 'WinStore.App', 'AppInstaller', 'WinGet'),
    [string[]]$WatchedProcesses = @('TrustedInstaller', 'TiWorker', 'CompatTelRunner', 'MsMpEng')
)
$ErrorActionPreference = 'Continue'
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $OutFile) | Out-Null
Set-Content -LiteralPath $OutFile -Value $null -Encoding utf8

function Write-Line([string]$Text) {
    Write-Host $Text
    Add-Content -LiteralPath $OutFile -Value $Text -Encoding utf8
}

# Starts a probe in its own process; returns an object to collect later, so several probes run in parallel.
function Start-Probe([string]$Exe, [string]$Arguments) {
    $tmp = Join-Path ([IO.Path]::GetTempPath()) ("quiet-" + [guid]::NewGuid().ToString('N') + '.txt')
    $sw = [Diagnostics.Stopwatch]::StartNew()
    try {
        $p = Start-Process -FilePath $Exe -ArgumentList $Arguments -WindowStyle Hidden -PassThru -RedirectStandardOutput $tmp
    } catch { return [pscustomobject]@{ Process = $null; Watch = $sw; Tmp = $tmp; Error = $_.Exception.Message } }
    [pscustomobject]@{ Process = $p; Watch = $sw; Tmp = $tmp; Error = $null }
}

# Returns the elapsed milliseconds until the probe ended, or $null when it did not end within the hard limit.
function Complete-Probe($Probe, [int]$HardLimitSeconds, [switch]$ReadMilliseconds) {
    if ($Probe.Error) { Remove-Item -LiteralPath $Probe.Tmp -Force -ErrorAction SilentlyContinue; return $null }
    $left = [Math]::Max(0, $HardLimitSeconds * 1000 - $Probe.Watch.ElapsedMilliseconds)
    $ended = $Probe.Process.WaitForExit([int]$left)
    $ms = $null
    if ($ended) {
        if ($ReadMilliseconds) {
            $text = (Get-Content -LiteralPath $Probe.Tmp -Raw -ErrorAction SilentlyContinue)
            $value = 0
            if ($text -and [int]::TryParse($text.Trim(), [ref]$value)) { $ms = $value }
        } else {
            $ms = $Probe.Watch.ElapsedMilliseconds
        }
    } else {
        try { Stop-Process -Id $Probe.Process.Id -Force -ErrorAction Stop } catch { }
    }
    Remove-Item -LiteralPath $Probe.Tmp -Force -ErrorAction SilentlyContinue
    $ms
}

$cores = [Environment]::ProcessorCount
$sys = [Environment]::SystemDirectory
$cimCommand = '-NoProfile -NonInteractive -Command "$sw=[Diagnostics.Stopwatch]::StartNew(); Get-CimInstance Win32_OperatingSystem | Out-Null; $sw.ElapsedMilliseconds"'
$windowsPowerShell = Join-Path $sys 'WindowsPowerShell\v1.0\powershell.exe'

$bootNow = [DateTime]::Now.AddMilliseconds(-[Environment]::TickCount64)
Write-Line ("Quiet gate (read only). Start: {0:o}; boot (tick count): {1:o}; cores: {2}" -f (Get-Date), $bootNow, $cores)
Write-Line ("Limits: max {0} min; CPU avg over {1} s < {2} %; watched process ({3}) < {4} % of machine CPU; CIM < {5} s; netsh < {6} s" -f $MaxMinutes, $WindowSeconds, $CpuMaxPercent, ($WatchedProcesses -join '/'), $ProcessMaxPercent, $CimMaxSeconds, $NetshMaxSeconds)

$lastCpu = @{}        # PID -> cumulative CPU seconds at the previous sample
$samples = New-Object System.Collections.Generic.List[object]
$watch = [Diagnostics.Stopwatch]::StartNew()
$lastSampleAt = $null
$lastMinuteLine = -1
$previousProbesOk = $false
$calm = $false
$last = $null
$updateQuietSince = $null

while ($true) {
    $cycleStart = $watch.Elapsed.TotalSeconds
    $probeCim = Start-Probe $windowsPowerShell $cimCommand
    $probeNetsh = Start-Probe "$sys\netsh.exe" 'advfirewall firewall show rule name="HaelpMi Gate Probe"'

    # CPU delta per process since the previous sample; the first sample is only the baseline.
    $now = $watch.Elapsed.TotalSeconds
    $total = 0.0
    $byName = @{}
    $byAll = @{}
    $seenIds = @{}
    foreach ($p in (Get-Process -ErrorAction SilentlyContinue)) {
        try { $cpu = $p.TotalProcessorTime.TotalSeconds } catch { continue }
        $seenIds[$p.Id] = $true
        if ($lastCpu.ContainsKey($p.Id)) { $delta = [Math]::Max(0.0, $cpu - $lastCpu[$p.Id]) } elseif ($lastSampleAt -ne $null) { $delta = $cpu } else { $delta = 0.0 }
        $lastCpu[$p.Id] = $cpu
        $total += $delta
        $byAll[$p.ProcessName] = [double]$byAll[$p.ProcessName] + $delta
        if ($WatchedProcesses -contains $p.ProcessName) { $byName[$p.ProcessName] = [double]$byName[$p.ProcessName] + $delta }
    }
    foreach ($id in @($lastCpu.Keys)) { if (-not $seenIds.ContainsKey($id)) { $lastCpu.Remove($id) } }
    if ($lastSampleAt -ne $null) {
        $samples.Add([pscustomobject]@{ At = $now; Span = $now - $lastSampleAt; Total = $total; ByName = $byName; ByAll = $byAll })
    }
    $lastSampleAt = $now
    while ($samples.Count -gt 0 -and ($now - $samples[0].At) -gt $WindowSeconds) { $samples.RemoveAt(0) }

    $cimMs = Complete-Probe $probeCim $ProbeHardLimitSeconds -ReadMilliseconds
    $netshMs = Complete-Probe $probeNetsh $ProbeHardLimitSeconds

    $topAll = 'n/a'
    if ($samples.Count -gt 0) {
        $sum = @{}
        foreach ($s in $samples) { foreach ($k in $s.ByAll.Keys) { $sum[$k] = [double]$sum[$k] + $s.ByAll[$k] } }
        $spanAll = ($samples | Measure-Object -Property Span -Sum).Sum
        if ($spanAll -gt 0) { $topAll = (($sum.GetEnumerator() | Sort-Object Value -Descending | Select-Object -First 5 | ForEach-Object { '{0} {1:N1} %' -f $_.Key, (100.0 * $_.Value / ($spanAll * $cores)) }) -join ', ') }
    }
    $span = ($samples | Measure-Object -Property Span -Sum).Sum
    $windowFull = $span -ge ($WindowSeconds - $SampleSeconds)
    $cpuAvg = $null
    $worst = $null
    $worstPercent = 0.0
    if ($span -gt 0) {
        $cpuAvg = 100.0 * (($samples | Measure-Object -Property Total -Sum).Sum) / ($span * $cores)
        foreach ($n in $WatchedProcesses) {
            $sum = 0.0
            foreach ($s in $samples) { $sum += [double]$s.ByName[$n] }
            $percent = 100.0 * $sum / ($span * $cores)
            if ($percent -gt $worstPercent) { $worstPercent = $percent; $worst = $n }
        }
    }

    $cimOk = $cimMs -ne $null -and $cimMs -lt ($CimMaxSeconds * 1000)
    $netshOk = $netshMs -ne $null -and $netshMs -lt ($NetshMaxSeconds * 1000)
    $cpuOk = $windowFull -and $cpuAvg -ne $null -and $cpuAvg -lt $CpuMaxPercent
    $procOk = $windowFull -and $worstPercent -lt $ProcessMaxPercent
    $probesOk = $cimOk -and $netshOk
    # Existence, not CPU: an idle TiWorker that is merely present still means an update is in progress.
    $updateActive = @(Get-Process -Name $UpdateProcesses -ErrorAction SilentlyContinue | ForEach-Object { $_.ProcessName } | Sort-Object -Unique)
    if ($updateActive.Count -gt 0) { $updateQuietSince = $null } elseif ($updateQuietSince -eq $null) { $updateQuietSince = $watch.Elapsed.TotalSeconds }
    $updateQuiet = $updateQuietSince -ne $null -and ($watch.Elapsed.TotalSeconds - $updateQuietSince) -ge $UpdateQuietSeconds
    $last = [pscustomobject]@{
        Minutes = [Math]::Round($watch.Elapsed.TotalMinutes, 1)
        Cim = if ($cimMs -eq $null) { 'no answer' } else { "$cimMs ms" }
        Netsh = if ($netshMs -eq $null) { 'no answer' } else { "$netshMs ms" }
        Cpu = if ($cpuAvg -eq $null) { 'n/a' } else { ('{0:N1} %' -f $cpuAvg) }
        TopAll = $topAll
        Updates = if ($updateActive.Count -gt 0) { $updateActive -join '/' } else { 'none' }
        Worst = if ($worst) { ('{0} {1:N1} %' -f $worst, $worstPercent) } else { 'none' }
    }

    # Two probe rounds in a row, so a single lucky answer does not end the wait.
    if ($cpuOk -and $procOk -and $probesOk -and $previousProbesOk -and $updateQuiet) { $calm = $true }
    $previousProbesOk = $probesOk

    $minute = [int][Math]::Floor($watch.Elapsed.TotalMinutes)
    if ($calm -or $minute -ne $lastMinuteLine) {
        $lastMinuteLine = $minute
        $uptime = [TimeSpan]::FromMilliseconds([Environment]::TickCount64)
        Write-Line ("[{0:o}] t+{1} min, uptime {2:hh\:mm\:ss}: CPU avg {3}, top watched process {4}, CIM {5} ({6}), netsh {7} ({8}), CPU window {9}, update/store processes {10} (quiet {11} s needed), top CPU: {12}" -f (Get-Date), $last.Minutes, $uptime, $last.Cpu, $last.Worst,
            $last.Cim, $(if ($cimOk) { 'ok' } else { 'not calm' }), $last.Netsh, $(if ($netshOk) { 'ok' } else { 'not calm' }), $(if ($windowFull) { 'full' } else { 'filling' }), $last.Updates, $UpdateQuietSeconds, $last.TopAll)
    }
    if ($calm) { break }
    if ($watch.Elapsed.TotalMinutes -ge $MaxMinutes) { break }

    $rest = $SampleSeconds - ($watch.Elapsed.TotalSeconds - $cycleStart)
    if ($rest -gt 0) { Start-Sleep -Milliseconds ([int]($rest * 1000)) }
}

$waited = [Math]::Round($watch.Elapsed.TotalMinutes, 1)
if ($calm) {
    Write-Line ("RESULT: calm after {0} min. CPU avg {1}, top watched process {2}, CIM {3}, netsh {4}." -f $waited, $last.Cpu, $last.Worst, $last.Cim, $last.Netsh)
} else {
    $message = "VM not calm after {0} min (limit {1} min): CPU avg {2}, top watched process {3}, CIM {4}, netsh {5}. Tests start anyway; a red run may be a flake caused by the load." -f $waited, $MaxMinutes, $last.Cpu, $last.Worst, $last.Cim, $last.Netsh
    Write-Line "RESULT: NOT CALM - $message"
    Write-Host "::warning title=VM not calm::$message"
}
exit 0
