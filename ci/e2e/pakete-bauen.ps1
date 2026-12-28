<#
.SYNOPSIS
    Baut und signiert die Update-Pakete für die E2E-Fälle T49 ff. (Kanal Test, Wegwerf-Anbieterschlüssel).

.DESCRIPTION
    Versionen ausgehend von der installierten Version V (<Version> in Directory.Build.props), jeweils nur der FIX-Teil höher:
      gut         V+1  echte Nutzlast mit Dateiversion V+1, signiert mit Schlüssel 1
      defekt      V+2  Nutzlast bleibt auf V: Der Selbsttest findet die falsche Agent-Version und löst den Rückweg aus (T53)
      defekt2     V+3  wie defekt, eigene Version, weil der Dienst eine fehlgeschlagene Version nie wiederholt (T62)
      sprung      V+4  echte Nutzlast mit Dateiversion V+4 (überspringt V+3), signiert mit Schlüssel 1
      fremd       V+5  Nutzlast des Ausgangsstands, signiert nur mit einem fremden Schlüssel (wird nie angenommen, T58)
      bruecke     V+6  echte Nutzlast, signiert mit Schlüssel 1 und 2 (Schlüsselwechsel, T52)
      nachbruecke V+7  echte Nutzlast, nur mit Schlüssel 2 signiert, kleinste Ausgangsversion = Brücke (T52)
      alt         V    Nutzlast des Ausgangsstands, echt signiert (Downgrade und Wiederholung, T59)
    Ergebnis in -Ausgabe: HaelpMi-Update-<Version>.exe und .manifest je Paket sowie pakete.json (Name, Version, Dateien).
    Die geheimen Schlüssel kommen aus -Schluesselordner und bleiben dort.

.PARAMETER Quelle
    Wurzel des Produktstands.
.PARAMETER Iscc
    Pfad zu ISCC.exe.
#>
param(
    [Parameter(Mandatory)] [string] $Quelle,
    [Parameter(Mandatory)] [string] $Schluesselordner,
    [Parameter(Mandatory)] [string] $Iscc,
    [Parameter(Mandatory)] [string] $Ausgabe
)
$ErrorActionPreference = 'Stop'

$props = Get-Content -Raw -LiteralPath (Join-Path $Quelle 'Directory.Build.props')
if ($props -notmatch '<Version>(\d+)\.(\d+)\.(\d+)</Version>') { throw 'Directory.Build.props: <Version> nicht lesbar.' }
$haupt, $neben, $fix = [int]$Matches[1], [int]$Matches[2], [int]$Matches[3]
$basis = "$haupt.$neben.$fix"
function Version([int] $Plus) { "$haupt.$neben.$($fix + $Plus)" }

$payload = Join-Path $Quelle 'installer/payload'
$basisNutzlast = Join-Path $env:RUNNER_TEMP 'nutzlast-basis'
Remove-Item -Recurse -Force -LiteralPath $basisNutzlast -ErrorAction SilentlyContinue
Copy-Item -Recurse -LiteralPath $payload -Destination $basisNutzlast

function NutzlastMitVersion([string] $Version) {
    $ziel = Join-Path $env:RUNNER_TEMP "nutzlast-$Version"
    if (-not (Test-Path -LiteralPath $ziel)) {
        foreach ($p in 'HaelpMi.Agent', 'HaelpMi.Config', 'HaelpMi.Notify', 'HaelpMi.UpdateService') {
            dotnet publish "$Quelle/src/$p/$p.csproj" -c Release -r win-x64 -p:Platform=x64 -p:Version=$Version --self-contained true -p:PublishReadyToRun=true -o $ziel | Out-Host
            if ($LASTEXITCODE) { exit $LASTEXITCODE }
        }
    }
    $ziel
}

function LegeNutzlast([string] $Ordner) {
    Remove-Item -Recurse -Force -Path (Join-Path $payload '*')
    Copy-Item -Recurse -Path (Join-Path $Ordner '*') -Destination $payload
}

$werkzeug = Join-Path $Schluesselordner 'signer/HaelpMi.UpdateSigner.dll'
$schluessel1 = Join-Path $Schluesselordner 'anbieter1.privat'
$schluessel2 = Join-Path $Schluesselordner 'anbieter2.privat'
$fremdOrdner = Join-Path $env:RUNNER_TEMP 'fremder-schluessel'
New-Item -ItemType Directory -Force -Path $fremdOrdner | Out-Null
$fremd = Join-Path $fremdOrdner 'fremd.privat'
Remove-Item -Force -LiteralPath $fremd, "$fremd.pub" -ErrorAction SilentlyContinue
dotnet $werkzeug genkey $fremd "$fremd.pub" | Out-Null
if ($LASTEXITCODE) { exit $LASTEXITCODE }

New-Item -ItemType Directory -Force -Path $Ausgabe | Out-Null
$zwischen = Join-Path $env:RUNNER_TEMP 'update-ausgabe'
$pakete = @()

function BauePaket([string] $Name, [string] $Version, [string] $Nutzlast, [string[]] $Schluessel, [string] $Ausgang = $basis) {
    LegeNutzlast $Nutzlast
    & $Iscc "/DTestVersion=$Version" "/O$zwischen" (Join-Path $Quelle 'installer/HaelpMi-Update.iss')
    if ($LASTEXITCODE) { throw "ISCC für Paket $Name ($Version) endete mit $LASTEXITCODE" }
    $exe = Join-Path $zwischen "HaelpMi-Update-$Version.exe"
    if (-not (Test-Path -LiteralPath $exe)) { throw "$exe fehlt." }
    $manifest = Join-Path $zwischen "HaelpMi-Update-$Version.manifest"
    dotnet $werkzeug sign $exe $manifest $Ausgang test @Schluessel
    if ($LASTEXITCODE) { throw "Signieren von Paket $Name ($Version) endete mit $LASTEXITCODE" }
    Copy-Item -LiteralPath $exe, $manifest -Destination $Ausgabe
    $script:pakete += [pscustomobject]@{ name = $Name; version = $Version; exe = "HaelpMi-Update-$Version.exe"; manifest = "HaelpMi-Update-$Version.manifest" }
}

$v1 = Version 1; $v2 = Version 2; $v3 = Version 3; $v4 = Version 4; $v5 = Version 5; $v6 = Version 6; $v7 = Version 7
BauePaket 'gut' $v1 (NutzlastMitVersion $v1) @($schluessel1)
BauePaket 'defekt' $v2 $basisNutzlast @($schluessel1)
BauePaket 'defekt2' $v3 $basisNutzlast @($schluessel1)
BauePaket 'sprung' $v4 (NutzlastMitVersion $v4) @($schluessel1)
BauePaket 'fremd' $v5 $basisNutzlast @($fremd)
BauePaket 'bruecke' $v6 (NutzlastMitVersion $v6) @($schluessel1, $schluessel2)
BauePaket 'nachbruecke' $v7 (NutzlastMitVersion $v7) @($schluessel2) $v6
BauePaket 'alt' $basis $basisNutzlast @($schluessel1)

# Die Nutzlast des Produktstands wiederherstellen, falls danach noch etwas aus installer\payload gebaut wird.
LegeNutzlast $basisNutzlast
Remove-Item -Recurse -Force -LiteralPath $fremdOrdner

[pscustomobject]@{ basis = $basis; pakete = $pakete } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $Ausgabe 'pakete.json') -Encoding utf8
Get-ChildItem -LiteralPath $Ausgabe | ForEach-Object { "$($_.Name) $($_.Length)" }
