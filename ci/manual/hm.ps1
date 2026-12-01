# Starter fuer die Handtest-VMs. Aufruf in einer PowerShell als Administrator:
#   irm https://raw.githubusercontent.com/it-scholle/HaelpMi/develop/ci/manual/hm.ps1 | iex
# Laedt die Skripte aus ci/manual/ desselben Branches in einen festen Ordner, aktualisiert sie
# bei jedem Aufruf und startet das Menue (handtest-menue.ps1).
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
    $dateien = @('handtest-menue.ps1', 'handtest-vm-einrichten.ps1', 'verteilen.ps1')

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

    # Windows PowerShell 5.1 bietet je nach .NET-Stand TLS 1.2 nicht von selbst an.
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

    if (-not (Test-Path $ordner)) { New-Item -ItemType Directory -Path $ordner | Out-Null }
    $basis = "https://raw.githubusercontent.com/$repo/$zweig/ci/manual"
    Write-Host "Lade Skripte von $repo, Branch $zweig nach $ordner ..."
    $fehlgeschlagen = @()
    foreach ($datei in $dateien) {
        $ziel = Join-Path $ordner $datei
        $neu = "$ziel.neu"
        try {
            # Als Datei laden statt als Text: so bleibt das BOM erhalten, das Windows PowerShell 5.1
            # fuer die Umlaute in den Skripten braucht.
            Invoke-WebRequest -Uri "$basis/$datei" -OutFile $neu -UseBasicParsing
            Move-Item -Path $neu -Destination $ziel -Force
        } catch {
            Remove-Item $neu -ErrorAction SilentlyContinue
            $fehlgeschlagen += "$datei ($($_.Exception.Message))"
        }
    }
    if ($fehlgeschlagen.Count -gt 0) {
        Write-Host "Nicht aktualisiert: $($fehlgeschlagen -join '; ')" -ForegroundColor Yellow
        Write-Host 'Netz und Branch pruefen. Vorhandene Dateien im Ordner bleiben in Gebrauch:' -ForegroundColor Yellow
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
