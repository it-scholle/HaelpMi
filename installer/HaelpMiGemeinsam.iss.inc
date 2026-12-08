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
