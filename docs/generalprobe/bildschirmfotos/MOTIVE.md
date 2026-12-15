# Bildschirmfotos HälpMi (Generalprobe) – Zuordnung

**Nicht mergen, nur Abholung durch Lio.** Dieser Branch (`docs/screenshots-lio`) dient nur der Übergabe.

Testumgebung: Rechner HAELPMI-E2E-A (Rolle Admin, Raum Empfang 101), HAELPMI-E2E-B (User, Bürgerbüro 1, 102), HAELPMI-E2E-C (User, Besprechung, 103); Benutzer `hmtest`. Alarm-Profil „Hilfe am Empfang“, Anzeigetext „Bitte Hilfe am Empfang“. Rechnername und Benutzer bleiben bewusst unverändert (keine Retusche). Alle Daten sind neutrale Testdaten.

| Datei | Motiv | Rolle / Gerät | Größe (px) |
|---|---|---|---|
| 01-alarmfenster-empfaenger | Alarmfenster beim Empfänger, 0 Personen unterwegs | Empfänger (Aufnahme auf B) | 460 x 301 |
| 02a-absender-alarm-laeuft | Absender: „Alarm wird gesendet“, Empfangen 2 von 2 | Admin/Absender (A) | 300 x 116 |
| 02b-absender-erste-rueckmeldung | Absender: Rückmeldungen „Auf dem Weg“ | Admin/Absender (A) | 300 x 176 |
| 02c-absender-alarm-beendet | Absender: „Alarm beendet“ | Admin/Absender (A) | 300 x 176 |
| 03-nach-bin-unterwegs | Alarmfenster nach „Bin unterwegs“, 2 Personen unterwegs, Schließen möglich | Empfänger | 460 x 301 |
| 03a-nach-bin-unterwegs-eine-rueckmeldung | Alarmfenster, 1 Person unterwegs, noch 1 bis schließbar | Empfänger | 460 x 301 |
| 04-tray-menue-admin | Tray-Menü mit „Dashboard öffnen“ | Admin (A) | 429 x 217 |
| 04-tray-menue-mitarbeiter | Tray-Menü ohne Dashboard | User (B) | 429 x 195 |
| 05-konfigurieren-mitarbeiter | Einstellungsfenster „HälpMi konfigurieren“ | User (B) | 1296 x 768 |
| 06-admin-dashboard | Admin-Dashboard, Reiter Alarm-Profile | Admin (A) | 1296 x 768 |
| 06b-admin-dashboard-geraete | Admin-Dashboard, Reiter Geräte / Lizenz | Admin (A) | 1296 x 768 |

## Mängel und Hinweise (ehrlich)

- Es sind 11 Bilder, nicht 13 (im Ordner `bildschirmfotos-final` liegen 11 PNG).
- Feste Fensterbreiten: die kleinen Fenster (Absender-Toast 300 px, Alarmfenster 460 px, Tray-Menü 429 px) sind feste, schmale Ausschnitte; Dashboard und Einstellungen sind volle Fenster (1296 x 768) mit viel leerer Fläche.
- 02b und 02c sind bitgleich (derselbe Zustand „Alarm beendet“ mit Liste „Auf dem Weg“); 02b zeigt also nicht den Zwischenstand.
- 02c (und 02b): der „Abbrechen“-Knopf scheint abgedunkelt durch und der Rand wirkt durchscheinend (Toast mit Transparenz über dem Hintergrund).
- Der Admin-Name „Empfang (101)“ nennt in 01/03/03a den Absender „HAELPMI-E2E-A - hmtest“.
- Die Dashboard-Fußzeile in 05/06/06b zeigt Version v0.48.55 (Stand der Aufnahme), nicht 0.48.56.
- Im Reiter Alarm-Profile (06) sind die unteren Empfängerlisten leer (kein Sender gewählt).
- Tray-Menü 04: Aufnahme mit Windows-11-Hintergrund und Uhr (15.12.2026).
