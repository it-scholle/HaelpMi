param(
    [Parameter(Mandatory)][string]$Quelle,
    [Parameter(Mandatory)][string]$Ziel,
    [string]$Dokument = 'docs/handbuch/admin-kurzanleitung.md',
    [string]$Name = 'haelpmi-admin-kurzanleitung',
    # Ordner, in dem $Dokument liegt; ohne Angabe $Quelle. Version und Farben kommen immer aus $Quelle.
    [string]$DokumentWurzel,
    [string]$Vorlage = 'vorlage.html',
    # Jeder Abschnitt bleibt mit seinem Bild auf einer Seite.
    [switch]$Abschnitte,
    [string]$Kopf = 'HälpMi – Kurzanleitung für Administratoren',
    [string]$Hinweis = 'Weitere im Text genannte Anleitungen sind nicht Teil dieser PDF. Fragen Sie dazu Ihren Installationspartner.',
    # Version in der Fußzeile; ohne Angabe die aus Directory.Build.props.
    [string]$Version,
    [string]$Edge = "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe"
)
$ErrorActionPreference = 'Stop'
if (-not $DokumentWurzel) { $DokumentWurzel = $Quelle }
$dokumentPfad = Join-Path (Resolve-Path $DokumentWurzel).Path $Dokument

$markdown = Get-Content -Raw -Encoding utf8 $dokumentPfad
$markdown = $markdown -replace '\A---\r?\n[\s\S]*?\r?\n---\r?\n', '' -replace '<!--[\s\S]*?-->', ''
$inhalt = ($markdown | ConvertFrom-Markdown).Html
# Verweise auf andere Handbuchseiten führen aus der PDF heraus ins Leere: nur der Text bleibt.
$inhalt = $inhalt -replace '<a href="[^"]*\.md(#[^"]*)?"[^>]*>([\s\S]*?)</a>', '$2'
if ($inhalt -match '<a ') { throw 'Es sind noch Links im Dokument, die nicht auf *.md zeigen. Regel in bauen.ps1 ergänzen.' }
if ($markdown -match '(?m)^\|' -and $inhalt -notmatch '<table') { throw 'Keine Tabelle im HTML: ConvertFrom-Markdown hat die Tabellen nicht erkannt.' }
$ordnerDesDokuments = Split-Path $dokumentPfad
foreach ($bild in [regex]::Matches($inhalt, '<img src="([^"]+)"')) {
    $pfad = Join-Path $ordnerDesDokuments $bild.Groups[1].Value
    if (-not (Test-Path $pfad)) { throw "Bild fehlt: $pfad" }
}
if ($Abschnitte) {
    # Eine Überschrift direkt nach der Kapitelüberschrift bleibt im selben Block.
    $teile = [regex]::Split($inhalt, '(?<!</h2>\s*)(?=<h[23][ >])')
    $inhalt = $teile[0] + (($teile | Select-Object -Skip 1 | ForEach-Object { "<section>$_</section>" }) -join "`n")
}

if (-not $Version) { $Version = ([xml](git -C $Quelle show HEAD:Directory.Build.props | Out-String)).SelectSingleNode('//Version').InnerText }
$design = Get-Content -Raw -Encoding utf8 (Join-Path $Quelle 'design/xaml/Design.xaml')
function Farbe([string]$Schluessel) {
    if ($design -notmatch "<Color x:Key=`"$Schluessel`">(#[0-9A-Fa-f]{6})</Color>") { throw "Farbe $Schluessel fehlt in Design.xaml." }
    $Matches[1]
}
$zone = [TimeZoneInfo]::FindSystemTimeZoneById('Europe/Berlin')
$datum = [TimeZoneInfo]::ConvertTimeFromUtc([DateTime]::UtcNow, $zone).ToString('dd.MM.yyyy')

$werte = @{
    BASIS = ([Uri]($ordnerDesDokuments + [IO.Path]::DirectorySeparatorChar)).AbsoluteUri
    KOPF = $Kopf; STAND = "Stand: Version $Version vom $datum"; INHALT = $inhalt; HINWEIS = $Hinweis
    AKZENT = Farbe 'AccentColor'; AKZENT_HELL = Farbe 'AccentLightColor'; TEXT = Farbe 'TextPrimaryColor'
    TEXT_LEISE = Farbe 'TextSecondaryColor'; LINIE = Farbe 'HairlineColor'; FLAECHE = Farbe 'SubtleBackgroundColor'
}
$html = Get-Content -Raw -Encoding utf8 (Join-Path $PSScriptRoot $Vorlage)
foreach ($schluessel in $werte.Keys) { $html = $html.Replace("{{$schluessel}}", $werte[$schluessel]) }

$ordner = (New-Item -ItemType Directory -Force $Ziel).FullName
$htmlDatei = Join-Path $ordner "$Name.html"
$pdfDatei = Join-Path $ordner "$Name.pdf"
[IO.File]::WriteAllText($htmlDatei, $html)

$profil = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid())
$lauf = Start-Process -PassThru -FilePath $Edge -ArgumentList @(
    '--headless', '--disable-gpu', "--user-data-dir=`"$profil`"", '--no-pdf-header-footer',
    "--print-to-pdf=`"$pdfDatei`"", "`"$(([Uri]$htmlDatei).AbsoluteUri)`"")
if (-not $lauf.WaitForExit(120000)) { $lauf.Kill(); throw 'Edge hat die PDF nicht innerhalb von 2 Minuten erzeugt.' }
if (-not (Test-Path $pdfDatei)) { throw "Edge (Exit $($lauf.ExitCode)) hat keine PDF geschrieben." }
"Version $Version, $((Get-Item $pdfDatei).Length) Byte: $pdfDatei"
