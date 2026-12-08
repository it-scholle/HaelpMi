# Entwurf der Oberfläche: Bereich „Updates“ im Dashboard (AP 7)

**Status: zur Abnahme durch Hannes (Runde 2, überarbeitet nach dem Persona-Test vom 08.12.2026). Hannes prüft nur noch die UI-Texte; die Logik-Lücken L1–L5 sind entschieden (Abschnitt „Lücken in der Logik“).** Das Ticket #324 verlangt, dass die
Oberfläche vorher als Mockup abgenommen wird. Gebaut ist bisher nur die Logik (`docs/wissen/update-verteilung.md`); die Fenster unten werden
erst nach „Hannes hat freigegeben“ umgesetzt. Alle Bausteine kommen aus dem Design-System (`design/KATALOG.md`), nichts davon wird neu
gestaltet. Aufbau und Regeln folgen dem Entwurf für AP 4 (`docs/wissen/mockup-signierte-konfiguration.md`); wo dort schon etwas festgelegt
ist (Wortliste, Prüfnummer, Kontakt-Hinweis), gilt es hier unverändert.

Stellen, an denen die Oberfläche etwas zeigt, was früher in der Logik fehlte, sind mit **[L1 …]** markiert; unten unter „Lücken in der Logik“
steht, wie jede Lücke geschlossen oder entschieden wurde.

## Einleitung (steht ganz oben im Bereich, kurz und mit Beispiel)

> **So funktioniert es:** Ein Update ist eine neue Fassung von HälpMi (zum Beispiel 1.0.1). Sie wird zuerst nur auf *diesem* PC eingespielt.
> Läuft dort alles, geben Sie sie **einmal für alle PCs frei**. Danach holen sich die PCs das Update selbst, einer nach dem anderen und nie
> mitten in einem Alarm.
>
> **Der Alarm bleibt dabei immer in Betrieb.** Klappt es bei einem PC nicht, stellt er den alten Stand selbst wieder her.

Dieser Text steht als einklappbarer Hinweis („Was bedeutet das?“), beim ersten Öffnen aufgeklappt.

## Regeln für alle Texte (zusätzlich zu den Regeln im Entwurf für AP 4)

- **Laiensprache.** Kein Dialog hat mehr als 2–3 Sätze Fließtext; alles andere sind Listen oder steht hinter „Technische Details“. Neue Wörter
  dieses Bereichs:

  | Nicht verwenden | Stattdessen |
  |---|---|
  | Version, Stand der Software | Update (Einleitung erklärt es); in Tabellen die Spalte „Software“ mit Kurzhilfe „Die Nummer zeigt, wie neu die Software ist.“ |
  | zugelassen | vom Admin bestätigt („Der Admin hat diesen PC als zugehörig bestätigt.“) |
  | Admin-Schlüssel, Freigabe signieren, Epoche, Nummer | bestätigen; „erneut bestätigen“ nach einer Sicherheitsänderung |
  | Update-Paket, Manifest, Installer, Prüf-Datei, .manifest | Update-Datei und Begleit-Datei (Dateinamen stehen nur als Beispiel im Feld) |
  | Sicherheitsliste, Sperrliste, Vertrauensliste | Sicherheitsliste (immer mit dem Satz aus Abschnitt 9: „Das ist eine Liste des Anbieters, die sagt, welchen Geräten nicht mehr zu trauen ist. Sie müssen sie nie von Hand ändern.“) |
  | Sicherheitsänderung | „Der Anbieter hat die Sicherheitsliste geändert, zum Beispiel weil ein Admin-PC verloren ging.“ |
  | Welle, Rollout | nacheinander („Erste PCs zuerst“) |
  | Rollback, Rückweg | alter Stand wird wiederhergestellt |
  | Aktualitätsprüfung, Challenge | (kommt in der Oberfläche nicht vor; nur unter „Technische Details“) |
  | Verteiler, Admin-PC als Quelle | PC mit Admin-Rechten, von dem die PCs die Update-Datei holen |

- **Zahlen nie unerklärt.** Jede Zahl steht mit ihrer Bedeutung („23 PCs insgesamt, 21 vom Admin bestätigt, 2 noch nicht“). Im ganzen
  Bereich gelten dieselben Zahlen: 23 PCs, davon 21 bestätigt und 2 nicht bestätigt (siehe Abschnitt 4); „Anhalten bei 3 Fehlern oder
  10 % der PCs“ immer in dieser Schreibweise.
- **Auswirkung auf den Alarm zuerst.** Jeder Dialog und jede Meldung nennt im ersten Satz, ob der Alarm weiter funktioniert, und danach,
  was sich für einen PC ändert (kurze Pause beim Einspielen, siehe Abschnitt 8).
- **Knöpfe sagen, was danach passiert** („Lösung ansehen“, „Nur diesen PC aktualisieren“, „Für alle PCs freigeben“). Verboten sind „OK“,
  „Weiter“, „Stimmt“, „Was tun?“, „Abbrechen“ ohne Folge. Knöpfe mit Folgen für andere PCs nennen die Folge in einem Satz direkt darüber
  (z. B. Abschnitt 5).
- **Sichere Standardknöpfe.** Der Fokus startet in jedem Dialog auf dem Knopf, der nichts ändert („Nichts ändern“, „Später entscheiden“,
  „In 1 Stunde erinnern“), nie auf „Für alle PCs freigeben“. Ausnahme ist nur „Verteilung anhalten“ (Abschnitt 5): Dort ist das Anhalten
  der sichere Weg und deshalb fokussiert.
- **Keine Umgehungen.** Es gibt keinen Haken, keine Option und keinen Zusatzknopf, der einen Schritt überspringt: Für alle PCs kann erst
  freigegeben werden, wenn dieser PC das Update erfolgreich betreibt; die Update-Datei wird nur angenommen, wenn sie vom Anbieter stammt
  und vollständig ist; eine angehaltene Verteilung startet nur durch eine neue, bewusst bestätigte Freigabe.
- **Nur PCs mit Admin-Rechten.** („Admin-Rechte“ heißt: Dieser PC ist der, an dem Einstellungen geändert werden.) Einlesen, Freigeben,
  Anhalten und Sicherheitsliste einlesen gehen nur dort, und nur im Windows-Konto, das bei der Installation als Admin bestätigt wurde. Auf
  allen anderen PCs ist der Bereich eine reine Anzeige; über der Liste steht: „Einlesen und Freigeben geht nur an einem PC mit
  Admin-Rechten.“
- **Hilfe holen.** Überall, wo „Wenden Sie sich an Ihre IT“ steht, folgt: „Haben Sie keine eigene IT? Dann wenden Sie sich an
  *\[Kontakt Installationspartner/Support – Platzhalter, wird je Kunde im Install-Creator hinterlegt\]*.“ Fehlt der Kontakt, steht dort: „Der
  Kontakt Ihres Installationspartners steht in den Unterlagen zur Installation.“ (Gleiche Regel wie in AP 4.)
- **Technik nur hinter „Technische Details (für die IT)“.** Dateiprüfsummen, Nummer der Freigabe, Fehlercodes und Prüfnummern stehen nur
  dort, einklappbar, standardmäßig zu, kopierbar.
- **Nie nur Farbe.** Jeder Zustand hat Symbol **und** Text (✔ aktuell, ⏳ wartet, ! fehlgeschlagen, ■ angehalten) und einen
  Screenreader-Namen. Alles ist per Tastatur bedienbar, Fokusreihenfolge von oben nach unten, Tabellen mit Spaltenüberschriften.
- **Protokoll.** Jede Freigabe, jeder Stopp, jedes Anhalten und jede neue Sicherheitsliste wird in der Liste aller Änderungen festgehalten
  (wer, wann, welches Update). Jeder Dialog nennt das in einer Zeile unten.
- **Keine Wartezeit ohne Anzeige.** Alles, was länger als etwa eine Sekunde dauert (Datei prüfen, Stand abfragen), zeigt sofort das
  Grundgerüst mit Platzhaltern und eine Ladeanzeige; der zuletzt bekannte Stand bleibt sichtbar („Angezeigt wird der Stand von 11:42“).

## 1. Übersicht „Updates“

Ein Bereich im Dashboard, ein eigener Reiter. Ganz oben steht **eine** Zeile „Was jetzt zu tun ist“ mit **einem** Knopf; darunter nur der
aktuelle Schritt, hervorgehoben. Erledigte und spätere Schritte sind unter „Alle Schritte ansehen“ eingeklappt. Es gibt nur einen Weg zu
jeder Aufgabe.

```
┌─ Updates ──────────────────────────────────────────────────────────────┐
│ ▸ Was bedeutet das?                                                    │
│                                                                        │
│ Was jetzt zu tun ist:                                                  │
│ ► Das Update läuft auf diesem PC einwandfrei. Geben Sie es für alle    │
│   PCs frei.                          [ Für alle PCs freigeben … ]      │
│                                                                        │
│ Der Alarm funktioniert auf allen PCs. 14 von 23 PCs haben das Update.  │
│                                                                        │
│ Schritt 3 von 3: Für alle PCs freigeben                                │
│   Dieser PC (PC-0815, Empfang) läuft seit 1 Std. 23 Min. mit dem       │
│   Update 1.0.1, ohne Fehler.                                           │
│                                                                        │
│ ▸ Alle Schritte ansehen (1 eingelesen ✔, 2 dieser PC ✔)                │
│ ▸ Technische Details (für die IT)                                      │
│                                                                        │
│ PCs                            (zuletzt aktualisiert um 12:03)  ⟳      │
│  PC          Raum      Software   Update                               │
│  PC-0815     Empfang   1.0.1      ✔ aktuell                            │
│  PC-0922     Büro 12   1.0.0      ⏳ wartet                             │
│  PC-0107     Lager 3   1.0.0      ! fehlgeschlagen  [ Lösung ansehen ] │
│  PC-0311     Archiv    1.0.0      ⏳ ausgeschaltet                      │
│                                                                        │
│ Wird in der Liste aller Änderungen vermerkt (wer, wann, welches Update).│
└────────────────────────────────────────────────────────────────────────┘
```

- **Die Zeile „Was jetzt zu tun ist“** zeigt immer genau eine Aufgabe und ihren Knopf; ohne Aufgabe steht dort „Nichts zu tun.“
  Sie folgt dem Zustand:

  | Zustand | Text | Knopf |
  |---|---|---|
  | Nichts eingelesen | „Lesen Sie das Update ein, das Sie vom Anbieter bekommen haben.“ | „Update-Dateien einlesen …“ |
  | Eingelesen, dieser PC noch alt | „Spielen Sie das Update zuerst nur auf diesem PC ein.“ | „Nur diesen PC aktualisieren …“ |
  | Dieser PC läuft mit dem Update | „Das Update läuft auf diesem PC einwandfrei. Geben Sie es für alle PCs frei.“ | „Für alle PCs freigeben …“ |
  | Verteilung läuft | „Nichts zu tun. Die PCs aktualisieren sich nacheinander.“ | (keiner; „Verteilung anhalten …“ steht in der Tabelle darunter) |
  | Automatisch angehalten | „Die Verteilung wurde angehalten. Sehen Sie sich die PCs mit ! an.“ | „Fehlgeschlagene PCs ansehen“ |
  | Neu bestätigen offen | „Bitte bestätigen Sie die Freigabe erneut (Sicherheitsliste geändert).“ | „Freigabe erneut bestätigen …“ |
  | PC ohne Admin-Rechte | „Nichts zu tun. Einlesen und Freigeben geht nur an einem PC mit Admin-Rechten.“ | (keiner) |

- **Schrittfolge:** Es steht nur der aktuelle Schritt offen („Schritt 3 von 3“). Die anderen Schritte stehen unter „Alle Schritte ansehen“
  mit ✔ oder ausgegraut und dem Grund („Erst nach dem Einlesen möglich.“, „Erst möglich, wenn dieser PC das Update erfolgreich
  betreibt.“); der Screenreader liest den Grund mit.
- **Zustände der Spalte „Update“:**
  - ✔ *aktuell*: Der PC hat das freigegebene Update.
  - ⏳ *wartet*: Der PC ist noch nicht an der Reihe oder aktualisiert sich erst nach einem laufenden Alarm. Hier ist nichts zu tun. Ein eigener
    Zustand „verschoben, es läuft ein Alarm“ ist in 1.0 bewusst nicht vorgesehen (**[L3]**, Folgeticket für 1.1).
  - ⏳ *ausgeschaltet*: Der PC hat sich seit der Freigabe nicht gemeldet und aktualisiert sich nach dem nächsten Anmelden von selbst.
  - ! *fehlgeschlagen* mit „Lösung ansehen“ (Abschnitt 7).
  - ■ *angehalten*: Die Verteilung ist angehalten, der PC bekommt nichts mehr.
  - „PC nicht bestätigt“: Der Admin hat diesen PC noch nicht als zugehörig bestätigt (aus AP 4). Er kommt zuletzt dran (Abschnitt 4).
- Ist **keine Freigabe für alle PCs** erteilt, steht statt der Spalte „Update“: „Keine Verteilung aktiv.“
- **Wer und wann:** Bei Freigabe und Stopp steht direkt im Bereich eine Zeile: „Freigegeben von PC-0815 (Empfang) am 08.12.2026 um 11:50.“
  bzw. „Angehalten von PC-0922 (Büro 12) am 08.12.2026 um 12:10.“ Bei automatischem Anhalten: „Angehalten von selbst am … um …
  (3 PCs ohne Erfolg).“ **[L2]** Name und Uhrzeit stehen in der signierten Freigabe bzw. im Stopp; beim automatischen Anhalten merkt sie der PC lokal.
- Auf PCs ohne Admin-Rechte fehlen alle Knöpfe; die Tabelle ist nur Anzeige.
- **Technische Details (für die IT):** Nummer der Freigabe und Stand der Sicherheitsliste, die letzte Meldung je PC mit Fehlercode,
  Prüfnummer der PCs mit Admin-Rechten, die Update-Dateien dieses PCs (Größe, Prüfsumme), [ Kopieren ].

## 2. Update-Datei einlesen

Die zwei Dateien eines Updates (Update-Datei und Begleit-Datei) bekommt der Admin vom Anbieter, in der Regel per Download oder auf einem
Datenträger. Der Dialog sagt das und nennt den Ansprechpartner.

```
┌─ Update einlesen ──────────────────────────────────────────────────────┐
│ Dabei ändert sich auf keinem PC etwas. Der Alarm funktioniert          │
│ unverändert.                                                           │
│                                                                        │
│ Wählen Sie die zwei Dateien, die Sie vom Anbieter bekommen haben:      │
│   Update-Datei:    [ HaelpMi-Update-1.0.1.exe       ] [ Auswählen … ]  │
│   Begleit-Datei:   [ HaelpMi-Update-1.0.1.manifest  ] [ Auswählen … ]  │
│                                                                        │
│ Keine Dateien? Fragen Sie Ihre IT oder Ihren Installationspartner      │
│ [Kontakt Installationspartner/Support].                                │
│                                                                        │
│ ▸ Technische Details (für die IT)                                      │
│                                                                        │
│  [ Nichts ändern ]                         [ Dieses Update einlesen ]  │
└────────────────────────────────────────────────────────────────────────┘
```

- Nach der Auswahl prüft der PC beide Dateien (Ladeanzeige) und zeigt: „✔ Die Dateien stammen vom Anbieter und gehören zusammen (Update
  1.0.1).“ Erst dann ist „Dieses Update einlesen“ bedienbar. Der Fokus startet auf „Nichts ändern“.
- **Fehlerfälle (jede Meldung nennt zuerst den Alarm und einen Lösungsweg):**

  | Fall | Text für alle |
  |---|---|
  | Dateien passen nicht zusammen | „Der Alarm funktioniert unverändert. Die beiden Dateien gehören nicht zum selben Update. Laden Sie beide noch einmal vom Anbieter herunter.“ |
  | Datei stammt nicht vom Anbieter oder ist beschädigt | „Der Alarm funktioniert unverändert. Diese Datei wurde nicht angenommen, weil sie nicht vom Anbieter stammt oder beschädigt ist. Laden Sie sie noch einmal herunter. Klappt es wieder nicht, wenden Sie sich an Ihre IT (oder an den Support, Kontakt siehe oben).“ |
  | Dieses Update ist schon eingelesen, aber anders | „Der Alarm funktioniert unverändert. Für dieses Update liegt schon eine andere Datei vor, es wurde nichts geändert. Wenden Sie sich an Ihre IT (oder an den Support).“ |
  | Speichern nicht möglich | „Der Alarm funktioniert unverändert. Die Dateien konnten nicht abgelegt werden (zu wenig Platz oder kein Zugriff). Schaffen Sie Platz oder wenden Sie sich an Ihre IT.“ |

  Technische Details nennen jeweils den Grund (z. B. „Signatur ungültig“, „Größe weicht ab“).
- Brückenversion: Verlangt das Update eine ältere Fassung als Zwischenschritt, fragt der Dialog nach einer **dritten** Datei („Zwischenstand
  1.0.0 – diese brauchen PCs, die noch sehr alt sind“) und zeigt, welche PCs betroffen sind. Ohne sie steht: „Sehr alte PCs bleiben auf ihrem
  Stand, bis Sie die Zwischendatei einlesen. Der Alarm funktioniert dort weiter.“

## 3. Zuerst nur dieser PC

Erscheint nach dem Einlesen als aktueller Schritt. Auf diesem PC wird das Update zuerst eingespielt, bevor ein anderer PC es bekommt.

```
┌─ Zuerst nur diesen PC aktualisieren ───────────────────────────────────┐
│ Der Alarm bleibt auf allen anderen PCs unverändert in Betrieb. Auf     │
│ diesem PC (PC-0815, Empfang) dauert das Einspielen etwa eine halbe     │
│ Minute; in dieser Zeit kann er keinen Alarm auslösen. Klappt etwas     │
│ nicht, stellt er den alten Stand selbst wieder her.                    │
│                                                                        │
│ Danach gibt es noch keine Freigabe für andere PCs.                     │
│                                                                        │
│ Wird in der Liste aller Änderungen vermerkt (wer, wann, welches Update).│
│                                                                        │
│  [ Nichts ändern ]              [ Nur diesen PC aktualisieren ]        │
└────────────────────────────────────────────────────────────────────────┘
```

- Der Dialog bestätigt automatisch mit dem Schlüssel dieses Admin-PCs; Windows fragt dafür nichts. Lässt sich nicht bestätigen (anderes
  Windows-Konto): „Ihre Freigabe wurde nicht gespeichert. Der Alarm funktioniert unverändert. Öffnen Sie das Dashboard mit dem
  Windows-Konto, das bei der Installation als Admin bestätigt wurde (*Kontoname*), oder wenden Sie sich an Ihre IT (oder den Support).“
  Unter Technische Details: „Admin-Schlüssel nicht nutzbar für dieses Konto.“
- Nach dem Klick: Fortschritt („Update wird heruntergeladen / eingespielt / geprüft“) und danach der nächste Schritt mit ✔ oder, bei
  Fehlschlag, „! Auf diesem PC hat es nicht geklappt. Der alte Stand ist wieder da; der Alarm funktioniert. Es wurde nichts an andere PCs
  verteilt.“ mit Lösungsweg (Abschnitt 7).
- Wartet das Einspielen wegen eines laufenden Alarms: „Auf diesem PC läuft gerade ein Alarm. Das Update wird danach eingespielt.“

## 4. Für alle PCs freigeben

Erst bedienbar, wenn dieser PC das Update erfolgreich betreibt. Vor dem Knopf sieht der Admin, wie gut es auf diesem PC bisher lief.

```
┌─ Für alle PCs freigeben ───────────────────────────────────────────────┐
│ Der Alarm bleibt auf allen PCs in Betrieb. Jeder PC aktualisiert sich  │
│ selbst, nacheinander und nie mitten in einem Alarm; das Einspielen     │
│ dauert etwa eine halbe Minute.                                         │
│                                                                        │
│ So lief das Update auf diesem PC (PC-0815):                            │
│   ✔ läuft seit 1 Std. 23 Min.   ✔ 0 Fehler                             │
│   Mehr Zeit schadet nicht: Warten Sie, wenn Sie unsicher sind.         │
│                                                                        │
│ So geht es weiter:                                                     │
│   1. Zuerst bekommt ein einzelner PC das Update.                       │
│   2. Erst wenn er Erfolg meldet, folgen weitere.                       │
│   3. Bei 3 Fehlern oder bei 10 % der PCs (je nachdem, was zuerst       │
│      eintritt) hält die Verteilung von selbst an.                      │
│   4. Zuletzt kommen die PCs dran, die der Admin noch nicht bestätigt   │
│      hat.                                                              │
│                                                                        │
│ Betroffen: 23 PCs. 21 sind vom Admin bestätigt, 2 noch nicht. Die 2    │
│ nicht bestätigten PCs werden zuletzt aktualisiert, nach allen          │
│ bestätigten und erst nach dem ersten Erfolg.                           │
│                                                                        │
│ Nach dem Einspielen gibt es kein Zurückholen: Bei einem Problem        │
│ verteilen Sie eine neue Fassung (Abschnitt 5).                         │
│                                                                        │
│ ▸ Technische Details (für die IT)                                      │
│ Wird in der Liste aller Änderungen vermerkt (wer, wann, welches Update).│
│                                                                        │
│  [ Nichts ändern ]              [ Update 1.0.1 für alle freigeben ]    │
└────────────────────────────────────────────────────────────────────────┘
```

- Der Fokus startet auf „Nichts ändern“. Der Knopf ist nie vorausgewählt.
- **Laufzeit und Fehler dieses PCs** stehen immer in diesem Dialog („Läuft seit 12 Minuten, 0 Fehler seit dem Start“). Läuft das Update erst
  seit weniger als 30 Minuten, ist die Laufzeit unbekannt oder gab es Fehler seit dem Start, steht darüber ein Hinweis: „⏳ Wir empfehlen,
  mindestens 30 Minuten fehlerfreien Betrieb abzuwarten, bevor Sie für alle freigeben.“ Der Knopf bleibt **bedienbar**: Die 30 Minuten sind
  nur ein Rat, kein Zwang (bewusst nur Hinweis). Erzwungen wird nur, dass dieser PC das Update betreibt (Schritt 2). **[L4]**
- **Zahlen (einheitlich):** „23 PCs“ = alle bekannten PCs. „Bestätigt“ = vom Admin als zugehörig bestätigt (AP 4); bis AP 4 gemerged ist,
  gelten alle PCs als bestätigt. Die Stopp-Schwelle (3 Fehler oder 10 %) bezieht sich auf die bestätigten PCs.
- Mit Zwischenstand steht zusätzlich: „Sehr alte PCs bekommen erst 1.0.0 und danach 1.0.1.“
- Schlägt das Bestätigen fehl: „✖ Die Freigabe wurde nicht gespeichert. Es wird nichts verteilt. Der Alarm funktioniert unverändert.
  Versuchen Sie es noch einmal; klappt es wieder nicht, wenden Sie sich an Ihre IT (oder den Support).“ Knöpfe: „Erneut versuchen“,
  „Nichts ändern“.
- **Technische Details (für die IT):** Nummer der Freigabe, Prüfnummern der PCs, von denen die Update-Datei geholt wird, Prüfsumme der Dateien.

## 5. Verteilung anhalten, automatisch angehalten, neue Fassung statt Zurückholen

**Anhalten** ist der sichere Weg und deshalb einfach zu erreichen: Der Knopf „Verteilung anhalten …“ steht im aktuellen Schritt und in der
Tabelle als Warnung, wenn ein PC fehlschlägt.

```
┌─ Verteilung anhalten ──────────────────────────────────────────────────┐
│ Der Alarm läuft weiter. Kein weiterer PC wird aktualisiert.            │
│                                                                        │
│ PCs, die das Update schon haben, behalten es. Bei PCs, die gerade      │
│ einspielen, wird das beendet oder der alte Stand kommt zurück.         │
│                                                                        │
│ Neu starten geht nur mit einer neuen Freigabe (Abschnitt 4).           │
│                                                                        │
│ Wird in der Liste aller Änderungen vermerkt (wer, wann, welches Update).│
│                                                                        │
│  [ Verteilung anhalten ]                       [ Nichts ändern ]       │
└────────────────────────────────────────────────────────────────────────┘
```

- Fokus auf „Verteilung anhalten“ (sicherer Standard). Anhalten geht jederzeit, auch wenn das Dashboard länger offen war.
- **Automatisch angehalten** (3 Fehler oder 10 % der PCs): Über dem Bereich steht dauerhaft, nicht wegklickbar: „■ Die Verteilung wurde von
  selbst angehalten, weil das Update bei 3 PCs nicht geklappt hat (die Zahl ist die tatsächliche, bei kleinen Installationen auch 1 oder 2). Der Alarm funktioniert auf allen PCs. Kein weiterer PC wird
  aktualisiert.“ Darunter die Zeile „Angehalten von selbst am … um …“ (Abschnitt 1).
  - Das automatische Anhalten geschieht auf den PCs sofort und braucht **keine** Bestätigung. Der Admin macht den Stopp mit dem Knopf
    „Anhalten für alle PCs bestätigen“ zusätzlich für alle PCs verbindlich (auch für ausgeschaltete); dazu steht ein Satz: „Dann bekommt
    auch ein PC, der gerade ausgeschaltet ist, das Update nicht.“
  - Zweiter Knopf: „Neue Freigabe erteilen …“ führt zu Abschnitt 4 (erst erlaubt, wenn dieser PC das Update betreibt).
- **Nach einem erfolgreichen Update gibt es kein Zurückholen.** Ein PC, der das Update hat, behält es. Wer das Update nicht mehr will,
  verteilt eine **neue Fassung** (Update-Dateien vom Anbieter, Abschnitt 2). Dazu steht in diesem Abschnitt der Hinweis: „Ein
  eingespieltes Update lässt sich nicht zurückholen. Fragen Sie den Anbieter nach einer neuen Fassung. Die Verteilung selbst geht schnell:
  Dateien einlesen, auf diesem PC einspielen, für alle freigeben (zusammen etwa 15 Minuten, dazu die Zeit, die die PCs nacheinander
  brauchen: etwa eine halbe Minute je PC, mehrere PCs gleichzeitig).“ Die Zeitangabe ist ein Richtwert und wird beim Fensterbau mit
  den gemessenen Werten ersetzt.

## 6. Nach einer Änderung der Sicherheitsliste neu bestätigen

Hat der Anbieter die Sicherheitsliste geändert (zum Beispiel weil ein Admin-PC verloren ging) und ist sie eingelesen (Abschnitt 9), gilt die
letzte Freigabe nicht mehr. **Der Alarm funktioniert unverändert.** PCs, die noch nicht aktualisiert sind, warten, bis der Admin erneut
bestätigt.

```
┌─ Freigabe erneut bestätigen ───────────────────────────────────────────┐
│ ! Der Anbieter hat die Sicherheitsliste geändert. Bitte bestätigen     │
│   Sie die Freigabe für Update 1.0.1 noch einmal. Der Alarm             │
│   funktioniert auf allen PCs.                                          │
│                                                                        │
│ Was ändert sich? Nichts am Update. Es wird nur Ihre Bestätigung        │
│ erneuert. Bis dahin warten alle PCs, die das Update noch nicht haben.  │
│                                                                        │
│ Wie lange? Die Aufgabe bleibt offen, bis Sie bestätigen. Es gibt kein  │
│ automatisches Ende. Sie erscheint bei jedem Öffnen des Bereichs.       │
│                                                                        │
│ ▸ Technische Details (für die IT)                                      │
│ Wird in der Liste aller Änderungen vermerkt (wer, wann, welches Update).│
│                                                                        │
│  [ Später entscheiden ]               [ Freigabe erneut bestätigen ]   │
└────────────────────────────────────────────────────────────────────────┘
```

- Dieser Hinweis steht oben im Bereich „Updates“ als „Was jetzt zu tun ist“, solange eine Neubestätigung offen ist.
- Bestätigt der Admin nicht, passiert nichts Schlimmes: Der Alarm läuft, bereits aktualisierte PCs behalten das Update, die anderen
  warten. **[L5: bewusst keine Frist und keine Erinnerung an andere Admin-PCs, Entscheidung 7.]**
- Eine **angehaltene** Verteilung wird nie automatisch neu bestätigt; der Knopf fehlt dann und es gilt Abschnitt 5.

## 7. Stand je PC mit Lösungsweg

„Lösung ansehen“ neben einem PC mit ! öffnet diesen Dialog. Jeder Fehler hat genau einen Satz zum Alarm, einen zur Ursache und einen Schritt.

```
┌─ PC-0107 (Lager 3): Update fehlgeschlagen ─────────────────────────────┐
│ Der Alarm funktioniert auf diesem PC. Der alte Stand (1.0.0) ist       │
│ wieder da.                                                             │
│                                                                        │
│ Was passiert ist:  Das Update wurde eingespielt, aber das Programm     │
│                    startete danach nicht richtig.                      │
│ Was Sie tun können: Starten Sie den PC neu und warten Sie ab. Hilft    │
│                    das nicht, wenden Sie sich an Ihre IT oder an       │
│                    [Kontakt Installationspartner/Support].             │
│                                                                        │
│ Dieser PC versucht dieses Update nicht noch einmal. Ein neuer          │
│ Versuch geht erst mit einer neuen Fassung.                             │
│                                                                        │
│ ▸ Technische Details (für die IT)                                      │
│     Fehlercode: SelbsttestFehlgeschlagen    gemeldet am 08.12. 11:58   │
│                                                                        │
│  [ Schließen ]                                                         │
└────────────────────────────────────────────────────────────────────────┘
```

Die Texte je Fehler stehen fest im Code (`UpdateFailureAdvice`), die Technik nur im Code-Feld:

| Fehlercode (nur unter „Technische Details“) | Text für alle |
|---|---|
| `SelbsttestFehlgeschlagen`, `AgentStartFehlgeschlagen`, `DienstStartFehlgeschlagen` | „Das Update wurde eingespielt, aber das Programm startete danach nicht richtig. Der alte Stand ist wieder da; der Alarm funktioniert. Starten Sie den PC neu …“ |
| `InstallerZeitueberschreitung` | „Das Update dauerte zu lange. Der alte Stand ist wieder da; der Alarm funktioniert. Prüfen Sie, ob der PC ausgelastet ist oder ein Virenscanner das Update bremst …“ |
| `PaketVeraendert` | „Die Update-Datei auf diesem PC war beschädigt. Es wurde nichts verändert. Die Datei wird beim nächsten Versuch neu geholt …“ |
| `InstallationUnterbrochen`, `RueckwegUnterbrochen` | „Das Update wurde unterbrochen, zum Beispiel durch Ausschalten. Der alte Stand ist wieder da. Lassen Sie den PC eingeschaltet …“ |
| `InstallerExit…` und alles Unbekannte | „Das Update meldete einen Fehler. Der alte Stand ist wieder da; der Alarm funktioniert. Wenden Sie sich an Ihre IT …“ |

Jeder dieser Texte endet mit dem Kontakt-Satz aus den Regeln („… oder an den Support“).

## 8. Hinweis am PC der Nutzer (kleines Fenster)

Erscheint auf jedem PC, wenn er an der Reihe ist, und nie während eines Alarms. Kein Fenster erscheint, wenn niemand angemeldet ist; dann
beginnt das Update beim nächsten Anmelden nach der Wartezeit.

```
┌─ HälpMi wird aktualisiert ─────────────────────────────────────────────┐
│ Der Alarm funktioniert bis dahin. Beim Aktualisieren wird HälpMi       │
│ kurz beendet und neu gestartet (etwa eine halbe Minute). In dieser     │
│ Zeit kann dieser PC keinen Alarm auslösen und keinen empfangen.        │
│                                                                        │
│ Danach läuft alles wie vorher. Sie können noch 2 Mal „Später“ wählen. │
│                                                                        │
│  [ In 1 Stunde erinnern ]               [ Jetzt aktualisieren ]        │
└────────────────────────────────────────────────────────────────────────┘
```

- **Was „Jetzt aktualisieren“ auslöst:** Es gibt keine weitere Rückfrage. HälpMi beendet sich, das Update wird eingespielt (etwa eine halbe
  Minute ohne Alarm), HälpMi startet von selbst neu und meldet unten rechts „HälpMi wurde aktualisiert.“ Das steht so im Fenster
  (zweiter Absatz) und nicht erst danach.
- Der Fokus startet auf „In 1 Stunde erinnern“. Beim **letzten** „Später“ ändert sich der Text: „Das ist das letzte Mal. Danach wird ohne
  weitere Frage aktualisiert.“ Nach dem letzten „Später“ beginnt das Update nach Ablauf der Stunde ohne weiteres Fenster; ein Alarm
  schiebt es immer auf.
- Die Frist steht in der Erinnerung („Erinnerung um 14:05“). Ein Klick auf „Später“ wird nicht protokolliert, nur das Ergebnis des Updates.
- Läuft ein Alarm: kein Fenster; das Update beginnt danach. Der Admin sieht den PC bis dahin als „wartet“ (Abschnitt 1).
  Der Screenreader liest den Hinweis beim Erscheinen vor.
- Nach dem Update (nach dem Neustart des Programms): eine unaufdringliche Meldung unten rechts: „HälpMi wurde auf 1.0.1 aktualisiert.“
  Bei einem Rückweg: „Die Aktualisierung hat nicht geklappt. Der alte Stand ist wieder da; der Alarm funktioniert. Ihre IT sieht den
  Fehler im Dashboard.“ (ohne Fehlercode).

## 9. Sicherheitsliste vom Anbieter einlesen

**Was ist das?** Die Sicherheitsliste ist eine Liste des Anbieters, die sagt, welchen Geräten nicht mehr zu trauen ist (zum Beispiel einem
verlorenen PC mit Admin-Rechten). **Sie müssen sie nie von Hand ändern.** Sie lesen nur die Datei ein, die der Anbieter schickt; dieser
Satz steht im Dialog an erster Stelle und steht im Kurzhilfe-Hinweis des Reiters.

```
┌─ Sicherheitsliste einlesen ────────────────────────────────────────────┐
│ Das ist eine Liste des Anbieters, die sagt, welchen Geräten nicht mehr │
│ zu trauen ist. Sie müssen sie nie von Hand ändern. Der Alarm          │
│ funktioniert unverändert.                                              │
│                                                                        │
│   Datei:   [ sicherheitsliste.bin    ]  [ Auswählen … ]                │
│                                                                        │
│ Nach dem Einlesen: ✔ Neue Liste (Stand 3, vorher 2). Sie geht an       │
│ alle PCs.                                                              │
│                                                                        │
│ ▸ Technische Details (für die IT)                                      │
│ Wird in der Liste aller Änderungen vermerkt (wer, wann, Stand der Liste).│
│                                                                        │
│  [ Nichts ändern ]                         [ Liste einlesen ]          │
└────────────────────────────────────────────────────────────────────────┘
```

- Die Zahlen („Stand 3, vorher 2“) heißen „Stand der Liste“ und werden erklärt: „Eine höhere Zahl heißt: neuer.“
- Der Fokus startet auf „Nichts ändern“. „Liste einlesen“ ist erst bedienbar, wenn die Datei geprüft und gültig ist.
- **Fehlerfälle:** „Der Alarm funktioniert unverändert. Diese Liste ist älter als die, die schon eingelesen ist.“ / „… stammt nicht von Ihrem
  Anbieter oder ist beschädigt. Laden Sie die Datei noch einmal herunter …“ / „… gehört zu einer anderen Installation.“ Jeweils mit
  „Wenden Sie sich an Ihre IT (oder den Support).“
- Bringt die Liste eine Änderung mit, die die Freigabe betrifft (Sperre eines PCs mit Admin-Rechten), erscheint danach sofort Abschnitt 6.
- Schlägt die Übergabe an das Update-Programm dieses PCs fehl: „✖ Die Liste ist eingelesen, aber das Update-Programm dieses PCs hat sie
  noch nicht übernommen. Der Alarm funktioniert unverändert. Sie wird beim nächsten Start erneut übergeben. Klappt das nicht, wenden Sie
  sich an Ihre IT (oder den Support).“

## 10. Mehrere PCs mit Admin-Rechten

Sind mehrere PCs mit Admin-Rechten eingerichtet, gleichen sie beim Start ihren Stand ab. Unter dem aktuellen Schritt steht dann
„Verfügbar auf 2 PCs mit Admin-Rechten“.

**Zwei Freigaben gleichzeitig:** Gibt ein zweiter Admin zeitgleich anders frei, erscheint oben die Zeile „Was jetzt zu tun ist“ mit Knopf.

```
┌─ Zwei Freigaben gleichzeitig ──────────────────────────────────────────┐
│ ! Zwei Admins haben fast gleichzeitig freigegeben. Der Alarm           │
│   funktioniert unverändert; es wird nichts doppelt eingespielt.        │
│                                                                        │
│   Freigabe A  PC-0815 (Empfang)   08.12.2026 11:50   Update 1.0.1      │
│   Freigabe B  PC-0922 (Büro 12)   08.12.2026 11:50   Update 1.0.2      │
│                                                                        │
│ Alle PCs folgen vorerst einer der beiden. Welche gilt, sehen Sie unter │
│ „Technische Details“. Geben Sie bei Bedarf neu frei.                   │
│                                                                        │
│ ▸ Technische Details (für die IT)                                      │
│                                                                        │
│  [ Später entscheiden ]               [ Neu freigeben … ]              │
└────────────────────────────────────────────────────────────────────────┘
```

- „Neu freigeben …“ führt zu Abschnitt 4; die neue Freigabe löst den Widerspruch auf (siehe Logik: `ApprovalStore.Offer`). Fokus auf
  „Später entscheiden“. Beide Admin-PCs zeigen dieselbe Meldung, bis eine neue Freigabe gilt. **[L2: Name und Uhrzeit beider Freigaben
  stehen in der jeweiligen signierten Freigabe.]**
- Wird ein PC mit Admin-Rechten ersetzt, holt der neue den Stand der anderen automatisch, bevor er etwas bestätigt. Solange kein anderer
  PC mit Admin-Rechten erreichbar ist, steht dort: „Dieser PC gleicht gerade seinen Stand ab. Der Alarm funktioniert unverändert.
  Schalten Sie einen weiteren PC mit Admin-Rechten ein.“

## 11. Meldungen im Bereich

| Anlass | Text für alle | Technische Details (für die IT) |
|---|---|---|
| Kein PC mit Admin-Rechten erreichbar, PC will aktualisieren | „Der Alarm funktioniert unverändert. Dieser PC wartet auf einen PC mit Admin-Rechten, von dem er das Update holen kann. Er versucht es von selbst wieder, sobald einer eingeschaltet ist.“ | „Kein Admin-PC erreichbar auf Port 51506; Wiederholung bei Ereignissen, nie im festen Takt.“ |
| PC aktualisiert nicht, weil die Verteilung angehalten ist | „Der Alarm funktioniert unverändert. Die Verteilung ist angehalten. Dieser PC bleibt vorerst auf seinem Stand.“ | „Freigabe gestoppt oder angehalten (Nummer, Epoche).“ |
| Update abgelehnt, weil die Freigabe nicht bestätigt werden konnte | „Der Alarm funktioniert unverändert. Das Update wurde nicht eingespielt, weil kein PC mit Admin-Rechten bestätigt hat, dass die Freigabe noch gilt. Es versucht es später erneut.“ | „Aktualitätsantwort fehlt oder abgelehnt.“ |

## Lücken in der Logik (entschieden und umgesetzt, Stand 08.12.2026)

Die Oberfläche zeigte fünf Dinge, die die Logik zunächst nicht lieferte. Der Product Owner hat entschieden; die Logik ist, wo gewollt, umgesetzt und
getestet (`docs/wissen/update-verteilung.md`).

| Nr. | Was die Oberfläche zeigt | Ergebnis |
|---|---|---|
| L1 | Stopp bei „3 Fehlern oder 10 % der PCs“ | **Umgesetzt.** `WavePolicy.HaltThreshold`: der kleinere Wert aus 3 und 10 % der bestätigten PCs, aufgerundet, mindestens 1 (bis 10 PCs: 1 Fehler, 11–20 PCs: 2, ab 21 PCs: 3). Dieselbe Rechnung im Wellenentscheid und im `WaveHaltEvaluator`. |
| L2 | Name des Admin-PCs und Uhrzeit bei Freigabe und Stopp | **Umgesetzt.** `issuedBy` (Rechnername, höchstens 64 Zeichen, ohne Steuerzeichen) und `issuedAt` (UTC) stehen im signierten Inhalt jeder Freigabe, jedes Stopps und jeder Neubestätigung; sie gehören dem Signierenden, nicht dem ersten Freigebenden. Nur zur Anzeige. Automatisches Anhalten: `WaveHalt.Info` (Zeitpunkt, Version, Zahl der PCs). Angezeigt wird nur der Rechnername, nicht der Raum (Datensparsamkeit). |
| L3 | PC „verschoben, es läuft ein Alarm“ | **Nicht in 1.0.** Der PC erscheint bis nach dem Alarm als „wartet“. Folgeticket für 1.1 vorgeschlagen (Meldung nur bei Ereignis, kein Heartbeat). |
| L4 | Laufzeit und Fehlerzahl dieses PCs vor „Für alle PCs freigeben“ | **Umgesetzt, nur als Hinweis.** `OwnPcRunStatus.Build` rechnet lokal aus dem Ergebnis des Update-Dienstes (Zeitpunkt des Selbsttests) und den FEHLER-Einträgen des Betriebs-Logs seit dann (`BetriebsLogFehlerZaehler`); keine Netznachricht. Mindestlaufzeit `OwnPcRunStatus.MinimumRuntime` = 30 Minuten, kein Zwang. |
| L5 | Frist und Erinnerung bei offener Neubestätigung | **Bewusst keine Frist.** Es bleibt wie im Entwurf: Der Alarm läuft, bereits aktualisierte PCs behalten das Update, die anderen warten. |

## Zuordnung zur Logik (für die Umsetzung nach der Abnahme)

| Oberfläche | Logik (HaelpMi.Core/UpdateDistribution) |
|---|---|
| Abschnitt 1 „Was jetzt zu tun ist“ | `UpdateOverview.Build`, `ApprovalIssuer.NeedsResign`, `WaveHalt` |
| Abschnitt 2 Einlesen | `PackageStore.Import` |
| Abschnitt 3, 4 Freigeben | `ApprovalIssuer.Issue` (Umfang „ThisDevice“ bzw. „AllDevices“) |
| Abschnitt 5 Anhalten | `ApprovalIssuer.Stop`, `WaveHalt`, `WaveHaltEvaluator` |
| Abschnitt 6 Neu bestätigen | `ApprovalIssuer.NeedsResign`, `ApprovalIssuer.Resign` |
| Abschnitt 7, Tabelle | `UpdateOverview.Build`, `UpdateFailureAdvice.For`, `ReportBook` |
| Abschnitt 8 Hinweis | `UpdateGate`, `UpdateCoordinator.OnNoticeAnsweredAsync` |
| Abschnitt 9 Sicherheitsliste | `TrustListSync.AcceptAsync` |
| Abschnitt 10 Abgleich | `ApprovalReconciler`, `ApprovalStore.Offer` (Widerspruch) |

## Entscheidungen (1–5 offen für Hannes, 6–9 hat der PO entschieden)

1. **Anzahl „Später“ und Dauer:** vorgeschlagen 3 Mal je 1 Stunde (einstellbar im Code). Danach beginnt das Update nach Ablauf ohne Frage.
2. **Zwei Knöpfe zum Anhalten:** Das automatische Anhalten braucht keine Bestätigung; der Admin bestätigt es nur, damit auch ausgeschaltete PCs
   es erfahren (Abschnitt 5). Reicht das so, oder soll das Bestätigen entfallen?
3. **„Später“ wird nicht protokolliert** (Datenschutz, kein Nutzerverhalten). Einverstanden?
4. **Nicht bestätigte PCs** (aus AP 4) werden **zuletzt** aktualisiert: nach allen bestätigten PCs und erst nach dem ersten Erfolg. So ist es
   in der Logik (`WavePolicy`) und so zeigt es Abschnitt 4. Sie zählen für die Stopp-Schwelle nicht mit. Bis AP 4 gemerged ist, gelten alle PCs
   als bestätigt.
5. **Kein Zeitfenster** (z. B. nur nachts): bewusst nicht enthalten (Ticket „Nicht enthalten“).
6. **Stopp-Schwelle „3 Fehler oder 10 % der PCs“** (L1): PO hat entschieden, umgesetzt (Abschnitt „Lücken in der Logik“). Die Texte bleiben
   „3 Fehler oder 10 % der PCs“. Bei wenigen PCs hält schon 1 Fehler an; die Texte nennen dann die tatsächliche Zahl („bei 1 PC nicht geklappt“).
7. **Frist für die Neubestätigung** (L5): PO hat entschieden: bewusst keine Frist.
8. **Name, Uhrzeit und „verschoben“-Meldung** (L2, L3): PO hat entschieden: Name und Uhrzeit sind umgesetzt; die „verschoben“-Meldung kommt nicht
   in 1.0, der PC steht bis nach dem Alarm als „wartet“ in der Liste (Folgeticket 1.1).
9. **Mindestlaufzeit dieses PCs vor „Für alle PCs freigeben“** (L4): PO hat entschieden: 30 Minuten, nur als Hinweis, kein Zwang.
