# Bildschirmfotos HälpMi (Generalprobe) – Zuordnung

**Nicht mergen, nur Abholung durch Lio.** Dieser Branch (`docs/screenshots-lio-abholung`) dient nur der Übergabe.

Quelle: E2E-Foto-Lauf 49833011970 (Branch `docs/screenshots-lio`, Filter Basis|Vertrauen|Screenshots, a,b,c), Artefakte `e2e-a` und `e2e-b`. Aufnahmetag 16.12.2026, Programmstand v0.48.55.

Testumgebung: HAELPMI-E2E-A (Rolle Admin, Raum Empfang 101), HAELPMI-E2E-B (User, Bürgerbüro 1, 102), HAELPMI-E2E-C (User, Besprechung, 103); Benutzer `hmtest`. Alarm-Profil „Hilfe am Empfang“, Anzeigetext „Bitte Hilfe am Empfang“. Nur neutrale Testdaten, keine Retusche. Die Vollbildaufnahmen (1280 x 800) aus dem Lauf sind nicht übernommen.

| Datei | Motiv | Rolle / Gerät | Größe (px) |
|---|---|---|---|
| 01-alarmfenster-empfaenger | Alarmfenster beim Empfänger, 0 Personen unterwegs, „noch 2 bis schließbar“ | Empfänger (B) | 460 x 301 |
| 02a-absender-alarm-laeuft | Absender: „Alarm wird gesendet“, Empfangen 2 von 2 | Admin/Absender (A) | 300 x 116 |
| 02b-absender-erste-rueckmeldung | Absender: erste Rückmeldung (Bürgerbüro 1 auf dem Weg) | Admin/Absender (A) | 300 x 159 |
| 02c-absender-alarm-beendet | Absender: „Alarm beendet“, beide auf dem Weg | Admin/Absender (A) | 300 x 176 |
| 03-nach-bin-unterwegs | Alarmfenster nach „Bin unterwegs“, 2 Personen unterwegs, Schließen möglich | Empfänger (B) | 460 x 301 |
| 03a-nach-bin-unterwegs-eine-rueckmeldung | Alarmfenster, 1 Person unterwegs, „noch 1 bis schließbar“ | Empfänger (B) | 460 x 301 |
| 03c-nach-abbruch-0-unterwegs | Empfänger-Popup nach Abbruch durch den Absender: 0 unterwegs, Fenster schließbar | Empfänger (B) | 460 x 301 |
| 04-tray-menue-admin | Tray-Menü mit „Dashboard öffnen“ | Admin (A) | 429 x 217 |
| 04-tray-menue-mitarbeiter | Tray-Menü ohne Dashboard | User (B) | 429 x 195 |
| 05-konfigurieren-mitarbeiter | Einstellungsfenster „HälpMi konfigurieren“ | User (B) | 1296 x 768 |
| 06-admin-dashboard | Admin-Dashboard, Reiter Alarm-Profile, noch kein Sender gewählt | Admin (A) | 1296 x 768 |
| 06b-admin-dashboard-geraete | Admin-Dashboard, Reiter Geräte / Lizenz (3 Geräte) | Admin (A) | 1296 x 768 |
| 06c-dashboard-sender-empfaenger | Admin-Dashboard, Sender Empfang gewählt, alle drei Empfänger zugeordnet | Admin (A) | 1296 x 768 |

## Mängel und Hinweise (ehrlich)

- 06c: Die Überschrift sagt „grün = zugeordnet“, im Bild sind die Empfänger aber nicht grün hinterlegt, nur fett gedruckt; sichtbar ist allein die hellblaue Auswahl „Empfang (101)“ bei den Räumen. Das Bild belegt die Zuordnung also nur über die gefüllten Listen, nicht über Farbe.
- 03c: Der Abbruch ist dem Bild nicht anzusehen (Text lautet wie bei „alle haben geantwortet“: „0 Person(en) sind unterwegs – Fenster kann jetzt geschlossen werden“); beide Knöpfe aktiv.
- 02c: Der „Abbrechen“-Knopf ist ausgegraut und der Rand wirkt durchscheinend (Toast mit Transparenz über dem Desktop-Hintergrund).
- 02a–02c: Der Hintergrund hinter den Toasts ist der Windows-11-Standard-Hintergrund und schimmert durch.
- Rechnername (HAELPMI-E2E-x) und Benutzer `hmtest` stehen bewusst unverändert in den Bildern (01, 03, 03a, 03c, 02b, 02c, 05, 06b).
- Feste Fenstergrößen: die kleinen Fenster (Toast 300 px, Alarmfenster 460 px, Tray-Menü 429 px) sind schmale Ausschnitte; Dashboard und Einstellungen sind volle Fenster (1296 x 768), im Bild 05 und 06b mit viel leerer Fläche; unten ist die Fußzeile am Rand angeschnitten.
- Fußzeile in 05/06/06b/06c zeigt v0.48.55, nicht den aktuellen develop-Stand (v0.48.62).
- 06: Empfängerlisten unten leer (kein Sender gewählt) – für die Zuordnung 06c verwenden.
- 04: Aufnahme mit Windows-11-Hintergrund, Uhr (16.12.2026) und weiteren Tray-Symbolen.
- 05: Für dieses Gerät ist kein Alarm-Profil als Sender eingerichtet (User-Gerät), daher leere Felder „Tastenkürzel/Empfänger“.
