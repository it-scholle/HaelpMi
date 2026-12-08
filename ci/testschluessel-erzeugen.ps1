<#
.SYNOPSIS
    Erzeugt Wegwerfschlüssel und Passwort für Test-Installer, mit demselben Code wie der Install-Creator.

.DESCRIPTION
    Legt unter -Ausgabe die Ordner user und admin an, wie Baudaten.cs sie für ISCC /DBaudaten=<Ordner> schreibt. Den fertigen
    User-Installer legt der Aufrufer vor dem Bau des Admin-Installers als admin\HaelpMi-User-Setup.exe dazu.
    Nur für Tests: Die Schlüssel gelten für keine echte Kundengruppe.

.PARAMETER InstallCreator
    Pfad zur gebauten HaelpMi.InstallCreator.dll.
#>
param(
    [Parameter(Mandatory)] [string] $InstallCreator,
    [Parameter(Mandatory)] [guid] $Gruppe,
    [Parameter(Mandatory)] [string] $Ausgabe
)
$ErrorActionPreference = 'Stop'

# Die Typen sind internal, deshalb Reflection. PowerShell ruft ihre Methoden nicht direkt auf.
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path $InstallCreator).Path)
$alle = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance'
function Typ([string] $Name) { $assembly.GetType("HaelpMi.InstallCreator.Kundendaten.$Name", $true) }
function Wert($Objekt, [string] $Name) { , $Objekt.GetType().GetProperty($Name, $alle).GetValue($Objekt) }

$vertrauen = (Typ 'Kundenvertrauen').GetMethod('Erzeugen', $alle).Invoke($null, @($Gruppe, [DateTime]::Now))
$daten = $vertrauen.GetType().GetMethod('FuerInstaller', $alle).Invoke($vertrauen, @())
$passwort = (Typ 'Baudaten').GetMethod('PasswortErzeugen', $alle).Invoke($null, @())

foreach ($rolle in 'user', 'admin') {
    $ordner = (New-Item -ItemType Directory -Force -Path (Join-Path $Ausgabe $rolle)).FullName
    [IO.File]::WriteAllBytes("$ordner\kundenwurzel.cer", (Wert $daten 'Kundenwurzel'))
    [IO.File]::WriteAllBytes("$ordner\vertrauensliste.bin", (Wert $daten 'Vertrauensliste'))
    foreach ($art in @('User') + @('Admin' | Where-Object { $rolle -eq 'admin' })) {
        $beitritt = Wert $daten $art
        [IO.File]::WriteAllBytes("$ordner\beitritt-$($art.ToLower()).cer", (Wert $beitritt 'Zertifikat'))
        [IO.File]::WriteAllBytes("$ordner\beitritt-$($art.ToLower()).p8", (Wert $beitritt 'Privat'))
    }
}
[IO.File]::WriteAllText((Join-Path (Resolve-Path $Ausgabe) 'admin\passwort.txt'), $passwort)
