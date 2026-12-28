# Pauses Windows Update and automatic Store app updates on a disposable E2E test VM, before the quiet gate.
# Only for the throw-away VMs 9101-9103 during a run: the reset to the clean-base snapshot at the start of every run undoes it.
# Windows Defender is NOT touched (no signature update off, no real-time protection change): the tests run under active Defender.
# Fail-open: every step has a deadline and a log line; an error is logged (and shown as a warning) but never fails the run. Always exits 0.
param(
    [Parameter(Mandatory)][string]$OutFile,
    [int]$StepSeconds = 30
)
$ErrorActionPreference = 'Continue'
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $OutFile) | Out-Null
Set-Content -LiteralPath $OutFile -Value $null -Encoding utf8
$script:Problems = 0

function Write-Line([string]$Text) {
    Write-Host $Text
    Add-Content -LiteralPath $OutFile -Value $Text -Encoding utf8
}

# Runs a step in its own job with a hard deadline, so a hanging service call cannot block the run.
function Invoke-Step([string]$Name, [scriptblock]$Body) {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $job = Start-Job -ScriptBlock $Body
    if (Wait-Job $job -Timeout $StepSeconds) {
        $result = (Receive-Job $job -ErrorAction Continue 2>&1 | Out-String).Trim()
        $state = if ($job.State -eq 'Completed') { 'ok' } else { $script:Problems++; "PROBLEM ($($job.State))" }
        Write-Line ("[{0:o}] {1}: {2} in {3} ms{4}" -f (Get-Date), $Name, $state, $sw.ElapsedMilliseconds, $(if ($result) { " - $result" } else { '' }))
    } else {
        $script:Problems++
        Write-Line ("[{0:o}] {1}: PROBLEM no answer within {2} s (step abandoned)" -f (Get-Date), $Name, $StepSeconds)
    }
    Remove-Job $job -Force -ErrorAction SilentlyContinue
}

Write-Line ("Updates pause (disposable test VM, undone by the next reset). Start: {0:o}" -f (Get-Date))

foreach ($svc in 'wuauserv', 'UsoSvc', 'WaaSMedicSvc') {
    Invoke-Step "service $svc stop and disable" {
        $name = $using:svc
        $s = Get-Service -Name $name -ErrorAction SilentlyContinue
        if (-not $s) { return "not present" }
        $out = @()
        # WaaSMedicSvc and parts of the update stack protect their start type; sc.exe reports access denied then, which is logged, not fatal.
        $out += (& sc.exe config $name start= disabled 2>&1 | Out-String).Trim()
        $configExit = $LASTEXITCODE
        $out += (& sc.exe stop $name 2>&1 | Out-String).Trim()
        # Exit code 5 (access denied) on the protected WaaSMedicSvc is expected; anything else on config is a real problem.
        if ($configExit -ne 0 -and $name -ne 'WaaSMedicSvc') { throw "sc config exit code ${configExit}: $($out -join ' | ')" }
        ($out -join ' | ') -replace '\s+', ' '
    }
}
# WaaSMedicSvc is protected by Windows (start type restored by the system itself); the registry value is the only remaining way.
Invoke-Step 'WaaSMedicSvc start type via registry' {
    # Best effort: the key belongs to TrustedInstaller; access denied is expected and not counted as a problem.
    try { Set-ItemProperty -Path 'HKLM:\SYSTEM\CurrentControlSet\Services\WaaSMedicSvc' -Name Start -Value 4 -ErrorAction Stop; 'Start=4' }
    catch { "best effort failed (expected on current Windows): $($_.Exception.Message)" }
}

foreach ($path in '\Microsoft\Windows\WindowsUpdate\', '\Microsoft\Windows\UpdateOrchestrator\') {
    Invoke-Step "scheduled tasks $path disable" {
        $p = $using:path
        $tasks = Get-ScheduledTask -TaskPath $p -ErrorAction SilentlyContinue
        $done = 0; $failed = @()
        foreach ($t in $tasks) {
            try { Disable-ScheduledTask -TaskPath $t.TaskPath -TaskName $t.TaskName -ErrorAction Stop | Out-Null; $done++ }
            catch { $failed += "$($t.TaskName): $($_.Exception.Message)" }
        }
        "disabled $done of $(@($tasks).Count); protected by Windows (access denied, tolerated): $(if ($failed) { $failed -join '; ' } else { 'none' })"
    }
}

$policies = @(
    @('HKLM:\SOFTWARE\Policies\Microsoft\WindowsStore', 'AutoDownload', 2),
    @('HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU', 'NoAutoUpdate', 1),
    @('HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU', 'AUOptions', 1),
    @('HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU', 'NoAutoRebootWithLoggedOnUsers', 1)
)
foreach ($pol in $policies) {
    Invoke-Step "policy $($pol[0])\$($pol[1])" {
        $path, $name, $value = $using:pol
        if (-not (Test-Path $path)) { New-Item -Path $path -Force -ErrorAction Stop | Out-Null }
        $current = (Get-ItemProperty -Path $path -Name $name -ErrorAction SilentlyContinue).$name
        if ($current -eq $value) { return "already $value" }
        New-ItemProperty -Path $path -Name $name -Value $value -PropertyType DWord -Force -ErrorAction Stop | Out-Null
        "set $value (was $current)"
    }
}

if ($script:Problems -gt 0) {
    $message = "Updates pause: $($script:Problems) step(s) failed or timed out; the run continues (see vm-updates-pause log)."
    Write-Line "RESULT: PARTIAL - $message"
    Write-Host "::warning title=Updates pause incomplete::$message"
} else {
    Write-Line 'RESULT: all steps ok'
}
exit 0
