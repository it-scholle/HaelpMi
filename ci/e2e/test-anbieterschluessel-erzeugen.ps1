<#
.SYNOPSIS
    Erzeugt zwei Wegwerf-Anbieterschlüssel (Ed25519) für einen E2E-Lauf.

.DESCRIPTION
    Die geheimen Teile liegen nur im Ordner -Ausgabe auf dem Build-Runner (kurzlebig, nie im Repo, nie als Artefakt). Die
    öffentlichen Teile gehen als /DTestProviderKeys in die Test-Installer; ein Kunden-Installer vertraut ihnen nie.
    Ausgabe in GITHUB_OUTPUT: oeffentlich=<Base64 Schlüssel 1>,<Base64 Schlüssel 2>

.PARAMETER Quelle
    Wurzel des Produktstands (enthält src/HaelpMi.UpdateSigner).
#>
param(
    [Parameter(Mandatory)] [string] $Quelle,
    [Parameter(Mandatory)] [string] $Ausgabe
)
$ErrorActionPreference = 'Stop'

New-Item -ItemType Directory -Force -Path $Ausgabe | Out-Null
$werkzeug = Join-Path $Ausgabe 'signer'
dotnet build "$Quelle/src/HaelpMi.UpdateSigner" -c Release -o $werkzeug
if ($LASTEXITCODE) { exit $LASTEXITCODE }

foreach ($n in 1, 2) {
    dotnet "$werkzeug/HaelpMi.UpdateSigner.dll" genkey (Join-Path $Ausgabe "anbieter$n.privat") (Join-Path $Ausgabe "anbieter$n.oeffentlich") | Out-Null
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
}
$oeffentlich = (1, 2 | ForEach-Object { (Get-Content -Raw -LiteralPath (Join-Path $Ausgabe "anbieter$_.oeffentlich")).Trim() }) -join ','
if ($oeffentlich -notmatch '^[A-Za-z0-9+/=]+,[A-Za-z0-9+/=]+$') { throw 'Die öffentlichen Test-Anbieterschlüssel sind nicht lesbar.' }
"oeffentlich=$oeffentlich" >> $env:GITHUB_OUTPUT
