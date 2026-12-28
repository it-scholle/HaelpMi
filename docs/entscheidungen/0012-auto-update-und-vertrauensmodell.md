# 0012 – Auto-Update und Vertrauensmodell für 1.0

- Datum: 2026-12-07
- Status: angenommen; ersetzt 0003 teilweise, ergänzt 0002, 0006 und 0011
- Entschieden von: Repo-Owner. Regeländerung vom Repo-Owner am 07.12.2026 angenommen (Vorgang v-bf37c0348d0f, Wahl A).

## Kontext
Künftig soll nur noch ein Admin-Gerät von Hand aktualisiert werden. Konfiguration, Deaktivierung und
Alarme tragen heute keine Signatur, und die vorhandene Update-Pipeline ist inaktiv und so nicht einsetzbar.
Analyse, Alternativen und Arbeitspakete: `docs/plan/sicherheit-update-1.0.md`.

## Entscheidung
1. **Umfang 1.0 (Wahl A):** Update-Hintergrundprozess (AP 0–3, 5–9) und signierte Konfiguration mit
   Deaktivierung (#15, AP 4). Signierte Alarme (AP 10, 11) folgen in 1.1, Verschlüsselung (#14, AP 13) in 1.2.
2. **Installation (Wahl A):** stiller Update-Installer mit Selbsttest und automatischem Rückweg statt
   Dateitausch mit paralleler Testinstanz.
3. **Admin-Geräte (Wahl A):** Admin-Installer mit Pflichtpasswort. Wer Datei und Passwort hat, wird Admin.

Damit geändert in `AGENTS.md` Teil B:

- Programm-Updates über den Update-Installer statt über die Swap-Pipeline
- Verteilung in 1.0 nur durch Admin-Geräte
- Admin-Signatur je Kundengruppe mit ECDSA P-256 statt Ed25519
- Schlüsselliste um Reserve-, Beitritts-, Geräte- und Admin-Schlüssel ergänzt
- Installer-Passwort für den Admin-Installer verpflichtend
- Audit-Ereignisse: Freigabe, Stopp, Installation, Rückweg, Sperre, abgelehnte Signatur

Als direkte Folge des beschlossenen Plans zusätzlich angepasst (Festlegung der Projektleitung vom 2026-12-07 auf
Grundlage desselben Vorgangs):

- Geheime Beitrittsschlüssel dürfen in den kundenspezifischen Installern liegen, nie im Repo und nie in
  Programmdateien oder Update-Paketen für alle Kunden. Der Beitrittsschlüssel Admin liegt außer in
  Vaultwarden nur im passwortverschlüsselten Admin-Installer. Der bei der Installation
  entpackte Schlüssel wird danach vom PC entfernt; der User-Installer auf dem Admin-PC behält seinen.
- Die Rolle ergibt sich aus dem Geräteausweis statt aus Lizenz- oder Konfigurationsdatei. Der Admin-Schlüssel ist
  an das bestätigte Windows-Konto (SID) gebunden.
- Freigabe: zuerst nur für den eigenen PC, nach dessen Selbsttest einmal für alle Geräte; nach einer Sperre
  (neue Epoche) wird die laufende Freigabe neu signiert.

## Folgen
- Beim Update ist ein PC geschätzt 10–40 s nicht alarmbereit. Deshalb nie alle Geräte gleichzeitig und nie
  während eines laufenden Alarms.
- Einmalig muss 1.0 von Hand auf alle PCs; danach genügt das Admin-Gerät.
- Bis AP 12 (1.1) kann niemand verlorene Admin-PCs oder bekannt gewordene Beitrittsschlüssel sperren. Die Geräte
  verstehen Sperren aber schon ab 1.0.
- Ergänzt 0011: Beitrittsschlüssel und Installer-Passwort liegen beim Bauen als kurzlebige Datei vor, nur für die
  Dauer des Kompilierens. Sie werden danach gelöscht, auch bei Abbruch.
- Gefälschte Alarme bleiben bis 1.1 möglich, Mitlesen bis 1.2.
- 1.0 verschiebt sich auf geschätzt fünf bis sieben Wochen nach Freigabe.
- Bis zur Umsetzung gilt der heutige Stand: Updates von Hand, Admin-Rolle als Selbstauskunft.
