<#
.SYNOPSIS
    Baut Admin- und User-Test-Installer für mehrere Produktstände in EINER gemeinsamen Test-Kundengruppe
    mit EINER Testlizenz, für Upgrade-Handtests (z. B. Kundenstand 0.46.1 -> Hotfix 0.46.2).

.DESCRIPTION
    Gleicher Weg wie der Install-Creator des jeweiligen Stands: Nutzlast aus dessen PayloadProjects per
    dotnet publish, danach ISCC mit /DCustomerGroupId, /DCustomerNumber, /DIsTestInstaller=true und
    /DLicensePublicKeyHex, erst User, dann Admin (der Admin-Installer bettet den User-Installer ein).
    Kundengruppe, Schlüsselpaar und Lizenz kommen aus ci/e2e/testlizenz-erzeugen.ps1; der private Schlüssel
    existiert nur im Speicher dieses Laufs. Mit KUNDENGRUPPE und LIZENZ_PRUEFSCHLUESSEL entstehen Installer für eine
    bestehende Gruppe, ohne neue Lizenz. Je Stand wird die Inno-Setup-Version aus der Konfiguration
    installiert und am Banner des Compilers geprüft.

.PARAMETER Konfig
    Datei im Format von ci/handtest/installer.env.

.PARAMETER Ausgabe
    Leerer Ordner für Installer, Testlizenz, SHA256SUMS.txt und BUILD-INFO.txt.

.PARAMETER Arbeit
    Arbeitsordner für Inno-Installationen und Arbeitskopien der Stände.
#>
param(
    [Parameter(Mandatory)] [string] $Konfig,
    [Parameter(Mandatory)] [string] $Ausgabe,
    [Parameter(Mandatory)] [string] $Arbeit
)
$ErrorActionPreference = 'Stop'

# Prüfsummen laut GitHub-Release-Digest (jrsoftware/issrc), Dateien innosetup-<Version>-x64.exe.
$INNO_SHA256 = @{
    '7.0.2' = '5ad54ca3def786f8f4212552e54cc6d8d61329e2d24a1cfee0571d42c2684ff1'
    '7.1.1' = '8a5a6711c3766a6e5fb74f280ba0e3551e719ce94538d901fdbd1f8f9920b3f0'
}
$repo = (git rev-parse --show-toplevel).Trim()
if ($LASTEXITCODE) { throw 'Kein Git-Arbeitsverzeichnis.' }

function Lies-Konfig([string] $Pfad) {
    $staende = [System.Collections.Generic.List[object]]::new()
    $werte = @{}
    foreach ($zeile in Get-Content -LiteralPath $Pfad) {
        if ($zeile -match '^\s*(#|$)') { continue }
        if ($zeile -cmatch '^STAND=(\d+\.\d+\.\d+)\|([A-Za-z0-9._/-]+)\|(\d+\.\d+\.\d+)\|([A-Za-z0-9-]+)$') {
            if ($Matches[2].StartsWith('-')) { throw "${Pfad}: Ref darf nicht mit '-' beginnen: $zeile" }
            if (-not $INNO_SHA256.ContainsKey($Matches[3])) { throw "${Pfad}: Inno Setup $($Matches[3]) hat keine hinterlegte Prüfsumme (INNO_SHA256 in installer-bauen.ps1)." }
            $staende.Add([pscustomobject]@{ Version = $Matches[1]; Ref = $Matches[2]; Inno = $Matches[3]; Kennzeichen = $Matches[4] })
        } elseif ($zeile -cmatch '^(KUNDENNUMMER|GUELTIG_TAGE)=([0-9]{1,6})$') {
            $werte[$Matches[1]] = [int]$Matches[2]
        } elseif ($zeile -cmatch '^(KUNDENGRUPPE)=([0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12})$' -or
                  $zeile -cmatch '^(LIZENZ_PRUEFSCHLUESSEL)=([0-9A-F]{64})$' -or
                  $zeile -cmatch '^(INSTALL_CREATOR)=(ja|nein)$') {
            $werte[$Matches[1]] = $Matches[2]
        } else {
            throw "${Pfad}: unbekannte oder ungültige Zeile: $zeile"
        }
    }
    if ($staende.Count -eq 0) { throw "${Pfad}: keine STAND=-Zeile." }
    foreach ($name in 'KUNDENNUMMER', 'GUELTIG_TAGE') { if (-not $werte.ContainsKey($name)) { throw "${Pfad}: $name fehlt." } }
    if ($werte.GUELTIG_TAGE -lt 14) { throw "${Pfad}: GUELTIG_TAGE mindestens 14." }
    if ($werte.ContainsKey('KUNDENGRUPPE') -ne $werte.ContainsKey('LIZENZ_PRUEFSCHLUESSEL')) { throw "${Pfad}: KUNDENGRUPPE und LIZENZ_PRUEFSCHLUESSEL nur zusammen." }
    $doppelt = $staende | Group-Object Version, Kennzeichen | Where-Object Count -gt 1
    if ($doppelt) { throw "${Pfad}: Version und Kennzeichen doppelt: $($doppelt.Name -join ', ')" }
    [pscustomobject]@{
        Staende = $staende; Kundennummer = $werte.KUNDENNUMMER; GueltigTage = $werte.GUELTIG_TAGE
        Gruppe = $werte.KUNDENGRUPPE; Pruefschluessel = $werte.LIZENZ_PRUEFSCHLUESSEL; InstallCreator = $werte.INSTALL_CREATOR -eq 'ja'
    }
}

function Installiere-Inno([string] $Version) {
    $datei = "innosetup-$Version-x64.exe"
    $tag = 'is-' + ($Version -replace '\.', '_')
    $pfad = Join-Path $Arbeit $datei
    Invoke-WebRequest "https://github.com/jrsoftware/issrc/releases/download/$tag/$datei" -OutFile $pfad
    $ist = (Get-FileHash $pfad -Algorithm SHA256).Hash
    if ($ist -ne $INNO_SHA256[$Version]) { throw "SHA256 von $datei ist $ist, erwartet $($INNO_SHA256[$Version])" }
    $ziel = Join-Path $Arbeit "inno-$Version"
    # Kein -Wait: in PowerShell 7 wartet es auf den ganzen Prozessbaum und kann hängen bleiben.
    $p = Start-Process $pfad -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/SP-', "/DIR=`"$ziel`"" -PassThru
    $p.WaitForExit()
    if ($p.ExitCode) { throw "Installation von Inno Setup $Version endete mit $($p.ExitCode)" }
    $iscc = Join-Path $ziel 'ISCC.exe'
    if (-not (Test-Path -LiteralPath $iscc)) { throw "$iscc fehlt nach der Installation von Inno Setup $Version." }
    $iscc
}

# Projektliste wie der Install-Creator des Stands (PayloadProjects in MainWindow.xaml.cs).
function Lies-PayloadProjekte([string] $Quelle) {
    $text = Get-Content -Raw -LiteralPath (Join-Path $Quelle 'src/HaelpMi.InstallCreator/MainWindow.xaml.cs')
    if ($text -notmatch '(?s)PayloadProjects\s*=\s*\{(.*?)\};') { throw "${Quelle}: PayloadProjects im Install-Creator nicht gefunden." }
    $projekte = [regex]::Matches($Matches[1], 'Path\.Combine\(\s*"src"\s*,\s*"([A-Za-z0-9.]+)"\s*,\s*"([A-Za-z0-9.]+\.csproj)"\s*\)') |
        ForEach-Object { "src/$($_.Groups[1].Value)/$($_.Groups[2].Value)" }
    if (@($projekte).Count -lt 2) { throw "${Quelle}: PayloadProjects enthält weniger als zwei erkennbare Projekte." }
    @($projekte)
}

function Iscc([string] $Exe, [string] $ErwarteteVersion, [string[]] $Argumente) {
    $ausgabe = & $Exe @Argumente 2>&1 | ForEach-Object { "$_" }
    $code = $LASTEXITCODE
    $ausgabe | Write-Host
    if ($code) { throw "ISCC endete mit $code ($($Argumente[-1]))." }
    # Die Kopfzeile nennt nur die Hauptversion ("Inno Setup 7 Command-Line Compiler"), die genaue steht hier.
    $banner = $ausgabe | Select-String -Pattern '^Compiler engine version: Inno Setup (\d+\.\d+\.\d+)' | Select-Object -First 1
    if (-not $banner) { throw "ISCC-Banner mit Versionsnummer nicht gefunden ($Exe)." }
    $ist = $banner.Matches[0].Groups[1].Value
    if ($ist -ne $ErwarteteVersion) { throw "ISCC meldet Inno Setup $ist, erwartet $ErwarteteVersion ($Exe)." }
    $ist
}

$konfiguration = Lies-Konfig $Konfig
New-Item -ItemType Directory -Force -Path $Ausgabe, $Arbeit | Out-Null
if (Get-ChildItem -LiteralPath $Ausgabe -Force) { throw "Ausgabeordner $Ausgabe ist nicht leer." }

$iscc = @{}
foreach ($version in $konfiguration.Staende.Inno | Sort-Object -Unique) { $iscc[$version] = Installiere-Inno $version }

foreach ($stand in $konfiguration.Staende) {
    $quelle = Join-Path $Arbeit "stand-$($stand.Version)-$($stand.Kennzeichen)"
    git -C $repo worktree add --detach $quelle $stand.Ref
    if ($LASTEXITCODE) { throw "Arbeitskopie für $($stand.Ref) nicht anlegbar." }
    $props = Get-Content -Raw -LiteralPath (Join-Path $quelle 'Directory.Build.props')
    if ($props -notmatch '<Version>(\d+\.\d+\.\d+)</Version>') { throw "$($stand.Ref): <Version> in Directory.Build.props nicht lesbar." }
    if ($Matches[1] -ne $stand.Version) { throw "$($stand.Ref) hat Version $($Matches[1]), konfiguriert ist $($stand.Version)." }
    $stand | Add-Member Quelle $quelle
    $stand | Add-Member Sha (git -C $quelle rev-parse HEAD).Trim()
    $stand | Add-Member Projekte (Lies-PayloadProjekte $quelle)

    $payload = Join-Path $quelle 'installer/payload'
    foreach ($projekt in $stand.Projekte) {
        dotnet publish (Join-Path $quelle $projekt) -c Release -r win-x64 -p:Platform=x64 --self-contained true -p:PublishReadyToRun=true -o $payload
        if ($LASTEXITCODE) { throw "dotnet publish $projekt ($($stand.Version)) endete mit $LASTEXITCODE." }
    }
}

$neuester = $konfiguration.Staende | Sort-Object { [version]$_.Version } | Select-Object -Last 1
if ($konfiguration.Gruppe) {
    # Bestehende Gruppe: deren Lizenz gilt weiter, eine neue ließe sich ohne den privaten Schlüssel nicht signieren.
    $gruppe = [guid]$konfiguration.Gruppe
    $pruefschluessel = $konfiguration.Pruefschluessel
    $lizenzInfo = 'keine neue, die Lizenz des Laufs, der die Gruppe erzeugt hat, gilt weiter'
} else {
    # Lizenz mit HaelpMi.Core des neuesten Stands: testlizenz-erzeugen.ps1 lädt die Assembly in PowerShell (.NET 10).
    # Das Lizenzformat (License.GetSigningPayload) ist ab 0.46.1 unverändert; jeder Stand prüft die Signatur selbst.
    $lizenzOrdner = Join-Path $Arbeit 'lizenz'
    $lizenzAusgaben = Join-Path $Arbeit 'lizenz-ausgaben.txt'
    $githubOutput = $env:GITHUB_OUTPUT
    try {
        $env:GITHUB_OUTPUT = $lizenzAusgaben
        & (Join-Path $repo 'ci/e2e/testlizenz-erzeugen.ps1') -Payload (Join-Path $neuester.Quelle 'installer/payload') -Ausgabe (Join-Path $lizenzOrdner 'lizenz.json') -GueltigTage $konfiguration.GueltigTage
    } finally {
        $env:GITHUB_OUTPUT = $githubOutput
    }
    $lizenzWerte = @{}
    foreach ($zeile in Get-Content -LiteralPath $lizenzAusgaben) { if ($zeile -match '^(customer_group_id|license_public_key_hex)=(.+)$') { $lizenzWerte[$Matches[1]] = $Matches[2].Trim() } }
    $gruppe = [guid]::Empty
    if (-not [guid]::TryParse($lizenzWerte.customer_group_id, [ref]$gruppe) -or $gruppe -eq [guid]::Empty) { throw 'Keine gültige Kundengruppe aus testlizenz-erzeugen.ps1.' }
    if ($lizenzWerte.license_public_key_hex -notmatch '^[0-9A-Fa-f]{64}$') { throw 'Kein gültiger Lizenzschlüssel aus testlizenz-erzeugen.ps1.' }
    $pruefschluessel = $lizenzWerte.license_public_key_hex
    $lizenz = Get-Content -Raw -LiteralPath (Join-Path $lizenzOrdner 'lizenz.json') | ConvertFrom-Json
    if ([guid]$lizenz.CustomerGroupId -ne $gruppe) { throw 'Kundengruppe in lizenz.json passt nicht zur erzeugten Gruppe.' }
    $ablauf = ([datetime]$lizenz.ExpiryDateUtc).ToUniversalTime()
    $lizenzName = "NUR-ZUM-TESTEN_Testlizenz-bis-$($ablauf.ToString('yyyy-MM-dd')).json"
    Copy-Item -LiteralPath (Join-Path $lizenzOrdner 'lizenz.json') -Destination (Join-Path $Ausgabe $lizenzName)
    $lizenzInfo = "$lizenzName (Kontingent $($lizenz.UserLimit), gültig bis $($ablauf.ToString('yyyy-MM-dd HH:mm')) UTC)"
}

foreach ($stand in $konfiguration.Staende) {
    $installer = Join-Path $stand.Quelle 'installer'
    $gemeinsam = "/DCustomerGroupId=$gruppe", "/DCustomerNumber=$($konfiguration.Kundennummer)", '/DIsTestInstaller=true', "/DLicensePublicKeyHex=$pruefschluessel"
    $exe = $iscc[$stand.Inno]
    $userOrdner = Join-Path $installer 'UserInstallerPayload'
    $stand | Add-Member InnoGeprueft (Iscc $exe $stand.Inno ($gemeinsam + "/O$userOrdner", '/FHaelpMi-User-Setup', (Join-Path $installer 'HaelpMi.iss')))
    $userExe = Join-Path $userOrdner 'HaelpMi-User-Setup.exe'
    if (-not (Test-Path -LiteralPath $userExe)) { throw "User-Installer $($stand.Version) fehlt, der Admin-Installer würde ohne ihn scheitern." }
    $adminOrdner = Join-Path $Arbeit "admin-$($stand.Version)-$($stand.Kennzeichen)"
    Iscc $exe $stand.Inno ($gemeinsam + "/O$adminOrdner", '/FHaelpMi-Admin-Setup', (Join-Path $installer 'HaelpMi-Admin.iss')) | Out-Null

    $suffix = "$($stand.Version)-$($stand.Kennzeichen)_Testgruppe.exe"
    $stand | Add-Member Admin "NUR-ZUM-TESTEN_HaelpMi-Admin-Setup-$suffix"
    $stand | Add-Member User "NUR-ZUM-TESTEN_HaelpMi-User-Setup-$suffix"
    Copy-Item -LiteralPath (Join-Path $adminOrdner 'HaelpMi-Admin-Setup.exe') -Destination (Join-Path $Ausgabe $stand.Admin)
    Copy-Item -LiteralPath $userExe -Destination (Join-Path $Ausgabe $stand.User)
}

$creatorInfo = 'nicht enthalten'
if ($konfiguration.InstallCreator) {
    # Der Install-Creator baut aus dem Quellstand, neben dem er liegt: ZIP aus Quellstand plus veröffentlichter exe
    # unter tools/InstallCreator, dieselben publish-Argumente wie tools/InstallCreator/Start.ps1.
    $name = "NUR-ZUM-TESTEN_HaelpMi-Install-Creator-$($neuester.Version)"
    $paket = Join-Path $Arbeit $name
    git -C $neuester.Quelle archive --format=zip -o "$paket-quelle.zip" HEAD
    if ($LASTEXITCODE) { throw "git archive für $($neuester.Version) endete mit $LASTEXITCODE." }
    Expand-Archive -LiteralPath "$paket-quelle.zip" -DestinationPath $paket
    dotnet publish (Join-Path $neuester.Quelle 'src/HaelpMi.InstallCreator/HaelpMi.InstallCreator.csproj') -c Release -r win-x64 -p:Platform=x64 --self-contained true -p:PublishReadyToRun=true -o (Join-Path $paket 'tools/InstallCreator')
    if ($LASTEXITCODE) { throw "dotnet publish Install-Creator ($($neuester.Version)) endete mit $LASTEXITCODE." }
    Compress-Archive -Path (Join-Path $paket '*') -DestinationPath (Join-Path $Ausgabe "$name.zip")
    $creatorInfo = "$name.zip (Stand $($neuester.Version), baut nur mit .NET-10-SDK und Inno Setup auf dem Gerät)"
}

$lauf = if ($env:GITHUB_RUN_ID) { "$env:GITHUB_SERVER_URL/$env:GITHUB_REPOSITORY/actions/runs/$env:GITHUB_RUN_ID" } else { '(lokal)' }
$info = [System.Collections.Generic.List[string]]::new()
$info.Add('NUR ZUM TESTEN - nicht an Kunden weitergeben.')
$info.Add("Erzeugt (UTC):     $([datetime]::UtcNow.ToString('yyyy-MM-dd HH:mm'))")
$info.Add("CI-Lauf:           $lauf")
$info.Add("Test-Kundengruppe: $gruppe")
$info.Add("Kundennummer:      T$($konfiguration.Kundennummer)")
$info.Add("Testlizenz:        $lizenzInfo")
$info.Add("Install-Creator:   $creatorInfo")
foreach ($stand in $konfiguration.Staende) {
    $info.Add('')
    $info.Add("Stand $($stand.Version) ($($stand.Kennzeichen))")
    $info.Add("  Ref:        $($stand.Ref)")
    $info.Add("  Commit:     $($stand.Sha)")
    $info.Add("  Inno Setup: $($stand.InnoGeprueft) (laut ISCC-Zeile 'Compiler engine version' geprüft)")
    $info.Add("  Nutzlast:   $($stand.Projekte -join ', ')")
    $info.Add("  .NET-SDK:   $(dotnet --version) (ohne global.json im Stand baut immer das neueste SDK)")
    $info.Add("  Admin:      $($stand.Admin)")
    $info.Add("  User:       $($stand.User)")
}
[IO.File]::WriteAllLines((Join-Path $Ausgabe 'BUILD-INFO.txt'), $info, [Text.UTF8Encoding]::new($false))

$summen = Get-ChildItem -LiteralPath $Ausgabe -File | Sort-Object Name |
    ForEach-Object { "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant())  $($_.Name)" }
# LF statt CRLF, damit sha256sum -c unter Linux die Dateinamen ohne angehängtes CR liest.
[IO.File]::WriteAllText((Join-Path $Ausgabe 'SHA256SUMS.txt'), ($summen -join "`n") + "`n", [Text.UTF8Encoding]::new($false))

$info | Write-Host
if ($env:GITHUB_STEP_SUMMARY) {
    $zaun = '```'
    $teile = '### Handtest-Installer', '', "${zaun}text", ($info -join "`n"), $zaun, '', "${zaun}text", ($summen -join "`n"), $zaun
    ($teile -join "`n") | Out-File -Append -Encoding utf8 $env:GITHUB_STEP_SUMMARY
}
