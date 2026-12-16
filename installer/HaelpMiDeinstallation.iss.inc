// Deinstallation für Admin- und User-Installer; der Update-Installer bindet dieselbe Datei ein. Jede Installation über eine
// vorhandene ersetzt deren Deinstallations-Code: Fehlt er, bleiben Datenordner, Schlüssel und Autostart-Aufgabe zurück.
// Braucht MyAppVersion, MyAgentExeName, MyConfigExeName, MyNotifyExeName, AgentFirewallRule, ConfigFirewallRule und die Update-Dienst-Namen
// sowie die Bausteine aus HaelpMiGemeinsam.iss.inc.

[Code]
// --- Uninstall: remove every trace, not just {app} ---------------------------------
// Inno only ever auto-removes {app}, the Start Menu group and the uninstall registry
// key by itself. Four things it does NOT know about because they were created by the
// *app*, not by Setup, and would otherwise be left behind forever:
//   1. the running Agent process (would block deleting its own .exe/.dll files)
//   2. the self-registered "bei Anmeldung" Task-Scheduler entry (5.7)
//   3. the keys in the Windows key store (removed together with 4)
//   4. %ProgramData%\HaelpMi (settings/devices/logs, maschinenweit seit Teil 2/FR-34) -
//      real (device) data, so asked about explicitly rather than silently wiped, except
//      in a silent uninstall where there is no one to ask and "remove everything" is the
//      only sensible default.
var
  RemoveUserDataOnUninstall: Boolean;

function InitializeUninstall(): Boolean;
begin
  Result := True;
  if UninstallSilent() then
    RemoveUserDataOnUninstall := True
  else
    RemoveUserDataOnUninstall := (SuppressibleMsgBox(
      'Sollen auch die lokal gespeicherten Einstellungen und die Geräteliste entfernt werden?' + #13#10 +
      '(' + ExpandConstant('{commonappdata}') + '\HaelpMi)' + #13#10#13#10 +
      'Bei "Nein" bleiben sie erhalten - z. B. für eine spätere Neuinstallation auf diesem Rechner.',
      mbConfirmation, MB_YESNO, IDYES) = IDYES);
end;

// Untersuchung 09.08.2026 (Fehlerbericht "im Hintergrund läuft nach dem Deinstallieren
// immer noch eine Alarmmeldung"): Codeanalyse fand ein passendes Risiko in
// HaelpMi.UpdateService/UpdateServiceWorker.cs - Testinstanzen des Agents aus
// StartTest() (--update-test-port, volle AlarmFlowCoordinator-Logik, gestartet unter
// {app}\versions\<Version>\) werden nur in einem In-Memory-Dictionary verfolgt und laufen
// als Waise unbegrenzt weiter, falls der Update-Dienst währenddessen neu startet (siehe
// Kommentar dort - jetzt mit eigener Aufräumroutine beim Dienststart gehärtet). Auf der
// Entwicklungsmaschine ließ sich der Vorfall nicht selbst nachstellen (HälpMi war dort
// gar nicht installiert) - dieses Log soll beim nächsten Auftreten harte Beweise statt
// erneuter Vermutung liefern, bevor der Uninstaller die Spuren beseitigt. Bewusst NICHT
// unter {commonappdata}\HaelpMi (siehe RemoveUserDataOnUninstall unten) - genau der Fall
// "Nutzer entfernt auch die lokalen Daten" darf die Diagnose nicht mit wegwerfen.
procedure LogUninstallDiagnostics(const Line: String);
begin
  SaveStringToFile(
    ExpandConstant('{commonappdata}') + '\HaelpMi-uninstall-diagnostics.log',
    GetDateTimeString('yyyy-mm-dd hh:nn:ss', #0, #0) + '  ' + Line + #13#10,
    True);
end;

// Schreibt die Ausgabe eines Diagnosebefehls (mit Frist) in dieselbe Datei; ein Fristablauf steht dort als Warnung.
procedure LogUninstallBefehl(const Programm, Parameter: String);
var
  Ausgabe: String;
  ResultCode: Integer;
begin
  if ExecMitFrist(ExpandConstant('{sys}\') + Programm, Parameter, 'Diagnose ' + Programm, 30, Ausgabe, ResultCode) then
    LogUninstallDiagnostics(Programm + ' ' + Parameter + ' -> ' + IntToStr(ResultCode) + ': ' + Ausgabe)
  else
    LogUninstallDiagnostics('WARNUNG: ' + Programm + ' ' + Parameter + ' nicht fertig geworden');
end;

// Muss vor dem Löschen der Programmdateien laufen. Der Aufruf selbst braucht weder Netz noch Datenordner.
procedure EntferneSchluessel();
var
  Ausgabe: String;
  ResultCode: Integer;
begin
  if ExecProgrammMitFrist(ExpandConstant('{app}\{#MyAgentExeName}'), '--schluessel-entfernen', 'Schlüssel entfernen', 60, Ausgabe, ResultCode) and (ResultCode = 0) then
  begin
    LogUninstallDiagnostics('Schlüssel aus dem Windows-Schlüsselspeicher entfernt.');
    Exit;
  end;
  LogUninstallDiagnostics(Format('WARNUNG: Schlüssel nicht entfernt (Rückgabecode %d).', [ResultCode]));
  SuppressibleMsgBox('Die Schlüssel dieses PCs konnten nicht entfernt werden. Bitte HälpMi noch einmal installieren und ' +
    'danach erneut mit „Daten entfernen“ deinstallieren.', mbError, MB_OK, IDOK);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  ResultCode, Versuch: Integer;
  LogPath, Ausgabe: String;
begin
  if CurUninstallStep = usUninstall then
  begin
    LogPath := ExpandConstant('{commonappdata}') + '\HaelpMi-uninstall-diagnostics.log';
    LogUninstallDiagnostics('=== HaelpMi {#MyAppVersion} Uninstall gestartet ===');
    // Momentaufnahme VOR dem Aufräumen unten - genau das, was ein Support-Fall sonst nie
    // sieht, weil taskkill/DelTree es gleich darauf beseitigen. /V (tasklist) bzw. /FO LIST
    // (schtasks) liefern den vollen Bildpfad mit - der einzige Weg, um im Log zwischen einer
    // regulären Instanz ({app}\...) und einer herrenlosen Testinstanz ({app}\versions\...,
    // siehe Kommentar oben) zu unterscheiden.
    LogUninstallBefehl('tasklist.exe', '/FI "IMAGENAME eq {#MyAgentExeName}" /V');
    LogUninstallBefehl('tasklist.exe', '/FI "IMAGENAME eq {#MyConfigExeName}" /V');
    LogUninstallBefehl('schtasks.exe', '/Query /TN "HaelpMi Agent" /V /FO LIST');
    LogUninstallBefehl('sc.exe', 'query HaelpMiUpdateService');
    if DirExists(ExpandConstant('{app}\versions')) then
      LogUninstallDiagnostics('WARNUNG: {app}\versions existiert noch - deutet auf ein unterbrochenes Update hin (siehe UpdateServiceWorker-Kommentar).');
    if DirExists(ExpandConstant('{app}\_previous')) then
      LogUninstallDiagnostics('WARNUNG: {app}\_previous existiert noch - deutet auf einen unterbrochenen Swap hin.');

    // Zuerst den Dienst: Er könnte Agents neu starten und hält seine Programmdatei gesperrt. Entfernt auch den Ordner mit Anker,
    // Zähler und Sicherung (die Sicherung enthält eine vollständige alte Programmversion).
    EntferneUpdateDienst();

    // Issue #61-Nachtrag (Nutzerwunsch 08.09.2026 "der Admin sollte im besten Fall auch
    // gar nicht händisch deaktivieren müssen"): meldet die eigene Deinstallation aktiv ans
    // Netz (Broadcast + Direct-Unicast an jeden bisher bekannten Peer, siehe
    // DiscoveryService.AnnounceSelfRemovedAsync) - bewusst als expliziter Exec-Aufruf HIER,
    // nicht als deklaratives [UninstallRun] (dessen Ausführungsreihenfolge relativ zu DIESEM
    // Event-Handler nicht garantiert vor dem taskkill unten liegt): {#MyAgentExeName} matcht
    // taskkill /IM rein nach Bilddateinamen (siehe Kommentar dort) - ein zu spät gestarteter
    // Meldeversuch würde sich selbst mitten im Senden abschießen. ewWaitUntilTerminated
    // erzwingt genau die Reihenfolge "erst melden, dann killen". Best-effort: ein
    // Fehlschlag (z. B. kein Netz mehr) darf die eigentliche Deinstallation nicht
    // aufhalten - Exec liefert dafür ohnehin nur einen Ergebniscode, kein Abbruch.
    ExecProgrammMitFrist(ExpandConstant('{app}\{#MyAgentExeName}'), '--notify-uninstall', 'Deinstallation melden', 30, Ausgabe, ResultCode);

    // Bugfix 06.08.2026 ("Uninstall entfernt Programm-Ordner nicht", Fehlerbericht): hier
    // stand bisher NUR der Agent-Kill - HaelpMi.Config.exe (Dashboard/Konfigurationsfenster,
    // z. B. offen gelassen über das Tray-Menü "HälpMi öffnen") wurde nie beendet. Solange
    // dieser Prozess läuft, hält er seine eigenen Dateien UND gemeinsam genutzte DLLs
    // (HaelpMi.Core.dll, HaelpMi.UI.dll, PresentationNative_cor3.dll, ...) gesperrt - Inno
    // überspringt gesperrte Dateien beim automatischen {app}-Aufräumen kommentarlos, wodurch
    // der ganze Ordner nicht leer und damit nicht entfernbar wird. Gleiches Muster wie
    // CurStepChanged oben bei der Installation, hier nur bisher vergessen.
    RunSystemTool('taskkill.exe', '/IM {#MyConfigExeName} /F', 'taskkill {#MyConfigExeName}');
    RunSystemTool('taskkill.exe', '/IM {#MyNotifyExeName} /F', 'taskkill {#MyNotifyExeName}');
    // Stop the Agent first - otherwise its own files can be locked and skipped/
    // deferred-to-reboot instead of actually being removed. taskkill /IM matcht nach reinem
    // Bilddateinamen, unabhängig vom Pfad - trifft also auch eine herrenlose Testinstanz
    // unter {app}\versions\... (siehe Log-Ausgabe oben), sofern sie überhaupt noch läuft.
    RunSystemTool('taskkill.exe', '/IM {#MyAgentExeName} /F', 'taskkill {#MyAgentExeName}');
    // Erst nach dem Beenden der Programme: Löschte man die Regeln vorher, fragt Windows bei einer noch laufenden Anwendung
    // beim nächsten Netzzugriff mit einem Firewall-Fenster nach, das die Oberfläche verdeckt.
    // Spiegel von EnsureFirewallRules: eine übrige Allow-Regel für ein nicht mehr installiertes Programm soll nicht bleiben.
    // Mit Frist über RunNetsh statt als [UninstallRun]-Eintrag, damit ein hängender Firewall-Dienst die Deinstallation nie blockiert.
    RunNetsh('advfirewall firewall delete rule name="{#AgentFirewallRule}"');
    RunNetsh('advfirewall firewall delete rule name="{#ConfigFirewallRule}"');
    // Task name must match AutostartRegistrar.TaskName in HaelpMi.Core exactly ("HaelpMi
    // Agent", plain ASCII spelling - not "HälpMi") or this silently deletes nothing.
    RunSystemTool('schtasks.exe', '/Delete /TN "HaelpMi Agent" /F', 'Autostart-Aufgabe entfernen');
    // Handles werden nach Prozessende nicht immer sofort freigegeben (gleiches Prinzip wie
    // CurStepChanged oben und UpdateServiceWorker.ConfirmSwapAsync) - kurz warten, bevor
    // die Dateien unter {app} gelöscht werden.
    Sleep(500);

    // Bugfix 10.09.2026 (Issue #104), REVERTIERT/korrigiert 10.09.2026 (Fehlerbericht
    // "Uninstaller haengt bei 0% Fortschritt"): Issue #104 verlegte den vollstaendigen
    // DelTree({app}) hierher (usUninstall, vor Innos eigener interner Loeschung), um die
    // faelschliche UninstalledMost-Meldung zu vermeiden. Das riss dabei aber {app}\
    // unins000.exe/unins000.dat mit weg - Innos eigenes Uninstall-Log/Datenfile, das
    // Inno fuer die anschliessende, fortschrittsbalkengetriebene Loeschung der eigenen
    // [Files]-Eintraege noch braucht (siehe AppPaths.FindUninstallerExecutable). Ohne
    // diese Datei bleibt Innos interne Loeschung bei 0% haengen. Deshalb hier nur noch
    // gezielt die konkret bekannten, nicht in [Files] registrierten Laufzeit-Artefakte
    // vorab entfernen (nie {app} als Ganzes) - {app} enthaelt danach beim Start von Innos
    // eigener Loeschung nur noch das, was Inno selbst kennt (inkl. unins000.*), wird also
    // korrekt vollstaendig entfernt und zeigt die richtige Abschlussmeldung.
    if RemoveUserDataOnUninstall then
      EntferneSchluessel();
    DeleteFile(ExpandConstant('{app}\ausweise.json'));
    DeleteFile(ExpandConstant('{app}\vertrauensliste.bin'));
    DeleteFile(ExpandConstant('{app}\installed-by.json'));
    DeleteFile(ExpandConstant('{app}\deployment.json'));
    DelTree(ExpandConstant('{app}\versions'), True, True, True);
    DelTree(ExpandConstant('{app}\_previous'), True, True, True);
  end;

  if CurUninstallStep = usPostUninstall then
  begin
    LogPath := ExpandConstant('{commonappdata}') + '\HaelpMi-uninstall-diagnostics.log';
    // Sicherheitsnetz fuer alles, was trotz obigem gezieltem Aufraeumen und Innos eigener
    // Loeschung noch uebrig ist (z. B. eine zum Kill-Zeitpunkt noch gesperrte Datei) -
    // laeuft bewusst erst HIER, NACH Innos eigener Loeschung/Abschlussmeldungs-Entscheidung
    // (siehe Kommentar oben), damit unins000.exe/.dat waehrend der eigentlichen Loeschung
    // unangetastet bleiben.
    // Mehrere Versuche: Ein eben beendeter Prozess gibt seine Dateien erst kurz danach frei.
    for Versuch := 1 to 10 do
    begin
      DelTree(ExpandConstant('{app}'), True, True, True);
      if not DirExists(ExpandConstant('{app}')) then
        Break;
      RunSystemTool('taskkill.exe', '/F /IM {#UpdateServiceExeName}', 'taskkill {#UpdateServiceExeName}');
      RunSystemTool('taskkill.exe', '/F /IM {#MyAgentExeName}', 'taskkill {#MyAgentExeName}');
      Sleep(1000);
    end;

    if DirExists(ExpandConstant('{app}')) then
    begin
      LogUninstallDiagnostics('WARNUNG: {app} konnte nicht vollstaendig entfernt werden (vermutlich noch eine gesperrte Datei) - siehe Liste unten.');
      LogUninstallBefehl('tasklist.exe', '/V /FI "IMAGENAME eq HaelpMi*"');
      LogUninstallBefehl('sc.exe', 'queryex {#UpdateServiceName}');
      LogUninstallBefehl('cmd.exe', '/C dir /S /B "' + ExpandConstant('{app}') + '"');
    end;

    if RemoveUserDataOnUninstall then
      DelTree(ExpandConstant('{commonappdata}\HaelpMi'), True, True, True);

    LogUninstallDiagnostics('=== HaelpMi {#MyAppVersion} Uninstall abgeschlossen ===');
  end;
end;
