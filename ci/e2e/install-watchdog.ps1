# Read-only watchdog: if an installer is still running after -AfterSeconds, it saves the process tree, the end of the setup log and
# recent events once per installer process. Changes nothing, kills nothing. Ends when -StopFile exists.
param(
    [Parameter(Mandatory)][string]$OutDir,
    [Parameter(Mandatory)][string]$StopFile,
    [int]$AfterSeconds = 180
)
$ErrorActionPreference = 'Continue'
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$seen = @{}
while (-not (Test-Path -LiteralPath $StopFile)) {
    $setups = @(Get-CimInstance Win32_Process -ErrorAction SilentlyContinue | Where-Object {
        $_.Name -match '^HaelpMi-(Admin|User)-Setup.*\.exe$' -or ($_.Name -like '*.tmp' -and $_.CommandLine -match '/SL5=') })
    foreach ($p in $setups) {
        $age = ((Get-Date) - $p.CreationDate).TotalSeconds
        if ($age -lt $AfterSeconds -or $seen.ContainsKey($p.ProcessId)) { continue }
        $seen[$p.ProcessId] = $true
        $file = Join-Path $OutDir ("watchdog-{0}-{1}.txt" -f $p.ProcessId, (Get-Date -Format 'HHmmss'))
        & {
            "Installer {0} (PID {1}) is still running after {2} s. Time: {3}" -f $p.Name, $p.ProcessId, [int]$age, (Get-Date -Format o)
            "`n== Process tree (PID, parent, start, command line)"
            Get-CimInstance Win32_Process | Where-Object { $_.Name -match 'HaelpMi|netsh|icacls|cmd|powershell|sc|taskkill|tasklist|\.tmp$|ping' } |
                Sort-Object CreationDate | ForEach-Object { '{0} parent={1} {2:o} {3} | {4}' -f $_.ProcessId, $_.ParentProcessId, $_.CreationDate, $_.Name, $_.CommandLine }
            "`n== Threads and handles of netsh and setup processes"
            Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -match 'netsh|HaelpMi.*Setup|\.tmp$' } |
                Select-Object Id, ProcessName, @{n = 'Threads'; e = { $_.Threads.Count } }, HandleCount, CPU | Format-Table -AutoSize | Out-String
            "`n== Setup log, last 40 lines"
            $log = Get-ChildItem -LiteralPath $OutDir -Filter 'installer-*.log' -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
            if ($log) { $log.FullName; Get-Content -LiteralPath $log.FullName -Tail 40 } else { 'no installer-*.log in the output folder' }
            "`n== Services"
            Get-Service BFE, MpsSvc, WinDefend, wuauserv, TrustedInstaller, winmgmt -ErrorAction SilentlyContinue | Format-Table Name, Status -AutoSize | Out-String
            foreach ($l in 'System', 'Microsoft-Windows-Windows Firewall With Advanced Security/Firewall') {
                "`n== Last 40 errors/warnings: $l"
                try { Get-WinEvent -FilterHashtable @{ LogName = $l; Level = 2, 3 } -MaxEvents 40 -ErrorAction Stop |
                    ForEach-Object { '{0:o} {1} {2}: {3}' -f $_.TimeCreated, $_.ProviderName, $_.Id, (($_.Message -replace '\s+', ' ') -replace '^(.{300}).*$', '$1') } }
                catch { "none or not readable: $($_.Exception.Message)" }
            }
        } *>&1 | Out-File -LiteralPath $file -Encoding utf8 -Width 4096
    }
    Start-Sleep -Seconds 5
}
