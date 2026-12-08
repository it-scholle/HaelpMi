# Entwurf der Oberfläche: Einstellungen bestätigen und Geräte zulassen (AP 4)

**Status: zur Abnahme durch Hannes (Runde 3, überarbeitet nach dem zweiten Persona-Test vom 08.12.2026).** Das Ticket #321 verlangt, dass die
Oberfläche vorher als Mockup abgenommen wird. Gebaut ist bisher nur die Logik; die Fenster unten werden erst nach „Hannes hat freigegeben“
umgesetzt. Alle Bausteine kommen aus dem Design-System (`design/KATALOG.md`), nichts davon wird neu gestaltet.

## Einleitung (steht ganz oben in jedem Fenster, kurz und mit Beispiel)

> **So funktioniert es:** *Bestätigen* heißt: Sie sagen „Diese Einstellungen sind in Ordnung, so soll es gelten.“ *Zulassen* heißt:
> Sie sagen „Diesen PC kenne ich, er gehört zu uns.“ Im Zweifel lassen Sie nichts zu – der Alarm funktioniert trotzdem.

Dieser Satz steht als einklappbarer Hinweis („Was bedeutet das?“) oben im Fenster, beim ersten Öffnen aufgeklappt.

## Regeln für alle Texte (gelten für jedes Fenster unten)

- **Laiensprache.** Was ein Amtsleiter ohne IT-Kenntnisse sieht, enthält keine Fachwörter. Es gilt diese Wortliste:

  | Nicht verwenden | Stattdessen |
  |---|---|
  | Konfiguration | Einstellungen |
  | beglaubigen, unterschreiben, Signatur, Schlüssel | bestätigen, Freigabe |
  | freigeben (für einen PC) | zulassen |
  | Alarm-Profile | Alarmarten (z. B. „Feueralarm“, „Hilfe im Büro“) |
  | Netzwerkadresse | PC-Adresse im Netz (Kurzhilfe: „Damit findet das Netz diesen PC. Sie müssen sie nicht kennen; Ihre IT erkennt den PC daran.“) |
  | Programmversion | Stand der Software |
  | Altgeräte, Geräte mit älterer Version | PCs mit alter Software (ohne das Update auf 1.0) |
  | Admin-PC | PC mit Verwalter-Rechten (der PC, an dem Einstellungen geändert werden) |
  | Änderungsverlauf | Liste aller Änderungen (wer, wann, was) |

  Ist ein Fachwort unvermeidbar, steht es nur hinter „Technische Details (für die IT)“.
- **Knöpfe sagen, was passiert.** Ein Knopf nennt die Folge, nicht den Vorgang: „Diese Einstellungen übernehmen“, „PC-0922 zulassen“,
  „Warnung ansehen“, „Gerät sperren“, „Später entscheiden“. Verboten sind „OK“, „Stimmt“, „Prüfen …“, „Abbrechen“ ohne Folge.
- **Auswirkung auf den Alarm zuerst.** Jede Meldung und jeder Hinweis über der Geräteliste sagt im ersten Satz, ob der Alarm weiter
  funktioniert.
- **Prüfhilfe bei jedem Zulassen.** Jeder Dialog, der einen PC zulässt, fragt in einer eigenen Zeile: „Kennen Sie diesen PC und diese
  Person?“ Antwort „Nein“ oder „Unsicher“ führt zu „Später entscheiden“.
- **Technik nur hinter „Technische Details (für die IT)“.** Das ist ein einklappbarer Bereich, standardmäßig zu. Dort stehen
  Fingerabdruck, Installer, Windows-Konto, Größen und Versionsnummern.
- **Nie nur Farbe.** Zustände haben Symbol und Text (✔ bestätigt, ! offen, ✖ Achtung). Die Symbole bekommen einen Screenreader-Namen
  („bestätigt“, „noch nicht bestätigt“, „Gerät hat sich verändert“). Alles ist per Tastatur bedienbar; der Fokus startet im Fenster auf
  dem sicheren Knopf (nie auf „Alle … zulassen“ oder „Diese Einstellungen übernehmen“).
- **Fingerabdrücke** stehen in Gruppen zu 4 Zeichen (`3F9A 07C1 B2D4 …`), sind markier- und kopierbar und haben einen Knopf „Kopieren“.
- **Wenn es keine IT gibt.** Überall, wo „Bitte wenden Sie sich an Ihre IT“ steht, folgt: „Haben Sie keine eigene IT? Dann wenden Sie sich
  an *\[Kontakt Installationspartner/Support – Platzhalter, wird je Kunde im Install-Creator hinterlegt\]*.“ Fehlt der Kontakt, steht dort:
  „Der Kontakt Ihres Installationspartners steht in den Unterlagen zur Installation.“
- **Protokoll.** Jede Zulassung und jede Sperre wird in der Liste aller Änderungen festgehalten (wer, wann, Fingerabdruck des PCs).
  Jeder Dialog nennt das in einer Zeile unten: „Wird in der Liste aller Änderungen vermerkt (wer, wann, welcher PC).“

## 1. Einstellungen zum ersten Mal bestätigen (einmalig)

Erscheint, wenn man nach dem Update auf 1.0 die erste Änderung speichern will und es noch keine bestätigten Einstellungen gibt.
Hintergrund: Ein PC mit alter Software könnte unbemerkt Einstellungen eingeschleust haben. Man soll nichts bestätigen, was man nicht kennt.

```
┌─ Vorhandene Einstellungen bestätigen (einmalig) ───────────────────────┐
│ ▾ Was bedeutet das?                                                    │
│   Bestätigen heißt: Sie sagen „Diese Einstellungen sind in Ordnung,    │
│   so soll es gelten.“ Zulassen heißt: „Diesen PC kenne ich, er gehört  │
│   zu uns.“                                                             │
│                                                                        │
│ Danach gelten Ihre Einstellungen nur noch, wenn ein PC mit             │
│ Verwalter-Rechten sie bestätigt hat. Der Alarm funktioniert während    │
│ und nach der Bestätigung unverändert weiter.                           │
│                                                                        │
│ Was Sie jetzt bestätigen (zum Prüfen aufklappen):                      │
│   ▸ Gruppen: 4                    ▸ Alarmarten: 6                      │
│   ▸ Zugeordnete Geräte: 23        ▸ Gesperrte Geräte: 2                │
│                                                                        │
│ Änderungen der letzten 30 Tage: 12                                     │
│   ▸ Liste ansehen (wer, welcher PC, wann, was)                         │
│                                                                        │
│ ! Achtung: 3 dieser Änderungen kamen von PCs mit alter Software.       │
│   Bitte besonders prüfen.                                              │
│                                                                        │
│ Kommen Ihnen diese Zahlen bekannt vor? Wenn nicht, fragen Sie vor dem  │
│ Übernehmen Ihre IT. Haben Sie keine eigene IT, wenden Sie sich an      │
│ [Kontakt Installationspartner/Support].                                │
│                                                                        │
│ [ ] Ich habe die Listen geprüft.                                       │
│                                                                        │
│ ▸ Technische Details (für die IT)                                      │
│                                                                        │
│ Wird in der Liste aller Änderungen vermerkt (wer, wann, welcher PC).   │
│                                                                        │
│  [ Nichts ändern ]          [ Diese Einstellungen übernehmen ]         │
└────────────────────────────────────────────────────────────────────────┘
```

- Die Zeilen mit ▸ klappen auf und zeigen die Namen (Gruppen, Alarmarten, Geräte mit Raum). So lässt sich jede Zahl nachprüfen.
- **„Diese Einstellungen übernehmen“ ist erst bedienbar,** nachdem mindestens eine der Listen aufgeklappt wurde ODER der Haken
  „Ich habe die Listen geprüft.“ gesetzt ist. Bis dahin ist der Knopf ausgegraut und eine Zeile darunter erklärt warum:
  „Klappen Sie mindestens eine Liste auf oder setzen Sie den Haken.“ (Screenreader liest den Grund mit.)
- „Liste ansehen“ zeigt je Änderung: Wer (Benutzername), welcher PC, wann, was. Die Warnung über PCs mit alter Software nennt die
  betroffenen PCs und fehlt, wenn es keine solchen Änderungen gibt.
- Der sichere Standard ist „Nichts ändern“: Es wird nichts gespeichert, die Änderung bleibt offen und der Dialog kommt beim nächsten Versuch wieder.
- **Technische Details (für die IT):**
  - „Die Einstellungen werden mit dem Schlüssel dieses PCs digital signiert. Ab dann lehnen alle Geräte dieses Kunden unsignierte
    Einstellungen ab; Geräte mit Version 0.46.1 behalten ihren Stand.“
  - Fingerabdruck dieses PCs mit Verwalter-Rechten: `3F9A 07C1 B2D4 …` [ Kopieren ].
  - Zurückkommen: Die Bestätigung gilt nur für diesen PC. Geht dieser PC verloren oder wird er neu aufgesetzt, führt man den
    Admin-Installer erneut aus (Reparatur); danach bestätigt man erneut. Ein anderer PC mit Verwalter-Rechten bleibt dafür nötig, wenn
    mehrere vorgesehen sind. Die Alarmfunktion bleibt in jedem Fall unberührt.

## 2. Geräte-Tab: neue Spalte „Zulassung“

Über der Liste steht, wenn es offene oder auffällige Geräte gibt, ein Hinweis. Der erste Satz nennt immer die Alarm-Auswirkung:

- Nur offene Geräte: „Der Alarm funktioniert auf allen Geräten. 2 Geräte sind noch nicht zugelassen; das betrifft nur Updates und die
  automatische Abmeldung bei der Deinstallation.“
- Auffällige Geräte (eigene Warnung, ganz oben, immer sichtbar, nicht wegklickbar): „✖ Achtung: 1 Gerät hat sich verändert. Der Alarm
  funktioniert dort weiter, bis Sie das Gerät sperren. Im Zweifel: sperren – Sie können es später wieder zulassen.“

```
 Gerät         Raum        Status      Zulassung
 PC-0815       Empfang 0   aktiv       ✔ zugelassen
 PC-0922       Büro 12     aktiv       ! noch nicht zugelassen    [ PC-0922 zulassen … ]
 PC-0107       Lager 3     aktiv       ✖ Gerät hat sich verändert [ Warnung ansehen ]
```

Über der Liste: Knopf „Alle angezeigten zulassen (2)“ nur, wenn mindestens ein Gerät offen ist **und höchstens 5 Geräte** offen sind.
Sind es mehr als 5, fehlt der Knopf; dort steht „Bei mehr als 5 Geräten bitte einzeln zulassen – so prüfen Sie jedes Gerät.“ Geräte mit
„Gerät hat sich verändert“ sind nie dabei und werden in der Rückfrage nicht mitgezählt.

## 3. Dialog „PC zulassen“

```
┌─ PC-0922 zulassen ─────────────────────────────────────────────────────┐
│ Zulassen heißt: „Diesen PC kenne ich, er gehört zu uns.“               │
│ Der Alarm funktioniert auf diesem PC auch ohne Zulassung. Mit der      │
│ Zulassung zählt er bei Updates mit und kann sich bei der               │
│ Deinstallation selbst abmelden.                                        │
│                                                                        │
│ Kennen Sie diesen PC und diese Person?                                 │
│  Gerät:               PC-0922                                          │
│  Raum:                Büro 12                                          │
│  Angemeldeter Nutzer: m.muster                                         │
│  PC-Adresse im Netz:  192.168.10.42   (?)                              │
│  Erster Kontakt:      02.12.2026                                       │
│  Zuletzt gesehen:     08.12.2026 11:42                                 │
│  Stand der Software:  1.0.0                                            │
│                                                                        │
│ Gerätekennung (Ende): …C3F8                                            │
│ Stimmt sie mit der Anzeige am PC überein?                              │
│ (Am PC: Tray-Symbol unten rechts → „Info“.)                            │
│                                                                        │
│ ▸ Technische Details (für die IT)                                      │
│     Fingerabdruck: 3F9A 07C1 B2D4 5E60 9A11 C3F8 …  [ Kopieren ]       │
│                                                                        │
│ Wird in der Liste aller Änderungen vermerkt (wer, wann, welcher PC).   │
│                                                                        │
│  [ Später entscheiden ]                    [ PC-0922 zulassen ]        │
└────────────────────────────────────────────────────────────────────────┘
```

- (?) neben „PC-Adresse im Netz“ öffnet die Kurzhilfe: „Damit findet das Netz diesen PC. Sie müssen sie nicht kennen; Ihre IT erkennt den PC daran.“
- Die Gerätekennung (die **letzten 8 Zeichen** des Fingerabdrucks) steht oberhalb der Technik-Details, damit auch ohne IT-Kenntnisse
  verglichen werden kann. Der Knopf „PC-0922 zulassen“ ist der Standard nur, wenn man die Frage „Stimmt sie überein?“ bejaht hat (Haken
  „Ja, sie stimmt überein.“ oder „Ich kann den PC gerade nicht ansehen“ → dann Hinweis „Später entscheiden ist sicherer.“, Zulassen bleibt möglich).
- Der PC holt vorher den Ausweis des Geräts und prüft ihn; erst nach „PC-0922 zulassen“ wird das Gerät eingetragen.
- Gelingt das Abholen nicht (Gerät aus oder nicht erreichbar), steht statt des Dialogs: „Dieser PC antwortet gerade nicht. Der Alarm
  ist davon nicht betroffen. Bitte versuchen Sie es erneut, wenn der PC eingeschaltet ist.“

**Sammelzulassung** („Alle angezeigten zulassen (2)“, höchstens 5 Geräte, mehr nur einzeln):

```
┌─ 2 PCs zulassen ───────────────────────────────────────────────────────┐
│ Kennen Sie diese PCs und diese Personen?                               │
│  PC-0922  Büro 12  m.muster   192.168.10.42   …C3F8                    │
│  PC-0933  Büro 14  a.beispiel 192.168.10.51   …07AA                    │
│                                                                        │
│ Zur Sicherheit: Tippen Sie die Anzahl der PCs ein:  [   ]              │
│ (oder: [ ] Ich habe jeden dieser PCs einzeln geprüft)                  │
│                                                                        │
│ Wird in der Liste aller Änderungen vermerkt (wer, wann, welcher PC).   │
│  [ Später entscheiden ]              [ Diese 2 PCs zulassen ]          │
└────────────────────────────────────────────────────────────────────────┘
```

- „Diese 2 PCs zulassen“ ist erst bedienbar, wenn die richtige Zahl eingetippt oder der Haken gesetzt ist.
- Die Liste zeigt je PC Name, Raum, Nutzer, PC-Adresse im Netz und die letzten 8 Zeichen des Fingerabdrucks; der volle Fingerabdruck
  steht pro Zeile unter „Technische Details (für die IT)“.
- Geräte mit Warnung sind nicht dabei.

## 4. Gerät hat sich verändert (Sicherheitsereignis)

„Warnung ansehen“ öffnet diesen Dialog. Der sichere Standard ist „Gerät sperren“.

```
┌─ Gerät hat sich verändert ─────────────────────────────────────────────┐
│ ✖ PC-0107 (Lager 3) meldet sich anders als bei der Zulassung.          │
│                                                                        │
│ Was geändert hat sich: der Ausweis des PCs (seine „Kennung“).          │
│ Seit wann: erstmals bemerkt am 08.12.2026 um 09:15.                    │
│                                                                        │
│ Solange Sie nichts tun:                                                │
│   Der Alarm läuft auf diesem PC weiter und er bekommt weiter           │
│   Einstellungen.                                                       │
│ Wenn Sie „Gerät sperren“ wählen:                                       │
│   Dieser PC bekommt keine Alarme und keine Einstellungen mehr. Sie     │
│   können ihn später wieder zulassen.                                   │
│                                                                        │
│ Im Zweifel: sperren – Sie können es später wieder zulassen.            │
│                                                                        │
│ Das ist normal, wenn der PC neu aufgesetzt wurde. Es kann aber auch    │
│ ein fremdes Gerät sein, das sich als dieser PC ausgibt. Fragen Sie im  │
│ Zweifel Ihre IT (ohne eigene IT: [Kontakt Installationspartner/        │
│ Support]), bevor Sie etwas zulassen.                                   │
│                                                                        │
│ ▸ Technische Details (für die IT)                                      │
│     Zugelassen war:  3F9A 07C1 B2D4 …   [ Kopieren ]                   │
│     Jetzt gemeldet:  9B20 5D11 E7A3 …   [ Kopieren ]                   │
│                                                                        │
│ Wird in der Liste aller Änderungen vermerkt (wer, wann, welcher PC).   │
│                                                                        │
│  [ Gerät sperren ]  [ Später entscheiden ]                             │
│  [ Neues Gerät zulassen … ]  (kleiner, nachrangiger Knopf)             │
└────────────────────────────────────────────────────────────────────────┘
```

- „Gerät sperren“ ist der Standardknopf (hervorgehoben, Fokus). Die Rückfrage wiederholt die Folge: „Dieser PC bekommt keine Alarme und
  keine Einstellungen mehr, bis Sie ihn wieder zulassen.“
- „Später entscheiden“ schließt den Dialog ohne Änderung; die Warnung in der Geräteliste bleibt stehen.
- „Neues Gerät zulassen …“ verlangt eine zweite Rückfrage mit dem Satz „Ich habe geprüft, dass dieser PC neu aufgesetzt wurde.“
  und einem Haken, den man setzen muss. Ein zweiter Mensch muss nicht zustimmen (Entscheidung Projektleitung), aber der Vorgang steht mit
  Wer, Wann und beiden Fingerabdrücken in der Liste aller Änderungen.

## 5. Meldungen (alle mit Lösungsweg, Alarm-Auswirkung zuerst)

Jede Meldung für alle endet bei Bedarf mit: „Haben Sie keine eigene IT, wenden Sie sich an *\[Kontakt Installationspartner/Support\]*.“

| Anlass | Text für alle | Technische Details (für die IT) |
|---|---|---|
| Dieser PC darf nicht speichern | „Ihre Änderung wurde nicht gespeichert. Der Alarm funktioniert unverändert. Bitte wenden Sie sich an Ihre IT. Haben Sie keine eigene IT, wenden Sie sich an [Kontakt Installationspartner/Support].“ | „Dieser PC kann nicht signieren. Dashboard mit dem Windows-Konto öffnen, das bei der Installation als Admin bestätigt wurde (erwartet: *Kontoname*), oder den Admin-Installer erneut ausführen (Reparatur).“ |
| Einstellungen von einem gesperrten PC mit Verwalter-Rechten | „Der Alarm funktioniert unverändert. Die aktuellen Einstellungen stammen von einem PC, der gesperrt wurde (*PC-Name*, zuletzt am *Zeitpunkt*). Schauen Sie sich die Änderungen an, bevor Sie neu speichern.“ Knopf: „Änderungen ansehen“ (öffnet die Liste aller Änderungen, danach erst „Diese Einstellungen neu übernehmen“). | „Auf einem gültigen Admin-PC speichern, damit die Einstellungen neu signiert werden.“ |
| Einstellungen für PCs mit alter Software zu groß | „Einige PCs mit alter Software bekommen diese Änderung erst nach ihrem Update. Der Alarm funktioniert dort mit dem bisherigen Stand weiter.“ Darunter: „Betroffen: 3 PCs“ mit aufklappbarer Liste (Name, Raum). | „Die Einstellungen überschreiten 8 KiB für Geräte mit Version 0.46.1; diese behalten ihren alten Stand, bis sie aktualisiert sind.“ |

## Frühere Entscheidungen zu diesem Entwurf (Projektleitung, 08.12.2026)

- „Alle angezeigten zulassen“ wird angeboten, mit Anzahl und Liste in der Rückfrage; Geräte mit „Gerät hat sich verändert“ gehen nie in die
  Sammelzulassung, nur einzeln über „Warnung ansehen“. Runde 3: höchstens 5 Geräte, mit Sicherheitsabfrage (Anzahl eintippen oder Haken).
- Die erste Bestätigung zeigt die Anzahl der Änderungen der letzten 30 Tage.
- „Neues Gerät zulassen“ braucht kein Vier-Augen-Prinzip, aber eine zweite Rückfrage und einen Eintrag in der Liste aller Änderungen.
- Gilt weiter, bis Hannes freigibt: Fenster werden erst danach gebaut.

## Offene Lücke in der Logik (nicht Teil dieses Entwurfs)

Die Zusage „Jede Zulassung und Sperre steht in der Liste aller Änderungen (wer, wann, Fingerabdruck)“ ist in der Logik noch nicht erfüllt:
`ConfigHistoryEntry` kennt nur Feldänderungen an Gruppen und Alarmarten (ohne Fingerabdruck-Feld), und in `Vertrauen/` und `Konfiguration/`
wird weder ein Verlaufseintrag noch ein Audit-Eintrag für Zulassen, Sperren oder „Neues Gerät zulassen“ geschrieben. Vor dem Bau der Fenster
ist ein eigenes Teilticket nötig (Entscheidung Hannes/Projektleitung).
