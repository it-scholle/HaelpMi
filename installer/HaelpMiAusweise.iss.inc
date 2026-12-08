// Schlüssel und Ausweise dieses PCs sowie die Wahl des Windows-Kontos für das Dashboard. Wird im [Code] von
// HaelpMiCommon.iss.inc eingebunden. Die Schlüssel selbst legt HaelpMi.Agent.exe an (Ausweisbefehle.cs).

// Exit-Code, wenn HälpMi installiert ist, die Ausweise aber fehlen. Inno selbst vergibt 1 bis 8.
const
  ExitCodeOhneAusweise = 20;

var
  AusweisFehler: String;

function KundenwurzelHex(): String;
#ifdef Baudaten
var
  Inhalt: AnsiString;
  I: Integer;
#endif
begin
  Result := '';
#ifdef Baudaten
  ExtractTemporaryFile('kundenwurzel.cer');
  if not LoadStringFromFile(ExpandConstant('{tmp}\kundenwurzel.cer'), Inhalt) then
    RaiseException('Die Kundenwurzel ist nicht lesbar. Bitte den Installer noch einmal ausführen.');
  for I := 1 to Length(Inhalt) do
    Result := Result + Format('%.2x', [Ord(Inhalt[I])]);
#endif
end;

#ifdef HaelpMiAdminInstall
var
  KontoSeite: TInputQueryWizardPage;
  KontoName, KontoSid: String;
  GespeichertesKonto, GespeicherteSid: String;

// UINT_PTR statt fester Breite: Zeiger sind je nach Inno-Ausgabe 4 oder 8 Byte groß.
function WTSQuerySessionInformationW(Server: UINT_PTR; Sitzung, Angabe: Integer; var Puffer: UINT_PTR; var Bytes: Cardinal): LongBool;
  external 'WTSQuerySessionInformationW@wtsapi32.dll stdcall setuponly';
procedure WTSFreeMemory(Puffer: UINT_PTR);
  external 'WTSFreeMemory@wtsapi32.dll stdcall setuponly';
function lstrcpynW(Ziel: String; Quelle: UINT_PTR; Zeichen: Integer): UINT_PTR;
  external 'lstrcpynW@kernel32.dll stdcall setuponly';
function LookupAccountNameW(Rechner: UINT_PTR; Konto, Sid: String; var SidBytes: Cardinal; Domaene: String; var DomaeneZeichen: Cardinal; var Art: Integer): LongBool;
  external 'LookupAccountNameW@advapi32.dll stdcall setuponly';

function BisNull(const S: String): String;
var
  Ende: Integer;
begin
  Ende := Pos(#0, S);
  if Ende > 0 then
    Result := Copy(S, 1, Ende - 1)
  else
    Result := S;
end;

function NameOhneDomaene(const Konto: String): String;
begin
  Result := Copy(Konto, Pos('\', Konto) + 1, Length(Konto));
end;

// Angabe: 5 = Name, 7 = Domäne (WTS_INFO_CLASS). Sitzung -1 ist die eigene.
function SitzungsAngabe(Angabe: Integer): String;
var
  Puffer: UINT_PTR;
  Bytes: Cardinal;
  Text: String;
begin
  Result := '';
  if not WTSQuerySessionInformationW(0, -1, Angabe, Puffer, Bytes) then
    Exit;
  SetLength(Text, 512);
  lstrcpynW(Text, Puffer, 512);
  WTSFreeMemory(Puffer);
  Result := BisNull(Text);
end;

// Person, in deren Sitzung der Installer läuft. {username} wäre bei einer Installation mit fremdem Administratorkonto dieses.
function PersonDerSitzung(): String;
begin
  Result := SitzungsAngabe(5);
  if Result <> '' then
    Result := SitzungsAngabe(7) + '\' + Result;
end;

// Sid: Binärform, zwei Byte je Zeichen. Aufbau: Version, Anzahl, 6 Byte Aussteller (Big Endian), je 4 Byte Teilwert (Little Endian).
function SidAlsText(const Sid: String): String;
var
  I, Anzahl: Integer;
  Teil: Int64;
begin
  Anzahl := Ord(Sid[1]) shr 8;
  Result := 'S-1-' + IntToStr((Ord(Sid[4]) and 255) * 256 + (Ord(Sid[4]) shr 8));
  for I := 0 to Anzahl - 1 do
  begin
    Teil := Ord(Sid[6 + 2 * I]);
    Teil := Teil * 65536 + Ord(Sid[5 + 2 * I]);
    Result := Result + '-' + IntToStr(Teil);
  end;
end;

// Nur echte Benutzerkonten, keine Gruppen und keine Dienstkonten wie SYSTEM.
function SucheKonto(Eingabe: String; var Konto, SidText: String): Boolean;
var
  Sid, Domaene: String;
  SidBytes, DomaeneZeichen: Cardinal;
  Art: Integer;
begin
  Result := False;
  Eingabe := Trim(Eingabe);
  if Eingabe = '' then
    Exit;
  // max@firma.de wäre auflösbar, ergäbe aber keinen Kontonamen der Form Domäne\Name.
  if (Pos('@', Eingabe) > 0) and (Pos('\', Eingabe) = 0) then
    Exit;
  if Copy(Eingabe, 1, 2) = '.\' then
    Eingabe := ExpandConstant('{computername}') + Copy(Eingabe, 2, Length(Eingabe));
  SetLength(Sid, 64);
  SidBytes := 128;
  SetLength(Domaene, 256);
  DomaeneZeichen := 256;
  if not LookupAccountNameW(0, Eingabe, Sid, SidBytes, Domaene, DomaeneZeichen, Art) then
    Exit;
  if Art <> 1 then
    Exit;
  SidText := SidAlsText(Sid);
  Konto := BisNull(Domaene) + '\' + NameOhneDomaene(Eingabe);
  Result := True;
end;

// Liest einen Textwert aus einer der vom Installer geschriebenen Dateien (ein Feld je Zeile).
function JsonTextfeld(const Datei, Feld: String): String;
var
  Zeilen: TArrayOfString;
  I, Anfang: Integer;
  Marke: String;
begin
  Result := '';
  Marke := '"' + Feld + '": "';
  if not LoadStringsFromFile(Datei, Zeilen) then
    Exit;
  for I := 0 to GetArrayLength(Zeilen) - 1 do
  begin
    Anfang := Pos(Marke, Zeilen[I]);
    if Anfang > 0 then
    begin
      Result := Trim(Copy(Zeilen[I], Anfang + Length(Marke), Length(Zeilen[I])));
      if Copy(Result, Length(Result), 1) = ',' then
        Result := Copy(Result, 1, Length(Result) - 1);
      Result := Copy(Result, 1, Length(Result) - 1);
      StringChangeEx(Result, '\\', '\', True);
      Exit;
    end;
  end;
end;

function WarAdminInstallation(): Boolean;
var
  Inhalt: AnsiString;
begin
  Result := LoadStringFromFile(FesterOrdner() + '\deployment.json', Inhalt) and (Pos('"Role": 1', String(Inhalt)) > 0);
end;

// Nach einer User-Installation zählt deren installed-by.json nicht: Dort steht, wer installiert hat, nicht wer Admin ist.
function KontoVorschlag(): String;
var
  AlterName: String;
begin
  AlterName := '';
  if WarAdminInstallation() then
  begin
    GespeichertesKonto := JsonTextfeld(FesterOrdner() + '\installed-by.json', 'InstallingAccount');
    GespeicherteSid := JsonTextfeld(FesterOrdner() + '\installed-by.json', 'InstallingUserSid');
    AlterName := JsonTextfeld(FesterOrdner() + '\installed-by.json', 'InstallingUserName');
  end;

  Result := ExpandConstant('{param:KONTO|}');
  if (Result = '') and (GespeicherteSid <> '') then
    Result := GespeichertesKonto;
  // Ohne Rückfrage darf ein Update von vor 1.0 den Zugang nicht auf eine andere Person verschieben.
  if (Result = '') and WizardSilent() then
    Result := AlterName;
  if Result = '' then
    Result := PersonDerSitzung();
end;

procedure ErzeugeKontoSeite(NachSeite: Integer);
begin
  KontoSeite := CreateInputQueryPage(NachSeite,
    'Zugang zum Dashboard', 'Wer soll HälpMi auf diesem PC verwalten?',
    'Nur dieses Windows-Konto kann auf diesem PC das Dashboard öffnen und Änderungen freigeben. ' +
    'Bitte prüfen und bei Bedarf ändern, zum Beispiel FIRMA\max.muster oder ' + ExpandConstant('{computername}') + '\Max.');
  KontoSeite.Add('Windows-Konto (Domäne\Name):', False);
  KontoSeite.Values[0] := KontoVorschlag();
end;

function UebernimmKonto(): Boolean;
var
  Eingabe: String;
begin
  Eingabe := Trim(KontoSeite.Values[0]);
  Result := SucheKonto(Eingabe, KontoName, KontoSid);
  // Ohne Domäne findet Windows das lokale Konto vor dem gleichnamigen der Firma; welches gemeint ist, weiß nur der Mensch.
  if Result and (Pos('\', Eingabe) = 0) and not WizardSilent() then
  begin
    KontoSeite.Values[0] := KontoName;
    KontoSid := '';
    SuppressibleMsgBox('Gefunden wurde das Konto „' + KontoName + '“. Bitte prüfen, ob es das richtige ist, und dann noch einmal auf „Weiter“ klicken.', mbInformation, MB_OK, IDOK);
    Result := False;
    Exit;
  end;
  if Result then
    Exit;

  // Das schon bestätigte Konto gilt auch, wenn der Domänenserver gerade nicht erreichbar ist. Erst nach dem Nachschlagen:
  // Ein gelöschtes und gleichnamig neu angelegtes Konto hat eine andere SID.
  if (GespeicherteSid <> '') and (CompareText(Eingabe, GespeichertesKonto) = 0) then
  begin
    KontoName := GespeichertesKonto;
    KontoSid := GespeicherteSid;
    Result := True;
    Exit;
  end;
  KontoSid := '';
  Log('Das Windows-Konto für das Dashboard wurde nicht gefunden.');
  SuppressibleMsgBox('Das Windows-Konto „' + Eingabe + '“ wurde nicht gefunden.' + #13#10#13#10 +
    'Bitte als Domäne\Name eingeben, bei einem lokalen Konto als ' + ExpandConstant('{computername}') + '\Name. ' +
    'Bei einem Domänenkonto muss der PC mit dem Firmennetz verbunden sein. Im stillen Lauf: /KONTO=Domäne\Name.', mbError, MB_OK, IDOK);
end;

// Absichtlich nicht aus der Registry der Person (Shell Folders): Die könnte sie selbst auf einen beliebigen Ordner setzen.
function StartmenueVon(const Sid: String): String;
var
  Profil, Konto, EigeneSid: String;
begin
  Result := '';
  if SucheKonto(ExpandConstant('{username}'), Konto, EigeneSid) and (EigeneSid = Sid) then
    Result := ExpandConstant('{userprograms}')
  else if RegQueryStringValue(HKLM, 'SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\' + Sid, 'ProfileImagePath', Profil) then
  begin
    StringChangeEx(Profil, '%SystemDrive%', ExpandConstant('{sd}'), True);
    Result := Profil + '\AppData\Roaming\Microsoft\Windows\Start Menu\Programs';
  end;
  if not DirExists(Result) then
    Result := '';
end;

function DashboardMenue(Param: String): String;
begin
  Result := StartmenueVon(KontoSid);
end;

function DashboardMenueBekannt(): Boolean;
begin
  Result := StartmenueVon(KontoSid) <> '';
  if not Result then
    Log('Keine Dashboard-Verknüpfung: Das bestätigte Konto hat auf diesem PC noch kein Startmenü. Das Dashboard öffnet sich über das HälpMi-Symbol in der Taskleiste.');
end;

// Nach einem Kontowechsel bliebe die Verknüpfung sonst im Startmenü der bisherigen Person stehen.
procedure EntferneAlteVerknuepfung();
var
  Konto, Sid, Menue: String;
begin
  if not WarAdminInstallation() then
    Exit;
  Sid := GespeicherteSid;
  if (Sid = '') and not SucheKonto(JsonTextfeld(FesterOrdner() + '\installed-by.json', 'InstallingUserName'), Konto, Sid) then
    Exit;
  if Sid = KontoSid then
    Exit;
  Menue := StartmenueVon(Sid);
  if Menue <> '' then
    DeleteFile(Menue + '\{#MyAppName}\HälpMi Dashboard.lnk');
end;
#endif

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

// Ein Fehler bricht die Installation nicht ab: Alarme hängen nicht an den Ausweisen, und ein PC ohne HälpMi wäre schlimmer.
procedure RichteAusweiseEin();
#ifdef Baudaten
var
  Parameter: String;
  Ergebnis: TArrayOfString;
  ResultCode: Integer;
#endif
begin
#ifdef Baudaten
  try
    ExtractTemporaryFile('vertrauensliste.bin');
    ExtractTemporaryFile('beitritt-user.cer');
    ExtractTemporaryFile('beitritt-user.p8');
    Parameter := '--ausweise-einrichten="' + ExpandConstant('{tmp}') + '"';
#ifdef HaelpMiAdminInstall
    ExtractTemporaryFile('beitritt-admin.cer');
    ExtractTemporaryFile('beitritt-admin.p8');
    Parameter := Parameter + ' --konto=' + KontoSid;
#endif
    if not Exec(ExpandConstant('{app}\{#MyAgentExeName}'), Parameter, ExpandConstant('{app}'), SW_HIDE, ewWaitUntilTerminated, ResultCode) then
      AusweisFehler := 'HaelpMi.Agent.exe ließ sich nicht starten: ' + SysErrorMessage(ResultCode) + ' Bitte den Installer noch einmal ausführen.'
    else if ResultCode <> 0 then
    begin
      if LoadStringsFromFile(ExpandConstant('{tmp}\ergebnis.txt'), Ergebnis) and (GetArrayLength(Ergebnis) > 0) then
        AusweisFehler := Ergebnis[0]
      else
        AusweisFehler := Format('Rückgabecode %d. Bitte den Installer noch einmal ausführen.', [ResultCode]);
    end;
  except
    AusweisFehler := GetExceptionMessage() + ' Bitte den Installer noch einmal ausführen.';
  end;

  // Auch wenn HaelpMi.Agent.exe nicht so weit kam, darf kein Beitrittsschlüssel liegen bleiben.
  DeleteFile(ExpandConstant('{tmp}\beitritt-user.p8'));
  DeleteFile(ExpandConstant('{tmp}\beitritt-admin.p8'));
  if FileExists(ExpandConstant('{tmp}\beitritt-user.p8')) or FileExists(ExpandConstant('{tmp}\beitritt-admin.p8')) then
    AusweisFehler := 'Ein Beitrittsschlüssel ließ sich nicht löschen. Bitte den Ordner ' + ExpandConstant('{tmp}') + ' nach der Installation löschen.';

  if AusweisFehler = '' then
    Log('Ausweise eingerichtet, Beitrittsschlüssel entfernt.')
  else
  begin
    Log('Ausweise nicht eingerichtet: ' + AusweisFehler);
    SuppressibleMsgBox('HälpMi ist installiert und kann alarmieren, die Einrichtung ist aber unvollständig.' + #13#10#13#10 + AusweisFehler, mbError, MB_OK, IDOK);
  end;
#else
  Log('Installer ohne Schlüssel (Test), keine Ausweise eingerichtet.');
#endif
end;

function GetCustomSetupExitCode(): Integer;
begin
  Result := 0;
  if AusweisFehler <> '' then
    Result := ExitCodeOhneAusweise;
end;
