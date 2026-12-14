# Read-only: prints the System events that explain a restart or shutdown (1074, 6005, 6006, 6008, 41, 109) and the
# Windows Update events 19, 20 and 43, to the job log (stdout). Used when a job fails; the artifact upload may no longer work then.
# Changes nothing. -OutFile is optional and receives the same text.
param(
    [string]$OutFile = '',
    [int]$Hours = 6
)
$ErrorActionPreference = 'Continue'

# Event ID -> expected provider, so the Update IDs 19/20/43 of other providers do not add noise.
$wanted = @{
    1074 = 'User32'
    6005 = 'EventLog'
    6006 = 'EventLog'
    6008 = 'EventLog'
    41   = 'Microsoft-Windows-Kernel-Power'
    109  = 'Microsoft-Windows-Kernel-Power'
    19   = 'Microsoft-Windows-WindowsUpdateClient'
    20   = 'Microsoft-Windows-WindowsUpdateClient'
    43   = 'Microsoft-Windows-WindowsUpdateClient'
}
$text = & {
    "Restart events of the last $Hours h. Time: $(Get-Date -Format o)"
    "Boot (tick count): {0:o}" -f [DateTime]::Now.AddMilliseconds(-[Environment]::TickCount64)
    try {
        Get-WinEvent -FilterHashtable @{ LogName = 'System'; Id = [int[]]$wanted.Keys; StartTime = (Get-Date).AddHours(-$Hours) } -ErrorAction Stop |
            Where-Object { $_.ProviderName -eq $wanted[[int]$_.Id] } | Sort-Object TimeCreated |
            ForEach-Object { '{0:o} {1} {2}: {3}' -f $_.TimeCreated, $_.ProviderName, $_.Id, (($_.Message -replace '\s+', ' ') -replace '^(.{400}).*$', '$1') }
    } catch { "none or not readable: $($_.Exception.Message)" }
} *>&1 | Out-String
Write-Host $text
if ($OutFile) { Set-Content -LiteralPath $OutFile -Value $text -Encoding utf8 -ErrorAction SilentlyContinue }
exit 0
