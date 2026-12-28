# 0006 – Getrennte Schlüssel und Aufbewahrung des Update-Schlüssels

- Datum: 2026-08-13 (Vaultwarden), 2026-08-17 (Admin-Rollen-Signatur, nur Legacy)
- Status: angenommen; Schlüsselliste, Installer-Passwort und Ablage der Beitrittsschlüssel ergänzt durch 0012 (2026-12-07)
- Entschieden von: Repo-Owner

## Kontext
Lizenz, Programm-Updates und Installer brauchen unterschiedliche Vertrauensanker. Ein privater
Schlüssel als Klartextdatei auf einer Build-Maschine ist ein vermeidbares Risiko.

## Entscheidung
- Getrennte Schlüssel: Lizenzsignatur, Update-Signatur, optionales Installer-Passwort, später
  Admin-Rollen-Signatur pro Kunden-Gruppe. Nie verwechseln oder zusammenlegen; nur öffentliche
  Schlüssel ins Repo bzw. in die Binary.
- Der private Update-Schlüssel liegt verschlüsselt in Vaultwarden. Der Install-Creator holt ihn per
  Bitwarden-CLI (Master-Passwort einmal pro Programmstart), hält ihn nur im Arbeitsspeicher und
  schreibt ihn nie auf die Platte. Der manuelle Weg über `HaelpMi.UpdateSigner` bleibt Fallback.
- Legacy: Die Admin-Rollen-Signatur machte `Role.Admin` in Boot-Calls nachprüfbar; Bestandsgeräte
  bekamen den Schlüssel per Trust-on-First-Use über einen verschlüsselten P2P-Kanal. Im aktuellen
  Stand nicht vorhanden.

## Folgen
- Seit 1.0 (0012) ergibt sich die Rolle aus dem Geräteausweis; der Admin-Schlüssel gehört je Kundengruppe dem bestätigten Windows-Konto. Die Rolle in Boot-Calls und im Lizenzkontingent bleibt bis 1.1 eine Selbstauskunft, die nur der Anzeige dient.
