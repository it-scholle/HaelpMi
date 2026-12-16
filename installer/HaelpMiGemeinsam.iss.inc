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

function GetTickCount(): Cardinal;
  external 'GetTickCount@kernel32.dll stdcall';

var
  ExecZaehler: Integer;
  ExecDauerMs: Integer;
  LetzterAufrufAbgelaufen: Boolean;
  AufProgrammEndeWarten: Boolean;

// Startet ein Programm mit Frist, damit ein hängender Aufruf (Defender, Richtlinien, WMI, Firewall-Dienst) die Installation nie blockiert.
// Inno kann einen gestarteten Prozess nicht selbst abfragen; deshalb führt cmd.exe das Programm aus und schreibt danach den
// Rückgabecode in eine Datei, die hier regelmäßig geprüft wird. Die Ausgabe landet in einer Datei und wird zurückgegeben.
// Die Warteschleife nutzt nur Sleep, GetTickCount und Dateiprüfungen der Inno-API, nie einen weiteren Prozess: Ein Prozess, der in
// einem Systemdienst (RPC, BFE) hängt, lässt sich nicht beenden, und das Warten darauf wäre selbst ein Hänger.
// Ist die Frist abgelaufen, steht ein WARNUNG-Eintrag im Setup-Log, ResultCode ist -1 und das Ergebnis False;
// LetzterAufrufAbgelaufen ist dann True. Der Prozess wird abandoniert (läuft weiter, die Installation nicht).
// Wer das Ergebnis braucht, entscheidet selbst, ob ein Fristablauf den Schritt scheitern lässt (Sicherheit) oder nur eine Warnung ist (Aufräumen).
function ExecMitFrist(const Programm, Parameter, Zweck: String; const FristSekunden: Integer;
  var Ausgabe: String; var ResultCode: Integer): Boolean;
var
  AusgabeDatei, CodeDatei, CmdZeile, Aufruf: String;
  Sonderzeichen: Boolean;
  Zeilen: TArrayOfString;
  Start, Jetzt: Cardinal;
  I, Dummy: Integer;
  Fertig: Boolean;
begin
  Ausgabe := '';
  ResultCode := -1;
  Result := False;
  LetzterAufrufAbgelaufen := False;
  ExecZaehler := ExecZaehler + 1;
  // cmd wartet nur auf Konsolenprogramme; die eigenen Programme (WinExe) brauchen "start /wait", sonst liefe der Code sofort mit 0.
  if AufProgrammEndeWarten then
    Aufruf := 'start "" /wait "' + Programm + '"'
  else
    Aufruf := '"' + Programm + '"';
  AufProgrammEndeWarten := False;
  AusgabeDatei := ExpandConstant('{tmp}\exec-') + IntToStr(ExecZaehler) + '.out';
  CodeDatei := ExpandConstant('{tmp}\exec-') + IntToStr(ExecZaehler) + '.rc';
  DeleteFile(AusgabeDatei);
  DeleteFile(CodeDatei);
  ExecDauerMs := 0;
  // Nur % lässt sich in cmd nicht maskieren (eine Variable gleichen Namens würde eingesetzt): dann direkt ohne Frist starten.
  if Pos('%', AusgabeDatei + Programm + Parameter) > 0 then
  begin
    Log(Format('WARNUNG: %s: Pfad oder Parameter enthält %%, Start ohne Frist', [Zweck]));
    Result := Exec(Programm, Parameter, ExpandConstant('{sys}'), SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exit;
  end;
  // /V:ON wertet "!" aus und "^" ist Escape-Zeichen; bei diesen Zeichen läuft cmd ohne verzögerte Erweiterung, den
  // Rückgabecode liefert dann "call echo %^ERRORLEVEL%". Pfade stehen in Anführungszeichen, dort ist "^" wörtlich.
  Sonderzeichen := (Pos('!', AusgabeDatei + Programm + Parameter) > 0) or (Pos('^', AusgabeDatei + Programm + Parameter) > 0);
  // Der Eintrag vor dem Start zeigt im Setup-Log, wo ein Lauf stehen geblieben ist, auch wenn kein Fristablauf mehr folgt.
  Log(Format('%s: gestartet (Frist %d s)', [Zweck, FristSekunden]));
  // Arbeitsverzeichnis {sys}: cmd sucht nackte Programmnamen zuerst dort und nicht im (oft beschreibbaren) Ordner des Setups.
  if Sonderzeichen then
    CmdZeile := '/S /V:OFF /C "' + Aufruf + ' ' + Parameter + ' > "' + AusgabeDatei + '" 2>&1 & call echo %^ERRORLEVEL%> "' + CodeDatei + '""'
  else
    CmdZeile := '/S /V:ON /C "' + Aufruf + ' ' + Parameter + ' > "' + AusgabeDatei + '" 2>&1 & echo !ERRORLEVEL!> "' + CodeDatei + '""';
  if not Exec(ExpandConstant('{sys}\cmd.exe'), CmdZeile, ExpandConstant('{sys}'), SW_HIDE, ewNoWait, Dummy) then
  begin
    Log(Format('%s: nicht gestartet: %s', [Zweck, SysErrorMessage(Dummy)]));
    Exit;
  end;

  // Die Frist gilt nach der Uhr, nicht nach der Zahl der Schleifendurchläufe: Auf einem träge laufenden System dauert schon die Dateiprüfung.
  Start := GetTickCount();
  Fertig := False;
  repeat
    if FileExists(CodeDatei) then
      if LoadStringsFromFile(CodeDatei, Zeilen) then
        if GetArrayLength(Zeilen) > 0 then
          if Trim(Zeilen[0]) <> '' then
          begin
            ResultCode := StrToIntDef(Trim(Zeilen[0]), -1);
            Fertig := True;
          end;
    Jetzt := GetTickCount();
    if (not Fertig) and (Jetzt - Start < Cardinal(FristSekunden) * 1000) then
      Sleep(100);
  until Fertig or (Jetzt - Start >= Cardinal(FristSekunden) * 1000);

  ExecDauerMs := Integer(Jetzt - Start);
  if Fertig then
  begin
    if LoadStringsFromFile(AusgabeDatei, Zeilen) then
      for I := 0 to GetArrayLength(Zeilen) - 1 do
        if Trim(Zeilen[I]) <> '' then
        begin
          if Ausgabe <> '' then
            Ausgabe := Ausgabe + ' | ';
          Ausgabe := Ausgabe + Trim(Zeilen[I]);
        end;
    if ExecDauerMs >= 1000 then
      Log(Format('%s: langsam, fertig nach ca. %d ms', [Zweck, ExecDauerMs]));
    Result := True;
    DeleteFile(AusgabeDatei);
    DeleteFile(CodeDatei);
  end
  else
  begin
    LetzterAufrufAbgelaufen := True;
    Log(Format('WARNUNG: %s: nach %d s nicht fertig, wird abandoniert (Prozess läuft weiter, wird nicht beendet)', [Zweck, FristSekunden]));
  end;
end;

// Wie ExecMitFrist für ein eigenes Programm ohne Konsole (HaelpMi.Agent.exe): wartet auf dessen Ende und liefert den Rückgabecode.
function ExecProgrammMitFrist(const Programm, Parameter, Zweck: String; const FristSekunden: Integer;
  var Ausgabe: String; var ResultCode: Integer): Boolean;
begin
  AufProgrammEndeWarten := True;
  Result := ExecMitFrist(Programm, Parameter, Zweck, FristSekunden, Ausgabe, ResultCode);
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
  Skript, Ausgabe: String;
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
  // Sicherheitsrelevant: Läuft die Prüfung nicht fertig, gilt der Ordner als nicht geprüft (ResultCode -1, Abbruch).
  if not ExecMitFrist(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
    '-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command "' + Skript + '"', 'Rechte des vorhandenen Programmordners', 120, Ausgabe, ResultCode) then
    ResultCode := -1;
  Log(Format('Rechte des vorhandenen Programmordners prüfen -> Rückgabecode %d', [ResultCode]));
  if ResultCode <> 0 then
    Result := 'Der Ordner ' + FesterOrdner() + ' ist nicht ausreichend geschützt oder lässt sich nicht prüfen.' + #13#10#13#10 +
      'So geht es weiter:' + #13#10 +
      '1. HälpMi unter „Installierte Apps“ deinstallieren. Die Frage, ob auch Einstellungen und Geräteliste entfernt werden sollen, mit „Nein“ beantworten.' + #13#10 +
      '2. Den Ordner ' + FesterOrdner() + ' löschen, falls es ihn noch gibt.' + #13#10 +
      '3. Diesen Installer noch einmal starten. Raum, Lizenz und Konfiguration bleiben erhalten.';
end;

// Antwortet der Firewall-Stack (BFE/MpsSvc) nicht, läuft jeder weitere netsh-Aufruf ebenfalls in die Frist. Nach dem ersten
// Fristablauf werden deshalb alle weiteren Firewall-Aufrufe des Laufs übersprungen. Das ist fail-open und gewollt: Fehlt die
// Allow-Regel, fragt Windows beim ersten Start selbst oder der Alarm kommt nicht an, was das Dashboard als nicht erreichbar zeigt.
// Alles Sicherheitsrelevante (Ordnerrechte, Ausweise, Schlüssel) bleibt fail-closed und hängt nicht an dieser Variable.
var
  FirewallAntwortetNicht: Boolean;

function FirewallHinweis(): String;
begin
  Result := 'Windows-Firewall antwortet nicht; Regeln wurden nicht angelegt/aufgeräumt; bitte Dienst Windows-Firewall prüfen und den Installer im Reparaturmodus erneut ausführen';
end;

// Schreibt den netsh-Rückgabecode ins Setup-Log (/LOG), damit eine fehlende Regel ohne Nachstellen
// erklärbar ist. Bei "delete" ist ein Code ungleich 0 normal, wenn die Regel nicht existiert.
procedure RunNetsh(const Params: String);
var
  Ausgabe: String;
  ResultCode: Integer;
begin
  if FirewallAntwortetNicht then
  begin
    Log('netsh ' + Params + ' -> übersprungen (Firewall antwortet nicht)');
    Exit;
  end;
  if ExecMitFrist(ExpandConstant('{sys}\netsh.exe'), Params, 'netsh ' + Params, 60, Ausgabe, ResultCode) then
    Log(Format('netsh %s -> Rückgabecode %d (ca. %d ms): %s', [Params, ResultCode, ExecDauerMs, Ausgabe]))
  else
  begin
    Log(Format('netsh %s -> Rückgabecode %d: nicht fertig geworden', [Params, ResultCode]));
    if LetzterAufrufAbgelaufen then
    begin
      FirewallAntwortetNicht := True;
      Log('WARNUNG: ' + FirewallHinweis());
    end;
  end;
end;

// Entfernt alle lokalen Inbound-Regeln eines HälpMi-Programms, darunter die Block-Regeln, die Windows nach einer abgebrochenen
// Firewall-Abfrage anlegt und die jede Allow-Regel schlagen. Gelöscht wird nach Programmpfad: netsh kann nicht nach Aktion
// filtern, und Windows benennt die Regeln nicht verlässlich. Das ist unschädlich, weil direkt danach die Allow-Regel für alle
// Profile entsteht (ErneuereAgentRegel, EnsureFirewallRules); eine engere Allow-Regel für dasselbe Programm wäre damit ohnehin überflüssig.
// GPO-Regeln liegen nicht im lokalen Speicher, netsh fasst sie nicht an; Regeln für andere Programme und ausgehende Regeln bleiben.
// Rückgabecode 0 = Regeln gelöscht, 1 = es gab keine (normal).
procedure LoescheRegelnFuerProgramm(const Programm: String);
begin
  RunNetsh('advfirewall firewall delete rule name=all dir=in program="' + Programm + '"');
end;

// Der Update-Installer legt die Konfigurations-Regel nicht an (nur der Admin-Installer); eine vorhandene muss ihn überleben.
var
  KonfigRegelVorhanden: Boolean;

procedure EntferneBlockRegeln();
var
  Ausgabe: String;
  ResultCode: Integer;
begin
  Log('Firewall-Aufräumen: Start');
  KonfigRegelVorhanden := False;
  if FirewallAntwortetNicht then
    Log('Firewall-Aufräumen: übersprungen (Firewall antwortet nicht)')
  else
  begin
    KonfigRegelVorhanden := ExecMitFrist(ExpandConstant('{sys}\netsh.exe'), 'advfirewall firewall show rule name="{#ConfigFirewallRule}"',
      'netsh Konfigurations-Regel vorhanden?', 60, Ausgabe, ResultCode) and (ResultCode = 0);
    if LetzterAufrufAbgelaufen then
    begin
      FirewallAntwortetNicht := True;
      Log('WARNUNG: ' + FirewallHinweis());
    end;
    LoescheRegelnFuerProgramm(ExpandConstant('{app}\{#MyAgentExeName}'));
    LoescheRegelnFuerProgramm(ExpandConstant('{app}\{#MyConfigExeName}'));
  end;
  Log('Firewall-Aufräumen: Ende');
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
  if KonfigRegelVorhanden then
    RunNetsh(ExpandConstant('advfirewall firewall add rule name="{#ConfigFirewallRule}" dir=in action=allow profile=any program="{app}\{#MyConfigExeName}"'));
end;

// Fristablauf oder ein Rückgabecode <> 0 (auch bei /reset) gilt als Fehler: Die Rechte des Programmordners sind sicherheitsrelevant.
// Die Frist ist großzügig, weil icacls den ganzen Programmordner durchläuft.
var
  OrdnerrechteFehler: Boolean;

procedure RunIcacls(const Parameter: String);
var
  Ausgabe: String;
  ResultCode: Integer;
begin
  if not ExecMitFrist(ExpandConstant('{sys}\icacls.exe'), '"' + ExpandConstant('{app}') + '" ' + Parameter + ' /T /L /Q', 'icacls ' + Parameter, 120, Ausgabe, ResultCode) then
    ResultCode := -1;
  Log(Format('icacls %s -> Rückgabecode %d', [Parameter, ResultCode]));
  if ResultCode <> 0 then
  begin
    OrdnerrechteFehler := True;
    Log(Format('FEHLER: icacls %s ist fehlgeschlagen oder nicht fertig geworden; die Rechte des Programmordners sind nicht gesichert', [Parameter]));
  end;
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
  Ausgabe: String;
  ResultCode: Integer;
begin
  if not ExecMitFrist(ExpandConstant('{sys}\') + Programm, Parameter, Zweck, 60, Ausgabe, ResultCode) then
  begin
    Log(Format('%s -> nicht fertig oder nicht gestartet', [Zweck]));
    ResultCode := -1;
  end
  else
    Log(Format('%s -> Rückgabecode %d', [Zweck, ResultCode]));
  Result := ResultCode;
end;

// sc.exe: Der Dienst existiert, wenn "sc query" 0 liefert (1060 = nicht installiert).
function UpdateDienstVorhanden(): Boolean;
var
  Ausgabe: String;
  ResultCode: Integer;
begin
  Result := ExecMitFrist(ExpandConstant('{sys}\sc.exe'), 'query {#UpdateServiceName}', 'sc query (Update-Dienst vorhanden?)', 30, Ausgabe, ResultCode) and (ResultCode = 0);
end;

// Prüft die Ausgabe von "sc query" auf eines der Wörter (Leerzeichen = oder). Die Zustandsnamen sind in jeder Sprache englisch und
// kommen in der Ausgabe nur in der Zustandszeile vor.
function UpdateDienstZustandEnthaelt(const Woerter: String): Boolean;
var
  Ausgabe, Rest, Wort: String;
  ResultCode, P: Integer;
begin
  Result := False;
  if not ExecMitFrist(ExpandConstant('{sys}\sc.exe'), 'query {#UpdateServiceName}', 'sc query (Zustand des Update-Dienstes)', 30, Ausgabe, ResultCode) then
    Exit;
  Rest := Woerter;
  while (Rest <> '') and (not Result) do
  begin
    P := Pos(' ', Rest);
    if P = 0 then
      P := Length(Rest) + 1;
    Wort := Copy(Rest, 1, P - 1);
    Rest := Copy(Rest, P + 1, Length(Rest));
    if (Wort <> '') and (Pos(Wort, Ausgabe) > 0) then
      Result := True;
  end;
end;

// Wartet, bis ein Dienst im Zustand START_PENDING fertig gestartet ist (höchstens Sekunden * 1000 / 500 Runden). Gibt zurück, ob er
// danach nicht mehr START_PENDING war.
function WarteBisDienstGestartet(const Sekunden: Integer): Boolean;
var
  I: Integer;
begin
  for I := 1 to Sekunden * 2 do
  begin
    if not UpdateDienstZustandEnthaelt('START_PENDING') then
    begin
      Result := True;
      Exit;
    end;
    Sleep(500);
  end;
  Result := not UpdateDienstZustandEnthaelt('START_PENDING');
end;

function WarteBisDienstGestoppt(const Sekunden: Integer): Boolean;
var
  I: Integer;
begin
  for I := 1 to Sekunden * 2 do
  begin
    if UpdateDienstZustandEnthaelt('STOPPED') then
    begin
      Result := True;
      Exit;
    end;
    Sleep(500);
  end;
  Result := UpdateDienstZustandEnthaelt('STOPPED');
end;

// tasklist liefert auch ohne Treffer 0; der Dateiname in der Ausgabe unterscheidet. /NH unterdrückt die Kopfzeile.
function UpdateDienstProzessLaeuft(): Boolean;
var
  Ausgabe: String;
  ResultCode: Integer;
begin
  Result := ExecMitFrist(ExpandConstant('{sys}\tasklist.exe'), '/NH /FI "IMAGENAME eq {#UpdateServiceExeName}"', 'tasklist (Prozess des Update-Dienstes?)', 30, Ausgabe, ResultCode)
    and (ResultCode = 0) and (Pos(Lowercase('{#UpdateServiceExeName}'), Lowercase(Ausgabe)) > 0);
end;

// Der Dienst meldet STOPPED, bevor sein Prozess beendet ist (nach Fehler 1053 kann der Prozess sogar weiterlaufen). Solange er läuft,
// ist seine Datei gesperrt und Inno löscht sie nicht ("Einige Komponenten konnten nicht entfernt werden"). Erst abwarten, dann beenden.
procedure SichereUpdateDienstProzessBeendet();
var
  I, ResultCode: Integer;
begin
  for I := 1 to 10 do
  begin
    if not UpdateDienstProzessLaeuft() then
      Exit;
    Sleep(500);
  end;
  Log('WARNUNG: Der Prozess des Update-Dienstes läuft nach dem Stoppen noch, er wird beendet.');
  RunSystemTool('sc.exe', 'failure {#UpdateServiceName} reset= 0 actions= ""', 'Wiederanlauf des Update-Dienstes abschalten');
  RunSystemTool('taskkill.exe', '/F /T /IM {#UpdateServiceExeName}', 'taskkill (Dateiname)');
  for I := 1 to 20 do
  begin
    if not UpdateDienstProzessLaeuft() then
      Exit;
    Sleep(500);
  end;
  Log('WARNUNG: Der Prozess des Update-Dienstes lässt sich nicht beenden.');
end;

// Beendet den Dienstprozess, wenn der Dienst nicht stoppt (z. B. dauerhaft START_PENDING, Fehler 1053): sonst bliebe seine Datei
// gesperrt und das Ersetzen bzw. Deinstallieren scheiterte. Der Wiederanlauf wird vorher abgeschaltet, sonst startete Windows den
// Prozess nach 1 min wieder. Zuerst nur der Prozess dieses Dienstes (taskkill-Filter SERVICES); erst wenn der Dienst danach noch nicht
// STOPPED ist, der Prozess über seinen Dateinamen. Ein Helfer eines laufenden Updates heißt gleich, aber Update und Deinstallation
// laufen nie gleichzeitig; bleibt die Datei gesperrt, wäre sie ohnehin nicht ersetzbar.
procedure BeendeUpdateDienstProzess();
var
  ResultCode: Integer;
begin
  Log('Update-Dienst reagiert nicht, sein Prozess wird beendet.');
  RunSystemTool('sc.exe', 'failure {#UpdateServiceName} reset= 0 actions= ""', 'Wiederanlauf des Update-Dienstes abschalten');
  RunSystemTool('taskkill.exe', '/F /T /FI "SERVICES eq {#UpdateServiceName}"', 'taskkill (Dienstfilter)');
  if WarteBisDienstGestoppt(10) then
  begin
    SichereUpdateDienstProzessBeendet();
    Exit;
  end;
  RunSystemTool('taskkill.exe', '/F /T /IM {#UpdateServiceExeName}', 'taskkill (Dateiname)');
  if not WarteBisDienstGestoppt(10) then
    Log('WARNUNG: Der Update-Dienst ließ sich auch durch Beenden des Prozesses nicht stoppen.');
  SichereUpdateDienstProzessBeendet();
end;

// Der Start wird nicht abgewartet (siehe RichteUpdateDienstEin), deshalb kann der Dienst hier noch START_PENDING sein und lässt sich
// dann nicht stoppen. Erst bis zu 40 s auf das Ende des Starts warten, dann stoppen (bis zu 30 s); danach den Prozess beenden.
procedure StoppeUpdateDienst();
begin
  if not UpdateDienstVorhanden() then
  begin
    Log('Update-Dienst nicht installiert, nichts zu stoppen');
    Exit;
  end;
  if UpdateDienstZustandEnthaelt('STOPPED') then
  begin
    SichereUpdateDienstProzessBeendet();
    Log('Update-Dienst gestoppt');
    Exit;
  end;
  if not WarteBisDienstGestartet(40) then
    Log('WARNUNG: Der Update-Dienst blieb länger als 40 s in START_PENDING.');
  if not UpdateDienstZustandEnthaelt('START_PENDING') then
  begin
    RunSystemTool('sc.exe', 'stop {#UpdateServiceName}', 'Update-Dienst stoppen');
    if WarteBisDienstGestoppt(30) then
    begin
      SichereUpdateDienstProzessBeendet();
      Log('Update-Dienst gestoppt');
      Exit;
    end;
    Log('WARNUNG: Der Update-Dienst ließ sich nicht binnen 30 s stoppen.');
  end;
  BeendeUpdateDienstProzess();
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

// Legt den Dienst an oder gleicht einen vorhandenen an (Pfad, Startart, Konto); beides ist wiederholbar. Ein "sc"-Argument
// besteht aus Name=, Leerzeichen und Wert.
function RichteUpdateDienstEin(): Boolean;
var
  Exe, Aktion: String;
  ResultCode: Integer;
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

  // Der Start wird nicht abgewartet: Auf manchen PCs braucht Windows für die neue Datei länger als die 30 s, die es dem Dienst gibt
  // (Fehler 1053), und das darf die Installation nicht verlängern. Läuft er nicht an, startet ihn der Wiederanlauf bzw. der nächste Neustart.
  if not Exec(ExpandConstant('{sys}\sc.exe'), 'start {#UpdateServiceName}', '', SW_HIDE, ewNoWait, ResultCode) then
    Log('WARNUNG: Der Update-Dienst ließ sich nicht starten (' + SysErrorMessage(ResultCode) + '); er startet beim nächsten Neustart.')
  else
    Log('Update-Dienst: Start angestoßen, nicht abgewartet');
  Result := True;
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
