; Shared between HaelpMi.iss (User-Installer, FR-35) and HaelpMi-Admin.iss (Admin-
; Installer). #include this near the top of each - ISPP just pastes it in place, so
; the #define values below are usable in that script's own [Setup] section.
;
; Same AppId in both variants on purpose: if someone installs one variant and later runs
; the other on the same machine, this is what lets the version-check below recognize it
; as the same product (FR-28) and offer a repair/update instead of a silent parallel
; install. Since Teil 2/FR-34 both variants now run PrivilegesRequired=admin (see
; HaelpMi.iss), so they also agree on install root ({autopf}) and registry hive (HKLM) -
; running the other variant afterwards is treated as an update of the same product.

#define MyAppName "HälpMi"
#include "HaelpMiVersion.iss.inc"
#define MyAppPublisher "HälpMi contributors"
#define MyAgentExeName "HaelpMi.Agent.exe"
#define MyConfigExeName "HaelpMi.Config.exe"
; Zeigt nur den neutralen Wartungshinweis; keine Netzwerkfunktion, daher keine Firewall-Regel.
#define MyNotifyExeName "HaelpMi.Notify.exe"
; MyAppGuid ist die GUID wie in der Registry. MyAppId ist dieselbe GUID für [Setup] AppId=: Dort
; verdoppelt Inno die öffnende Klammer, sonst hielte es sie für eine Konstante. Im [Code] gilt
; das Escape nicht; Registry-Pfade dort immer mit MyAppGuid bilden.
#define MyAppGuid "{4B6C0A6E-6D9C-4A2E-8C7E-2E7B7E1A5F3D}"
#define MyAppId "{" + MyAppGuid
; Ergibt in [Registry] den Namen mit doppelter Klammer ({{4B6C…}), siehe dort.
#define AltstandAppId "{{" + MyAppId

; Programmregeln statt Portregeln: Windows zeigt beim ersten Lauschen einer .exe ohne eigene
; Programmregel den Firewall-Dialog, auch wenn Portregeln den Verkehr schon erlauben würden.
#define AgentFirewallRule "HälpMi Agent"
#define ConfigFirewallRule "HälpMi Konfiguration"

#include "HaelpMiKundengruppe.iss.inc"

; Issue #39: menschenlesbares Pendant zur CustomerGroupId, das der Kunde tatsächlich zu
; sehen bekommt (z. B. im "Über mich"-Popup) - die UUID selbst bleibt rein intern. Vom
; Install-Creator pro Installation fortlaufend vergeben (ISCC /DCustomerNumber={n}),
; beginnend bei 10001. Ohne Angabe (manuelles Kompilieren) Platzhalter 0.
#ifndef CustomerNumber
  #define CustomerNumber "0"
#endif

; Issue #56: EIN Ed25519-Prüfschlüssel pro Kundengruppe (nicht global - Blast-Radius: ein
; kompromittierter Schlüssel betrifft dann nur diese eine Kundengruppe). Vom Install-Creator
; automatisch erzeugt und per ISCC-Kommandozeile gesetzt ("/DLicensePublicKeyHex={hex}"),
; zusammen mit CustomerGroupId. Format: 64 Hex-Zeichen (32-Byte-Schlüssel). Ohne Angabe
; (manuelles Kompilieren) ein strukturell ungültiger Platzhalter, den LicenseReader als
; "kein echter Lizenzschlüssel" behandelt statt abzustürzen (siehe #55) - ein damit gebauter
; Installer kann daher NIE eine echte Lizenz verifizieren, genau wie beabsichtigt.
#ifndef LicensePublicKeyHex
  #define LicensePublicKeyHex "0000000000000000000000000000000000000000000000000000000000000000"
#endif

; Beitrittsschlüssel, Vertrauensliste und Passwort des Admin-Installers.
#include "HaelpMiBaudaten.iss.inc"

[Languages]
Name: "german"; MessagesFile: "compiler:Languages\German.isl"

[Dirs]
; Teil 2, FR-34: maschinenweiter Speicherort statt %AppData% (siehe AppPaths.cs) - eine
; Geräte-ID/ein Raum gehört zum physischen Gerät, nicht zum jeweils angemeldeten Windows-
; Konto. "users-modify" vergibt Schreibrechte an die normale Users-Gruppe, weil die
; eigentliche App weiterhin rechtelos im User-Kontext läuft (CLAUDE.md) und dorthin
; schreiben können muss (Geräteliste, Config-Cache, Änderungshistorie, ...).
Name: "{commonappdata}\HaelpMi"; Permissions: users-modify

[Files]
; Payload is produced by the dotnet publish commands documented in docs/handbuch/entwickler-bauen-und-installieren.md.
Source: "payload\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

#ifdef HaelpMiAdminInstall
; Nutzerwunsch 04.08.2026: "eine Datei an den Sysadmin, jeder daraus exportierte User-
; Installer bekommt automatisch dieselbe Kunden-Gruppen-ID" - aber der Kundenrechner soll
; dafür nicht selbst mit ISCC neu kompilieren müssen. Bis Version 0.4.2 bettete der Admin-
; Installer dafür einen kompletten Bausatz ein (Nutzlast + Skripte + ~57 MB Inno-Compiler)
; und "User-Installer exportieren" rief ISCC live auf dem Kundenrechner auf - Quelle
; mehrerer Bugs (stdout/stderr, fehlende Icon-Datei im Bausatz, verwaiste ISCC-Prozesse)
; und unnötig groß. Der Install-Creator (MainWindow.xaml.cs) kompiliert den User-Installer
; jetzt VORAB, mit dem exakt gleichen CustomerGroupId/IsTestInstaller wie diesen
; Admin-Installer (aber ohne Passwort), in den Ordner aus /DBaudaten - hier wird nur noch die fertige,
; bereits vollständig gebaute Datei eingebettet. "User-Installer exportieren" im Admin-
; Dashboard ist damit eine reine Kopieroperation ohne ISCC-Aufruf auf dem Kundenrechner.
#ifdef Baudaten
Source: "{#Baudaten}\HaelpMi-User-Setup.exe"; DestDir: "{app}"; Flags: ignoreversion
#else
Source: "UserInstallerPayload\HaelpMi-User-Setup.exe"; DestDir: "{app}"; Flags: ignoreversion
#endif
#endif

#ifndef HaelpMiAdminInstall
[InstallDelete]
; Rest einer Admin-Installation; der User-Installer enthält den Beitrittsschlüssel für User-PCs.
Type: files; Name: "{app}\HaelpMi-User-Setup.exe"
#endif

[Registry]
; Installer bis 0.46.1 suchen die installierte Version wegen eines Klammerfehlers unter „{{4B6C…}_is1“ statt unter dem
; Schlüssel, den Inno anlegt. Steht sie auch dort, brechen sie selbst mit „neuere Version installiert“ ab, statt die
; Installation zu überschreiben. Kein DisplayName: Windows zeigt den Eintrag so nicht unter „Installierte Apps“.
Root: HKLM; Subkey: "Software\Microsoft\Windows\CurrentVersion\Uninstall\{#AltstandAppId}_is1"; ValueType: string; ValueName: "DisplayVersion"; ValueData: "{#MyAppVersion}"; Flags: uninsdeletekey

[Icons]
; FR-4: Start Menu shortcut for the Konfigurationsprogramm - the Agent has no shortcut
; and no window of its own; it is reached only via its own autostart self-registration.
; User-Installer: reines Einstellungsfenster (eigener Raum/Hotkeys/Ton), kein Dashboard -
; Admin-Installer: derselbe Prozess, aber mit --open-dashboard direkt ins Dashboard, daher
; auch anders benannt, damit der Unterschied schon am Startmenü-Eintrag sichtbar ist.
#ifdef HaelpMiAdminInstall
; Im Startmenü des bestätigten Kontos: {userprograms} gehört bei einer Installation mit fremdem Administratorkonto diesem
; Administrator. Die Zugriffssperre selbst ist DashboardAccessGuard.
Name: "{code:DashboardMenue}\{#MyAppName}\HälpMi Dashboard"; Filename: "{app}\{#MyConfigExeName}"; Parameters: "--open-dashboard"; Check: DashboardMenueBekannt
#else
Name: "{group}\HälpMi Konfiguration"; Filename: "{app}\{#MyConfigExeName}"
#endif
Name: "{group}\{cm:UninstallProgram,HälpMi}"; Filename: "{uninstallexe}"

[Run]
; Nutzerwunsch 20.08.2026 ("die 16 soll das Update-Ei und die Update-Pipeline komplett
; ignorieren, nur manueller Installer und manuelle Updates"): der Windows-Dienst
; HaelpMiUpdateService (Abschnitt 11) wird auf diesem Vorstellungsversion-Branch bewusst
; NICHT mehr angelegt/gestartet - HaelpMi.UpdateService.exe liegt seit dieser Änderung gar
; nicht mehr im Payload (siehe HaelpMi.InstallCreator/MainWindow.xaml.cs PayloadProjects
; und HaelpMi.iss-Kopfkommentar), ein sc.exe create dagegen wäre ein von Anfang an
; kaputter Dienst. Ein Update dieses Demo-Standes läuft ausschließlich manuell: neuer
; Installer-Lauf pro Gerät.

; Bugfix 11.08.2026 (Fehlerbericht "Autostart nicht eingerichtet", auf einem normalen
; Win11-Rechner reproduziert): der Agent-Start unten läuft mit Absicht "runasoriginaluser"
; (siehe dortiger Kommentar) - AutostartRegistrar.EnsureRegistered lief deshalb noch NIE
; elevated, obwohl DIESER Installer selbst gerade mit Adminrechten läuft. Ein Task mit
; Principal-GroupId (BUILTIN\Users, für "läuft für jede Anmeldung, nicht nur den
; installierenden Nutzer") lässt sich aber nur mit Adminrechten anlegen - ohne diese Zeile
; schlägt die Registrierung auf jedem Rechner fehl, auf dem der angemeldete Nutzer kein
; lokaler Windows-Admin ist (der von CLAUDE.md ausdrücklich vorgesehene Normalfall). Läuft
; OHNE runasoriginaluser (also elevated wie der Rest des Installers), VOR dem eigentlichen
; Agent-Start, und wartet auf dessen Ende, damit der Task-Eintrag garantiert schon steht,
; bevor der echte (de-elevated) Produktivprozess gleich danach seinerseits nur noch prüft
; statt neu anzulegen. Best-effort: schlägt auch das fehl (z. B. echte GPO-Sperre), bleibt
; die bestehende Selbstheilung im Agent-Start plus Tray-Meldung an den Admin als
; Rückfallebene - deshalb kein Abbruch der Installation bei einem Fehlschlag hier.
;
; BeforeInstall: Inno führt [Run]-Einträge ohne postinstall vor CurStepChanged(ssPostInstall) aus. Vor dem ersten
; HälpMi-Start müssen deshalb hier stehen: die Installationsdateien (ohne deployment.json bricht der Agent mit
; „Installation unvollständig“ ab) und die Firewall-Regeln (sonst fragt Windows beim ersten Lauschen nach, und eine
; abgebrochene Abfrage hinterlässt Block-Regeln, die die Allow-Regel schlagen).
Filename: "{app}\{#MyAgentExeName}"; Parameters: "--register-autostart"; Flags: runhidden waituntilterminated; BeforeInstall: BereiteErstenStartVor

; Startet den Agent automatisch im Hintergrund - kein Postinstall-Haken, weil der Agent
; kein eigenes Fenster hat (ein anhakbarer "jetzt starten"-Punkt ohne sichtbaren Effekt
; sah für den Nutzer wie "macht nichts" aus). "runasoriginaluser" ist hier Pflicht, nicht
; kosmetisch: ohne dieses Flag erbt der Prozess das elevated Token des (per UAC erhöhten)
; Installers und liefe beim allerersten Start fälschlich mit Adminrechten, obwohl der
; Agent laut CLAUDE.md immer rechtelos im User-Kontext laufen soll - jeder spätere Start
; über den selbstregistrierten Autostart-Task läuft ohnehin schon unelevated, das hier
; nur die (bisher inkonsistente) Erstausführung. Der Autostart-Task selbst steht dank der
; Zeile oben davor schon fest, auch wenn der hier gestartete Prozess selbst nicht elevated ist.
;
; Issue #68: "--post-install" unterdrückt einmalig das Lizenz-Erinnerungs-Popup auf genau
; diesem Start - ohne den Parameter poppte es schon während der Nutzer noch im
; Installationsfenster stand, statt erst ab dem nächsten echten Neustart/Login.
Filename: "{app}\{#MyAgentExeName}"; Parameters: "--post-install"; Flags: nowait runasoriginaluser

; Postinstall-Haken mit sichtbarem Effekt statt des bisherigen "jetzt starten": beim User
; die eigene Konfiguration (Hotkeys/Empfängerkreise stehen dort), beim Admin direkt das
; Dashboard. Ebenfalls runasoriginaluser - dieselbe Elevation-Falle wie beim Agent oben.
#ifdef HaelpMiAdminInstall
Filename: "{app}\{#MyConfigExeName}"; Parameters: "--open-dashboard"; Description: "Dashboard öffnen"; Flags: nowait postinstall runasoriginaluser
#else
Filename: "{app}\{#MyConfigExeName}"; Description: "HälpMi Konfiguration öffnen - hier siehst du deine Hotkeys und wen sie im Alarmfall erreichen"; Flags: nowait postinstall runasoriginaluser
#endif

[Code]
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

function InitializeSetup(): Boolean;
var
  InstalledVersion: String;
  Comparison: Integer;
begin
  Result := True;
  InstalledVersion := GetInstalledVersion();

  if InstalledVersion <> '' then
  begin
    Comparison := CompareDottedVersion(InstalledVersion, '{#MyAppVersion}');
    if Comparison = 0 then
    begin
      // Same version re-run ("just execute the installer again"): treat as a repair,
      // not an error - CurStepChanged still stops the Agent first and [Files]'s
      // ignoreversion still overwrites everything, so this is a safe no-op if nothing
      // actually changed. Only ask when there's an interactive user to ask; a silent/
      // scripted re-run (WizardSilent) must never block forever waiting for a click.
      if not WizardSilent() then
      begin
        if SuppressibleMsgBox('HälpMi ' + InstalledVersion + ' ist bereits installiert. Erneut installieren (Reparatur)?',
                  mbConfirmation, MB_YESNO, IDYES) = IDNO then
          Result := False;
      end;
    end
    else if Comparison > 0 then
    begin
      // Downgrade: always blocked, silent or not - unlike the repair case above, there is
      // no safe default to fall back to here, so silent mode fails closed instead of
      // guessing (FR-28 exists specifically to prevent this).
      Log('Abbruch: Version ' + InstalledVersion + ' ist installiert, dieser Installer hat {#MyAppVersion} (Downgrade).');
      if not WizardSilent() then
        SuppressibleMsgBox('Eine neuere Version von HälpMi (' + InstalledVersion + ') ist bereits installiert. ' +
               'Dieser Installer (Version {#MyAppVersion}) würde ein Downgrade durchführen und wird daher abgebrochen.',
               mbError, MB_OK, IDOK);
      Result := False;
    end;
    // Comparison < 0: an older version is installed - this is a genuine update, proceed
    // without asking (FR-28: "bietet Update statt Neuinstallation an").
  end;

  if Result then
    Result := PruefeInstallationsordner();

  // FR-37: Raumbezeichnung/Raumnummer sind Pflichtangaben bei der Ersteinrichtung (siehe
  // RoomPage unten) - die kann ein unbeaufsichtigter/silent-Lauf naturgemäß nicht
  // interaktiv beantworten. Bei einem Update/einer Reparatur (settings.json existiert
  // bereits) wird die Seite ohnehin übersprungen (ShouldSkipPage) und silent bleibt erlaubt.
  // Mit /SUPPRESSMSGBOXES kommt keine Meldung, sonst hinge eine Softwareverteilung am OK; der Grund
  // steht dann nur im Setup-Log (SetupLogging=yes bzw. /LOG), Setup endet mit Exit-Code 1 (InitializeSetup = False).
  if Result and WizardSilent() and not FileExists(ExpandConstant('{commonappdata}\HaelpMi\settings.json')) then
  begin
    Log('Abbruch: Erstinstallation ohne settings.json braucht Raumbezeichnung und Raumnummer und ist unbeaufsichtigt nicht möglich.');
    SuppressibleMsgBox('Diese Ersteinrichtung benötigt zwingend Raumbezeichnung und Raumnummer und kann ' +
           'daher nicht unbeaufsichtigt (silent) durchgeführt werden.', mbError, MB_OK, IDOK);
    Result := False;
  end;
end;

// --- FR-3/FR-36 bis FR-39: Geräte-ID + Raum/Raumnummer bei der Ersteinrichtung erfassen ---
// Ersetzt das frühere App-eigene Ersteinrichtungsfenster (Version 1) vollständig: die
// Angaben werden ein einziges Mal hier erfasst und direkt als settings.json ins
// maschinenweite ProgramData-Verzeichnis geschrieben (siehe [Dirs] oben), sodass die App
// beim allerersten Start bereits vollständige, gültige Einstellungen vorfindet -
// SettingsStore.Load() bricht ohne diese Datei bewusst mit einer klaren Fehlermeldung ab,
// statt mit leeren/erfundenen Werten weiterzulaufen (siehe HaelpMi.Core/Storage/SettingsStore.cs).
//
// WICHTIG (Update/Reparatur): läuft dieser Installer erneut auf einem Gerät, das schon
// eine settings.json hat, wird die Raum-Seite übersprungen und nichts überschrieben - die
// Geräte-ID darf sich über ein Update hinweg nie ändern (FR-3, Pflichtenheft 6.: "Risiko
// einer versehentlichen Neu-Erzeugung der ID").
var
  RoomPage: TInputQueryWizardPage;

function CoCreateGuid(var Guid: TGUID): Integer;
  external 'CoCreateGuid@ole32.dll stdcall';
// var statt Wert-Parameter: StringFromGUID2 erwartet einen Zeiger (REFGUID). Seit Inno Setup 7.1.0
// legt Pascal Script einen Wert-Record über 4 Byte bei stdcall vollständig auf den Stack; die
// Funktion nimmt dann Teile der GUID als Adressen und bricht in combase.dll ab.
function StringFromGUID2(var Guid: TGUID; Buffer: String; CchMax: Integer): Integer;
  external 'StringFromGUID2@ole32.dll stdcall';

// Generiert die dauerhafte Geräte-ID (FR-3) - .NET erwartet für Guid-Felder ausschließlich
// das reine "D"-Format (36 Zeichen, ohne geschweifte Klammern); StringFromGUID2 liefert
// das Windows-übliche Format inklusive Klammern und Null-Terminator im Puffer, beides wird
// hier entfernt.
function IsHexChar(C: Char): Boolean;
begin
  Result := ((C >= '0') and (C <= '9')) or ((C >= 'A') and (C <= 'F')) or ((C >= 'a') and (C <= 'f'));
end;

// Verifiziert das strikte "D"-Format (8-4-4-4-12 Hex-Ziffern), das System.Text.Json beim
// Einlesen von settings.json als Guid-Feld verlangt - entdeckt am 04.08.2026: CoCreateGuid/
// StringFromGUID2 werfen bei Fehlschlag keine Pascal-Exception (Rückgabewerte wurden bisher
// ignoriert), auf mindestens einem realen Testrechner landete dadurch ein technisch 36
// Zeichen langer, aber nicht-hexadezimaler Wert in settings.json - App-seitig nur als
// kryptischer JsonException-Absturz beim allerersten Start sichtbar (siehe HaelpMi.Agent/
// HaelpMi.Config App.xaml.cs, dortiger Kommentar zum selben Vorfall).
function IsValidGuidFormat(const S: String): Boolean;
var
  I: Integer;
begin
  Result := False;
  if Length(S) <> 36 then
    Exit;
  for I := 1 to 36 do
  begin
    if (I = 9) or (I = 14) or (I = 19) or (I = 24) then
    begin
      if S[I] <> '-' then Exit;
    end
    else if not IsHexChar(S[I]) then
      Exit;
  end;
  Result := True;
end;

// Reiner Pascal-Fallback (kein externer DLL-Aufruf) - schwächer zufällig als ein echtes
// COM-GUID, aber für eine lokale Geräte-Kennung ausreichend eindeutig und immer syntaktisch
// gültig. Nur der Notanker, falls der Win32-Weg unten wiederholt fehlschlägt.
function GenerateFallbackDeviceId(): String;
var
  HexDigits: String;
  S: String;
  I: Integer;
begin
  HexDigits := '0123456789abcdef';
  S := '';
  for I := 1 to 32 do
    S := S + HexDigits[Random(16) + 1];
  Result := Copy(S, 1, 8) + '-' + Copy(S, 9, 4) + '-' + Copy(S, 13, 4) + '-' + Copy(S, 17, 4) + '-' + Copy(S, 21, 12);
end;

function GenerateDeviceId(): String;
var
  Guid: TGUID;
  Buffer: String;
  Attempt: Integer;
begin
  for Attempt := 1 to 3 do
  begin
    CoCreateGuid(Guid);
    SetLength(Buffer, 40);
    StringFromGUID2(Guid, Buffer, Length(Buffer));
    StringChangeEx(Buffer, #0, '', True);
    Buffer := Trim(Buffer);
    Buffer := Copy(Buffer, 2, Length(Buffer) - 2); // äußere { } entfernen
    if IsValidGuidFormat(Buffer) then
    begin
      Result := Buffer;
      Exit;
    end;
  end;

  // Win32-Weg dreimal in Folge ungültig - lieber ein technisch gültiges, schwächer
  // zufälliges Fallback-Format schreiben als eine kaputte settings.json, an der App und
  // Dashboard erst beim allerersten Start unsichtbar scheitern (siehe Kommentar oben).
  Result := GenerateFallbackDeviceId();
end;

// Raumbezeichnung ist bewusst ein freies Eingabefeld (siehe RoomPage.Add unten) und kann
// daher Anführungszeichen/Backslashes enthalten, die sonst das JSON-Dokument zerstören
// würden. Escaped zusätzlich Steuerzeichen (CR/LF/Tab) - unescaped im JSON-String-Literal
// sind sie laut Spec ungültig; ein per Copy-Paste eingefügter Zeilenumbruch in der
// Raumbezeichnung führte genau dazu ("Installation unvollständig", 04.08.2026 per
// Fehlerbericht entdeckt: "$.RoomName ... could not be converted to System.String").
function JsonEscape(const S: String): String;
var
  R: String;
begin
  R := S;
  StringChangeEx(R, '\', '\\', True);
  StringChangeEx(R, '"', '\"', True);
  StringChangeEx(R, #13, '\r', True);
  StringChangeEx(R, #10, '\n', True);
  StringChangeEx(R, #9, '\t', True);
  Result := R;
end;

// SaveStringToFile schreibt in der System-ANSI-Codepage - jeder Umlaut in Raumname/
// Computername (z. B. "Büro") wäre dann als Einzelbyte statt als gültiges UTF-8
// geschrieben worden, was System.Text.Json (erwartet strikt UTF-8) zum Scheitern brachte
// ("$.RoomName ... could not be converted to System.String", 04.08.2026 per Fehlerbericht
// entdeckt). Es gibt kein SaveStringToUTF8File (Singular) - nur die Plural-Variante für ein
// TArrayOfString, hier mit einer einzigen Zeile (das gesamte JSON-Dokument als ein String).
procedure SaveJsonUtf8(const FileName, Json: String);
var
  Lines: TArrayOfString;
begin
  SetArrayLength(Lines, 1);
  Lines[0] := Json;
  SaveStringsToUTF8FileWithoutBOM(FileName, Lines, False);
end;

#include "HaelpMiAusweise.iss.inc"

// Models.Role: User = 0, Admin = 1 (System.Text.Json serialisiert Enums standardmäßig als
// Zahl, siehe HaelpMi.Core/Storage/JsonFileStore.cs). HaelpMiAdminInstall unterscheidet
// HaelpMi.iss (User-Installer) von HaelpMi-Admin.iss (Admin-Installer, siehe FR-35) -
// beide teilen sich dieses .inc, das #define ist bereits das, was die zwei Installer-
// Typen im Sinne von FR-33/35 tatsächlich unterscheidet.
function GetRoleValue(): String;
begin
#ifdef HaelpMiAdminInstall
  Result := '1';
#else
  Result := '0';
#endif
end;

procedure WriteSettingsJson();
var
  DeviceId, ComputerName, RoomName, RoomNumber, Json, SettingsDir: String;
begin
  DeviceId := GenerateDeviceId();
  ComputerName := ExpandConstant('{computername}'); // FR-36: automatisch aus Windows, nicht editierbar
  RoomName := RoomPage.Values[0];
  RoomNumber := RoomPage.Values[1];

  // Role/CustomerGroupId sind hier nur eine lokale Cache-Kopie (siehe OwnSettings.cs-
  // Kommentar) - verbindlich ist ausschließlich deployment.json (WriteDeploymentJson).
  Json :=
    '{' + #13#10 +
    '  "DeviceId": "' + DeviceId + '",' + #13#10 +
    '  "ComputerName": "' + JsonEscape(ComputerName) + '",' + #13#10 +
    '  "RoomName": "' + JsonEscape(RoomName) + '",' + #13#10 +
    '  "RoomNumber": "' + JsonEscape(RoomNumber) + '",' + #13#10 +
    '  "IncomingSoundId": "ton-1",' + #13#10 +
    '  "Role": ' + GetRoleValue() + ',' + #13#10 +
    '  "CustomerGroupId": "{#CustomerGroupId}",' + #13#10 +
    '  "AppliedConfigVersion": 0,' + #13#10 +
    '  "FirstRunCompleted": true' + #13#10 +
    '}';

  SettingsDir := ExpandConstant('{commonappdata}\HaelpMi');
  ForceDirectories(SettingsDir);
  SaveJsonUtf8(SettingsDir + '\settings.json', Json);
end;

// FR-35/FR-49: die verbindliche Beschreibung DIESES Installer-Builds - anders als
// settings.json (einmalig, geräteindividuell) sind diese Werte compile-time-konstant für
// jeden Installer, den der Install-Creator für einen Kunden erzeugt, und werden daher bei
// JEDEM Lauf (auch Update/Reparatur) neu geschrieben, nicht nur beim ersten Install.
// HaelpMi.Core/Storage/DeploymentInfoStore.Load() bricht ohne diese Datei bewusst ab.
procedure WriteDeploymentJson();
var
  Json: String;
begin
  Json :=
    '{' + #13#10 +
    '  "CustomerGroupId": "{#CustomerGroupId}",' + #13#10 +
    '  "CustomerNumber": {#CustomerNumber},' + #13#10 +
    '  "Role": ' + GetRoleValue() + ',' + #13#10 +
    '  "IsTestInstaller": {#IsTestInstaller},' + #13#10 +
    '  "LicensePublicKeyHex": "{#LicensePublicKeyHex}",' + #13#10 +
    '  "KundenwurzelHex": "' + KundenwurzelHex() + '"' + #13#10 +
    '}';

  // Aktuell nur ASCII-Inhalte (GUID/Zahlen), aber aus Konsistenz mit WriteSettingsJson
  // ebenfalls UTF-8 statt System-ANSI-Codepage - siehe Kommentar dort.
  SaveJsonUtf8(ExpandConstant('{app}\deployment.json'), Json);
end;

// Wer das Dashboard öffnen darf (DashboardAccessGuard). Der Admin-Installer trägt bei jedem Lauf das bestätigte Konto ein;
// der User-Installer hat keine Kontoseite und schreibt die Datei nur, wenn sie fehlt.
procedure WriteInstalledByJson();
var
  Json: String;
begin
#ifdef HaelpMiAdminInstall
  Json :=
    '{' + #13#10 +
    '  "InstallingUserName": "' + JsonEscape(NameOhneDomaene(KontoName)) + '",' + #13#10 +
    '  "InstallingAccount": "' + JsonEscape(KontoName) + '",' + #13#10 +
    '  "InstallingUserSid": "' + KontoSid + '"' + #13#10 +
    '}';
#else
  Json :=
    '{' + #13#10 +
    '  "InstallingUserName": "' + JsonEscape(ExpandConstant('{username}')) + '"' + #13#10 +
    '}';
#endif

  SaveJsonUtf8(ExpandConstant('{app}\installed-by.json'), Json);
end;

// Issue #99: der Installer wird immer manuell per Doppelklick gestartet (bei
// HaelpMiAdminInstall zusätzlich erst nach UAC-Bestätigung, siehe PrivilegesRequired=admin
// in HaelpMi.iss) - ohne diesen Aufruf geht das Wizard-Fenster mitunter hinter dem Explorer
// oder dem UAC-Dialog auf statt sichtbar zu erscheinen. Der Aufruf sitzt bewusst in
// CurPageChanged (erste Seite) statt in InitializeWizard - dort existiert WizardForm zwar
// schon, ist aber noch nicht sichtbar/aktivierbar.
function SetForegroundWindow(hWnd: LongInt): LongBool;
  external 'SetForegroundWindow@user32.dll stdcall';

var
  ForegroundedOnce: Boolean;

procedure InitializeWizard();
begin
  RoomPage := CreateInputQueryPage(wpSelectDir,
    'Raum-Zuordnung', 'Diesem Gerät einen Raum zuordnen',
    'Raumbezeichnung und Raumnummer sind Pflichtangaben (FR-37) - sie werden einmalig bei ' +
    'dieser Installation erfasst. Später lässt sich die Zuordnung nur noch zentral über das ' +
    'Admin-Dashboard ändern.');
  RoomPage.Add('Raumbezeichnung:', False);
  RoomPage.Add('Raumnummer:', False);
#ifdef HaelpMiAdminInstall
  ErzeugeKontoSeite(RoomPage.ID);
#endif
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if not ForegroundedOnce then
  begin
    ForegroundedOnce := True;
    SetForegroundWindow(WizardForm.Handle);
  end;
end;

// Bei Update/Reparatur (settings.json existiert schon) nie erneut fragen - siehe Kommentar
// oben bei WriteSettingsJson.
function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := False;
  if PageID = RoomPage.ID then
    Result := FileExists(ExpandConstant('{commonappdata}\HaelpMi\settings.json'));
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if CurPageID = RoomPage.ID then
  begin
    if Trim(RoomPage.Values[0]) = '' then
    begin
      Log('Pflichtfeld Raumbezeichnung ist leer.');
      SuppressibleMsgBox('Bitte eine Raumbezeichnung eingeben (Pflichtfeld).', mbError, MB_OK, IDOK);
      Result := False;
    end
    else if Trim(RoomPage.Values[1]) = '' then
    begin
      Log('Pflichtfeld Raumnummer ist leer.');
      SuppressibleMsgBox('Bitte eine Raumnummer eingeben (Pflichtfeld).', mbError, MB_OK, IDOK);
      Result := False;
    end;
  end;
#ifdef HaelpMiAdminInstall
  if CurPageID = KontoSeite.ID then
    Result := UebernimmKonto();
#endif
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

// Letzte Prüfung vor dem Kopieren, auch für Angaben aus /LOADINF.
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if not IstFesterOrdner(WizardDirValue()) then
    Result := 'HälpMi wird immer in ' + FesterOrdner() + ' installiert. Bitte den Installer ohne Ordnerangabe starten.'
  else
    Result := PruefeVorhandenenOrdner();
#ifdef HaelpMiAdminInstall
  if (Result = '') and (KontoSid = '') then
    Result := 'Es steht nicht fest, welches Windows-Konto das Dashboard öffnen darf. Bitte den Installer mit /KONTO=Domäne\Name starten.';
#endif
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

// Only reachable with admin rights (PrivilegesRequired=admin in both variants) - this is
// the one piece of installer behavior that genuinely needs elevation; the app itself never
// does (Pflichtenheft: kein Admin). Delete-then-add rather than a "does it exist" check
// first, since netsh's exit code for "rule not found" isn't consistent enough across
// Windows versions to branch on reliably - this way is idempotent regardless.
// HaelpMi.Config.exe öffnet nur in der Admin-Rolle Sockets (Config-Sync, Edit-Lock); der
// User-Installer entfernt deshalb eine von einer früheren Admin-Installation übrige Regel.
// "HälpMi Discovery"/"HälpMi Alarm" sind die Portregeln älterer Versionen.
procedure EnsureFirewallRules();
begin
  EntferneBlockRegeln();
  RunNetsh('advfirewall firewall delete rule name="HälpMi Discovery"');
  RunNetsh('advfirewall firewall delete rule name="HälpMi Alarm"');

  RunNetsh('advfirewall firewall delete rule name="{#AgentFirewallRule}"');
  RunNetsh(ExpandConstant('advfirewall firewall add rule name="{#AgentFirewallRule}" dir=in action=allow profile=any program="{app}\{#MyAgentExeName}"'));

  RunNetsh('advfirewall firewall delete rule name="{#ConfigFirewallRule}"');
#ifdef HaelpMiAdminInstall
  RunNetsh(ExpandConstant('advfirewall firewall add rule name="{#ConfigFirewallRule}" dir=in action=allow profile=any program="{app}\{#MyConfigExeName}"'));
#endif
end;

var
  InstallationsdateienGeschrieben: Boolean;

// Schreibt bei jedem Lauf eine Setup-Log-Zeile je Datei, damit die Reihenfolge zum ersten [Run]-Start nachprüfbar ist.
// settings.json nur beim ersten Mal, deployment.json bei jedem Lauf; installed-by.json siehe WriteInstalledByJson.
procedure SchreibeInstallationsdateien();
begin
  if not FileExists(ExpandConstant('{commonappdata}\HaelpMi\settings.json')) then
  begin
    WriteSettingsJson();
    Log('Installationsdatei geschrieben: settings.json');
  end
  else
    Log('Installationsdatei vorhanden, unverändert: settings.json');

#ifdef HaelpMiAdminInstall
  EntferneAlteVerknuepfung();
  WriteInstalledByJson();
  Log('Installationsdatei geschrieben: installed-by.json');
#else
  if not FileExists(ExpandConstant('{app}\installed-by.json')) then
  begin
    WriteInstalledByJson();
    Log('Installationsdatei geschrieben: installed-by.json');
  end
  else
    Log('Installationsdatei vorhanden, unverändert: installed-by.json');
#endif

  WriteDeploymentJson();
  Log('Installationsdatei geschrieben: deployment.json');
  InstallationsdateienGeschrieben := True;
end;

// BeforeInstall des ersten [Run]-Eintrags, siehe Kommentar dort.
procedure BereiteErstenStartVor();
begin
  SchreibeInstallationsdateien();
  EnsureFirewallRules();
  SetzeOrdnerrechte();
  RichteAusweiseEin();
end;

// Update must stop the running Agent before overwriting its files, and the [Run]
// section above starts it again afterwards (Pflichtenheft 5.8). The device list lives
// under %ProgramData%\HaelpMi, entirely outside {app}, so nothing here can touch it -
// that is what actually keeps it intact across an update, not any special-case code.
//
// Entdeckt 04.08.2026: Agent war hier nicht das einzige, was seine eigenen Dateien
// gesperrt hält. HaelpMi.Config.exe (falls das Dashboard/Konfigurationsfenster gerade
// offen ist) hält seine Dateien - inklusive gemeinsam genutzter DLLs wie
// PresentationNative_cor3.dll - ebenfalls gesperrt, solange es läuft. Ohne das hier
// zeigt [Files] beim Kopieren einen "Datei kann nicht ersetzt werden"-Dialog, den ein
// Installer nie zeigen sollte - alles, was die eigenen Dateien sperren könnte, muss VOR
// [Files] beendet sein, nicht erst im [Run]-Abschnitt danach.
//
// Nutzerwunsch 20.08.2026: der frühere dritte Punkt hier (Windows-Dienst
// HaelpMiUpdateService stoppen) ist entfallen - dieser Branch installiert/startet den
// Dienst gar nicht mehr (siehe [Run] oben), es gibt also nichts mehr zu stoppen.
procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
begin
  if CurStep = ssInstall then
  begin
    Exec('taskkill.exe', '/IM {#MyAgentExeName} /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('taskkill.exe', '/IM {#MyConfigExeName} /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec('taskkill.exe', '/IM {#MyNotifyExeName} /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Sleep(500);
  end;

  // Rückfallebene, falls Inno die [Run]-Einträge nicht ausgeführt hat (z. B. bei nötigem Neustart): ohne die
  // Dateien bräche der Agent beim nächsten Start mit „Installation unvollständig“ ab.
  if (CurStep = ssPostInstall) and not InstallationsdateienGeschrieben then
  begin
    Log('Installationsdateien nicht vor einem [Run]-Start geschrieben, jetzt nachgeholt');
    SchreibeInstallationsdateien();
    SetzeOrdnerrechte();
    RichteAusweiseEin();
  end;

  // Noch einmal für die Dateien, die seit dem ersten Mal entstanden sind (Ausweise, Deinstallationsprogramm).
  if CurStep = ssPostInstall then
    SetzeOrdnerrechte();
end;

#include "HaelpMiDeinstallation.iss.inc"
