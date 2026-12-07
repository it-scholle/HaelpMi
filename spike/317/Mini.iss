; Wegwerf-Installer: prüft RedirectionGuard, Konto und Sitzung, in denen Setup und [Run] laufen.
; ISCC /DGuard=yes|no. Laufparameter: /ordner=<Unterordner in ProgramData\Spike317> /aus=<Dateipräfix> /probe=<Probe317.exe>
#ifndef Guard
  #error /DGuard=yes oder /DGuard=no angeben
#endif

[Setup]
AppId=HaelpMiSpike317
AppName=HaelpMi Spike 317
AppVersion=1.0
DefaultDirName={commonpf64}\Spike317Mini
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
Uninstallable=no
CreateAppDir=no
SetupLogging=yes
CloseApplications=no
RedirectionGuard={#Guard}

[Files]
Source: "marke.txt"; DestDir: "{commonappdata}\Spike317\{param:ordner}"; Flags: ignoreversion

[Run]
Filename: "{param:probe}"; Parameters: "--nach ""{param:aus}-run.json"" wer"; Flags: runhidden
Filename: "{param:probe}"; Parameters: "--nach ""{param:aus}-original.json"" wer"; Flags: runhidden runasoriginaluser

[Code]
function InitializeSetup(): Boolean;
begin
  Log('Spike:username=' + ExpandConstant('{username}'));
  Log('Spike:userprograms=' + ExpandConstant('{userprograms}'));
  Log('Spike:tmp=' + ExpandConstant('{tmp}'));
  Result := True;
end;
