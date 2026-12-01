# Starter fuer die Handtest-VMs. Aufruf in einer PowerShell als Administrator:
#   irm https://raw.githubusercontent.com/it-scholle/HaelpMi/develop/ci/manual/hm.ps1 | iex
# Laedt die Skripte aus ci/manual/ in einen festen Ordner, aktualisiert sie bei jedem Aufruf
# und startet das Menue (handtest-menue.ps1). Der Branch kommt aus HM_ZWEIG, sonst develop,
# unabhaengig von der URL, mit der diese Datei geladen wurde.
#
# Bewusst nur ASCII und ohne #Requires/param: Der Text laeuft per Invoke-Expression, nicht als
# Datei; ein BOM, Umlaute oder ein "exit" wuerden dort die Konsole stoeren bzw. schliessen.
#
# Umgebungsvariablen (optional):
#   HM_ZWEIG   Branch, von dem geladen wird (Standard develop). Nur Zeichen A-Z a-z 0-9 . _ / -
#   HM_ORDNER  Zielordner (Standard C:\HaelpMi-Handtest)
& {
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'

    # Nur das eigene Repo; der Branch ist waehlbar, damit vor dem Merge der Ticket-Branch geht.
    $repo = 'it-scholle/HaelpMi'
    $zweig = if ($env:HM_ZWEIG) { $env:HM_ZWEIG } else { 'develop' }
    $ordner = if ($env:HM_ORDNER) { $env:HM_ORDNER } else { 'C:\HaelpMi-Handtest' }
    $dateien = @('handtest-menue.ps1', 'handtest-vm-einrichten.ps1', 'verteilen.ps1', 'leitstand-zugang.ps1', 'leitstand-handtest.pub')

    if ($zweig -notmatch '^[A-Za-z0-9._/-]+$' -or $zweig -match '\.\.') {
        Write-Host "HM_ZWEIG '$zweig' ist kein gueltiger Branch-Name. Mit Remove-Item Env:HM_ZWEIG zuruecksetzen." -ForegroundColor Red
        return
    }
    $admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
        [Security.Principal.WindowsBuiltInRole]::Administrator)
    if (-not $admin) {
        Write-Host 'Bitte PowerShell als Administrator oeffnen (Rechtsklick auf Start > Terminal (Administrator)) und die Zeile erneut einfuegen.' -ForegroundColor Red
        return
    }

    # Fuer die weiteren Downloads; die Ein-Zeilen-Zeile selbst braucht TLS 1.2 schon vorher
    # (auf aktuellem Windows 10/11 ist es Standard).
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

    if (-not (Test-Path $ordner)) { New-Item -ItemType Directory -Path $ordner | Out-Null }
    elseif ($env:HM_ORDNER -and (Get-ChildItem $ordner -Force | Where-Object { $_.Name -notin ($dateien + 'werte.json') -and $_.Name -notlike '*.neu' })) {
        Write-Host "HM_ORDNER $ordner enthaelt fremde Dateien; dessen Rechte werden nicht umgestellt. Einen eigenen, leeren Ordner angeben." -ForegroundColor Red
        return
    }
    # Die Skripte laufen erhoeht; ein unter C:\ geerbtes "Authenticated Users: Aendern" wuerde
    # normalen Konten erlauben, sie oder werte.json (SSH-Schluessel) unterzuschieben.
    $null = icacls $ordner /setowner '*S-1-5-32-544' /T
    if ($LASTEXITCODE -eq 0) { $null = icacls $ordner /inheritance:r /grant:r '*S-1-5-32-544:(OI)(CI)F' '*S-1-5-18:(OI)(CI)F' }
    if ($LASTEXITCODE -ne 0) {
        Write-Host "Rechte auf $ordner liessen sich nicht setzen (icacls $LASTEXITCODE). Ordner loeschen und erneut versuchen." -ForegroundColor Red
        return
    }

    $basis = "https://raw.githubusercontent.com/$repo/$zweig/ci/manual"
    if ($zweig -ne 'develop') {
        Write-Host "Achtung: Lade vom Branch $zweig statt develop (HM_ZWEIG). Zurueck: Remove-Item Env:HM_ZWEIG" -ForegroundColor Yellow
    }
    Write-Host "Lade Skripte von $repo, Branch $zweig nach $ordner ..."
    # Erst alle laden, dann alle tauschen: kein Mix aus neuen und alten Skripten.
    $fehler = ''
    foreach ($datei in $dateien) {
        try {
            # Als Datei laden statt als Text: so bleibt das BOM erhalten, das Windows PowerShell 5.1
            # fuer die Umlaute in den Skripten braucht.
            Invoke-WebRequest -Uri "$basis/$datei" -OutFile (Join-Path $ordner "$datei.neu") -UseBasicParsing
        } catch {
            $fehler = "$datei ($($_.Exception.Message))"
            break
        }
    }
    if (-not $fehler) {
        try {
            foreach ($datei in $dateien) {
                $ziel = Join-Path $ordner $datei
                Move-Item -Path "$ziel.neu" -Destination $ziel -Force
            }
        } catch {
            Write-Host "Austausch der Skripte abgebrochen ($($_.Exception.Message)). Die Zeile erneut einfuegen; bleibt es dabei, $ordner loeschen." -ForegroundColor Red
            return
        }
    } else {
        foreach ($datei in $dateien) { Remove-Item (Join-Path $ordner "$datei.neu") -ErrorAction SilentlyContinue }
        Write-Host "Nicht aktualisiert: $fehler" -ForegroundColor Yellow
        Write-Host 'Netz und Branch pruefen. Die vorhandenen Dateien im Ordner bleiben in Gebrauch:' -ForegroundColor Yellow
        foreach ($datei in $dateien) {
            $pfad = Join-Path $ordner $datei
            if (Test-Path $pfad) {
                Write-Host ("  {0}  Stand vom {1:dd.MM.yyyy HH:mm}" -f $datei, (Get-Item $pfad).LastWriteTime) -ForegroundColor Yellow
            }
        }
    }
    $menue = Join-Path $ordner 'handtest-menue.ps1'
    if (-not (Test-Path $menue)) {
        Write-Host "Das Menue fehlt in $ordner; ohne Download geht es nicht weiter." -ForegroundColor Red
        return
    }
    # Eigener Prozess, damit ein "exit" in den Skripten dieses Fenster nicht schliesst.
    $exe = Join-Path $PSHOME $(if ($PSVersionTable.PSEdition -eq 'Core') { 'pwsh.exe' } else { 'powershell.exe' })
    & $exe -NoProfile -ExecutionPolicy Bypass -File $menue
}
