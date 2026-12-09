# Entwurf der Oberfläche: Bereich „Updates“ im Dashboard

**So läuft ein Update: 1. Update-Dateien einlesen, 2. erst diesen PC aktualisieren, 3. dann für alle PCs freigeben.**
„Freigabe“ heißt: Sie erlauben das Update. „Verteilung“ heißt: Die PCs holen es sich danach selbst. Beide Wörter stehen so in allen Texten.

**Status: zur Abnahme durch Hannes (Runde 4, überarbeitet nach dem dritten Kurztest vom 09.12.2026).** Alle Bildschirmtexte stehen in den
Abschnitten 1 bis 11 und sind für sich lesbar. Alles, was nur für die Umsetzung wichtig ist (Ticket-Bezüge, Klassennamen, Fehlercodes, Port,
Dateinamen), steht getrennt am Ende unter „Hinweise für Entwickler“. Die Entscheidungen für Hannes stehen direkt davor.

Gebaut ist bisher nur die Logik; die Fenster unten werden erst nach „Hannes hat freigegeben“ umgesetzt. Alle Bausteine kommen aus dem
Design-System, nichts davon wird neu gestaltet.

## Einleitung (steht ganz oben im Bereich, kurz und mit Beispiel)

> **So läuft ein Update:** 1. Update-Dateien einlesen, 2. erst diesen PC aktualisieren, 3. dann für alle PCs freigeben.
>
> Ein Update ist eine neue Ausgabe von HälpMi (zum Beispiel 1.0.1). Mit der **Freigabe** erlauben Sie das Update; bei der **Verteilung**
> holen sich die PCs es danach selbst, einer nach dem anderen und nie mitten in einem Alarm.
>
> **Der Alarm bleibt dabei immer in Betrieb.** Klappt es bei einem PC nicht, stellt er den alten Zustand selbst wieder her.

Dieser Text steht als einklappbarer Hinweis („Was bedeutet das?“), beim ersten Öffnen aufgeklappt.

## Regeln für alle Texte

- **Laiensprache.** Kein Dialog hat mehr als 2–3 Sätze Fließtext; alles andere sind Listen oder steht hinter „Technische Details (für die IT)“.
  Einheitliche Wörter:

  | Nicht verwenden | Stattdessen |
  |---|---|
  | Version, Fassung, Stand, Zwischenstand, Brückenversion | **Update** (zum Beispiel „Update 1.0.1“). Ein nötiges Zwischen-Update heißt „Zwischen-Update“. |
  | Update-Paket, Update-Datei im Singular, Manifest, Installer, Prüf-Datei | **Update-Dateien** (zwei Dateien, die zusammengehören: die Programmdatei und die Bestätigungsdatei des Anbieters). Dateinamen und Endungen stehen nur in Klammern als Beispiel. |
  | zugelassen, signiert | vom Admin bestätigt |
  | Epoche, Prüfnummer, signierte Freigabe, Admin-Schlüssel | „bestätigen“, „erneut bestätigen“; Technisches nur unter „Technische Details (für die IT)“ |
  | Verteiler, PC mit Admin-Rechten, Admin | **Admin-PC** (ein PC, an dem Einstellungen geändert werden); die Person heißt „Admin“ |
  | Welle, Rollout | nacheinander |
  | Rollback, Rückweg | der alte Zustand wird wiederhergestellt |
  | Sicherheitsliste ohne Erklärung | „Sicherheitsliste (Liste des Anbieters mit Geräten, denen nicht mehr zu trauen ist)“ beim ersten Auftreten je Dialog |

- **Zahlen nie unerklärt.** Im ganzen Bereich gilt dasselbe Beispiel: 23 PCs insgesamt, davon 21 vom Admin bestätigt und 2 noch nicht.
  Die Regel zum automatischen Anhalten steht immer als ein Satz (Abschnitt 4) und nie als Rechenformel.
- **Auswirkung auf den Alarm zuerst.** Jeder Dialog und jede Meldung nennt im ersten Satz, ob der Alarm weiter funktioniert, danach, was sich
  für einen PC ändert.
- **Knöpfe sagen, was danach passiert.** Feste Knopfnamen im ganzen Bereich: „Update-Dateien einlesen“, „Nur diesen PC aktualisieren“,
  „Für alle PCs freigeben“, „Verteilung anhalten“, „Freigabe erneut bestätigen“, „Nichts ändern“, „Später entscheiden“, „In 1 Stunde erinnern“.
  Verboten sind „OK“, „Weiter“, „Stimmt“, „Abbrechen“ ohne Folge. Knöpfe mit Folgen für andere PCs nennen die Folge in einem Satz direkt darüber.
- **Sichere Standardknöpfe.** Der Fokus startet auf dem Knopf, der nichts ändert („Nichts ändern“, „Später entscheiden“, „In 1 Stunde erinnern“),
  nie auf „Für alle PCs freigeben“. Ausnahme „Verteilung anhalten“: Anhalten ist der sichere Weg, deshalb ist es fokussiert.
- **Keine Umgehungen.** Es gibt keinen Haken und keinen Zusatzknopf, der einen Schritt überspringt: Für alle PCs kann erst freigegeben werden,
  wenn dieser PC das Update erfolgreich betreibt; Update-Dateien werden nur angenommen, wenn sie vom Anbieter stammen und vollständig sind;
  eine angehaltene Verteilung startet nur durch eine neue, bewusst bestätigte Freigabe.
- **Nur Admin-PCs.** Einlesen, Freigeben, Anhalten und die Sicherheitsliste einlesen gehen nur an einem Admin-PC, und nur im Windows-Konto,
  das bei der Installation als Admin bestätigt wurde. Auf allen anderen PCs ist der Bereich eine reine Anzeige; über der Liste steht:
  „Einlesen und Freigeben geht nur an einem Admin-PC.“
- **Hilfe holen.** Überall, wo „Wenden Sie sich an Ihre IT“ steht, folgt: „Haben Sie keine eigene IT? Dann wenden Sie sich an
  *\[Kontakt Installationspartner\]*.“ Fehlt der Kontakt, steht dort: „Der Kontakt Ihres Installationspartners steht in den Unterlagen zur
  Installation.“ Der Platzhalter heißt überall gleich und ist ein Pflicht-Platzhalter: Hannes füllt ihn vor dem Release.
- **Technik nur hinter „Technische Details (für die IT)“.** Prüfsummen, Fehlercodes und Kennungen stehen nur dort, einklappbar, standardmäßig
  zu, kopierbar.
- **Nie nur Farbe.** Jeder Zustand hat Symbol **und** Text (✔ aktuell, ⏳ wartet, ! fehlgeschlagen, ■ angehalten) und einen
  Screenreader-Namen. Alles ist per Tastatur bedienbar, Tabellen haben Spaltenüberschriften.
- **Protokoll.** Jede Freigabe, jedes Anhalten und jede neue Sicherheitsliste wird in der Liste aller Änderungen festgehalten (wer, wann,
  welches Update). Jeder Dialog sagt das in einer Zeile unten.
- **Keine Wartezeit ohne Anzeige.** Alles, was länger als etwa eine Sekunde dauert, zeigt sofort das Grundgerüst mit Platzhaltern und eine
  Ladeanzeige; der zuletzt bekannte Stand bleibt sichtbar („Angezeigt wird der Stand von 11:42“).

## 1. Übersicht „Updates“

Ein Bereich im Dashboard, ein eigener Reiter. Ganz oben steht **eine** Zeile „Was jetzt zu tun ist“ mit **einem** Knopf; darunter nur der
aktuelle Schritt. Erledigte und spätere Schritte sind unter „Alle Schritte ansehen“ eingeklappt.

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
│  PC          Raum      Update    Zustand                               │
│  PC-0815     Empfang   1.0.1     ✔ aktuell                             │
│  PC-0922     Büro 12   1.0.0     ⏳ wartet                              │
│  PC-0107     Lager 3   1.0.0     ! fehlgeschlagen  [ Lösung ansehen ]  │
│  PC-0311     Archiv    1.0.0     ⏳ ausgeschaltet                       │
│                                                                        │
│ Wird in der Liste aller Änderungen vermerkt (wer, wann, welches Update).│
└────────────────────────────────────────────────────────────────────────┘
```

Die Spalte „Update“ zeigt, welches Update auf dem PC läuft; die Kurzhilfe sagt: „Die Nummer zeigt, wie neu die Software ist.“

- **Die Zeile „Was jetzt zu tun ist“** zeigt immer genau eine Aufgabe und ihren Knopf; ohne Aufgabe steht dort „Nichts zu tun.“

  | Zustand | Text | Knopf |
  |---|---|---|
  | Nichts eingelesen | „Lesen Sie die Update-Dateien ein, die Sie vom Installationspartner bekommen haben.“ | „Update-Dateien einlesen …“ |
  | Eingelesen, dieser PC noch auf dem alten Update | „Spielen Sie das Update zuerst nur auf diesem PC ein.“ | „Nur diesen PC aktualisieren …“ |
  | Dieser PC läuft mit dem Update | „Das Update läuft auf diesem PC einwandfrei. Geben Sie es für alle PCs frei.“ | „Für alle PCs freigeben …“ |
  | Verteilung läuft | „Nichts zu tun. Die PCs aktualisieren sich nacheinander.“ | „Verteilung anhalten …“ |
  | Automatisch angehalten | „Die Verteilung wurde von selbst angehalten. Sehen Sie sich die PCs mit ! an.“ | „Fehlgeschlagene PCs ansehen“ |
  | Erneut bestätigen offen | „Bitte bestätigen Sie die Freigabe erneut (Sicherheitsliste geändert).“ | „Freigabe erneut bestätigen …“ |
  | Kein Admin-PC | „Nichts zu tun. Einlesen und Freigeben geht nur an einem Admin-PC.“ | (keiner) |

- **Schrittfolge:** Es steht nur der aktuelle Schritt offen („Schritt 3 von 3“). Die anderen stehen unter „Alle Schritte ansehen“ mit ✔
  oder ausgegraut und dem Grund („Erst nach dem Einlesen möglich.“, „Erst möglich, wenn dieser PC das Update erfolgreich betreibt.“).
- **Zustände der Spalte „Zustand“:**
  - ✔ *aktuell*: Der PC hat das freigegebene Update.
  - ⏳ *wartet*: Der PC ist noch nicht an der Reihe oder aktualisiert sich erst nach einem laufenden Alarm. Hier ist nichts zu tun.
  - ⏳ *ausgeschaltet*: Der PC hat sich seit der Freigabe nicht gemeldet. Er aktualisiert sich von selbst bei der nächsten Anmeldung (nach
    der kurzen Wartezeit aus Abschnitt 8); er hält die Verteilung nicht auf und muss nicht eingeschaltet werden.
  - ! *fehlgeschlagen* mit „Lösung ansehen“ (Abschnitt 7).
  - ■ *angehalten*: Die Verteilung ist angehalten, dieser PC bekommt das Update nicht mehr.
  - *nicht bestätigt*: Der Admin hat diesen PC noch nicht als zugehörig bestätigt. Er kommt zuletzt dran. **Was Sie tun:** den PC im Fenster
    „Geräte zulassen“ bestätigen; danach zählt er als bestätigt.
- Ist **keine Freigabe für alle PCs** erteilt, steht statt der Spalte „Zustand“: „Keine Verteilung aktiv.“
- **Wer und wann:** Bei Freigabe und Anhalten steht eine Zeile: „Freigegeben von PC-0815 (Empfang) am 08.12.2026 um 11:50.“ bzw.
  „Angehalten von PC-0922 (Büro 12) am 08.12.2026 um 12:10.“ Bei automatischem Anhalten: „Von selbst angehalten am 08.12.2026 um 12:10
  (bei 3 PCs hat das Update nicht geklappt).“
- Auf Nicht-Admin-PCs fehlen alle Knöpfe; die Tabelle ist nur Anzeige.
- **Technische Details (für die IT):** Kennung der Freigabe, Nummer der Sicherheitsliste, letzte Meldung je PC mit Fehlercode, Kennungen der
  Admin-PCs, die Update-Dateien dieses PCs (Größe, Prüfsumme), Knopf „Kopieren“.

## 2. Update-Dateien einlesen

Die **Update-Dateien** sind zwei Dateien, die zusammengehören: die Programmdatei des Updates und die Bestätigungsdatei des Anbieters. Der Admin
bekommt sie von seinem Installationspartner, in der Regel per Download oder auf einem Datenträger.

```
┌─ Update einlesen ──────────────────────────────────────────────────────┐
│ Dabei ändert sich auf keinem PC etwas. Der Alarm funktioniert          │
│ unverändert.                                                           │
│                                                                        │
│ Die Update-Dateien bekommen Sie von Ihrem Installationspartner. Wählen │
│ Sie beide Dateien aus:                                                 │
│   Datei 1, Programmdatei des Updates:      [ Auswählen … ]             │
│            (Beispiel: HaelpMi-Update-1.0.1.exe)                        │
│   Datei 2, Bestätigungsdatei des Anbieters: [ Auswählen … ]            │
│            (Beispiel: HaelpMi-Update-1.0.1.manifest)                   │
│                                                                        │
│ Keine Update-Dateien? Fragen Sie Ihre IT. Haben Sie keine eigene IT?   │
│ Dann wenden Sie sich an [Kontakt Installationspartner].                │
│                                                                        │
│ ▸ Technische Details (für die IT)                                      │
│                                                                        │
│  [ Nichts ändern ]                       [ Update-Dateien einlesen ]   │
└────────────────────────────────────────────────────────────────────────┘
```

- Nach der Auswahl prüft der PC beide Dateien (Ladeanzeige) und zeigt: „✔ Die Dateien stammen vom Anbieter und gehören zusammen (Update
  1.0.1).“ Erst dann ist „Update-Dateien einlesen“ bedienbar. Der Fokus startet auf „Nichts ändern“.
- **Fehlerfälle (jede Meldung nennt zuerst den Alarm und einen Lösungsweg):**

  | Fall | Text für alle |
  |---|---|
  | Dateien passen nicht zusammen | „Der Alarm funktioniert unverändert. Die beiden Dateien gehören nicht zum selben Update. Laden Sie beide noch einmal herunter oder fragen Sie Ihren Installationspartner.“ |
  | Datei stammt nicht vom Anbieter oder ist beschädigt | „Der Alarm funktioniert unverändert. Diese Datei wurde nicht angenommen, weil sie nicht vom Anbieter stammt oder beschädigt ist. Laden Sie sie noch einmal herunter. Klappt es wieder nicht, wenden Sie sich an Ihre IT.“ |
  | Dieses Update ist schon eingelesen, aber anders | „Der Alarm funktioniert unverändert. Für dieses Update liegen schon andere Dateien vor, es wurde nichts geändert. Wenden Sie sich an Ihre IT.“ |
  | Speichern nicht möglich | „Der Alarm funktioniert unverändert. Die Dateien konnten nicht abgelegt werden (zu wenig Platz oder kein Zugriff). Schaffen Sie Platz oder wenden Sie sich an Ihre IT.“ |

  Jeder Text endet mit dem Satz „Haben Sie keine eigene IT? Dann wenden Sie sich an [Kontakt Installationspartner].“ (Regel „Hilfe holen“).
  Technische Details nennen jeweils den Grund (zum Beispiel „Unterschrift ungültig“, „Größe weicht ab“).
- **Zwischen-Update:** Braucht das Update ein älteres Update als Zwischenschritt, fragt der Dialog nach zwei weiteren Dateien (dem
  Zwischen-Update, zum Beispiel 1.0.0) und zeigt, welche PCs betroffen sind. Ohne sie steht: „Sehr alte PCs bleiben auf ihrem Update, bis Sie
  das Zwischen-Update einlesen. Der Alarm funktioniert dort weiter.“

## 3. Zuerst nur dieser PC

Erscheint nach dem Einlesen als aktueller Schritt. Auf diesem PC wird das Update zuerst eingespielt, bevor ein anderer PC es bekommt.

```
┌─ Zuerst nur diesen PC aktualisieren ───────────────────────────────────┐
│ Der Alarm bleibt auf allen anderen PCs unverändert in Betrieb. Auf     │
│ diesem PC (PC-0815, Empfang) dauert das Einspielen etwa eine halbe     │
│ Minute; in dieser Zeit kann er keinen Alarm auslösen. Klappt etwas     │
│ nicht, stellt er den alten Zustand selbst wieder her.                  │
│                                                                        │
│ Danach gibt es noch keine Freigabe für andere PCs.                     │
│                                                                        │
│ Wird in der Liste aller Änderungen vermerkt (wer, wann, welches Update).│
│                                                                        │
│  [ Nichts ändern ]              [ Nur diesen PC aktualisieren ]        │
└────────────────────────────────────────────────────────────────────────┘
```

- Der Dialog bestätigt automatisch mit dem Schlüssel dieses Admin-PCs; Windows fragt dafür nichts. Lässt sich nicht bestätigen (anderes
  Windows-Konto): „Der Alarm funktioniert unverändert. Ihre Bestätigung wurde nicht gespeichert. Öffnen Sie das Dashboard mit dem
  Windows-Konto, das bei der Installation als Admin bestätigt wurde (*Kontoname*), oder wenden Sie sich an Ihre IT.“ Knöpfe: „Erneut
  versuchen“, „Nichts ändern“.
- Nach dem Klick: Fortschritt („Update wird heruntergeladen / eingespielt / geprüft“), danach der nächste Schritt mit ✔.
- Läuft gerade ein Alarm: „Auf diesem PC läuft gerade ein Alarm. Das Update wird danach eingespielt.“
- **Wenn Schritt 2 fehlschlägt** (das Update ist eingespielt, aber das Programm läuft danach nicht richtig):

```
┌─ Dieser PC: Update hat nicht geklappt ─────────────────────────────────┐
│ ! Der alte Zustand ist wieder da; der Alarm funktioniert auf diesem    │
│   PC und auf allen anderen. Es wurde nichts an andere PCs verteilt.    │
│                                                                        │
│ Was Sie tun können: Starten Sie diesen PC neu und prüfen Sie, ob       │
│ HälpMi läuft. Dieser PC versucht dasselbe Update nicht noch einmal.    │
│ Wenden Sie sich an Ihre IT und bitten Sie den Installationspartner um  │
│ ein neues Update. Haben Sie keine eigene IT? Dann wenden Sie sich an   │
│ [Kontakt Installationspartner].                                        │
│                                                                        │
│ Sobald Sie die neuen Update-Dateien haben: Update-Dateien einlesen und │
│ wieder mit Schritt 2 beginnen.                                         │
│                                                                        │
│ ▸ Technische Details (für die IT)                                      │
│                                                                        │
│  [ Schließen ]                       [ Update-Dateien einlesen … ]     │
└────────────────────────────────────────────────────────────────────────┘
```

  Auf dem Weg dorthin kann die Aktualisierung auch einfach nicht gestartet sein (zum Beispiel Alarm läuft, Konto passt nicht); dann steht der
  jeweilige Hinweis oben und der Knopf „Erneut versuchen“ ist da. Nur ein wirklich fehlgeschlagenes Einspielen sperrt dasselbe Update.

## 4. Für alle PCs freigeben

Das ist Schritt 3. Der Knopf „Für alle PCs freigeben“ ist nur bedienbar, wenn dieser PC das Update erfolgreich betreibt. Sonst steht er
**sichtbar ausgegraut** da, mit dem Grund darunter („Erst möglich, wenn dieser PC das Update erfolgreich betreibt.“). Dass dieser PC
mindestens 30 Minuten fehlerfrei läuft, ist nur eine Empfehlung, kein Zwang.

```
┌─ Für alle PCs freigeben ───────────────────────────────────────────────┐
│ Der Alarm bleibt auf allen PCs in Betrieb. Alle 23 PCs holen sich      │
│ Update 1.0.1 selbst, nacheinander und nie mitten in einem Alarm.       │
│ Die Verteilung hält von selbst an, sobald das Update bei 3 PCs nicht   │
│ geklappt hat.  ▸ Wann hält die Verteilung an?                          │
│                                                                        │
│ So lief das Update auf diesem PC (PC-0815):                            │
│   ✔ läuft seit 1 Std. 23 Min.   ✔ 0 Fehler                             │
│                                                                        │
│ 21 PCs sind vom Admin bestätigt, 2 noch nicht. Die 2 kommen zuletzt    │
│ dran (bestätigen im Fenster „Geräte zulassen“).                        │
│                                                                        │
│ ▸ Technische Details (für die IT)                                      │
│ Wird in der Liste aller Änderungen vermerkt (wer, wann, welches Update).│
│                                                                        │
│ ! PCs, die das Update schon haben, behalten es. Beim Anhalten         │
│   bekommen es nur die übrigen PCs nicht mehr.                          │
│  [ Nichts ändern ]                    [ Für alle PCs freigeben ]       │
└────────────────────────────────────────────────────────────────────────┘
```

- Der Fokus startet auf „Nichts ändern“. „Für alle PCs freigeben“ ist nie vorausgewählt.
- **„Wann hält die Verteilung an?“** (aufklappbar) zeigt die Tabelle. Die Zahl im Dialog (hier 3) richtet sich nach der Zahl der bestätigten PCs;
  nicht bestätigte PCs zählen nicht mit.

  | Bestätigte PCs | Die Verteilung hält an, sobald das Update bei … PCs nicht geklappt hat |
  |---|---|
  | 1 bis 10 | 1 PC |
  | 11 bis 20 | 2 PCs |
  | ab 21 | 3 PCs |

  Beispiel (wie im Dialog): Bei 21 bestätigten PCs hält die Verteilung an, sobald das Update bei 3 PCs nicht geklappt hat.
- **Was Anhalten bewirkt und was nicht:** Anhalten stoppt die Verteilung für alle PCs, die das Update noch nicht haben. PCs, die es schon
  haben, behalten es; es gibt keine Möglichkeit, ein eingespieltes Update zurückzunehmen. Wer ein Update nicht mehr will, braucht vom
  Installationspartner ein neues (Abschnitt 5).
- **Wie kommt ein PC mit Fehler wieder in die Verteilung?** Von selbst gar nicht: Ein PC, bei dem das Update nicht geklappt hat, versucht
  dasselbe Update nicht noch einmal. Er bekommt erst das nächste Update (neue Update-Dateien einlesen und wieder freigeben).
- **Ausgeschaltete PCs** aktualisieren sich bei der nächsten Anmeldung (Abschnitt 8); niemand muss sie extra einschalten.
- Ist die Laufzeit unbekannt, kürzer als 30 Minuten oder gab es Fehler seit dem Start, steht über dem Knopf: „⏳ Wir empfehlen, mindestens
  30 Minuten fehlerfreien Betrieb abzuwarten, bevor Sie für alle PCs freigeben.“ Der Knopf bleibt bedienbar.
- Mit Zwischen-Update steht zusätzlich: „Sehr alte PCs bekommen erst 1.0.0 und danach 1.0.1.“
- Schlägt das Bestätigen fehl: „✖ Die Freigabe wurde nicht gespeichert. Es wird nichts verteilt. Der Alarm funktioniert unverändert.
  Versuchen Sie es noch einmal; klappt es wieder nicht, wenden Sie sich an Ihre IT.“ Knöpfe: „Erneut versuchen“, „Nichts ändern“.
- **Technische Details (für die IT):** Kennung der Freigabe, Kennungen der Admin-PCs, von denen das Update geholt wird, Prüfsumme der Dateien.

## 5. Verteilung anhalten und automatisch angehalten

**Anhalten** ist der sichere Weg und deshalb einfach zu erreichen: Der Knopf „Verteilung anhalten …“ steht im aktuellen Schritt, solange die
Verteilung läuft.

```
┌─ Verteilung anhalten ──────────────────────────────────────────────────┐
│ Der Alarm läuft auf allen PCs weiter. Kein weiterer PC wird            │
│ aktualisiert.                                                          │
│                                                                        │
│ PCs, die das Update schon haben, behalten es. PCs, die gerade          │
│ einspielen, beenden das oder stellen den alten Zustand wieder her.     │
│ Neu starten geht nur mit einer neuen Freigabe.                         │
│                                                                        │
│ Wird in der Liste aller Änderungen vermerkt (wer, wann, welches Update).│
│                                                                        │
│  [ Verteilung anhalten ]                       [ Nichts ändern ]       │
└────────────────────────────────────────────────────────────────────────┘
```

- Fokus auf „Verteilung anhalten“ (sicherer Standard). Anhalten geht jederzeit, auch wenn das Dashboard länger offen war.
- **Automatisch angehalten** hat einen eigenen Dialog. Er erscheint beim nächsten Öffnen des Bereichs, und ein Hinweis steht dauerhaft über
  dem Bereich („■ Die Verteilung wurde von selbst angehalten.“, nicht wegklickbar):

```
┌─ Verteilung von selbst angehalten ─────────────────────────────────────┐
│ ■ Das Update hat bei 3 PCs nicht geklappt. Der Alarm funktioniert auf  │
│   allen PCs. Kein weiterer PC wird aktualisiert.                       │
│                                                                        │
│ Müssen Sie etwas tun? Nein, das Anhalten gilt schon jetzt für alle     │
│ eingeschalteten PCs. Klicken Sie nichts, passiert nichts weiter.       │
│ Ein PC, der gerade ausgeschaltet ist, würde das Update aber noch beim  │
│ Anmelden holen. Damit das nicht passiert, bestätigen Sie das Anhalten. │
│                                                                        │
│ Von selbst angehalten am 08.12.2026 um 12:10.                          │
│ Wird in der Liste aller Änderungen vermerkt (wer, wann, welches Update).│
│                                                                        │
│  [ Später entscheiden ]            [ Anhalten für alle PCs bestätigen ]│
│  [ Fehlgeschlagene PCs ansehen ]                                       │
└────────────────────────────────────────────────────────────────────────┘
```

  „Neu starten“ geht nur mit einer neuen Freigabe: Der Knopf „Für alle PCs freigeben …“ führt zu Abschnitt 4 und ist erst bedienbar, wenn dieser
  PC das Update erfolgreich betreibt.
- **Ein eingespieltes Update lässt sich nicht zurückholen.** Wer es nicht mehr will, braucht ein neues Update vom Installationspartner
  (Abschnitt 2): Update-Dateien einlesen, auf diesem PC einspielen, für alle PCs freigeben. Das dauert zusammen etwa 15 Minuten plus etwa
  eine halbe Minute je PC (mehrere PCs gleichzeitig). Die Zeiten sind Richtwerte.

## 6. Nach einer Änderung der Sicherheitsliste erneut bestätigen

Hat der Anbieter die Sicherheitsliste geändert (zum Beispiel weil ein Admin-PC verloren ging) und ist sie eingelesen (Abschnitt 9), gilt Ihre
letzte Freigabe nicht mehr. **Der Alarm funktioniert unverändert.** PCs, die das Update noch nicht haben, warten, bis der Admin erneut
bestätigt.

```
┌─ Freigabe erneut bestätigen ───────────────────────────────────────────┐
│ ! Der Anbieter hat die Sicherheitsliste geändert (Liste mit Geräten,   │
│   denen nicht mehr zu trauen ist). Bitte bestätigen Sie die Freigabe   │
│   für Update 1.0.1 noch einmal. Der Alarm funktioniert auf allen PCs.  │
│                                                                        │
│ Was ändert sich? Nichts am Update, nur Ihre Bestätigung wird erneuert. │
│ Bis dahin warten alle PCs, die das Update noch nicht haben.            │
│ Es gibt keine Frist. Die Aufgabe erscheint bei jedem Öffnen des        │
│ Bereichs, bis Sie bestätigen.                                          │
│                                                                        │
│ ▸ Technische Details (für die IT)                                      │
│ Wird in der Liste aller Änderungen vermerkt (wer, wann, welches Update).│
│                                                                        │
│  [ Später entscheiden ]               [ Freigabe erneut bestätigen ]   │
└────────────────────────────────────────────────────────────────────────┘
```

- Dieser Hinweis steht oben im Bereich als „Was jetzt zu tun ist“, solange eine erneute Bestätigung offen ist.
- Bestätigt der Admin nicht, passiert nichts Schlimmes: Der Alarm läuft, aktualisierte PCs behalten das Update, die anderen warten.
- Eine **angehaltene** Verteilung wird nie automatisch erneut bestätigt; der Knopf fehlt dann und es gilt Abschnitt 5.

## 7. Zustand je PC mit Lösungsweg

„Lösung ansehen“ neben einem PC mit ! öffnet diesen Dialog. Jeder Fehler hat einen Satz zum Alarm, einen zur Ursache und einen Schritt.

```
┌─ PC-0107 (Lager 3): Update hat nicht geklappt ─────────────────────────┐
│ Der Alarm funktioniert auf diesem PC. Der alte Zustand (Update 1.0.0)  │
│ ist wieder da.                                                         │
│                                                                        │
│ Was passiert ist:  Das Update wurde eingespielt, aber das Programm     │
│                    startete danach nicht richtig.                      │
│ Was Sie tun können: Starten Sie den PC neu und warten Sie ab. Hilft    │
│                    das nicht, wenden Sie sich an Ihre IT. Haben Sie    │
│                    keine eigene IT? Dann wenden Sie sich an            │
│                    [Kontakt Installationspartner].                     │
│                                                                        │
│ Dieser PC versucht dasselbe Update nicht noch einmal. Er bekommt erst  │
│ das nächste Update.                                                    │
│                                                                        │
│ ▸ Technische Details (für die IT)                                      │
│     Fehlercode: Selbsttest fehlgeschlagen   gemeldet am 08.12. 11:58   │
│                                                                        │
│  [ Schließen ]                                                         │
└────────────────────────────────────────────────────────────────────────┘
```

**Wie kommt der PC wieder in die Verteilung?** Von selbst nicht, ein Neustart ändert daran nichts. Sobald Sie neue Update-Dateien einlesen und
freigeben (Abschnitt 4), bekommt er das neue Update wie alle anderen PCs. Auch ohne dieses läuft HälpMi auf dem PC weiter, mit dem alten
Zustand.

| Fehlerart (Fehlercode nur unter „Technische Details“) | Text für alle |
|---|---|
| Selbsttest nach dem Update fehlgeschlagen | „Das Update wurde eingespielt, aber das Programm startete danach nicht richtig. Der alte Zustand ist wieder da; der Alarm funktioniert. Starten Sie den PC neu …“ |
| Zeitüberschreitung | „Das Update dauerte zu lange. Der alte Zustand ist wieder da; der Alarm funktioniert. Prüfen Sie, ob der PC ausgelastet ist oder ein Virenscanner das Update bremst …“ |
| Update-Datei verändert | „Die Update-Datei auf diesem PC war beschädigt. Es wurde nichts verändert. Die Datei wird beim nächsten Versuch neu geholt …“ |
| Unterbrochen | „Das Update wurde unterbrochen, zum Beispiel durch Ausschalten. Der alte Zustand ist wieder da. Lassen Sie den PC eingeschaltet …“ |
| Unbekannter Fehler | „Das Update meldete einen Fehler. Der alte Zustand ist wieder da; der Alarm funktioniert. Wenden Sie sich an Ihre IT …“ |

Jeder dieser Texte endet mit dem Satz „Haben Sie keine eigene IT? Dann wenden Sie sich an [Kontakt Installationspartner].“

## 8. Hinweis am PC der Nutzer (kleines Fenster)

Erscheint auf jedem PC, wenn er an der Reihe ist, und nie während eines Alarms. Ist niemand angemeldet, erscheint kein Fenster; das Update
beginnt beim nächsten Anmelden nach der Wartezeit.

```
┌─ HälpMi wird aktualisiert ─────────────────────────────────────────────┐
│ Der Alarm funktioniert bis dahin. Beim Aktualisieren wird HälpMi       │
│ kurz beendet und neu gestartet (etwa eine halbe Minute). In dieser     │
│ Zeit kann dieser PC keinen Alarm auslösen und keinen empfangen.        │
│ Danach meldet HälpMi unten rechts „HälpMi wurde aktualisiert.“         │
│                                                                        │
│ Sie können noch 3 Mal „In 1 Stunde erinnern“ wählen.                   │
│                                                                        │
│  [ In 1 Stunde erinnern ]               [ Jetzt aktualisieren ]        │
└────────────────────────────────────────────────────────────────────────┘
```

- „Jetzt aktualisieren“ hat keine weitere Rückfrage: HälpMi beendet sich, das Update wird eingespielt, HälpMi startet von selbst neu.
- **„In 1 Stunde erinnern“ gibt es genau 3 Mal.** Das Fenster zählt herunter: „noch 3 Mal“, „noch 2 Mal“, „noch 1 Mal“.
- Beim dritten Erscheinen steht statt der Zahl: „Das ist das letzte Mal. Wenn Sie jetzt wählen, beginnt das Update in 1 Stunde ohne
  weitere Frage.“ Der Knopf heißt dann „In 1 Stunde aktualisieren“. Danach beginnt das Update **ohne weiteres Fenster**; ein laufender Alarm
  schiebt es immer auf.
- Der Fokus startet auf „In 1 Stunde erinnern“ (sicherer Standard). Die Erinnerung nennt die Uhrzeit („Erinnerung um 14:05“).
- Läuft ein Alarm: kein Fenster; das Update beginnt danach. Der Admin sieht den PC bis dahin als „wartet“ (Abschnitt 1). Der Screenreader
  liest den Hinweis beim Erscheinen vor.
- Nach dem Update: eine unaufdringliche Meldung unten rechts: „HälpMi wurde auf Update 1.0.1 aktualisiert.“ Bei einem Fehlschlag: „Das
  Update hat nicht geklappt. Der alte Zustand ist wieder da; der Alarm funktioniert. Ihre IT sieht den Fehler im Dashboard.“

## 9. Sicherheitsliste vom Anbieter einlesen

```
┌─ Sicherheitsliste einlesen ────────────────────────────────────────────┐
│ Das ist eine Liste des Anbieters, die sagt, welchen Geräten nicht mehr │
│ zu trauen ist (zum Beispiel einem verlorenen Admin-PC). Sie müssen sie │
│ nie von Hand ändern. Der Alarm funktioniert unverändert.               │
│                                                                        │
│   Datei vom Anbieter:   [ Auswählen … ]                                │
│                                                                        │
│ Nach dem Einlesen: ✔ Neue Liste (Nummer 3, vorher 2; eine höhere       │
│ Nummer heißt: neuer). Sie geht an alle PCs.                            │
│                                                                        │
│ ▸ Technische Details (für die IT)                                      │
│ Wird in der Liste aller Änderungen vermerkt (wer, wann, Nummer der Liste).│
│                                                                        │
│  [ Nichts ändern ]                         [ Liste einlesen ]          │
└────────────────────────────────────────────────────────────────────────┘
```

- Der Fokus startet auf „Nichts ändern“. „Liste einlesen“ ist erst bedienbar, wenn die Datei geprüft und gültig ist.
- **Fehlerfälle:** „Der Alarm funktioniert unverändert. Diese Liste ist älter als die, die schon eingelesen ist.“ / „… stammt nicht von Ihrem
  Anbieter oder ist beschädigt. Laden Sie die Datei noch einmal herunter …“ / „… gehört zu einer anderen Installation.“ Jeweils mit „Wenden
  Sie sich an Ihre IT. Haben Sie keine eigene IT? Dann wenden Sie sich an [Kontakt Installationspartner].“
- Bringt die Liste eine Änderung mit, die die Freigabe betrifft (Sperre eines Admin-PCs), erscheint danach sofort Abschnitt 6.
- Schlägt die Übergabe an den Update-Dienst dieses PCs fehl: „✖ Die Liste ist eingelesen, aber der Update-Dienst dieses PCs hat sie noch nicht
  übernommen. Der Alarm funktioniert unverändert. Sie wird beim nächsten Start erneut übergeben. Klappt das nicht, wenden Sie sich an Ihre IT.
  Haben Sie keine eigene IT? Dann wenden Sie sich an [Kontakt Installationspartner].“

## 10. Mehrere Admin-PCs

Sind mehrere Admin-PCs eingerichtet, gleichen sie beim Start ihren Stand ab. Unter dem aktuellen Schritt steht dann „Verfügbar auf 2
Admin-PCs“.

**Zwei Freigaben gleichzeitig:** Gibt ein zweiter Admin zeitgleich ein anderes Update frei, erscheint oben „Was jetzt zu tun ist“ mit Knopf.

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
│  [ Später entscheiden ]                [ Für alle PCs freigeben … ]    │
└────────────────────────────────────────────────────────────────────────┘
```

- „Für alle PCs freigeben …“ führt zu Abschnitt 4; die neue Freigabe löst den Widerspruch auf. Fokus auf „Später entscheiden“. Beide Admin-PCs
  zeigen dieselbe Meldung, bis eine neue Freigabe gilt.
- Wird ein Admin-PC ersetzt, holt der neue den Stand der anderen automatisch, bevor er etwas bestätigt. Solange kein anderer Admin-PC
  erreichbar ist, steht dort: „Dieser PC gleicht gerade seinen Stand ab. Der Alarm funktioniert unverändert. Schalten Sie einen weiteren
  Admin-PC ein.“

## 11. Meldungen im Bereich

| Anlass | Text für alle | Technische Details (für die IT) |
|---|---|---|
| Kein Admin-PC erreichbar, PC will aktualisieren | „Der Alarm funktioniert unverändert. Dieser PC wartet auf einen Admin-PC, von dem er das Update holen kann. Er versucht es von selbst wieder, sobald einer eingeschaltet ist.“ | „Kein Admin-PC erreichbar; Wiederholung bei Ereignissen, nie im festen Takt.“ |
| PC aktualisiert nicht, weil die Verteilung angehalten ist | „Der Alarm funktioniert unverändert. Die Verteilung ist angehalten. Dieser PC bleibt vorerst auf seinem Update.“ | „Freigabe angehalten (Kennung der Freigabe).“ |
| Update abgelehnt, weil die Freigabe nicht bestätigt werden konnte | „Der Alarm funktioniert unverändert. Das Update wurde nicht eingespielt, weil kein Admin-PC bestätigt hat, dass die Freigabe noch gilt. Der PC versucht es später erneut.“ | „Bestätigung der Aktualität fehlt oder wurde abgelehnt.“ |

## Offene Entscheidungen für Hannes

Nur UI; jede Frage mit Empfehlung.

1. **„In 1 Stunde erinnern“: 3 Mal je 1 Stunde, danach ohne Frage?** Empfehlung: einverstanden (einmalige Warnung vor dem letzten Mal).
2. **Zwei Wege beim automatischen Anhalten (sofort für eingeschaltete PCs, Bestätigung für ausgeschaltete)?** Empfehlung: so lassen, sonst holt sich ein ausgeschalteter PC das Update beim Anmelden doch noch.
3. **„In 1 Stunde erinnern“ nicht protokollieren (Datenschutz)?** Empfehlung: einverstanden.
4. **Nicht bestätigte PCs zuletzt aktualisieren und bei der Anhalte-Regel nicht mitzählen, mit Hinweis auf „Geräte zulassen“?** Empfehlung: einverstanden.
5. **Kein Zeitfenster (zum Beispiel nur nachts)?** Empfehlung: so lassen; ein Zeitfenster wäre ein eigenes Ticket.
6. **„Für alle PCs freigeben“ erst nach 30 Minuten fehlerfreiem Betrieb sperren?** Empfehlung: nur als Hinweis, nicht sperren (sonst bliebe der Knopf bei unbekannter Laufzeit dauerhaft gesperrt).

## Hinweise für Entwickler

Dieser Abschnitt gehört nicht zu den Bildschirmtexten.

**Herkunft und Bezüge**

- Ticket #324, Arbeitspaket 7. Aufbau und Wortliste folgen dem Entwurf für AP 4 (`docs/wissen/mockup-signierte-konfiguration.md`); dort festgelegt sind
  Wortliste, „Geräte zulassen“ (Abschnitt „nicht bestätigt“) und der Kontakt-Hinweis. Bis AP 4 gemerged ist, gelten alle PCs als bestätigt.
- Der Platzhalter `[Kontakt Installationspartner]` wird je Kunde im Install-Creator hinterlegt und vor dem Release von Hannes gefüllt (offener Punkt in #324);
  ohne Kontakt gilt der Ersatztext aus „Hilfe holen“.
- Logik: `docs/wissen/update-verteilung.md`. Die Fenster werden erst nach der Abnahme gebaut.
- Entschiedene Logik-Lücken (Stand 08.12.2026):

  | Nr. | Inhalt | Ergebnis |
  |---|---|---|
  | L1 | Anhalten bei Fehlern | Umgesetzt (`WavePolicy.HaltThreshold`, Stand 499cf8c): kleinerer Wert aus 3 und 10 % der bestätigten PCs, aufgerundet, mindestens 1 (bis 10 PCs: 1, 11–20: 2, ab 21: 3). Dieselbe Rechnung im Wellenentscheid und im `WaveHaltEvaluator`. |
  | L2 | Name und Uhrzeit bei Freigabe/Anhalten | Umgesetzt: `issuedBy` (Rechnername, höchstens 64 Zeichen, ohne Steuerzeichen) und `issuedAt` (UTC) im signierten Inhalt jeder Freigabe, jedes Stopps und jeder Neubestätigung (nur Anzeige). Automatisches Anhalten: `WaveHalt.Info`. Angezeigt wird nur der Rechnername, nicht der Raum. |
  | L3 | „verschoben, es läuft ein Alarm“ | Nicht in 1.0: PC erscheint bis nach dem Alarm als „wartet“. Folgeticket 1.1 vorgeschlagen. |
  | L4 | Laufzeit und Fehler dieses PCs | Umgesetzt als Hinweis: `OwnPcRunStatus.Build` aus dem Ergebnis des Update-Dienstes und den FEHLER-Einträgen des Betriebs-Logs (`BetriebsLogFehlerZaehler`); `OwnPcRunStatus.MinimumRuntime` = 30 Minuten, kein Zwang. |
  | L5 | Frist bei offener Neubestätigung | Bewusst keine Frist (Entscheidung 7 des PO). |

- Entscheidung 6 (Mindestlaufzeit): Der Auftrag der Leitstelle wollte den Knopf erst nach der Mindestlaufzeit freischalten. Das passt nicht zur Logik:
  `ApprovalIssuer` verlangt nur das neueste Update, `ShouldWarn` ist auch bei unbekannter Laufzeit wahr. Wer eine Sperre will, ändert Entscheidung 9
  des PO; dann sind Logik und Tests zu ergänzen (auch „Laufzeit unbekannt“).
- Entscheidung 4: Verhalten nicht bestätigter PCs in `WavePolicy`.

**Dateien**

- Update-Dateien: Programmdatei `HaelpMi-Update-<Nummer>.exe` und `HaelpMi-Update-<Nummer>.manifest`.
- Sicherheitsliste: Datei `sicherheitsliste.bin`.
- Kommunikation der Admin-PCs: Port 51506; Wiederholung nur bei Ereignissen.

**Fehlercodes (nur „Technische Details“)**

| Fehlerart im Bildschirmtext | Interner Code |
|---|---|
| Selbsttest nach dem Update fehlgeschlagen | `SelbsttestFehlgeschlagen`, `AgentStartFehlgeschlagen`, `DienstStartFehlgeschlagen` |
| Zeitüberschreitung | `InstallerZeitueberschreitung` |
| Update-Datei verändert | `PaketVeraendert` |
| Unterbrochen | `InstallationUnterbrochen`, `RueckwegUnterbrochen` |
| Unbekannter Fehler | `InstallerExit…` und alles Unbekannte |

Die Texte je Fehler stehen fest im Code (`UpdateFailureAdvice`). „Technische Details“ zeigen außerdem „Freigabe gestoppt oder angehalten (Nummer, Epoche)“
und „Aktualitätsantwort fehlt oder abgelehnt“ (Abschnitt 11) sowie Prüfnummern der Admin-PCs (Abschnitt 1, 4).

**Verteilung und Hinweisfenster**

- „In 1 Stunde erinnern“: `UpdateGateOptions.MaxPostponements` = 3, `PostponeFor` = 1 Stunde, einstellbar im Code.

**Zuordnung Oberfläche → Logik (`HaelpMi.Core/UpdateDistribution`)**

| Oberfläche | Logik |
|---|---|
| Abschnitt 1 „Was jetzt zu tun ist“ | `UpdateOverview.Build`, `ApprovalIssuer.NeedsResign`, `WaveHalt` |
| Abschnitt 2 Einlesen | `PackageStore.Import` |
| Abschnitt 3, 4 Freigeben | `ApprovalIssuer.Issue` (Umfang „ThisDevice“ bzw. „AllDevices“) |
| Abschnitt 5 Anhalten | `ApprovalIssuer.Stop`, `WaveHalt`, `WaveHaltEvaluator` |
| Abschnitt 6 Erneut bestätigen | `ApprovalIssuer.NeedsResign`, `ApprovalIssuer.Resign` |
| Abschnitt 7 Tabelle | `UpdateOverview.Build`, `UpdateFailureAdvice.For`, `ReportBook` |
| Abschnitt 8 Hinweis | `UpdateGate`, `UpdateCoordinator.OnNoticeAnsweredAsync` |
| Abschnitt 9 Sicherheitsliste | `TrustListSync.AcceptAsync` |
| Abschnitt 10 Abgleich | `ApprovalReconciler`, `ApprovalStore.Offer` (Widerspruch) |
