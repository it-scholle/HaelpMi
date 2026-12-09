; Namen, Kennungen und Versionsangaben, die Admin-, User- und Update-Installer teilen. Die Erläuterungen zur AppId stehen
; in HaelpMiCommon.iss.inc.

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

; Update-Dienst (docs/wissen/update-dienst.md). Die Namen müssen zu UpdateServicePaths.cs passen; ein Test vergleicht sie.
#define UpdateServiceName "HaelpMiUpdateService"
#define UpdateServiceExeName "HaelpMi.UpdateService.exe"
#define UpdateServiceDisplayName "HaelpMi Update-Dienst"
#define UpdateDataFolderName "HaelpMi-Update"
#define UpdateResumeTaskName "HaelpMiUpdateResume"
