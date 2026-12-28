# Read-only diagnosis of a test VM before the first installer runs (Windows Firewall hang, #386 follow-up).
# Changes no setting. Each timed call runs in its own process with a hard limit, so a hanging firewall stack
# never blocks the test run; a hung process is left alone (it cannot be killed while stuck in RPC).
param(
    [Parameter(Mandatory)][string]$OutFile,
    [int]$TimeoutSeconds = 60
)
$ErrorActionPreference = 'Continue'

function Section([string]$Title) { "`n== $Title" }

function Measure-Call([string]$Label, [string]$Exe, [string]$Arguments) {
    $tmp = Join-Path ([IO.Path]::GetTempPath()) ("health-" + [guid]::NewGuid().ToString('N') + '.txt')
    $sw = [Diagnostics.Stopwatch]::StartNew()
    try {
        $p = Start-Process -FilePath $Exe -ArgumentList $Arguments -NoNewWindow -PassThru -RedirectStandardOutput $tmp
        if ($p.WaitForExit($TimeoutSeconds * 1000)) {
            "{0}: {1} ms, exit code {2}" -f $Label, $sw.ElapsedMilliseconds, $p.ExitCode
        } else {
            "{0}: NOT FINISHED after {1} s (process {2} left running, not killed)" -f $Label, $TimeoutSeconds, $p.Id
        }
    } catch { "{0}: could not start: {1}" -f $Label, $_.Exception.Message }
    Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue
}

& {
    "VM health check, read only. Time: $(Get-Date -Format o)"
    Section 'Clock, time zone, last boot'
    Get-Date -Format o
    (Get-TimeZone).Id
    (Get-CimInstance Win32_OperatingSystem).LastBootUpTime.ToString('o')

    Section 'Services (state, start type, process start time)'
    foreach ($n in 'BFE', 'MpsSvc', 'WinDefend', 'wuauserv', 'TrustedInstaller', 'winmgmt') {
        $s = Get-CimInstance Win32_Service -Filter "Name='$n'" -ErrorAction SilentlyContinue
        if (-not $s) { "{0}: not found" -f $n; continue }
        $start = ''
        if ($s.ProcessId) { $start = (Get-Process -Id $s.ProcessId -ErrorAction SilentlyContinue).StartTime.ToString('o') }
        "{0}: state={1}, start type={2}, PID={3}, process started={4}" -f $n, $s.State, $s.StartMode, $s.ProcessId, $start
    }

    Section "Timing (limit $TimeoutSeconds s per call, own process)"
    $sys = [Environment]::SystemDirectory
    Measure-Call 'netsh advfirewall show allprofiles' "$sys\netsh.exe" 'advfirewall show allprofiles'
    Measure-Call 'netsh advfirewall firewall show rule name=all dir=in' "$sys\netsh.exe" 'advfirewall firewall show rule name=all dir=in'
    Measure-Call 'sc query mpssvc' "$sys\sc.exe" 'query mpssvc'

    Section 'Firewall rules in the registry (value count)'
    $key = 'HKLM:\SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\FirewallRules'
    try { "{0}: {1} values" -f $key, (Get-Item -LiteralPath $key).ValueCount } catch { "not readable: $($_.Exception.Message)" }

    Section 'Top 10 processes by CPU time'
    Get-Process | Sort-Object CPU -Descending | Select-Object -First 10 Id, ProcessName, CPU, WS | Format-Table -AutoSize | Out-String -Width 200

    Section 'Memory and disk queue'
    $os = Get-CimInstance Win32_OperatingSystem
    "Free memory: {0} MB of {1} MB" -f [int]($os.FreePhysicalMemory / 1024), [int]($os.TotalVisibleMemorySize / 1024)
    Get-CimInstance Win32_PerfFormattedData_PerfDisk_PhysicalDisk -Filter "Name='_Total'" -ErrorAction SilentlyContinue |
        Select-Object CurrentDiskQueueLength, PercentDiskTime | Format-List | Out-String

    Section 'Windows Update activity'
    "wuauserv state: {0}" -f (Get-Service wuauserv -ErrorAction SilentlyContinue).Status
    foreach ($l in 'System', 'Microsoft-Windows-Windows Firewall With Advanced Security/Firewall') {
        Section "Last 40 errors/warnings: $l"
        try {
            Get-WinEvent -FilterHashtable @{ LogName = $l; Level = 2, 3 } -MaxEvents 40 -ErrorAction Stop |
                ForEach-Object { '{0:o} {1} {2}: {3}' -f $_.TimeCreated, $_.ProviderName, $_.Id, (($_.Message -replace '\s+', ' ') -replace '^(.{300}).*$', '$1') }
        } catch { "none or not readable: $($_.Exception.Message)" }
    }
} *>&1 | Out-File -LiteralPath $OutFile -Encoding utf8 -Width 4096
