// Bausteine, die Admin-, User- und Update-Installer teilen. Wird im [Code] der Installer eingebunden, ohne eigenen Abschnitt;
// Voraussetzung sind die Konstanten aus HaelpMiKonstanten.iss.inc.

// Compares two dotted version strings (e.g. "1.2.0" vs "1.10.0") numerically,
// component by component - a plain string compare would wrongly rank "1.10.0" before
// "1.2.0". Returns -1/0/1 like a normal Compare function.
function CompareDottedVersion(V1, V2: String): Integer;
var
  S1, S2: String;
  P1, P2: Integer;
  N1, N2: Integer;
begin
  Result := 0;
  S1 := V1;
  S2 := V2;
  while (Result = 0) and ((S1 <> '') or (S2 <> '')) do
  begin
    P1 := Pos('.', S1);
    if P1 = 0 then P1 := Length(S1) + 1;
    P2 := Pos('.', S2);
    if P2 = 0 then P2 := Length(S2) + 1;

    N1 := StrToIntDef(Copy(S1, 1, P1 - 1), 0);
    N2 := StrToIntDef(Copy(S2, 1, P2 - 1), 0);

    if N1 < N2 then
      Result := -1
    else if N1 > N2 then
      Result := 1;

    S1 := Copy(S1, P1 + 1, Length(S1));
    S2 := Copy(S2, P2 + 1, Length(S2));
  end;
end;

// Inno auto-writes this key for every install; reading it back is how we detect "already
// installed" and which version (FR-28), without a separate custom version file/registry
// entry. HKCU is also checked for installs done by an old pre-Teil-2 PrivilegesRequired=
// lowest build of this installer (see top-of-file note) - a fresh install always uses HKLM.
function GetInstalledVersion(): String;
var
  Value: String;
  KeyPath: String;
begin
  KeyPath := 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{#MyAppGuid}_is1';
  if not RegQueryStringValue(HKLM, KeyPath, 'DisplayVersion', Value) then
    if not RegQueryStringValue(HKCU, KeyPath, 'DisplayVersion', Value) then
      Value := '';
  Result := Value;
end;

function FesterOrdner(): String;
begin
  Result := ExpandConstant('{autopf}\HaelpMi');
end;

// GetShortName: derselbe Ordner kann in kurzer (PROGRA~1) oder langer Schreibweise angegeben sein.
function IstFesterOrdner(const Ordner: String): Boolean;
begin
  Result := CompareText(RemoveBackslash(GetShortName(RemoveBackslash(Ordner))), RemoveBackslash(GetShortName(FesterOrdner()))) = 0;
end;

// Umziehen kommt nicht infrage: Der alte Ordner kann fremde Dateien enthalten und für normale Nutzer beschreibbar sein.
function PruefeInstallationsordner(): Boolean;
var
  Verlangt, Vorhanden: String;
begin
  Result := True;
  Verlangt := ExpandConstant('{param:DIR|}');
  if (Verlangt <> '') and not IstFesterOrdner(Verlangt) then
  begin
    Log('Abbruch: /DIR=' + Verlangt + ' ist nicht erlaubt, fester Ordner ist ' + FesterOrdner());
    SuppressibleMsgBox('HälpMi wird immer in ' + FesterOrdner() + ' installiert. Bitte den Installer ohne /DIR starten.', mbError, MB_OK, IDOK);
    Result := False;
    Exit;
  end;

  if RegQueryStringValue(HKLM, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{#MyAppGuid}_is1', 'Inno Setup: App Path', Vorhanden)
    and (Vorhanden <> '') and DirExists(Vorhanden) and not IstFesterOrdner(Vorhanden) then
  begin
    Log('Abbruch: HälpMi ist in ' + Vorhanden + ' installiert, fester Ordner ist ' + FesterOrdner());
    SuppressibleMsgBox('HälpMi ist auf diesem PC in einem anderen Ordner installiert:' + #13#10 + Vorhanden + #13#10#13#10 +
      'Ab dieser Version liegt HälpMi aus Sicherheitsgründen immer in ' + FesterOrdner() + '.' + #13#10#13#10 +
      'So geht es weiter:' + #13#10 +
      '1. HälpMi unter „Installierte Apps“ deinstallieren. Die Frage, ob auch Einstellungen und Geräteliste entfernt werden sollen, mit „Nein“ beantworten.' + #13#10 +
      '2. Diesen Installer noch einmal starten. Raum, Lizenz und Konfiguration bleiben erhalten.', mbError, MB_OK, IDOK);
    Result := False;
  end;
end;

// Für einen PowerShell-String in einfachen Anführungszeichen (z. B. /DIR mit Apostroph im Pfad).
function PsLiteral(Wert: String): String;
begin
  Result := Wert;
  StringChangeEx(Result, '''', '''''', True);
  Result := '''' + Result + '''';
end;

// Vor dem Kopieren: In einem für normale Nutzer beschreibbaren Ordner können fremde DLLs liegen, die HaelpMi.Agent.exe
// erhöht laden würde. Das installierende Konto ist selbst Administrator und darf deshalb Rechte haben. Auch ein
// Fehler der Prüfung bricht ab: SetzeOrdnerrechte überschreibt die Rechte später, danach wäre nichts mehr zu erkennen.
function PruefeVorhandenenOrdner(): String;
var
  Skript: String;
  ResultCode: Integer;
begin
  Result := '';
  if not DirExists(FesterOrdner()) then
    Exit;
  Skript := '& { $ErrorActionPreference = ''Stop''; ' +
    '$ok = ''S-1-5-18'', ''S-1-5-32-544'', ''S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464'', [Security.Principal.WindowsIdentity]::GetCurrent().User.Value; ' +
    '$sid = [Security.Principal.SecurityIdentifier]; $o = ' + PsLiteral(FesterOrdner()) + '; ' +
    '@(Get-Item -LiteralPath $o -Force) + @(Get-ChildItem -LiteralPath $o -Recurse -Force) | ForEach-Object { ' +
    'if ($_.Attributes -band 1024) { exit 3 }; $r = $_.GetAccessControl(''Owner, Access''); ' +
    'if ($ok -notcontains $r.GetOwner($sid).Value) { exit 3 }; ' +
    'foreach ($a in $r.GetAccessRules($true, $true, $sid)) { $k = $a.IdentityReference.Value; ' +
    'if ($a.AccessControlType -eq ''Allow'' -and $ok -notcontains $k -and ([int]$a.FileSystemRights -band 0x500D0046) ' +
    '-and -not ($k -eq ''S-1-3-0'' -and ([int]$a.PropagationFlags -band 2))) { exit 3 } } }; exit 0 }';
  if not Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'), '-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command "' + Skript + '"',
    '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
    ResultCode := -1;
  Log(Format('Rechte des vorhandenen Programmordners prüfen -> Rückgabecode %d', [ResultCode]));
  if ResultCode <> 0 then
    Result := 'Der Ordner ' + FesterOrdner() + ' ist nicht ausreichend geschützt oder lässt sich nicht prüfen.' + #13#10#13#10 +
      'So geht es weiter:' + #13#10 +
      '1. HälpMi unter „Installierte Apps“ deinstallieren. Die Frage, ob auch Einstellungen und Geräteliste entfernt werden sollen, mit „Nein“ beantworten.' + #13#10 +
      '2. Den Ordner ' + FesterOrdner() + ' löschen, falls es ihn noch gibt.' + #13#10 +
      '3. Diesen Installer noch einmal starten. Raum, Lizenz und Konfiguration bleiben erhalten.';
end;

// Schreibt den netsh-Rückgabecode ins Setup-Log (/LOG), damit eine fehlende Regel ohne Nachstellen
// erklärbar ist. Bei "delete" ist ein Code ungleich 0 normal, wenn die Regel nicht existiert.
procedure RunNetsh(const Params: String);
var
  ResultCode: Integer;
begin
  if Exec('netsh.exe', Params, '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
    Log(Format('netsh %s -> Rückgabecode %d', [Params, ResultCode]))
  else
    Log(Format('netsh %s -> nicht gestartet: %s', [Params, SysErrorMessage(ResultCode)]));
end;

// Entfernt nur lokale (PersistentStore) Inbound-Block-Regeln, deren Programm genau eine HälpMi-.exe
// in {app} ist, wie Windows sie nach einer abgebrochenen Firewall-Abfrage anlegt. GPO-Regeln
// liegen in einem anderen Speicher und bleiben unberührt. Jede entfernte Regel steht im Setup-Log.
// Gefiltert wird per Where-Object statt -Direction/-Action: Get-NetFirewallRule meldet bei null
// Treffern einen Fehler, PowerShell endet dann mit 1. Regeln dürfen den Pfad mit Umgebungsvariablen
// speichern (%ProgramFiles%\...), daher ExpandEnvironmentVariables; -contains ignoriert Groß-/Kleinschreibung.
procedure EntferneBlockRegeln();
var
  Ausgabe, Skript: String;
  Zeilen: TArrayOfString;
  ResultCode, I: Integer;
begin
  Ausgabe := ExpandConstant('{tmp}\block-regeln.txt');
  Skript := '& { $p = @(' + PsLiteral(ExpandConstant('{app}\{#MyAgentExeName}')) + ', ' + PsLiteral(ExpandConstant('{app}\{#MyConfigExeName}')) + '); ' +
    'Get-NetFirewallRule -PolicyStore PersistentStore | Where-Object { $_.Direction -eq ''Inbound'' -and $_.Action -eq ''Block'' } | ForEach-Object { ' +
    '$a = $_ | Get-NetFirewallApplicationFilter; ' +
    'if ($p -contains [Environment]::ExpandEnvironmentVariables([string]$a.Program)) { ''entfernt: '' + $_.DisplayName + '' | '' + $_.Profile + '' | '' + $a.Program; $_ | Remove-NetFirewallRule } } } *>&1 ' +
    '| Out-File -LiteralPath ' + PsLiteral(Ausgabe) + ' -Encoding utf8 -Width 4096';
  if Exec('powershell.exe', '-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command "' + Skript + '"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
    Log(Format('Block-Regeln mit HälpMi-Programmpfad prüfen -> Rückgabecode %d', [ResultCode]))
  else
    Log(Format('Block-Regeln mit HälpMi-Programmpfad prüfen -> nicht gestartet: %s', [SysErrorMessage(ResultCode)]));
  // Fehler von Get-/Remove-NetFirewallRule stehen ebenfalls in der Datei; nur Treffer heißen "Block-Regel entfernt: ...".
  if LoadStringsFromFile(Ausgabe, Zeilen) then
  begin
    for I := 0 to GetArrayLength(Zeilen) - 1 do
      if Pos('entfernt: ', Zeilen[I]) > 0 then
        Log('Block-Regel ' + Zeilen[I])
      else if Trim(Zeilen[I]) <> '' then
        Log('Block-Regel-Prüfung: ' + Zeilen[I]);
  end
  else
    Log('Block-Regeln mit HälpMi-Programmpfad prüfen -> keine Ausgabe, PowerShell lief nicht bis zum Ende (Rückgabecode oben)');
end;

// Die Programmregel des Agents samt Aufräumen von Block-Regeln und Regeln älterer Versionen. Admin-, User- und Update-Installer
// brauchen sie gleich; die Regel für HaelpMi.Config.exe legt nur der Admin-Installer an.
procedure ErneuereAgentRegel();
begin
  EntferneBlockRegeln();
  RunNetsh('advfirewall firewall delete rule name="HälpMi Discovery"');
  RunNetsh('advfirewall firewall delete rule name="HälpMi Alarm"');

  RunNetsh('advfirewall firewall delete rule name="{#AgentFirewallRule}"');
  RunNetsh(ExpandConstant('advfirewall firewall add rule name="{#AgentFirewallRule}" dir=in action=allow profile=any program="{app}\{#MyAgentExeName}"'));
end;

procedure RunIcacls(const Parameter: String);
var
  ResultCode: Integer;
begin
  if not Exec(ExpandConstant('{sys}\icacls.exe'), '"' + ExpandConstant('{app}') + '" ' + Parameter + ' /T /L /Q', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
    ResultCode := -1;
  Log(Format('icacls %s -> Rückgabecode %d', [Parameter, ResultCode]));
end;

// Je nach Richtlinie gehören neue Dateien dem installierenden Administrator persönlich. Zuerst der Besitzer: Aus ihm
// entstehen beim Zurücksetzen die geerbten Rechte für ERSTELLER-BESITZER.
procedure SetzeOrdnerrechte();
begin
  RunIcacls('/setowner *S-1-5-32-544');
  RunIcacls('/reset');
end;

// --- Update-Dienst (docs/wissen/update-dienst.md) ---------------------------------------------------------------------------
// Jeder PC braucht den Dienst, auch ein User-PC: Der Agent holt das Paket vom Admin-Gerät und reicht es dem lokalen Dienst, der es
// prüft und über den Helfer installiert. Der Dienst läuft als SYSTEM und fasst den Datenordner der Geräteeinstellungen nie an.

function UpdateDatenordner(): String;
begin
  Result := ExpandConstant('{autopf}\{#UpdateDataFolderName}');
end;

function RunSystemTool(const Programm, Parameter, Zweck: String): Integer;
var
  ResultCode: Integer;
begin
  if not Exec(ExpandConstant('{sys}\') + Programm, Parameter, '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
  begin
    Log(Format('%s -> nicht gestartet: %s', [Zweck, SysErrorMessage(ResultCode)]));
    ResultCode := -1;
  end
  else
    Log(Format('%s -> Rückgabecode %d', [Zweck, ResultCode]));
  Result := ResultCode;
end;

// sc.exe: Der Dienst existiert, wenn "sc query" 0 liefert (1060 = nicht installiert).
function UpdateDienstVorhanden(): Boolean;
var
  ResultCode: Integer;
begin
  Result := Exec(ExpandConstant('{sys}\sc.exe'), 'query {#UpdateServiceName}', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) and (ResultCode = 0);
end;

// findstr liefert 0, wenn die Zustandszeile eines der Wörter enthält (Leerzeichen = oder). Die Zustandsnamen sind in jeder Sprache englisch.
function UpdateDienstZustandEnthaelt(const Woerter: String): Boolean;
var
  ResultCode: Integer;
begin
  Result := Exec(ExpandConstant('{sys}\cmd.exe'),
    '/C ""' + ExpandConstant('{sys}\sc.exe') + '" query {#UpdateServiceName} | "' + ExpandConstant('{sys}\findstr.exe') + '" /R "' + Woerter + '""',
    '', SW_HIDE, ewWaitUntilTerminated, ResultCode) and (ResultCode = 0);
end;

// Wartet höchstens 30 s. Gelingt das Stoppen nicht, scheitert später das Ersetzen der Dienst-Datei mit einer Meldung von Inno
// Setup; der Dienst wird nie über seinen Dateinamen beendet, weil auch der Helfer eines laufenden Updates so heißt.
procedure StoppeUpdateDienst();
var
  I: Integer;
begin
  if not UpdateDienstVorhanden() then
  begin
    Log('Update-Dienst nicht installiert, nichts zu stoppen');
    Exit;
  end;
  RunSystemTool('sc.exe', 'stop {#UpdateServiceName}', 'Update-Dienst stoppen');
  for I := 1 to 60 do
  begin
    if not UpdateDienstZustandEnthaelt('RUNNING START_PENDING STOP_PENDING') then
    begin
      Log('Update-Dienst gestoppt');
      Exit;
    end;
    Sleep(500);
  end;
  Log('WARNUNG: Der Update-Dienst ließ sich nicht binnen 30 s stoppen.');
end;

// Nur SYSTEM und Administratoren: Der Dienst verweigert Updates, wenn andere in diesem Ordner schreiben dürfen. Bleibt vorhandener
// Inhalt (Zähler, Anker, Journal) erhalten, nimmt er die neuen Rechte durch die Vererbung mit.
function SchuetzeUpdateDatenordner(): Boolean;
var
  Ordner: String;
begin
  Ordner := UpdateDatenordner();
  if not DirExists(Ordner) then
    ForceDirectories(Ordner);
  Result := RunSystemTool('icacls.exe', '"' + Ordner + '" /setowner *S-1-5-32-544 /T /L /Q', 'Besitzer des Update-Ordners setzen') = 0;
  // Erst alles unterhalb auf die Vererbung zurücksetzen: /grant:r ersetzt nur die genannten Konten, ein von Hand gesetzter Eintrag für andere
  // bliebe sonst stehen. Danach die Rechte nur am Ordner setzen und vererben lassen; ein /T beim Entziehen der Vererbung ließe Dateien
  // ohne Rechte zurück (der Dienst könnte seine eigenen Dateien nicht mehr lesen). Erst gewähren, dann die Vererbung trennen: Scheitert
  // der zweite Schritt, hat SYSTEM trotzdem Zugriff.
  if RunSystemTool('icacls.exe', '"' + Ordner + '" /reset /T /L /Q', 'Rechte des Update-Ordners zurücksetzen') <> 0 then
    Result := False;
  if RunSystemTool('icacls.exe', '"' + Ordner + '" /grant:r *S-1-5-18:(OI)(CI)F *S-1-5-32-544:(OI)(CI)F /Q', 'Rechte des Update-Ordners setzen') <> 0 then
    Result := False;
  if RunSystemTool('icacls.exe', '"' + Ordner + '" /inheritance:r /Q', 'Vererbung des Update-Ordners trennen') <> 0 then
    Result := False;
end;

// Schreibt Zustand und die letzten Ereignisse des Dienstes ins Setup-Log; ohne sie wäre die Ursache auf einem fremden PC nicht zu erkennen.
procedure LogUpdateDienstDiagnose();
var
  Ausgabe, Skript: String;
  Zeilen: TArrayOfString;
  I: Integer;
begin
  Ausgabe := ExpandConstant('{tmp}\dienst-diagnose.txt');
  // Ein Probelauf als Konsolenprogramm zeigt, ob die Datei überhaupt startet und wie lange sie dafür braucht (Windows meldet sonst nur 1053).
  Skript := '& { sc.exe query {#UpdateServiceName}; $t = Get-Date; $p = Start-Process -FilePath ' + PsLiteral(ExpandConstant('{app}\{#UpdateServiceExeName}')) +
    ' -PassThru -WindowStyle Hidden -RedirectStandardOutput ' + PsLiteral(ExpandConstant('{tmp}\probe-out.txt')) + ' -RedirectStandardError ' + PsLiteral(ExpandConstant('{tmp}\probe-err.txt')) +
    '; Start-Sleep 20; ''Probelauf nach 20 s: beendet='' + $p.HasExited + '' Start bis jetzt='' + ((Get-Date) - $t).TotalSeconds; if (-not $p.HasExited) { $p.Kill() }; ' +
    'Get-Content ' + PsLiteral(ExpandConstant('{tmp}\probe-out.txt')) + ', ' + PsLiteral(ExpandConstant('{tmp}\probe-err.txt')) + ' -ErrorAction SilentlyContinue | Select-Object -First 15; Get-WinEvent -FilterHashtable @{LogName=''System'',''Application''; StartTime=(Get-Date).AddMinutes(-5)} -ErrorAction SilentlyContinue | ' +
    'Where-Object { $_.Message -match ''HaelpMi'' } | Select-Object -First 6 | ForEach-Object { $_.ProviderName + '' '' + $_.Id + '': '' + ($_.Message -replace ''\s+'', '' '') } } *>&1 ' +
    '| Out-File -LiteralPath ' + PsLiteral(Ausgabe) + ' -Encoding utf8 -Width 4096';
  RunSystemTool('WindowsPowerShell\v1.0\powershell.exe', '-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command "' + Skript + '"', 'Diagnose des Update-Dienstes sammeln');
  if LoadStringsFromFile(Ausgabe, Zeilen) then
    for I := 0 to GetArrayLength(Zeilen) - 1 do
      if Trim(Zeilen[I]) <> '' then
        Log('Diagnose Update-Dienst: ' + Zeilen[I]);
end;

// Legt den Dienst an oder gleicht einen vorhandenen an (Pfad, Startart, Konto); beides ist wiederholbar. Ein "sc"-Argument
// besteht aus Name=, Leerzeichen und Wert.
function RichteUpdateDienstEin(): Boolean;
var
  Exe, Aktion: String;
  I, Versuch, StartCode: Integer;
begin
  Result := False;
  Exe := ExpandConstant('{app}\{#UpdateServiceExeName}');
  if not FileExists(Exe) then
  begin
    Log('FEHLER: ' + Exe + ' fehlt, der Update-Dienst kann nicht eingerichtet werden.');
    Exit;
  end;

  if not SchuetzeUpdateDatenordner() then
  begin
    Log('FEHLER: Die Rechte von ' + UpdateDatenordner() + ' ließen sich nicht setzen.');
    Exit;
  end;

  if UpdateDienstVorhanden() then
    Aktion := 'config'
  else
    Aktion := 'create';
  if RunSystemTool('sc.exe', Aktion + ' {#UpdateServiceName} binPath= "\"' + Exe + '\"" start= auto obj= LocalSystem DisplayName= "{#UpdateServiceDisplayName}"',
    'Update-Dienst einrichten (' + Aktion + ')') <> 0 then
    Exit;
  RunSystemTool('sc.exe', 'description {#UpdateServiceName} "Prueft und installiert signierte HaelpMi-Updates. Nimmt nur lokale Anfragen an."', 'Beschreibung des Update-Dienstes');
  // Fällt der Dienst aus, startet ihn Windows nach 1 min neu; der Zähler wird nach einem Tag zurückgesetzt.
  RunSystemTool('sc.exe', 'failure {#UpdateServiceName} reset= 86400 actions= restart/60000/restart/60000/restart/60000', 'Wiederanlauf des Update-Dienstes');

  // Der erste Start nach dem Kopieren der Dateien kann auf einem langsamen PC (Virenscan der neuen Dateien) länger dauern als die 30 s, die
  // Windows dem Dienst gibt (Fehler 1053); der zweite Start geht über die schon geprüften Dateien. Deshalb bis zu dreimal.
  // 1056: läuft schon (der Stopp vor dem Kopieren ist gescheitert, die Datei war nicht ersetzt worden).
  for Versuch := 1 to 3 do
  begin
    StartCode := RunSystemTool('sc.exe', 'start {#UpdateServiceName}', Format('Update-Dienst starten (Versuch %d)', [Versuch]));
    if (StartCode = 0) or (StartCode = 1056) then
    begin
      for I := 1 to 120 do
      begin
        if UpdateDienstZustandEnthaelt('RUNNING') then
        begin
          Result := True;
          Exit;
        end;
        Sleep(500);
      end;
    end
    else if StartCode <> 1053 then
      Break;
  end;
  Log('FEHLER: Der Update-Dienst läuft 60 s nach dem Start nicht.');
  LogUpdateDienstDiagnose();
end;

// Entfernt Dienst, Aufgabe „beim Hochfahren fortsetzen“ und den Ordner samt Sicherung, Zähler und Anker. Der Anker gehört zu
// genau einer Kundengruppe und darf nicht in eine spätere Installation übergehen.
procedure EntferneUpdateDienst();
begin
  StoppeUpdateDienst();
  if UpdateDienstVorhanden() then
    RunSystemTool('sc.exe', 'delete {#UpdateServiceName}', 'Update-Dienst entfernen');
  RunSystemTool('schtasks.exe', '/Delete /TN "{#UpdateResumeTaskName}" /F', 'Fortsetzungs-Aufgabe des Updates entfernen');
  if DirExists(UpdateDatenordner()) then
    if not DelTree(UpdateDatenordner(), True, True, True) then
      Log('WARNUNG: ' + UpdateDatenordner() + ' ließ sich nicht vollständig entfernen.');
end;
