# Baut Probe317, die Mini-Installer, den User-Installer und den Update-Prototyp nach -Ausgabe. Aufruf aus der Repo-Wurzel.
param([Parameter(Mandatory)] [string] $Ausgabe)
$ErrorActionPreference = 'Stop'
function Pruefe([string] $Was) { if ($LASTEXITCODE) { throw "$Was endete mit $LASTEXITCODE" } }

$wurzel = "$PWD"
$aus = (New-Item -ItemType Directory -Force -Path $Ausgabe).FullName
$payload = Join-Path $wurzel 'installer\payload'
dotnet publish spike/317/Probe317 -c Release -r win-x64 --self-contained false -o "$aus\probe"; Pruefe 'Probe317'
foreach ($p in 'HaelpMi.Agent', 'HaelpMi.Config', 'HaelpMi.Notify', 'HaelpMi.UpdateService') {
    dotnet publish "src/$p/$p.csproj" -c Release -r win-x64 -p:Platform=x64 --self-contained true -p:PublishReadyToRun=true -o $payload; Pruefe $p
}

# Version und Prüfsumme wie in ci.yml und e2e.yml.
$version = '7.1.1'
$soll = '8a5a6711c3766a6e5fb74f280ba0e3551e719ce94538d901fdbd1f8f9920b3f0'
$setup = Join-Path $env:RUNNER_TEMP "innosetup-$version-x64.exe"
Invoke-WebRequest "https://github.com/jrsoftware/issrc/releases/download/is-$($version -replace '\.', '_')/innosetup-$version-x64.exe" -OutFile $setup
$ist = (Get-FileHash $setup -Algorithm SHA256).Hash
if ($ist -ne $soll) { throw "SHA256 von Inno Setup ist $ist, erwartet $soll" }
$ziel = Join-Path $env:RUNNER_TEMP 'inno'
$p = Start-Process $setup -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/SP-', "/DIR=`"$ziel`"" -PassThru
$p.WaitForExit()
$iscc = Join-Path $ziel 'ISCC.exe'

$setups = (New-Item -ItemType Directory -Force -Path "$aus\setups").FullName
& $iscc /Qp /DGuard=yes "/O$setups" /FSpike-Guard spike\317\Mini.iss; Pruefe 'Mini.iss (yes)'
& $iscc /Qp /DGuard=no "/O$setups" /FSpike-OhneGuard spike\317\Mini.iss; Pruefe 'Mini.iss (no)'
& $iscc /Qp /DIsTestInstaller=true "/O$setups" /FHaelpMi-User-Setup installer\HaelpMi.iss; Pruefe 'HaelpMi.iss'
$quelle = Get-Content -Raw -LiteralPath installer\HaelpMiCommon.iss.inc -Encoding utf8
$ab = $quelle.IndexOf('// --- Uninstall:')
if ($ab -lt 0) { throw 'Uninstall-Teil in HaelpMiCommon.iss.inc nicht gefunden' }
$uninstall = Join-Path $env:RUNNER_TEMP 'uninstall-code.inc'
Set-Content -LiteralPath $uninstall -Value $quelle.Substring($ab) -Encoding utf8BOM
& $iscc /Qp "/DPayload=$payload" "/DDeinstallationsCode=$uninstall" "/O$setups" /FHaelpMi-Update spike\317\HaelpMi-Update.iss; Pruefe 'HaelpMi-Update.iss'
# Gegenprobe mit winziger Nutzlast: Es geht nur um den Deinstallations-Code.
$klein = (New-Item -ItemType Directory -Force -Path (Join-Path $env:RUNNER_TEMP 'klein')).FullName
Copy-Item spike\317\marke.txt $klein
& $iscc /Qp "/DPayload=$klein" "/O$setups" /FHaelpMi-Update-OhneCode spike\317\HaelpMi-Update.iss; Pruefe 'HaelpMi-Update.iss (ohne Code)'
Get-ChildItem $setups | Format-Table Name, Length
