# Read-only: prints one line with boot time and uptime and appends it to -LogFile, so a Windows restart during a job
# becomes visible in the job log. The first line in the log file is the reference; a later boot time that differs by
# more than ToleranceSeconds is reported as RESTART DETECTED (with a ::warning annotation).
# Boot time comes from the tick count (no WMI, works under load) and, if it answers within CimTimeoutSeconds, from CIM LastBootUpTime.
param(
    [Parameter(Mandatory)][string]$LogFile,
    [string]$Label = 'check',
    [int]$CimTimeoutSeconds = 20,
    [int]$ToleranceSeconds = 60
)
$ErrorActionPreference = 'Continue'
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $LogFile) | Out-Null

$uptime = [TimeSpan]::FromMilliseconds([Environment]::TickCount64)
$bootTick = [DateTime]::Now.Subtract($uptime)

$bootCim = $null
$job = Start-Job -ScriptBlock { (Get-CimInstance Win32_OperatingSystem).LastBootUpTime.ToString('o') }
if (Wait-Job $job -Timeout $CimTimeoutSeconds) {
    $value = Receive-Job $job -ErrorAction SilentlyContinue
    if ($value) { $bootCim = [DateTime]::Parse($value) }
}
Remove-Job $job -Force -ErrorAction SilentlyContinue

$boot = if ($bootCim) { $bootCim } else { $bootTick }
$cimText = if ($bootCim) { $bootCim.ToString('o') } else { "no answer within $CimTimeoutSeconds s" }
$line = "BOOT [{0}] {1:o}: boot (CIM LastBootUpTime) {2}; boot (tick count) {3:o}; uptime {4:d\.hh\:mm\:ss}" -f $Label, (Get-Date), $cimText, $bootTick, $uptime

$first = $null
if (Test-Path -LiteralPath $LogFile) { $first = Get-Content -LiteralPath $LogFile -TotalCount 1 -ErrorAction SilentlyContinue }
if ($first -match 'reference-boot=(\S+)') {
    $reference = [DateTime]::Parse($Matches[1])
    if ([Math]::Abs(($boot - $reference).TotalSeconds) -gt $ToleranceSeconds) {
        $line += ("; RESTART DETECTED: boot time differs from the reference {0:o}" -f $reference)
        Write-Host "::warning title=Windows restart detected::VM restarted during the job (boot time now $($boot.ToString('o')), at the start $($reference.ToString('o')))."
    }
} else {
    $line += "; reference-boot=$($boot.ToString('o'))"
}
Write-Host $line
Add-Content -LiteralPath $LogFile -Value $line -Encoding utf8
