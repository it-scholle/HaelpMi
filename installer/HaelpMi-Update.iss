; HälpMi Update-Installer (Auto-Update, Plan „Auto-Update und Absicherung für 1.0“, Abschnitt C).
;
; Kundenneutral: Ein Paket pro Version für alle Kunden und beide Rollen. Er aktualisiert nur eine vorhandene Installation
; und lässt Rolle, Kundengruppe, Geräte-ID, Lizenz, Ausweise, Schlüssel und Einstellungen unverändert. Dazu schreibt er
; nichts nach %ProgramData%\HaelpMi, nichts in den Schlüsselspeicher und keine der Dateien deployment.json, installed-by.json
; und ausweise.json. Er enthält weder Beitrittsschlüssel noch Passwort.
;
; Gestartet wird er später still vom Update-Dienst als SYSTEM (Arbeitspaket 6), nie vom Agent. Als SYSTEM laufen [Run]-Einträge in
; Sitzung 0, persönliche Ordner wie {userprograms} zeigen auf das Profil von SYSTEM (docs/plan/ap0-machbarkeit.md, U1–U13).
; Deshalb gibt es hier weder [Run] noch [Icons]: Den Agent startet und die Autostart-Aufgabe richtet der Helfer des Dienstes ein.
;
; Die Deinstallation: Jede Installation über eine vorhandene ersetzt deren Deinstallations-Code. Der Code kommt darum wie bei
; Admin- und User-Installer aus HaelpMiDeinstallation.iss.inc; sonst bliebe nach einer späteren Deinstallation einiges zurück.
;
; Bauen (Nutzlast wie bei den anderen Installern in installer\payload, siehe HaelpMi.iss):
;   ISCC.exe installer\HaelpMi-Update.iss
; Ergebnis: Output\HaelpMi-Update-<Version>.exe. Erst der Install-Creator macht daraus ein Update-Paket: Er signiert das Manifest
; (docs/wissen/update-paket.md).

#include "HaelpMiKonstanten.iss.inc"

; Nur für den CI-Lauf, der ein Update über eine installierte Version prüft (ci/installer-lebenszyklus.ps1). Ein Paket mit dieser
; Angabe stimmt nicht mit der Version im Manifest überein und würde vom Dienst abgelehnt.
#ifdef TestVersion
  #undef MyAppVersion
  #define MyAppVersion TestVersion
#endif

; Erst ab 6.7 gibt es RedirectionGuard.
#if Ver < EncodeVer(6, 7, 0)
  #error Inno Setup 6.7 oder neuer ist nötig. Bitte Inno Setup aktualisieren.
#endif

[Setup]
AppId={#MyAppId}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
; Der Name unter „Installierte Apps“ bleibt wie ihn die Installation vergeben hat (Admin-Installer: mit Zusatz).
UninstallDisplayName={code:AnzeigeName}
DefaultDirName={autopf}\HaelpMi
DisableDirPage=yes
UsePreviousAppDir=no
; Wie bei den anderen Installern: Der Installer schreibt erhöht in Ordner, die normale Nutzer ändern dürfen.
RedirectionGuard=yes
DefaultGroupName=HälpMi
DisableProgramGroupPage=yes
OutputBaseFilename=HaelpMi-Update-{#MyAppVersion}
OutputDir=Output
Compression=lzma
SolidCompression=yes
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
UninstallDisplayIcon={app}\{#MyAgentExeName}
SetupIconFile=..\design\icons\haelpmi_icon.ico
SetupLogging=yes
CloseApplications=no
; Es gibt nichts zu entscheiden: kein Willkommen, keine Bereitschaftsseite, keine Abschlussseite.
DisableWelcomePage=yes
DisableReadyPage=yes
DisableFinishedPage=yes

[Languages]
Name: "german"; MessagesFile: "compiler:Languages\German.isl"

[Files]
Source: "payload\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
; Lizenztexte Dritter (MIT/BSD/Apache verlangen sie in jeder ausgelieferten Kopie, #396). Quelle liegt im Repo, nicht in der Nutzlast.
Source: "..\THIRD-PARTY-NOTICES"; DestDir: "{app}\Lizenzen"; DestName: "THIRD-PARTY-NOTICES.txt"; Flags: ignoreversion
Source: "lizenzen\THIRD-PARTY-NOTICES-dotnet.txt"; DestDir: "{app}\Lizenzen"; Flags: ignoreversion

[Registry]
; Wie in HaelpMiCommon.iss.inc: Installer bis 0.46.1 lesen die Version unter einem Schlüssel mit doppelter Klammer.
Root: HKLM; Subkey: "Software\Microsoft\Windows\CurrentVersion\Uninstall\{#AltstandAppId}_is1"; ValueType: string; ValueName: "DisplayVersion"; ValueData: "{#MyAppVersion}"; Flags: uninsdeletekey

[Code]
#include "HaelpMiGemeinsam.iss.inc"

var
  BisherigerName: String;

// Inno schreibt den Eintrag unter „Installierte Apps“ erst beim Installieren und überschreibt dabei den alten; deshalb wird der
// bisherige Name schon in InitializeSetup gemerkt.
function AnzeigeName(Param: String): String;
begin
  Result := BisherigerName;
  if Result = '' then
    Result := '{#MyAppName}';
end;

procedure Abbruch(const Grund: String);
begin
  Log('Abbruch: ' + Grund);
  SuppressibleMsgBox(Grund, mbError, MB_OK, IDOK);
end;

// Nur eine vorhandene Installation, nur auf eine neuere Version. Die Prüfung des Dienstes (Signatur, Freigabe, Version) geht voraus;
// das hier ist die zweite Linie, falls jemand den Installer von Hand startet.
function InitializeSetup(): Boolean;
var
  Installiert: String;
begin
  Result := False;
  if not RegQueryStringValue(HKLM, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{#MyAppGuid}_is1', 'DisplayName', BisherigerName) then
    BisherigerName := '';
  Installiert := GetInstalledVersion();
  if Installiert = '' then
    Abbruch('HälpMi ist auf diesem PC nicht installiert. Das Update aktualisiert nur eine vorhandene Installation. Bitte den Installer von HälpMi verwenden.')
  else if CompareDottedVersion(Installiert, '{#MyAppVersion}') >= 0 then
    Abbruch('Auf diesem PC ist schon HälpMi ' + Installiert + ' installiert. Das Update ' + '{#MyAppVersion}' + ' ist nicht neuer und wird nicht installiert.')
  else if not FileExists(FesterOrdner() + '\deployment.json') then
    Abbruch('Die Installation in ' + FesterOrdner() + ' ist unvollständig (deployment.json fehlt). Bitte HälpMi mit dem Installer neu installieren.')
  else
    Result := PruefeInstallationsordner();
end;

// Letzte Prüfung vor dem Kopieren, auch für Angaben aus /LOADINF.
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  if not IstFesterOrdner(WizardDirValue()) then
    Result := 'HälpMi wird immer in ' + FesterOrdner() + ' installiert. Bitte den Installer ohne Ordnerangabe starten.'
  else
    Result := PruefeVorhandenenOrdner();
end;

// Prozesse beenden, die ihre Dateien sperren (wie HaelpMiCommon.iss.inc). Danach die Regeln: Der Programmpfad bleibt gleich, die
// Programmregel wird trotzdem erneuert, damit eine nach einer abgebrochenen Abfrage entstandene Block-Regel nicht gewinnt.
procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
begin
  if CurStep = ssInstall then
  begin
    RunSystemTool('taskkill.exe', '/IM {#MyAgentExeName} /F', 'taskkill {#MyAgentExeName}');
    RunSystemTool('taskkill.exe', '/IM {#MyConfigExeName} /F', 'taskkill {#MyConfigExeName}');
    RunSystemTool('taskkill.exe', '/IM {#MyNotifyExeName} /F', 'taskkill {#MyNotifyExeName}');
    Sleep(500);
  end;

  if CurStep = ssPostInstall then
  begin
    ErneuereAgentRegel();
    SetzeOrdnerrechte();
  end;
end;

#include "HaelpMiDeinstallation.iss.inc"
