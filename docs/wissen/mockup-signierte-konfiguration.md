# Entwurf der Oberfläche: Einstellungen bestätigen und Geräte freigeben (AP 4)

**Status: zur Abnahme durch Hannes (überarbeitet nach dem Persona-Test vom 08.12.2026).** Das Ticket #321 verlangt, dass die Oberfläche vorher
als Mockup abgenommen wird. Gebaut ist bisher nur die Logik; die Fenster unten werden erst nach „Hannes hat freigegeben“ umgesetzt.
Alle Bausteine kommen aus dem Design-System (`design/KATALOG.md`), nichts davon wird neu gestaltet.

## Regeln für alle Texte (gelten für jedes Fenster unten)

- **Laiensprache.** Was ein Amtsleiter ohne IT-Kenntnisse sieht, enthält keine Fachwörter. Statt „Konfiguration“ steht „Einstellungen
  (Gruppen, Alarm-Profile, Geräte)“; statt „beglaubigen“, „unterschreiben“, „Signatur“ steht „bestätigen“ oder „freigeben“; statt
  „Schlüssel“ steht „Freigabe“.
- **Auswirkung auf den Alarm zuerst.** Jede Meldung und jeder Hinweis über der Geräteliste sagt im ersten Satz, ob der Alarm weiter
  funktioniert.
- **Technik nur hinter „Technische Details (für die IT)“.** Das ist ein einklappbarer Bereich, standardmäßig zu. Dort stehen
  Fingerabdruck, Admin-Installer, Windows-Konto, Größen und Versionsnummern.
- **Nie nur Farbe.** Zustände haben Symbol und Text (✔ bestätigt, ! offen, ✖ Achtung). Die Symbole bekommen einen Screenreader-Namen
  („bestätigt“, „noch nicht bestätigt“, „Gerät hat sich verändert“). Alles ist per Tastatur bedienbar; der Fokus startet im Fenster auf
  dem sicheren Knopf (nie auf „Alle bestätigen“ oder „Stimmt – speichern“).
- **Fingerabdrücke** stehen in Gruppen zu 4 Zeichen (`3F9A 07C1 B2D4 …`), sind markier- und kopierbar und haben einen Knopf „Kopieren“.

## 1. Einstellungen zum ersten Mal bestätigen (einmalig)

Erscheint, wenn ein Admin nach dem Update auf 1.0 die erste Änderung speichern will und es noch keine bestätigten Einstellungen gibt.
Hintergrund: Ein älteres Gerät könnte unbemerkt Einstellungen eingeschleust haben. Der Admin soll nichts bestätigen, was er nicht kennt.

```
┌─ Vorhandene Einstellungen bestätigen (einmalig) ───────────────────────┐
│ Danach gelten Ihre Einstellungen nur noch, wenn ein Admin-PC sie       │
│ bestätigt hat. Der Alarm funktioniert während und nach der Bestätigung │
│ unverändert weiter.                                                    │
│                                                                        │
│ Was Sie jetzt bestätigen (zum Prüfen aufklappen):                      │
│   ▸ Gruppen: 4                    ▸ Alarm-Profile: 6                   │
│   ▸ Zugeordnete Geräte: 23        ▸ Gesperrte Geräte: 2                │
│                                                                        │
│ Änderungen der letzten 30 Tage: 12                                     │
│   ▸ Liste ansehen (wer, welcher PC, wann, was)                         │
│                                                                        │
│ ! Achtung: 3 dieser Änderungen kamen von Geräten mit älterer Version.  │
│   Bitte besonders prüfen.                                              │
│                                                                        │
│ Kommen Ihnen diese Zahlen bekannt vor? Wenn nicht, fragen Sie vor dem  │
│ Speichern Ihre IT.                                                     │
│                                                                        │
│ ▸ Technische Details (für die IT)                                      │
│                                                                        │
│  [ Abbrechen (Änderung wird nicht gespeichert) ]  [ Stimmt – speichern ]│
└────────────────────────────────────────────────────────────────────────┘
```

- Die Zeilen mit ▸ klappen auf und zeigen die Namen (Gruppen, Alarm-Profile, Geräte mit Raum). So lässt sich jede Zahl nachprüfen.
- „Liste ansehen“ zeigt je Änderung: Wer (Benutzername), welcher PC, wann, was. Die Warnung über Altgeräte nennt die betroffenen PCs
  und fehlt, wenn es keine solchen Änderungen gibt.
- Der sichere Standard ist „Abbrechen“: Es wird nichts gespeichert, die Änderung bleibt offen und der Dialog kommt beim nächsten Versuch wieder.
- Technische Details (für die IT): „Die Einstellungen werden mit dem Schlüssel dieses Admin-PCs digital signiert. Ab dann lehnen alle
  Geräte dieses Kunden unsignierte Einstellungen ab; Geräte mit Version 0.46.1 behalten ihren Stand.“

## 2. Geräte-Tab: neue Spalte „Freigabe“

Über der Liste steht, wenn es offene oder auffällige Geräte gibt, ein Hinweis. Der erste Satz nennt immer die Alarm-Auswirkung:

- Nur offene Geräte: „Der Alarm funktioniert auf allen Geräten. 2 Geräte sind noch nicht freigegeben; das betrifft nur Updates und die
  automatische Abmeldung bei der Deinstallation.“
- Auffällige Geräte (eigene Warnung, ganz oben, immer sichtbar, nicht wegklickbar): „✖ Achtung: 1 Gerät hat sich verändert. Der Alarm
  funktioniert dort weiter, bis Sie entscheiden. Bitte fragen Sie Ihre IT.“

```
 Gerät         Raum        Status      Freigabe
 PC-0815       Empfang 0   aktiv       ✔ freigegeben
 PC-0922       Büro 12     aktiv       ! noch nicht freigegeben   [ Freigeben … ]
 PC-0107       Lager 3     aktiv       ✖ Gerät hat sich verändert [ Prüfen … ]
```

Über der Liste: Knopf „Alle angezeigten freigeben (2)“ nur, wenn mindestens ein Gerät offen ist. Geräte mit „Gerät hat sich verändert“
sind nie dabei und werden in der Rückfrage nicht mitgezählt.

## 3. Dialog „Gerät freigeben“

```
┌─ Gerät freigeben ──────────────────────────────────────────────────────┐
│ Der Alarm funktioniert auf diesem Gerät auch ohne Freigabe.            │
│ Mit der Freigabe zählt es bei Updates mit und kann sich bei der        │
│ Deinstallation selbst abmelden.                                        │
│                                                                        │
│ Nur Geräte aus Ihrem Haus freigeben.                                   │
│                                                                        │
│  Gerät:               PC-0922                                          │
│  Raum:                Büro 12                                          │
│  Angemeldeter Nutzer: m.muster                                         │
│  Netzwerkadresse:     192.168.10.42                                    │
│  Erster Kontakt:      02.12.2026                                       │
│  Zuletzt gesehen:     08.12.2026 11:42                                 │
│  Programmversion:     1.0.0                                            │
│                                                                        │
│ ▸ Technische Details (für die IT)                                      │
│     Fingerabdruck: 3F9A 07C1 B2D4 5E60 9A11 C3F8 …  [ Kopieren ]       │
│     Am Gerät zu finden unter: Tray-Symbol → Info.                      │
│                                                                        │
│              [ Abbrechen ]                    [ Freigeben ]            │
└────────────────────────────────────────────────────────────────────────┘
```

- Der PC holt vorher den Ausweis des Geräts und prüft ihn; erst nach „Freigeben“ wird das Gerät eingetragen.
- Gelingt das Abholen nicht (Gerät aus oder nicht erreichbar), steht statt des Dialogs: „Dieses Gerät antwortet gerade nicht. Der Alarm
  ist davon nicht betroffen. Bitte versuchen Sie es erneut, wenn das Gerät eingeschaltet ist.“

**Sammelfreigabe** („Alle angezeigten freigeben (2)“): Die Rückfrage nennt die Anzahl und zeigt die Liste der Geräte (Name, Raum, Nutzer,
Netzwerkadresse). Knöpfe: „Abbrechen“ und „Diese 2 Geräte freigeben“. Geräte mit Warnung sind nicht dabei.

## 4. Gerät hat sich verändert (Sicherheitsereignis)

„Prüfen …“ öffnet diesen Dialog. Der sichere Standard ist „Gerät sperren“.

```
┌─ Gerät hat sich verändert ─────────────────────────────────────────────┐
│ ✖ PC-0107 (Lager 3) meldet sich anders als bei der Freigabe.           │
│ Der Alarm funktioniert dort weiter, bis Sie das Gerät sperren.         │
│                                                                        │
│ Das ist normal, wenn der PC neu aufgesetzt wurde. Es kann aber auch    │
│ ein fremdes Gerät sein, das sich als dieses ausgibt. Fragen Sie im     │
│ Zweifel Ihre IT, bevor Sie etwas freigeben.                            │
│                                                                        │
│ ▸ Technische Details (für die IT)                                      │
│     Freigegeben war:  3F9A 07C1 B2D4 …   [ Kopieren ]                  │
│     Jetzt gemeldet:   9B20 5D11 E7A3 …   [ Kopieren ]                  │
│                                                                        │
│  [ Gerät sperren ]  [ Abbrechen ]  [ Neues Gerät freigeben … ]         │
└────────────────────────────────────────────────────────────────────────┘
```

- „Gerät sperren“ ist der Standardknopf (hervorgehoben, Fokus). Es erklärt die Folge in der Rückfrage: „Das Gerät bekommt keine Alarme und
  keine Einstellungen mehr, bis Sie es wieder freigeben.“
- „Neues Gerät freigeben …“ verlangt eine zweite Rückfrage mit dem Satz „Ich habe geprüft, dass dieser PC neu aufgesetzt wurde.“
  und einem Haken, den man setzen muss.

## 5. Meldungen (alle mit Lösungsweg, Alarm-Auswirkung zuerst)

| Anlass | Text für alle | Technische Details (für die IT) |
|---|---|---|
| Dieser PC darf nicht speichern | „Ihre Änderung wurde nicht gespeichert. Der Alarm funktioniert unverändert. Bitte wenden Sie sich an Ihre IT.“ | „Dieser PC kann nicht signieren. Dashboard mit dem Windows-Konto öffnen, das bei der Installation als Admin bestätigt wurde (erwartet: *Kontoname*), oder den Admin-Installer erneut ausführen (Reparatur).“ |
| Einstellungen von einem gesperrten Admin-PC | „Der Alarm funktioniert unverändert. Die aktuellen Einstellungen stammen von einem Admin-PC, der gesperrt wurde (*PC-Name*, zuletzt am *Zeitpunkt*). Schauen Sie sich die Änderungen an, bevor Sie neu speichern.“ Knopf: „Änderungen ansehen“ (öffnet den Änderungsverlauf, danach erst „Neu speichern“). | „Auf einem gültigen Admin-PC speichern, damit die Einstellungen neu signiert werden.“ |
| Einstellungen für ältere PCs zu groß | „Einige ältere PCs bekommen diese Änderung erst nach ihrem Update. Der Alarm funktioniert dort mit dem bisherigen Stand weiter.“ Darunter: „Betroffen: 3 PCs“ mit aufklappbarer Liste (Name, Raum). | „Die Einstellungen überschreiten 8 KiB für Geräte mit Version 0.46.1; diese behalten ihren alten Stand, bis sie aktualisiert sind.“ |

## Frühere Entscheidungen zu diesem Entwurf (Projektleitung, 08.12.2026)

- „Alle angezeigten freigeben“ wird angeboten, mit Anzahl und Liste in der Rückfrage; Geräte mit „Gerät hat sich verändert“ gehen nie in die
  Sammelfreigabe, nur einzeln über „Prüfen …“.
- Die erste Bestätigung zeigt die Anzahl der Änderungen der letzten 30 Tage.
- Gilt weiter, bis Hannes freigibt: Fenster werden erst danach gebaut.
