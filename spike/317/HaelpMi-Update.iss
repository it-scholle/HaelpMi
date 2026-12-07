; Prototyp des kundenneutralen Update-Installers: gleiche AppId und Nutzlast wie das Produkt, fasst
; %ProgramData%\HaelpMi, deployment.json und installed-by.json nicht an, startet keinen Agent.
; Nicht für Auslieferung. ISCC /DPayload=<Ordner mit der Nutzlast> [/DDeinstallationsCode=<Datei>]
; DeinstallationsCode: Uninstall-Teil aus HaelpMiCommon.iss.inc (schneidet bauen.ps1 aus). Ohne ihn ersetzt das
; Update den Deinstallations-Code des Produkts durch einen leeren (Gegenprobe).
#define MyAppVersion "99.0.0"
#define MyAgentExeName "HaelpMi.Agent.exe"
#define MyConfigExeName "HaelpMi.Config.exe"
#define MyNotifyExeName "HaelpMi.Notify.exe"
#define AppGuid "{4B6C0A6E-6D9C-4A2E-8C7E-2E7B7E1A5F3D}"

[Setup]
AppId={{#AppGuid}
AppName=HälpMi
AppVersion={#MyAppVersion}
DefaultDirName={commonpf64}\HaelpMi
DisableDirPage=yes
DisableProgramGroupPage=yes
Compression=lzma
SolidCompression=yes
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
SetupLogging=yes
CloseApplications=no
RedirectionGuard=yes

[Languages]
Name: "german"; MessagesFile: "compiler:Languages\German.isl"

[Files]
Source: "{#Payload}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Code]
function InitializeSetup(): Boolean;
begin
  Result := RegKeyExists(HKLM, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{#AppGuid}_is1');
  if not Result then
    Log('Abbruch: keine vorhandene Installation');
end;

// Wie CurStepChanged und EnsureFirewallRules im Produkt-Installer, damit die gemessene Zeit vergleichbar ist.
procedure CurStepChanged(CurStep: TSetupStep);
var
  Code: Integer;
begin
  if CurStep = ssInstall then
  begin
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/IM HaelpMi.Agent.exe /F', ExpandConstant('{sys}'), SW_HIDE, ewWaitUntilTerminated, Code);
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/IM HaelpMi.Config.exe /F', ExpandConstant('{sys}'), SW_HIDE, ewWaitUntilTerminated, Code);
    Sleep(500);
  end;
  if CurStep = ssPostInstall then
  begin
    Log('Spike: Firewall-Schritt beginnt');
    Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
      '-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command "Get-NetFirewallRule -PolicyStore PersistentStore | Where-Object { $_.Direction -eq ''Inbound'' -and $_.Action -eq ''Block'' } | Get-NetFirewallApplicationFilter | Out-Null"',
      ExpandConstant('{sys}'), SW_HIDE, ewWaitUntilTerminated, Code);
    Exec(ExpandConstant('{sys}\netsh.exe'), 'advfirewall firewall delete rule name="HälpMi Agent"', ExpandConstant('{sys}'), SW_HIDE, ewWaitUntilTerminated, Code);
    Exec(ExpandConstant('{sys}\netsh.exe'), ExpandConstant('advfirewall firewall add rule name="HälpMi Agent" dir=in action=allow profile=any program="{app}\HaelpMi.Agent.exe"'), ExpandConstant('{sys}'), SW_HIDE, ewWaitUntilTerminated, Code);
    Log(Format('Spike: Firewall-Schritt beendet, Rückgabecode %d', [Code]));
  end;
end;

#ifdef DeinstallationsCode
  #include DeinstallationsCode
#endif
