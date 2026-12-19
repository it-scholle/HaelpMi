# Entwurf der Oberfläche: Einstellungen bestätigen und Geräte zulassen (AP 4)

> **Ersetzt durch Ticket 437 (19.12.2026, Vorgabe von Hannes):** Spalte „Zulassung“ heißt „Verifiziert“; das Fenster „PC zulassen“ ist auf Codes, „Bestätigen“ und „Schließen“ gekürzt (keine Ja/Nein-Auswahl, keine Erklärung, keine Technikbereiche); die Codes stehen nicht mehr in „Info“, sondern unter „Gerät verifizieren“. Wo dieser Entwurf dem widerspricht, gilt `docs/wissen/mockups/437-verifizieren.md`.

**Status: von Hannes freigegeben am 08.12.2026 (Vorgang v-1fa945afe65a, Wahl A); die Fenster sind gebaut (AP 4, #321, PR #341).** Das Mockup
bleibt verbindlich für Texte, Knöpfe, Standardknöpfe und Reihenfolge; Abweichungen stehen im PR. Alle Bausteine kommen aus dem
Design-System (`design/KATALOG.md`), nichts davon wird neu gestaltet. Umsetzung: `docs/wissen/signierte-konfiguration.md`, Abschnitt „Oberfläche“.

## Einleitung (steht ganz oben in jedem Fenster, kurz und mit Beispiel)

> **So funktioniert es:** *Bestätigen* heißt: Sie sagen „Diese Einstellungen sind in Ordnung, so soll es gelten.“ *Zulassen* heißt:
> Sie sagen „Diesen PC kenne ich, er gehört zu uns.“ Im Zweifel lassen Sie nichts zu – der Alarm funktioniert trotzdem.
>
> **Warum die Sorgfalt?** Wenn Sie hier etwas bestätigen, das nicht stimmt, kann ein fremder PC Einstellungen oder Alarme empfangen.

Dieser Text steht als einklappbarer Hinweis („Was bedeutet das?“) oben im Fenster, beim ersten Öffnen aufgeklappt.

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
  | Altgeräte, Geräte mit älterer Version | PCs, die noch nicht auf die neue Version aktualisiert sind |
  | Verwalter-Rechte, Admin-PC | Admin-Rechte; „PC mit Admin-Rechten“ ist der PC, an dem Einstellungen geändert werden |
  | Änderungsverlauf | Liste aller Änderungen (wer, wann, was) |
  | Tray-Symbol | HälpMi-Symbol unten rechts neben der Uhr |
  | Fingerabdruck, Gerätekennung, Kennung, ID | Prüfwörter (am Telefon und im Dialog); „Prüfnummer“ nur für die vollständige Zeichenfolge unter „Technische Details“ |

  Ist ein Fachwort unvermeidbar, steht es nur hinter „Technische Details (für die IT)“.
- **Prüfwörter statt Zeichenreihe.** Jeder PC hat Prüfwörter: 6 Wörter, z. B. **Birne · Wolke · Anker · Tisch · Fuchs · Segel**. Sie
  stehen in allen Dialogen dort, wo man einen PC mit der Anzeige am PC vergleicht. Am Telefon liest der Admin die 6 Wörter vor; die Person
  am PC vergleicht sie mit der Anzeige unter „HälpMi-Symbol unten rechts neben der Uhr → ‚Info‘“. Satz im Dialog: „Lesen Sie der Person
  am PC die 6 Wörter vor. Sie müssen genau so auf ihrem Bildschirm stehen.“ Die Wörter stammen aus einer festen Liste (Abschnitt 6) und
  werden aus der vollständigen Prüfnummer des PCs berechnet; es gibt sie also nicht doppelt für verschiedene PCs.
- **Umschalter „Wörter | Emojis | Zeichen“** über der Anzeige (Standard: **Wörter**; die Wahl gilt für alle Dialoge und wird auf diesem PC
  gemerkt). *Emojis*: 8 Bilder, jedes mit Wortnamen darunter; nur als zusätzliche Ansicht, weil sie für Screenreader und am Telefon
  schlechter sind. *Zeichen*: das Ende der vollständigen Prüfnummer, 12 Zeichen in 3er-Gruppen von je 4 (z. B. `9A11 C3F8 55D2`), für die
  IT. Am PC (Info-Fenster) gibt es denselben Umschalter mit denselben Werten.
- **Prüfnummer (vollständig).** Die vollständige Prüfnummer (64 Zeichen in 4er-Gruppen, `3F9A 07C1 B2D4 …`) steht unter „Technische Details
  (für die IT)“. Sie ist markier- und kopierbar und hat einen Knopf „Kopieren“. Wo die Prüfwörter am PC stehen: „Am PC: HälpMi-Symbol
  unten rechts neben der Uhr → ‚Info‘.“ **Dieses Info-Fenster mit Prüfwörtern gibt es im Agent noch nicht; es ist Teil des
  Fensterbaus von AP 4** (Abschnitt 6).
- **Wann die volle Prüfnummer zusätzlich sichtbar ist.** Bei „Gerät hat sich verändert“ und „Neues Gerät zulassen“ (Abschnitt 4 und 4a)
  stehen neben den Prüfwörtern **immer auch die vollständigen Prüfnummern, nicht nur hinter dem Einklapp-Bereich**; Grund in Abschnitt 6.
- **Knöpfe sagen, was passiert.** Ein Knopf nennt die Folge, nicht den Vorgang: „Diese Einstellungen übernehmen“, „PC-0922 zulassen“,
  „Warnung ansehen“, „Gerät sperren“, „Später entscheiden“. Verboten sind „OK“, „Stimmt“, „Prüfen …“, „Abbrechen“ ohne Folge.
- **Auswirkung auf den Alarm zuerst.** Jede Meldung und jeder Hinweis über der Geräteliste sagt im ersten Satz, ob der Alarm weiter
  funktioniert.
- **Prüfhilfe bei jedem Zulassen.** Jeder Dialog, der einen PC zulässt, fragt in einer eigenen Zeile: „Kennen Sie diesen PC und diese
  Person?“ Antwort „Nein“ oder „Unsicher“ führt nur zu „Später entscheiden“.
- **Keine Umgehungen.** Es gibt keinen Haken, keine Option und keinen Zusatzknopf, der eine Prüfung ersetzt. Wer etwas nicht prüfen kann
  (zum Beispiel „Ich kann den PC gerade nicht ansehen“), kommt nur zu „Später entscheiden“, nie zum Zulassen.
- **Nur PCs mit Admin-Rechten.** Zulassen, Sperren und Wieder-Zulassen können nur PCs mit Admin-Rechten. Auf allen anderen PCs fehlen diese
  Knöpfe; die Spalte „Zulassung“ ist dort nur eine Anzeige. Wo Knöpfe fehlen, steht ein Satz: „Zulassen und Sperren geht nur an einem PC
  mit Admin-Rechten.“
- **Technik nur hinter „Technische Details (für die IT)“.** Das ist ein einklappbarer Bereich, standardmäßig zu. Dort stehen
  vollständige Prüfnummer, Installer, Windows-Konto, Größen und Versionsnummern.
- **Nie nur Farbe.** Zustände haben Symbol und Text (✔ bestätigt, ! offen, ✖ Achtung). Die Symbole bekommen einen Screenreader-Namen
  („bestätigt“, „noch nicht bestätigt“, „Gerät hat sich verändert“). Alles ist per Tastatur bedienbar; der Fokus startet im Fenster auf
  dem sicheren Knopf (nie auf „… zulassen“ oder „Diese Einstellungen übernehmen“).
- **Wenn es keine IT gibt.** Überall, wo „Bitte wenden Sie sich an Ihre IT“ steht, folgt: „Haben Sie keine eigene IT? Dann wenden Sie sich
  an *\[Kontakt Installationspartner/Support – Platzhalter, wird je Kunde im Install-Creator hinterlegt\]*.“ Fehlt der Kontakt, steht dort:
  „Der Kontakt Ihres Installationspartners steht in den Unterlagen zur Installation.“
- **Protokoll.** Jede Zulassung und jede Sperre wird in der Liste aller Änderungen festgehalten (wer, wann, Prüfwörter und Prüfnummer des PCs).
  Jeder Dialog nennt das in einer Zeile unten: „Wird in der Liste aller Änderungen vermerkt (wer, wann, welcher PC).“

## 1. Einstellungen zum ersten Mal bestätigen (einmalig)

Erscheint, wenn man nach dem Update auf 1.0 die erste Änderung speichern will und es noch keine bestätigten Einstellungen gibt.
**Diese Bestätigung ist einmalig.** Danach bestätigt der PC mit Admin-Rechten jede weitere Änderung automatisch beim Speichern; es kommt kein
Dialog mehr. Erneut erscheint sie nur, (a) wenn der bisherige PC mit Admin-Rechten gesperrt wurde und ein anderer übernimmt, oder (b) nach
einer Sperre mit neuer Epoche der Vertrauensliste (Abschnitt „Technische Details“ unten). Der Dialog sagt das auch: „Diese Bestätigung
brauchen Sie nur dieses eine Mal. Danach bestätigt dieser PC Ihre Änderungen von selbst.“
Hintergrund: Ein PC, der noch nicht auf die neue Version aktualisiert ist, könnte unbemerkt Einstellungen eingeschleust haben. Man soll
nichts bestätigen, was man nicht kennt.

```
┌─ Vorhandene Einstellungen bestätigen (einmalig) ───────────────────────┐
│ ▾ Was bedeutet das?                                                    │
│   Bestätigen heißt: Sie sagen „Diese Einstellungen sind in Ordnung,    │
│   so soll es gelten.“ Zulassen heißt: „Diesen PC kenne ich, er gehört  │
│   zu uns.“ Wenn Sie hier etwas bestätigen, das nicht stimmt, kann ein  │
│   fremder PC Einstellungen oder Alarme empfangen.                      │
│                                                                        │
│ Danach gelten Ihre Einstellungen nur noch, wenn ein PC mit             │
│ Admin-Rechten sie bestätigt hat. Der Alarm funktioniert während        │
│ und nach der Bestätigung unverändert weiter. Diese Bestätigung         │
│ brauchen Sie nur dieses eine Mal; danach bestätigt dieser PC Ihre      │
│ Änderungen von selbst.                                                 │
│                                                                        │
│ Was Sie jetzt bestätigen (jede Liste einmal aufklappen):               │
│   ▸ Gruppen: 4                    ▸ Alarmarten: 6                      │
│   ▸ Zugeordnete Geräte: 23        ▸ Gesperrte Geräte: 2                │
│   ▸ Änderungen der letzten 30 Tage: 12 (wer, welcher PC, wann, was)    │
│                                                                        │
│ ! Achtung: 3 dieser Änderungen kamen von PCs, die noch nicht auf die   │
│   neue Version aktualisiert sind. Bitte besonders prüfen.              │
│                                                                        │
│ Kommen Ihnen diese Zahlen bekannt vor? Wenn nicht, fragen Sie vor dem  │
│ Übernehmen Ihre IT. Haben Sie keine eigene IT, wenden Sie sich an      │
│ [Kontakt Installationspartner/Support].                                │
│                                                                        │
│ ▸ Technische Details (für die IT)                                      │
│                                                                        │
│ Noch nicht geöffnet: Gruppen, Alarmarten, Zugeordnete Geräte,          │
│ Gesperrte Geräte, Änderungen der letzten 30 Tage.                      │
│                                                                        │
│ Wird in der Liste aller Änderungen vermerkt (wer, wann, welcher PC).   │
│                                                                        │
│  [ Nichts ändern ]          [ Diese Einstellungen übernehmen ]         │
└────────────────────────────────────────────────────────────────────────┘
```

- Die Zeilen mit ▸ klappen auf und zeigen die Namen (Gruppen, Alarmarten, Geräte mit Raum, Änderungen). So lässt sich jede Zahl nachprüfen.
- **Es gibt keinen Haken „Ich habe die Listen geprüft“.** Stattdessen ist „Diese Einstellungen übernehmen“ **ausgegraut, bis jede der Listen
  (Gruppen, Alarmarten, Zugeordnete Geräte, Gesperrte Geräte, Änderungen der letzten 30 Tage) mindestens einmal aufgeklappt wurde.** Eine
  Zeile über den Knöpfen nennt, welche Listen noch fehlen („Noch nicht geöffnet: …“); sie wird mit jedem Aufklappen kürzer und verschwindet,
  wenn alle Listen geöffnet waren. Der Screenreader liest den Grund mit. Eine Liste mit 0 Einträgen zählt als geöffnet, sobald sie
  aufgeklappt wurde (sie zeigt dann „Keine Einträge“).
- Die Warnung über PCs, die noch nicht auf die neue Version aktualisiert sind, nennt die betroffenen PCs und fehlt, wenn es keine solchen
  Änderungen gibt.
- Der sichere Standard ist „Nichts ändern“: Es wird nichts gespeichert, die Änderung bleibt offen und der Dialog kommt beim nächsten Versuch wieder.
- **Technische Details (für die IT):**
  - „Die Einstellungen werden mit dem Schlüssel dieses PCs digital signiert. Ab dann lehnen alle Geräte dieses Kunden unsignierte
    Einstellungen ab; Geräte mit Version 0.46.1 behalten ihren Stand.“
  - Prüfwörter und vollständige Prüfnummer dieses PCs mit Admin-Rechten: `Birne · Wolke · Anker · Tisch · Fuchs · Segel`,
    `3F9A 07C1 B2D4 …` [ Kopieren ].
  - Nur einmalig: Ist der PC mit Admin-Rechten bestätigt, signiert er künftig jede Änderung selbst. Ein Dialog kommt nur wieder, wenn
    dieser PC gesperrt wird oder eine neue Epoche der Vertrauensliste beginnt (dann bestätigt man die laufende Freigabe einmal neu).
  - Zurückkommen: Die Bestätigung gilt nur für diesen PC. Geht dieser PC verloren oder wird er neu aufgesetzt, führt man den
    Admin-Installer erneut aus (Reparatur); danach bestätigt man erneut. Ein anderer PC mit Admin-Rechten bleibt dafür nötig, wenn
    mehrere vorgesehen sind. Die Alarmfunktion bleibt in jedem Fall unberührt.

## 2. Geräte-Tab: neue Spalte „Zulassung“

Über der Liste steht, wenn es offene oder auffällige Geräte gibt, ein Hinweis. Der erste Satz nennt immer die Alarm-Auswirkung:

- Nur offene Geräte: „Der Alarm funktioniert auf allen Geräten. 2 Geräte sind noch nicht zugelassen; das betrifft nur Updates und die
  automatische Abmeldung bei der Deinstallation.“
- Auffällige Geräte (eigene Warnung, ganz oben, immer sichtbar, nicht wegklickbar): „✖ Achtung: 1 Gerät hat sich verändert. Der Alarm
  funktioniert dort weiter, bis Sie das Gerät sperren. Im Zweifel: sperren – Sie können es später wieder zulassen.“
- Nach „Später entscheiden“ (siehe Dialoge 3 und 4): Der Hinweis bleibt unverändert oben in der Geräteliste stehen, bis entschieden ist.
  Es wird nichts gespeichert und keine Frist gesetzt; der Hinweis erscheint bei jedem Öffnen des Geräte-Tabs erneut.

```
 Gerät         Raum        Status      Zulassung
 PC-0815       Empfang 0   aktiv       ✔ zugelassen
 PC-0922       Büro 12     aktiv       ! noch nicht zugelassen    [ PC-0922 zulassen … ]
 PC-0107       Lager 3     aktiv       ✖ Gerät hat sich verändert [ Warnung ansehen ]
 PC-0311       Archiv      gesperrt    ✖ gesperrt                 [ PC-0311 wieder zulassen … ]
```

Über der Liste: Knopf „Alle angezeigten zulassen (2)“ nur, wenn mindestens ein Gerät offen ist **und höchstens 5 Geräte** offen sind.
Sind es mehr als 5, fehlt der Knopf; dort steht „Bei mehr als 5 Geräten bitte einzeln zulassen – so prüfen Sie jedes Gerät.“ Geräte mit
„Gerät hat sich verändert“ und gesperrte Geräte sind nie dabei und werden in der Rückfrage nicht mitgezählt.

Auf PCs ohne Admin-Rechte fehlen alle Knöpfe der Spalte; statt dessen steht über der Liste: „Zulassen und Sperren geht nur an einem PC mit
Admin-Rechten.“

## 3. Dialog „PC zulassen“

```
┌─ PC-0922 zulassen ─────────────────────────────────────────────────────┐
│ Zulassen heißt: „Diesen PC kenne ich, er gehört zu uns.“               │
│ Der Alarm funktioniert auf diesem PC auch ohne Zulassung. Mit der      │
│ Zulassung zählt er bei Updates mit und kann sich bei der               │
│ Deinstallation selbst abmelden.                                        │
│ Wenn Sie hier etwas bestätigen, das nicht stimmt, kann ein fremder PC  │
│ Einstellungen oder Alarme empfangen.                                   │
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
│ Prüfwörter:  Birne · Wolke · Anker · Tisch · Fuchs · Segel             │
│              [ Wörter | Emojis | Zeichen ]                             │
│ Lesen Sie der Person am PC diese 6 Wörter vor. Stimmen sie mit der     │
│ Anzeige am PC überein?                                                 │
│ (Am PC: HälpMi-Symbol unten rechts neben der Uhr → „Info“.)            │
│   ( ) Ja, sie stimmt überein.                                          │
│   ( ) Nein, sie stimmt nicht überein.                                  │
│   ( ) Ich kann den PC gerade nicht ansehen.                            │
│                                                                        │
│ ▸ Technische Details (für die IT)                                      │
│     Prüfnummer: 3F9A 07C1 B2D4 5E60 9A11 C3F8 55D2 …  [ Kopieren ]     │
│     Ableitung der Prüfwörter: siehe Abschnitt 6                        │
│                                                                        │
│ Wird in der Liste aller Änderungen vermerkt (wer, wann, welcher PC).   │
│                                                                        │
│  [ Später entscheiden ]                    [ PC-0922 zulassen ]        │
└────────────────────────────────────────────────────────────────────────┘
```

- (?) neben „PC-Adresse im Netz“ öffnet die Kurzhilfe: „Damit findet das Netz diesen PC. Sie müssen sie nicht kennen; Ihre IT erkennt den PC daran.“
- Die **6 Prüfwörter** stehen oberhalb der Technik-Details, damit auch ohne IT-Kenntnisse verglichen werden kann, auch am Telefon. In der
  Ansicht „Emojis“ stehen 8 Bilder mit Wortnamen, in der Ansicht „Zeichen“ das Ende der Prüfnummer (12 Zeichen in 4er-Gruppen).
- **„PC-0922 zulassen“ ist nur bedienbar, wenn „Ja, sie stimmt überein.“ gewählt ist.** Bei „Nein“ oder „Ich kann den PC gerade nicht
  ansehen“ ist der Knopf ausgegraut; ein Hinweis erklärt: „Dann entscheiden Sie später. Der PC bekommt bis dahin weiter Einstellungen und
  Alarme.“ Zur Wahl steht dann nur „Später entscheiden“. Ein Zulassen ohne Vergleich gibt es nicht.
- Der PC holt vorher den Ausweis des Geräts und prüft ihn; erst nach „PC-0922 zulassen“ wird das Gerät eingetragen.
- Gelingt das Abholen nicht (Gerät aus oder nicht erreichbar), steht statt des Dialogs: „Dieser PC antwortet gerade nicht. Der Alarm
  ist davon nicht betroffen. Bitte versuchen Sie es erneut, wenn der PC eingeschaltet ist.“
- **Fehlerfall „Zulassen ist fehlgeschlagen“** (Eintragen oder Bestätigen gelingt nicht, z. B. Speichern nicht möglich): Der Dialog bleibt
  offen und zeigt oben: „✖ Zulassen ist fehlgeschlagen. PC-0922 ist noch nicht zugelassen. Der Alarm funktioniert unverändert. Bitte
  versuchen Sie es noch einmal. Klappt es wieder nicht, wenden Sie sich an Ihre IT. Haben Sie keine eigene IT, wenden Sie sich an
  [Kontakt Installationspartner/Support].“ Knöpfe: „Erneut versuchen“ und „Später entscheiden“. Unter „Technische Details (für die IT)“
  steht die Fehlerursache. Nichts wird als zugelassen angezeigt oder protokolliert, solange es nicht gelungen ist; der Fehlversuch selbst wird
  in der Liste aller Änderungen als „Zulassen fehlgeschlagen“ vermerkt.
- **Nach „Später entscheiden“:** Der Dialog schließt ohne Änderung. Der PC bleibt „noch nicht zugelassen“, der Hinweis bleibt oben in der
  Geräteliste stehen, der Alarm funktioniert unverändert.

**Sammelzulassung** („Alle angezeigten zulassen (2)“, höchstens 5 Geräte, mehr nur einzeln):

```
┌─ 2 PCs zulassen ───────────────────────────────────────────────────────┐
│ Wenn Sie hier etwas bestätigen, das nicht stimmt, kann ein fremder PC  │
│ Einstellungen oder Alarme empfangen.                                   │
│                                                                        │
│ Kennen Sie diese PCs und diese Personen? Gehen Sie Gerät für Gerät     │
│ durch und vergleichen Sie die Prüfwörter mit der Anzeige am PC:        │
│                                                                        │
│  PC-0922                                                               │
│    Büro 12 · m.muster · 192.168.10.42                                  │
│    Prüfwörter: Birne · Wolke · Anker · Tisch · Fuchs · Segel           │
│  ──────────────────────────────────────────────                        │
│  PC-0933                                                               │
│    Büro 14 · a.beispiel · 192.168.10.51                                │
│    Prüfwörter: Kerze · Dach · Möwe · Zebra · Tinte · Nebel             │
│                                                                        │
│ ▸ Technische Details (für die IT): vollständige Prüfnummern            │
│                                                                        │
│ Wird in der Liste aller Änderungen vermerkt (wer, wann, welcher PC).   │
│  [ Später entscheiden ]              [ Diese 2 PCs zulassen ]          │
└────────────────────────────────────────────────────────────────────────┘
```

- Die Liste ist **Gerät für Gerät sichtbar** (alle Geräte untereinander, bei 5 Geräten scrollt nichts weg) mit Name, Raum, Nutzer,
  PC-Adresse im Netz und den 6 Prüfwörtern (mit demselben Umschalter „Wörter | Emojis | Zeichen“ über der Liste). Es gibt **keine Zahl zum Abtippen und keinen Haken**.
- Der Knopf „Diese 2 PCs zulassen“ ist **nie vorausgewählt und nicht fokussiert**; der Fokus startet auf „Später entscheiden“. Der Knopf ist
  erst bedienbar, nachdem die Liste vollständig sichtbar war (bis zum Ende gescrollt bzw. alle Zeilen angezeigt).
- Die vollständigen Prüfnummern stehen pro Zeile unter „Technische Details (für die IT)“.
- Geräte mit Warnung oder Sperre sind nicht dabei.
- Schlägt das Zulassen für einzelne PCs fehl, zeigt der Dialog: „✖ Zulassen ist fehlgeschlagen für: PC-0933. PC-0922 wurde zugelassen. Der
  Alarm funktioniert unverändert.“ Knöpfe: „Für PC-0933 erneut versuchen“ und „Später entscheiden“.

## 4. Gerät hat sich verändert (Sicherheitsereignis)

„Warnung ansehen“ öffnet diesen Dialog. Der sichere Standard ist „Gerät sperren“.

```
┌─ Gerät hat sich verändert ─────────────────────────────────────────────┐
│ ✖ PC-0107 (Lager 3) meldet sich anders als bei der Zulassung.          │
│                                                                        │
│ Was sich geändert hat: der Ausweis des PCs (seine Prüfwörter).         │
│ Seit wann: erstmals bemerkt am 08.12.2026 um 09:15.                    │
│                                                                        │
│ Solange Sie nichts tun:                                                │
│   Der Alarm läuft auf diesem PC weiter und er bekommt weiter           │
│   Einstellungen. Wenn der PC nicht der ist, für den Sie ihn halten,    │
│   kann ein fremder PC Einstellungen oder Alarme empfangen.             │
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
│ Zugelassen war:  Birne · Wolke · Anker · Tisch · Fuchs · Segel         │
│ Jetzt gemeldet:  Mühle · Gabel · Ente · Lampe · Reis · Brücke          │
│ Beide vollständigen Prüfnummern (zum genauen Vergleich):               │
│   3F9A 07C1 B2D4 5E60 9A11 C3F8 55D2 0B7E … [ Kopieren ]               │
│   9B20 5D11 E7A3 4C08 12FD 6A90 B3E1 77CD … [ Kopieren ]               │
│                                                                        │
│ ▸ Technische Details (für die IT)                                      │
│                                                                        │
│ Wird in der Liste aller Änderungen vermerkt (wer, wann, welcher PC).   │
│                                                                        │
│  [ Gerät sperren ]  [ Später entscheiden ]                             │
│  [ Neues Gerät zulassen … ]  (kleiner, nachrangiger Knopf)             │
└────────────────────────────────────────────────────────────────────────┘
```

- „Gerät sperren“ ist der Standardknopf (hervorgehoben, Fokus). Die Rückfrage wiederholt die Folge: „Dieser PC bekommt keine Alarme und
  keine Einstellungen mehr, bis Sie ihn wieder zulassen.“
- **Bis zur Entscheidung bekommt der PC weiter Einstellungen** (steht im Dialog, siehe „Solange Sie nichts tun“). Die Empfehlung lautet
  „Im Zweifel: sperren“.
- „Später entscheiden“ schließt den Dialog ohne Änderung; die Warnung in der Geräteliste bleibt oben stehen, der PC bleibt unverändert
  (Alarm und Einstellungen laufen weiter), und die Warnung erscheint bei jedem Öffnen des Geräte-Tabs erneut.
- „Neues Gerät zulassen …“ verlangt eine zweite Rückfrage mit dem Satz „Ich habe geprüft, dass dieser PC neu aufgesetzt wurde.“
  und einem Haken, den man setzen muss; auch dort stehen Prüfwörter **und** vollständige Prüfnummern (alt und neu). Ein zweiter Mensch muss nicht zustimmen (Entscheidung Projektleitung), aber der Vorgang steht mit
  Wer, Wann und beiden Prüfnummern in der Liste aller Änderungen.
- Schlägt das Sperren fehl: „✖ Sperren ist fehlgeschlagen. PC-0107 ist noch nicht gesperrt. Bitte versuchen Sie es noch einmal. Klappt es
  wieder nicht, wenden Sie sich an Ihre IT. Haben Sie keine eigene IT, wenden Sie sich an [Kontakt Installationspartner/Support].“

## 4a. Gesperrtes Gerät wieder zulassen (Entsperren)

Gesperrte Geräte stehen weiter in der Geräteliste (Zulassung: „✖ gesperrt“) mit dem Knopf „PC-0311 wieder zulassen …“. Er ist nur an einem
PC mit Admin-Rechten sichtbar und führt in dieses Fenster. Es gelten dieselben Prüfungen wie bei „PC zulassen“; zusätzlich steht dort,
warum und von wem der PC gesperrt wurde.

```
┌─ Gesperrten PC wieder zulassen ────────────────────────────────────────┐
│ PC-0311 (Archiv) wurde am 05.12.2026 von a.leiter gesperrt.            │
│                                                                        │
│ Solange der PC gesperrt ist, bekommt er keine Alarme und keine         │
│ Einstellungen. Wenn Sie ihn wieder zulassen, bekommt er beides wieder. │
│ Wenn Sie hier etwas bestätigen, das nicht stimmt, kann ein fremder PC  │
│ Einstellungen oder Alarme empfangen.                                   │
│                                                                        │
│ Kennen Sie diesen PC und diese Person?                                 │
│  Raum: Archiv · Nutzer: m.muster · PC-Adresse im Netz: 192.168.10.77   │
│ Prüfwörter: Pilz · Kanne · Wiese · Rabe · Stein · Tuch                 │
│ Stimmen sie mit der Anzeige am PC überein?                             │
│   ( ) Ja, sie stimmt überein.                                          │
│   ( ) Nein, sie stimmt nicht überein.                                  │
│   ( ) Ich kann den PC gerade nicht ansehen.                            │
│                                                                        │
│ ▸ Technische Details (für die IT)                                      │
│                                                                        │
│ Wird in der Liste aller Änderungen vermerkt (wer, wann, welcher PC).   │
│                                                                        │
│  [ PC gesperrt lassen ]              [ PC-0311 wieder zulassen ]       │
└────────────────────────────────────────────────────────────────────────┘
```

- Der Fokus startet auf „PC gesperrt lassen“ (sicherer Standard). „PC-0311 wieder zulassen“ ist nur bei „Ja, sie stimmt überein.“
  bedienbar; „Nein“ und „Ich kann den PC gerade nicht ansehen“ führen nur zu „PC gesperrt lassen“.
- Ein Fehlschlag zeigt „✖ Zulassen ist fehlgeschlagen. PC-0311 bleibt gesperrt.“ mit „Erneut versuchen“ und „PC gesperrt lassen“.
- Hat sich der Ausweis des gesperrten PCs inzwischen geändert (neue Prüfnummer), zeigt das Fenster zusätzlich die alten und neuen
  Prüfwörter **und** die vollständigen Prüfnummern und verlangt wie bei „Neues Gerät zulassen“ den Haken „Ich habe geprüft, dass dieser PC neu aufgesetzt wurde.“

## 5. Meldungen (alle mit Lösungsweg, Alarm-Auswirkung zuerst)

Jede Meldung für alle endet bei Bedarf mit: „Haben Sie keine eigene IT, wenden Sie sich an *\[Kontakt Installationspartner/Support\]*.“

| Anlass | Text für alle | Technische Details (für die IT) |
|---|---|---|
| Dieser PC darf nicht speichern | „Ihre Änderung wurde nicht gespeichert. Der Alarm funktioniert unverändert. Bitte wenden Sie sich an Ihre IT. Haben Sie keine eigene IT, wenden Sie sich an [Kontakt Installationspartner/Support].“ | „Dieser PC kann nicht signieren. Dashboard mit dem Windows-Konto öffnen, das bei der Installation als Admin bestätigt wurde (erwartet: *Kontoname*), oder den Admin-Installer erneut ausführen (Reparatur).“ |
| Einstellungen kommen von einem gesperrten PC mit Admin-Rechten | „Der Alarm funktioniert unverändert. Die aktuellen Einstellungen wurden an einem PC gespeichert, der inzwischen gesperrt ist (*PC-Name*, zuletzt am *Zeitpunkt*). Dieser PC darf keine Einstellungen mehr ändern. Schauen Sie sich die Änderungen an, die von ihm stammen, bevor Sie neu speichern.“ Knopf: „Änderungen ansehen“ (öffnet die Liste aller Änderungen, danach erst „Diese Einstellungen neu übernehmen“). | „Auf einem gültigen PC mit Admin-Rechten speichern, damit die Einstellungen neu signiert werden.“ |
| Einstellungen für PCs, die noch nicht aktualisiert sind, zu groß | „PCs, die noch nicht auf die neue Version aktualisiert sind, bekommen diese Änderung erst nach ihrem Update. Der Alarm funktioniert dort mit dem bisherigen Stand weiter.“ Darunter: „Betroffen: 3 PCs“ mit aufklappbarer Liste (Name, Raum). | „Die Einstellungen überschreiten 8 KiB für Geräte mit Version 0.46.1; diese behalten ihren alten Stand, bis sie aktualisiert sind.“ |

## 6. Prüfwörter und Prüf-Emojis (Ableitung, Listen, Grenzen)

Hintergrund: Eine lange Prüfnummer ist am Telefon abstrakt und fehleranfällig. Wie bei der Geräteprüfung in Matrix wird aus der
Prüfnummer eine kurze, sprechbare Darstellung abgeleitet. Die Prüfnummer selbst ändert sich nicht und bleibt die einzige echte Kennung.

### Für die Anwender (Laiensprache)

Am Telefon: Der Admin sagt „Bitte öffnen Sie das HälpMi-Symbol unten rechts neben der Uhr und dann ‚Info‘. Dort stehen 6 Wörter. Ich
lese Ihnen meine vor; sagen Sie mir, ob sie genau gleich sind.“ Gleich → „Ja, sie stimmt überein.“ Nicht gleich oder unsicher → „Später
entscheiden“. Emojis sind eine zusätzliche Ansicht; jedes hat einen Wortnamen und wird vom Screenreader vorgelesen.

### Für die IT: Ableitung

Beide Darstellungen sind **deterministisch** und werden aus der **vollständigen Prüfnummer** (64 Hex-Zeichen = SHA-256 über den
öffentlichen Schlüssel, `Fingerabdruck`) berechnet, nie aus dem gekürzten Ende. Nichts wird gespeichert; jedes Gerät rechnet gleich.

| | Prüfwörter | Prüf-Emojis |
|---|---|---|
| Eingabe | die 32 Bytes der Prüfnummer | dieselben 32 Bytes |
| Hash | SHA-256 über `"HaelpMi-Pruefwoerter-v1"` + Byte `0x00` + 32 Bytes | SHA-256 über `"HaelpMi-Pruefemojis-v1"` + Byte `0x00` + 32 Bytes |
| Genutzte Bits | die ersten 66 Bits, je 11 Bit → Index 0–2047 | die ersten 48 Bits, je 6 Bit → Index 0–63 |
| Ausgabe | 6 Wörter aus der festen Liste (Version `v1`) | 8 Symbole aus der festen Tabelle (Version `v1`) |
| Bitzahl | 66 | 48 |

- Die feste Kennung („Domain-Trennung“) sorgt dafür, dass Wörter und Emojis unabhängig voneinander entstehen. Die **Versionsnummer `v1` ist
  Teil der Kennung**: Eine geänderte Liste bekäme `v2`; `v1` bleibt unverändert in der Logik, solange Geräte dieser Version im Umlauf sind.
- Zusammenhang zur bestehenden Logik: `Fingerabdruck` (SHA-256, 64 Hex-Zeichen, `Fingerabdruck.cs`) und `GeraeteProtokoll.Anzeige` (zeigt
  heute nur die in 4er-Gruppen gegliederte volle Prüfnummer) bleiben unverändert. Die Ableitung ist rein additiv. Das Protokoll von Zulassen und
  Sperren speichert weiter nur die volle Prüfnummer; die Wörter werden bei der Anzeige berechnet. Eine Änderung am Format der Prüfnummer
  aus AP 1–3 ist nicht nötig. Die bisher gezeigten „12 Zeichen“ entsprechen ebenfalls 48 Bit; die Emojis sind also nicht schwächer als
  das bisherige Ende der Prüfnummer, die Wörter sind mit 66 Bit stärker.

### Grenze (ehrlich)

Die Wörter und Emojis zeigen nur einen Teil der 256 Bit. Wer sehr viel Rechenleistung hat und gezielt einen eigenen Schlüssel sucht,
dessen Prüfwörter zu denen eines echten PCs passen, braucht bei 48 Bit einen Aufwand, den man mit Grafikkarten für einen gezielten Angriff
nicht ausschließen kann; bei 66 Bit ist er deutlich höher, aber nicht unmöglich. Daher gilt:

- **Wörter sind der Standard**, Emojis nur als zusätzliche Ansicht (nie als einzige Prüfung).
- Bei „Gerät hat sich verändert“ und „Neues Gerät zulassen“ (Abschnitte 4 und 4a) steht **zusätzlich die vollständige Prüfnummer** im Dialog.
- Der Angreifer müsste außerdem im selben Netz sein und der Admin müsste den Vergleich trotz Abweichung mit „Ja“ bestätigen; die Prüfwörter
  ersetzen nicht die Vertrauenskette (Beitrittsschlüssel, Ausweis), sondern ergänzen sie als menschliche Gegenprobe.
- Für den Nutzer wird die Grenze nicht erklärt (Laien), steht aber unter „Technische Details (für die IT)“.

### Entwurf der Wortliste (2048 Wörter, Version `v1`)

Die Liste kommt später als Datei ins Repo (Name z. B. `Pruefwoerter.v1.txt`, ein Wort pro Zeile, Index = Zeilennummer − 1) und wird mit
einer Prüfsumme in den Tests festgeschrieben. Auswahlregeln (Entwurf):

- Deutsche Hauptwörter, 4–7 Buchstaben, ohne Umlaut und ß am Wortanfang, eindeutig und gut sprechbar, kein Eigenname, kein Wort mit
  Gewaltbezug, Sexualbezug oder Bezug zu Alarm/Notfall.
- Keine zwei Wörter mit gleicher oder sehr ähnlicher Aussprache (z. B. nicht gleichzeitig „Mai“ und „Mei“, „Waage“ und „Wache“, „Rad“
  und „Rat“; Mindestabstand zwei Buchstaben) und keine Wörter, die Teil eines anderen Wortes der Liste sind.
- Einfach zu schreiben (keine seltene Rechtschreibung) und am Telefon auch bei schlechter Verbindung eindeutig zu verstehen.
- Die ersten Einträge als Muster: `Anker`, `Apfel`, `Birne`, `Brücke`, `Dach`, `Ente`, `Fuchs`, `Gabel`, `Kanne`, `Kerze`, `Lampe`,
  `Möwe`, `Mühle`, `Nebel`, `Pilz`, `Rabe`, `Reis`, `Segel`, `Stein`, `Tinte`, `Tisch`, `Tuch`, `Wiese`, `Wolke`, `Zebra` …
- **Offen:** Die vollständige Liste (2048 Wörter) ist noch nicht ausgearbeitet; sie wird nach der Freigabe dieses Entwurfs erstellt und
  einmal von Hannes durchgesehen. Die Beispiele in den Dialogen oben sind erfunden.

### Entwurf der Emoji-Tabelle (64 Symbole, Version `v1`)

Index = Reihenfolge von links nach rechts, oben nach unten (0–63). Jedes Symbol hat einen festen Wortnamen für Screenreader und Telefon.

| Spalte 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 |
|---|---|---|---|---|---|---|---|
| 🐶 Hund | 🐱 Katze | 🐟 Fisch | 🐦 Vogel | 🐴 Pferd | 🐮 Kuh | 🦋 Schmetterling | 🐝 Biene |
| 🐢 Schildkröte | 🐸 Frosch | 🦉 Eule | 🐧 Pinguin | 🐘 Elefant | 🐌 Schnecke | 🦀 Krebs | 🦔 Igel |
| 🌳 Baum | 🌸 Blume | 🌵 Kaktus | 🍄 Pilz | ☀️ Sonne | 🌙 Mond | ⭐ Stern | ☁️ Wolke |
| ☂️ Regenschirm | ❄️ Schneeflocke | 🔥 Flamme | 💧 Tropfen | ⚡ Blitz | 🌈 Regenbogen | ⛰️ Berg | 🌊 Welle |
| 🍎 Apfel | 🍌 Banane | 🍒 Kirsche | 🍋 Zitrone | 🥕 Karotte | 🍞 Brot | 🧀 Käse | 🍰 Kuchen |
| ☕ Kaffeetasse | 🍇 Traube | 🏠 Haus | 🚗 Auto | 🚲 Fahrrad | 🚢 Schiff | ✈️ Flugzeug | 🚆 Zug |
| 🚀 Rakete | ⚓ Anker | 🔔 Glocke | 🔑 Schlüssel | ⏰ Uhr | 📖 Buch | ✏️ Stift | ✂️ Schere |
| 🔨 Hammer | 🔍 Lupe | 💡 Lampe | 🎸 Gitarre | 🎈 Ballon | 🎁 Geschenk | 🚩 Flagge | 📷 Kamera |

Auswahlregeln: keine Gesichter außer Tieren, keine Symbole mit Hautton, keine Flaggen von Ländern, keine ähnlichen Paare (zum Beispiel nicht
gleichzeitig Uhr und Wecker). Jede Plattform stellt Emojis etwas anders dar; deshalb steht der Wortname immer darunter.

### Code-Aufwand (nicht Teil dieses Entwurfs)

Kleine Ableitungsfunktion in `HaelpMi.Core` (SHA-256 + Bit-Auswahl, keine neue Abhängigkeit), Wortliste und Emoji-Tabelle als Ressourcen
mit Prüfsumme, Tests (feste Beispielwerte, Eindeutigkeit der Listen, Prüfsumme, stabile Ausgabe) und das **neue Info-Fenster im Agent**
(heute fehlt dort jede Prüfnummern-Anzeige) mit dem Umschalter. Schätzung: Funktion und Tests ½ Tag, Wortliste mit Durchsicht ½–1 Tag,
Info-Fenster mit Umschalter und Barrierefreiheit 1 Tag, Anpassung der Dialoge dieses Entwurfs im Fensterbau ohnehin eingeplant.

## Frühere Entscheidungen zu diesem Entwurf (Projektleitung, 08.12.2026)

- „Alle angezeigten zulassen“ wird angeboten, mit Anzahl und Liste in der Rückfrage; Geräte mit „Gerät hat sich verändert“ gehen nie in die
  Sammelzulassung, nur einzeln über „Warnung ansehen“. Runde 3: höchstens 5 Geräte. Runde 4: Gerät-für-Gerät-Liste statt Abtippen der Zahl.
- Die erste Bestätigung zeigt die Anzahl der Änderungen der letzten 30 Tage.
- „Neues Gerät zulassen“ braucht kein Vier-Augen-Prinzip, aber eine zweite Rückfrage und einen Eintrag in der Liste aller Änderungen.
- Runde 4: Keine Umgehungen (kein Haken „Listen geprüft“, kein Zulassen ohne Vergleich der Prüfnummer); nur PCs mit Admin-Rechten dürfen
  zulassen und sperren; Entsperren über Abschnitt 4a.
- Runde 5 (Anregung Hannes, 08.12.2026): Prüfwörter (6 Wörter, 66 Bit) als Standard statt der 12 Zeichen, Emojis (8, 48 Bit) und Zeichen
  als Umschalter; bei „Gerät hat sich verändert“ zusätzlich die volle Prüfnummer. Die Erstbestätigung ist einmalig. Das Info-Fenster am PC
  mit den Prüfwörtern ist noch zu bauen.

## Protokoll in der Logik (#343)

Die Zusage „Jede Zulassung und Sperre steht in der Liste aller Änderungen (wer, wann, Prüfnummer)“ ist in der Logik umgesetzt:
`SharedConfig.DeviceApprovalLog`, Anzeige über `GeraeteProtokoll.Anzeige`, Beschreibung in `signierte-konfiguration.md`. Zwei Abweichungen
vom Entwurf: Fehlversuche stehen nur im lokalen Audit-Log dieses PCs, nicht in der Liste aller Änderungen; die Liste zeigt Zulassen und
Sperren getrennt von den Änderungen an Gruppen und Alarmarten (eigene Quelle, die Oberfläche führt beide zusammen).
