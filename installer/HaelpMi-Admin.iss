; HälpMi installer (Inno Setup) - Admin-Installer (FR-35): schreibt Role=Admin in
; deployment.json (HaelpMiCommon.iss.inc/GetRoleValue) und legt neben der Firewall-
; Programmregel für den Agent auch eine für HaelpMi.Config.exe an, weil das Dashboard
; selbst Sockets öffnet (EnsureFirewallRules).
;
; Bewusst eine ZWEITE, separate Installer-Datei statt eines Assistenten-Schrittes im
; User-Installer: das Elevation-/Rollen-Bedürfnis ist damit schon am Dateinamen sichtbar,
; nicht erst mitten im Setup-Assistenten.
;
; Beide Varianten teilen AppId, Installationswurzel ({autopf}) und Registry-Hive (HKLM,
; siehe HaelpMiCommon.iss.inc) - den jeweils anderen Installer auf demselben Gerät später
; auszuführen wird von Inno als Update/Reparatur desselben Produkts erkannt (FR-28) und
; schreibt dabei deployment.json (nicht aber die bereits vorhandene settings.json) neu -
; das ist der unterstützte Weg, die Rolle eines bereits installierten Geräts nachträglich
; zu wechseln, kein Fehlerfall.
;
; Build/Payload identisch zu HaelpMi.iss - siehe dortige Kommentare bzw.
; docs/handbuch/entwickler-bauen-und-installieren.md.

#define HaelpMiAdminInstall
#include "HaelpMiCommon.iss.inc"

[Setup]
AppId={#MyAppId}
AppName={#MyAppName} (Admin-Installation)
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\HaelpMi
; Fester Ordner: Außerhalb von „Programme“ könnten normale Nutzer oft Programme und Kundenwurzel austauschen. /DIR und
; Bestand an anderem Ort behandelt PruefeInstallationsordner.
DisableDirPage=yes
UsePreviousAppDir=no
; Der Installer schreibt erhöht in Ordner, die normale Nutzer ändern dürfen; untergeschobene Umleitungen darf er nicht verfolgen.
RedirectionGuard=yes
DefaultGroupName=HälpMi
DisableProgramGroupPage=yes
OutputBaseFilename=HaelpMi-Setup-Admin-{#MyAppVersion}
OutputDir=Output
Compression=lzma
SolidCompression=yes
ArchitecturesInstallIn64BitMode=x64compatible
; Braucht Adminrechte/UAC-Prompt - ausschließlich für die Firewall-Regeln (siehe [Code]
; unten). Der Agent selbst läuft weiterhin ganz normal ohne Admin/SYSTEM (5.3/5.7).
PrivilegesRequired=admin
UninstallDisplayIcon={app}\{#MyAgentExeName}
SetupIconFile=..\design\icons\haelpmi_icon.ico
; Setup-Log immer schreiben (%TEMP%\Setup Log JJJJ-MM-TT #NNN.txt), nicht nur mit /LOG: bricht eine
; stille Installation mit /SUPPRESSMSGBOXES ab, steht der Grund sonst nirgends.
SetupLogging=yes
; Siehe HaelpMi.iss für die ausführliche Begründung - identisches Vorgehen hier.
CloseApplications=no
; Password und Encryption stehen in HaelpMiBaudaten.iss.inc.
