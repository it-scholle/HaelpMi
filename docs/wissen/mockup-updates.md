# Entwurf der Oberfläche: Bereich „Updates“ im Dashboard (AP 7)

**Status: zur Abnahme durch Hannes (Runde 1).** Das Ticket #324 verlangt, dass die Oberfläche vorher als Mockup abgenommen wird.
Gebaut ist bisher nur die Logik (`docs/wissen/update-verteilung.md`); die Fenster unten werden erst nach „Hannes hat freigegeben“
umgesetzt. Alle Bausteine kommen aus dem Design-System (`design/KATALOG.md`), nichts davon wird neu gestaltet. Aufbau und Regeln folgen dem
Entwurf für AP 4 (`docs/wissen/mockup-signierte-konfiguration.md`); wo dort schon etwas festgelegt ist (Wortliste, Prüfnummer, Hinweis
„Haben Sie keine eigene IT …“), gilt es hier unverändert.

## Einleitung (steht ganz oben im Bereich, kurz und mit Beispiel)

> **So funktioniert es:** Eine neue Version der Software wird zuerst nur auf *diesem* PC eingespielt. Läuft dort alles, geben Sie sie
> **einmal für alle PCs frei**. Danach holen sich die PCs die neue Version selbst, nacheinander und nie mitten in einem Alarm.
>
> **Der Alarm bleibt dabei immer in Betrieb.** Geht bei einem PC etwas schief, stellt er den alten Stand selbst wieder her.
> Bei **drei** PCs, bei denen es nicht klappt, hält die Verteilung von selbst an.

Dieser Text steht als einklappbarer Hinweis („Was bedeutet das?“), beim ersten Öffnen aufgeklappt.

## Regeln für alle Texte (zusätzlich zu den Regeln im Entwurf für AP 4)

- **Laiensprache.** Neue Wörter dieses Bereichs:

  | Nicht verwenden | Stattdessen |
  |---|---|
  | Update-Paket, Manifest, Installer | Update-Datei (für die zwei Dateien einer Version) |
  | Freigabe signieren, Epoche, Nummer | Freigabe bestätigen; „erneut bestätigen“ nach einer Sicherheitsänderung |
  | Welle, Rollout | nacheinander („Erste PCs zuerst“) |
  | Rollback, Rückweg | alter Stand wird wiederhergestellt |
  | Vertrauensliste, Sperrliste | Sicherheitsliste vom Anbieter |
  | Aktualitätsprüfung, Challenge | (kommt in der Oberfläche nicht vor; nur unter „Technische Details“) |
  | Verteiler, Admin-PC als Quelle | PC mit Admin-Rechten, von dem die PCs die Update-Datei holen |

- **Auswirkung auf den Alarm zuerst.** Jeder Dialog und jede Meldung nennt im ersten Satz, ob der Alarm weiter funktioniert, und danach,
  was sich für einen PC ändert (kurze Pause beim Einspielen, siehe Abschnitt 8).
- **Knöpfe sagen, was passiert** („Nur diesen PC aktualisieren“, „Für alle PCs freigeben“, „Verteilung anhalten“). Verboten sind „OK“,
  „Weiter“, „Stimmt“, „Abbrechen“ ohne Folge.
- **Sichere Standardknöpfe.** Der Fokus startet in jedem Dialog auf dem Knopf, der nichts ändert („Nichts ändern“, „Später entscheiden“,
  „In 1 Stunde erinnern“), nie auf „Für alle PCs freigeben“ oder „Verteilung wieder starten“. Ausnahme ist nur „Verteilung anhalten“
  (Abschnitt 5): Dort ist das Anhalten der sichere Weg und deshalb fokussiert.
- **Keine Umgehungen.** Es gibt keinen Haken, keine Option und keinen Zusatzknopf, der einen Schritt überspringt: Für alle PCs kann erst
  freigegeben werden, wenn dieser PC die neue Version erfolgreich betreibt; die Update-Datei wird nur angenommen, wenn sie vom Anbieter
  stammt und vollständig ist; eine angehaltene Verteilung startet nur durch eine neue, bewusst bestätigte Freigabe.
- **Nur PCs mit Admin-Rechten.** Einlesen, Freigeben, Anhalten und Sicherheitsliste einlesen gehen nur an einem PC mit Admin-Rechten, und
  nur im Windows-Konto, das bei der Installation als Admin bestätigt wurde. Auf allen anderen PCs ist der Bereich eine reine Anzeige;
  über der Liste steht: „Einlesen und Freigeben geht nur an einem PC mit Admin-Rechten.“
- **Technik nur hinter „Technische Details (für die IT)“.** Version, Hash, Nummer, Epoche, Fehlercodes und Prüfnummern stehen nur dort,
  einklappbar, standardmäßig zu, kopierbar.
- **Nie nur Farbe.** Jeder Zustand hat Symbol **und** Text (✔ aktuell, ⏳ wartet, ! fehlgeschlagen, ■ angehalten) und einen
  Screenreader-Namen. Alles ist per Tastatur bedienbar, Fokusreihenfolge von oben nach unten, Tabellen mit Spaltenüberschriften.
- **Protokoll.** Jede Freigabe, jeder Stopp, jedes Anhalten und jede neue Sicherheitsliste wird in der Liste aller Änderungen festgehalten
  (wer, wann, welche Version). Jeder Dialog nennt das in einer Zeile unten.
- **Keine Wartezeit ohne Anzeige.** Alles, was länger als etwa eine Sekunde dauert (Datei prüfen, Stand abfragen), zeigt sofort das
  Grundgerüst mit Platzhaltern und eine Ladeanzeige; der zuletzt bekannte Stand bleibt sichtbar („Angezeigt wird der Stand von 11:42“).

## 1. Übersicht „Updates“

Ein Bereich im Dashboard, ein eigener Reiter. Oben die zwei Schritte mit ihrem Stand, darunter die Tabelle der PCs. Es gibt nur einen Weg
zu jeder Aufgabe.

```
┌─ Updates ──────────────────────────────────────────────────────────────┐
│ ▾ Was bedeutet das?   (Einleitung von oben)                            │
│                                                                        │
│ Der Alarm funktioniert auf allen PCs. 14 von 23 PCs haben schon die    │
│ neue Version.                                                          │
│                                                                        │
│ 1  Neue Version einlesen                                               │
│    Eingelesen: Version 1.0.1 (am 08.12.2026)         ✔ vollständig     │
│    [ Andere Update-Datei einlesen … ]                                  │
│                                                                        │
│ 2  Zuerst nur dieser PC                                                │
│    ✔ Dieser PC läuft seit 08.12.2026 11:42 mit Version 1.0.1.          │
│                                                                        │
│ 3  Für alle PCs freigeben                                              │
│    ✔ Freigegeben am 08.12.2026 11:50. Die PCs holen sich die neue      │
│      Version nacheinander.                                             │
│    [ Verteilung anhalten … ]                                           │
│                                                                        │
│ ▸ Technische Details (für die IT)                                      │
│                                                                        │
│ Stand der PCs                  (zuletzt aktualisiert um 12:03)  ⟳      │
│  PC            Raum        Stand der Software   Update                 │
│  PC-0815       Empfang     1.0.1                ✔ aktuell              │
│  PC-0922       Büro 12     1.0.0                ⏳ wartet               │
│  PC-0107       Lager 3     1.0.0                ! fehlgeschlagen  [Was tun?] │
│  PC-0311       Archiv      1.0.0                ⏳ ausgeschaltet        │
│                                                                        │
│ Wird in der Liste aller Änderungen vermerkt (wer, wann, welche Version).│
└────────────────────────────────────────────────────────────────────────┘
```

- Die Schritte 2 und 3 werden erst freigeschaltet, wenn der Schritt davor erledigt ist; bis dahin steht dort in ausgegrautem Text, was
  fehlt („Erst nach dem Einlesen möglich.“, „Erst möglich, wenn dieser PC die neue Version erfolgreich betreibt.“). Der Screenreader liest
  den Grund mit.
- **Zustände der Spalte „Update“:**
  - ✔ *aktuell*: Der PC hat die freigegebene Version.
  - ⏳ *wartet*: Der PC ist noch nicht an der Reihe (Verteilung läuft nacheinander).
  - ⏳ *ausgeschaltet*: Der PC hat sich seit der Freigabe nicht gemeldet. Er aktualisiert sich nach dem nächsten Anmelden von selbst. Hier
    ist nichts zu tun.
  - ! *fehlgeschlagen* mit „Was tun?“ (Abschnitt 7).
  - ■ *angehalten*: Die Verteilung ist angehalten, der PC bekommt nichts mehr.
  - „PC noch nicht zugelassen“ (aus dem Entwurf für AP 4): Solche PCs werden angezeigt, zählen aber nicht mit (siehe Abschnitt 4).
- Ist **keine Freigabe für alle PCs** erteilt, steht statt der Spalte „Update“: „Keine Verteilung aktiv.“
- Auf PCs ohne Admin-Rechte fehlen alle Knöpfe; die Tabelle ist nur Anzeige.
- **Technische Details (für die IT):** Version und Datei der Freigabe, Nummer und „Stand der Sicherheitsliste“ (Zahl), die letzte
  Meldung je PC mit Fehlercode, Prüfnummer der PCs mit Admin-Rechten, die Update-Dateien dieses PCs (Version, Größe, Prüfsumme),
  [ Kopieren ].

## 2. Update-Datei einlesen

```
┌─ Neue Version einlesen ────────────────────────────────────────────────┐
│ Dabei ändert sich auf keinem PC etwas. Der Alarm funktioniert          │
│ unverändert.                                                           │
│                                                                        │
│ Wählen Sie die zwei Dateien, die Sie vom Anbieter bekommen haben:      │
│   Update-Datei:    [ HaelpMi-Update-1.0.1.exe       ] [ Auswählen … ]  │
│   Prüf-Datei:      [ HaelpMi-Update-1.0.1.manifest  ] [ Auswählen … ]  │
│                                                                        │
│ ▸ Technische Details (für die IT)                                      │
│                                                                        │
│  [ Nichts ändern ]                         [ Diese Version einlesen ]  │
└────────────────────────────────────────────────────────────────────────┘
```

- Nach der Auswahl prüft der PC beide Dateien (Ladeanzeige) und zeigt: „✔ Die Dateien stammen vom Anbieter und gehören zusammen. Version
  1.0.1.“ Erst dann ist „Diese Version einlesen“ bedienbar. Der Fokus startet auf „Nichts ändern“.
- **Fehlerfälle (jede Meldung nennt zuerst den Alarm und einen Lösungsweg):**

  | Fall | Text für alle |
  |---|---|
  | Dateien passen nicht zusammen | „Der Alarm funktioniert unverändert. Die beiden Dateien gehören nicht zur selben Version. Bitte laden Sie beide noch einmal vom Anbieter herunter.“ |
  | Datei stammt nicht vom Anbieter oder ist beschädigt | „Der Alarm funktioniert unverändert. Diese Datei wurde nicht angenommen, weil sie nicht vom Anbieter stammt oder beschädigt ist. Laden Sie sie noch einmal herunter. Klappt es wieder nicht, wenden Sie sich an Ihre IT. Haben Sie keine eigene IT, wenden Sie sich an *\[Kontakt Installationspartner/Support\]*.“ |
  | Diese Version ist schon eingelesen, aber anders | „Der Alarm funktioniert unverändert. Für diese Version liegt schon eine andere Datei vor. Es wurde nichts geändert. Wenden Sie sich an Ihre IT.“ |
  | Speichern nicht möglich | „Der Alarm funktioniert unverändert. Die Dateien konnten nicht abgelegt werden (zu wenig Platz oder kein Zugriff). Schaffen Sie Platz oder wenden Sie sich an Ihre IT.“ |

  Technische Details nennen jeweils den Grund (z. B. „Signatur ungültig“, „Größe weicht ab“).
- Brückenversion: Verlangt die neue Version eine ältere als Zwischenschritt, fragt der Dialog nach einer **dritten** Datei („Zwischenversion
  1.0.0 — diese brauchen PCs, die noch sehr alt sind“) und zeigt, welche PCs betroffen sind. Ohne sie steht der Hinweis: „PCs mit sehr altem
  Stand bleiben auf ihrem Stand, bis Sie die Zwischenversion einlesen. Der Alarm funktioniert dort weiter.“

## 3. Zuerst nur dieser PC

Erscheint nach dem Einlesen als Schritt 2. Auf diesem PC wird die Version zuerst eingespielt, bevor ein anderer PC sie bekommt.

```
┌─ Zuerst nur diesen PC aktualisieren ───────────────────────────────────┐
│ Der Alarm bleibt auf allen anderen PCs unverändert in Betrieb.         │
│ Auf diesem PC dauert das Einspielen etwa eine halbe Minute; in dieser  │
│ Zeit kann er keinen Alarm auslösen. Klappt etwas nicht, stellt er      │
│ den alten Stand selbst wieder her.                                     │
│                                                                        │
│ Version 1.0.1 wird nur auf diesem PC (PC-0815, Empfang) eingespielt.   │
│ Es gibt danach noch keine Freigabe für andere PCs.                     │
│                                                                        │
│ Wird in der Liste aller Änderungen vermerkt (wer, wann, welche Version).│
│                                                                        │
│  [ Nichts ändern ]              [ Nur diesen PC aktualisieren ]        │
└────────────────────────────────────────────────────────────────────────┘
```

- Der Dialog bestätigt mit dem Admin-Schlüssel dieses PCs; Windows fragt dafür nichts, das Konto ist bei der Installation festgelegt.
  Lässt sich nicht bestätigen (anderes Windows-Konto): „Ihre Freigabe wurde nicht gespeichert. Der Alarm funktioniert unverändert.
  Öffnen Sie das Dashboard mit dem Windows-Konto, das bei der Installation als Admin bestätigt wurde (*Kontoname*), oder wenden Sie sich
  an Ihre IT …“ Unter Technische Details: „Admin-Schlüssel nicht nutzbar für dieses Konto.“
- Nach dem Klick: Fortschritt („Version wird heruntergeladen / eingespielt / geprüft“) und danach Schritt 2 mit ✔ oder, bei Fehlschlag,
  „! Auf diesem PC hat es nicht geklappt. Der alte Stand ist wieder da; der Alarm funktioniert. Es wurde nichts an andere PCs verteilt.“
  mit Lösungsweg (Abschnitt 7).
- Wartet das Einspielen wegen eines laufenden Alarms: „Auf diesem PC läuft gerade ein Alarm. Die Version wird danach eingespielt.“

## 4. Für alle PCs freigeben

Erst bedienbar, wenn Schritt 2 mit ✔ abgeschlossen ist („Dieser PC läuft mit Version 1.0.1“).

```
┌─ Für alle PCs freigeben ───────────────────────────────────────────────┐
│ Der Alarm bleibt auf allen PCs in Betrieb. Jeder PC aktualisiert sich  │
│ selbst, nacheinander und nie mitten in einem Alarm. Auf jedem PC kann  │
│ während des Einspielens (etwa eine halbe Minute) kein Alarm ausgelöst  │
│ werden. Nutzer sehen vorher einen Hinweis und können dreimal „Später“  │
│ wählen.                                                                │
│                                                                        │
│ Das passiert:                                                          │
│   • Zuerst bekommt ein einzelner PC die Version.                       │
│   • Erst wenn er sie erfolgreich betreibt, folgen weitere.             │
│   • Klappt es bei 3 PCs nicht, hält die Verteilung von selbst an.      │
│   • Ausgeschaltete PCs aktualisieren sich nach dem nächsten Anmelden.  │
│                                                                        │
│ Betroffen: 22 PCs (davon 20 zugelassen). PCs, die noch nicht           │
│ zugelassen sind, werden aktualisiert, zählen aber nicht mit.           │
│                                                                        │
│ Diese Freigabe gilt für Version 1.0.1. Sie müssen sie nicht erneuern,  │
│ außer nach einer Sicherheitsänderung (Abschnitt 6).                    │
│                                                                        │
│ ▸ Technische Details (für die IT)                                      │
│                                                                        │
│ Wird in der Liste aller Änderungen vermerkt (wer, wann, welche Version).│
│                                                                        │
│  [ Nichts ändern ]                 [ Version 1.0.1 für alle freigeben ]│
└────────────────────────────────────────────────────────────────────────┘
```

- Der Fokus startet auf „Nichts ändern“. Der Knopf ist nie vorausgewählt.
- Mit Brückenversion steht zusätzlich: „Sehr alte PCs bekommen erst Version 1.0.0 und danach 1.0.1.“
- Schlägt das Bestätigen fehl: „✖ Die Freigabe wurde nicht gespeichert. Es wird nichts verteilt. Der Alarm funktioniert unverändert. Bitte
  versuchen Sie es noch einmal. Klappt es wieder nicht, wenden Sie sich an Ihre IT …“ Knöpfe: „Erneut versuchen“, „Nichts ändern“.
- **Technische Details (für die IT):** Nummer und Epoche der Freigabe, Prüfnummern der PCs, von denen die Update-Datei geholt wird, Hash
  der Dateien.

## 5. Verteilung anhalten (manuell) und automatisch angehaltene Verteilung

**Anhalten** ist der sichere Weg und deshalb einfach zu erreichen: Der Knopf „Verteilung anhalten …“ steht in Schritt 3 und in der Tabelle
als Warnung, wenn ein PC fehlschlägt.

```
┌─ Verteilung anhalten ──────────────────────────────────────────────────┐
│ Der Alarm bleibt in Betrieb. Kein weiterer PC bekommt die neue Version.│
│ PCs, die sie schon haben, behalten sie; PCs, bei denen das Einspielen  │
│ gerade läuft, beenden es oder stellen den alten Stand wieder her.      │
│                                                                        │
│ Danach starten Sie die Verteilung nur mit einer neuen Freigabe wieder  │
│ (Abschnitt 4).                                                         │
│                                                                        │
│ Wird in der Liste aller Änderungen vermerkt (wer, wann, welche Version).│
│                                                                        │
│  [ Verteilung anhalten ]                       [ Nichts ändern ]       │
└────────────────────────────────────────────────────────────────────────┘
```

- Fokus auf „Verteilung anhalten“ (sicherer Standard). Anhalten geht jederzeit, auch wenn das Dashboard länger offen war.
- **Automatisch angehalten** (3 PCs gescheitert): Über dem Bereich steht dauerhaft, nicht wegklickbar:
  „■ Die Verteilung wurde angehalten, weil das Einspielen bei 3 PCs nicht geklappt hat. Der Alarm funktioniert auf allen PCs. Kein weiterer
  PC bekommt die neue Version. Sehen Sie sich die PCs mit ! an (Abschnitt 7). Danach können Sie mit „Verteilung bestätigen und beenden“
  den Stopp für alle PCs verbindlich machen, oder eine neue Freigabe erteilen.“
  - Das automatische Anhalten geschieht auf den PCs sofort und braucht **keine** Bestätigung. Die Bestätigung durch einen Admin macht den
    Stopp zusätzlich für alle PCs verbindlich (auch für PCs, die gerade ausgeschaltet waren). Knopf: „Anhalten für alle PCs bestätigen“.
  - Zweiter Knopf: „Neue Freigabe erteilen …“ führt zu Abschnitt 4 (erst erlaubt, wenn dieser PC die Version betreibt).

## 6. Nach einer Sicherheitsänderung neu bestätigen

Hat der Anbieter eine neue Sicherheitsliste geliefert (zum Beispiel, weil ein PC mit Admin-Rechten verloren ging) und eingelesen
(Abschnitt 9), gilt die letzte Freigabe nicht mehr. **Der Alarm funktioniert unverändert.** Noch nicht aktualisierte PCs bekommen ihre
neue Version erst nach einer neuen Bestätigung.

```
┌─ Freigabe erneut bestätigen ───────────────────────────────────────────┐
│ ! Wegen einer Sicherheitsänderung muss die Freigabe für Version 1.0.1  │
│   erneut bestätigt werden. Der Alarm funktioniert auf allen PCs.       │
│   PCs, die noch nicht aktualisiert sind, warten, bis Sie bestätigen.   │
│                                                                        │
│ Es ändert sich nichts an der Version, nur die Bestätigung wird         │
│ erneuert.                                                              │
│                                                                        │
│ ▸ Technische Details (für die IT)                                      │
│                                                                        │
│ Wird in der Liste aller Änderungen vermerkt (wer, wann, welche Version).│
│                                                                        │
│  [ Später entscheiden ]               [ Freigabe erneut bestätigen ]   │
└────────────────────────────────────────────────────────────────────────┘
```

- Dieser Hinweis steht oben im Bereich „Updates“, solange eine Neubestätigung offen ist; er erscheint bei jedem Öffnen erneut.
- Eine **angehaltene** Verteilung wird nie automatisch neu bestätigt; der Knopf fehlt dann und es gilt Abschnitt 5.

## 7. Stand je PC mit Lösungsweg

„Was tun?“ neben einem PC mit ! öffnet diesen Dialog. Jeder Fehler hat genau einen Satz zum Alarm, einen zur Ursache und einen Schritt.

```
┌─ PC-0107 (Lager 3): Update fehlgeschlagen ─────────────────────────────┐
│ Der Alarm funktioniert auf diesem PC. Der alte Stand (1.0.0) ist       │
│ wieder da.                                                             │
│                                                                        │
│ Was passiert ist:  Das Update wurde eingespielt, aber das Programm     │
│                    startete danach nicht richtig.                      │
│ Was Sie tun können: Starten Sie den PC neu und warten Sie ab. Hilft    │
│                    das nicht, wenden Sie sich an Ihre IT. Haben Sie    │
│                    keine eigene IT, wenden Sie sich an                 │
│                    [Kontakt Installationspartner/Support].             │
│                                                                        │
│ Dieser PC versucht diese Version nicht noch einmal. Ein neuer          │
│ Versuch geht erst mit einer neuen Version.                             │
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
| `InstallerExit…` und alles Unbekannte | „Der Installer des Updates meldete einen Fehler. Der alte Stand ist wieder da; der Alarm funktioniert. Wenden Sie sich an Ihre IT …“ |

## 8. Hinweis am PC der Nutzer (kleines Fenster)

Erscheint auf jedem PC, wenn er an der Reihe ist, und nie während eines Alarms. Kein Fenster erscheint, wenn niemand angemeldet ist; dann
beginnt das Update beim nächsten Anmelden nach der Wartezeit.

```
┌─ HälpMi wird aktualisiert ─────────────────────────────────────────────┐
│ Der Alarm funktioniert bis dahin. Die Aktualisierung dauert etwa eine  │
│ halbe Minute. In dieser Zeit kann dieser PC keinen Alarm auslösen;     │
│ ein Alarm von anderen PCs erreicht ihn danach, solange er noch läuft.  │
│                                                                        │
│ Sie können noch 2 Mal „Später“ wählen.                                 │
│                                                                        │
│  [ In 1 Stunde erinnern ]               [ Jetzt aktualisieren ]        │
└────────────────────────────────────────────────────────────────────────┘
```

- Der Fokus startet auf „In 1 Stunde erinnern“. Beim **letzten** „Später“ ändert sich der Text: „Das ist das letzte Mal. Danach wird ohne
  weitere Frage aktualisiert.“ Nach dem letzten „Später“ beginnt das Update nach Ablauf der Stunde ohne weiteres Fenster; ein Alarm
  schiebt es immer auf.
- Die Frist steht in der Erinnerung („Erinnerung um 14:05“). Ein Klick auf „Später“ wird nicht protokolliert, nur das Ergebnis des Updates.
- Läuft ein Alarm: kein Fenster; das Update beginnt danach. Der Screenreader liest den Hinweis beim Erscheinen vor.
- Nach dem Update (nach dem Neustart des Programms): eine unaufdringliche Meldung unten rechts: „HälpMi wurde auf Version 1.0.1
  aktualisiert.“ Bei einem Rückweg: „Die Aktualisierung hat nicht geklappt. Der alte Stand ist wieder da; der Alarm funktioniert. Ihre IT
  sieht den Fehler im Dashboard.“ (ohne Fehlercode).

## 9. Sicherheitsliste vom Anbieter einlesen

Der Anbieter liefert diese Datei, wenn sich bei den Berechtigungen etwas ändert (zum Beispiel ein PC mit Admin-Rechten wird gesperrt).
Sie wird auf einem PC mit Admin-Rechten eingelesen und geht dann an alle PCs.

```
┌─ Sicherheitsliste einlesen ────────────────────────────────────────────┐
│ Der Alarm funktioniert unverändert. Die Liste sagt allen PCs, welchen  │
│ PCs sie nicht mehr trauen sollen. Sie kommt vom Anbieter.              │
│                                                                        │
│   Datei:   [ sicherheitsliste.bin    ]  [ Auswählen … ]                │
│                                                                        │
│ Nach dem Einlesen: ✔ Stand der Liste 3 (vorher 2). Sie wird an alle    │
│ PCs weitergegeben.                                                     │
│                                                                        │
│ ▸ Technische Details (für die IT)                                      │
│                                                                        │
│ Wird in der Liste aller Änderungen vermerkt (wer, wann, Stand der Liste).│
│  [ Nichts ändern ]                         [ Liste einlesen ]          │
└────────────────────────────────────────────────────────────────────────┘
```

- Der Fokus startet auf „Nichts ändern“. „Liste einlesen“ ist erst bedienbar, wenn die Datei geprüft und gültig ist.
- **Fehlerfälle:** „Der Alarm funktioniert unverändert. Diese Liste ist älter als die, die schon eingelesen ist.“ / „… stammt nicht von Ihrem
  Anbieter oder ist beschädigt. Laden Sie die Datei noch einmal herunter …“ / „… gehört zu einer anderen Installation.“ Jeweils mit
  „Wenden Sie sich an Ihre IT …“.
- Bringt die Liste eine neue Sicherheitsstufe mit (Sperre eines PCs mit Admin-Rechten), erscheint danach sofort Abschnitt 6 („Freigabe
  erneut bestätigen“).
- Schlägt die Übergabe an den Update-Dienst dieses PCs fehl (Dienst nicht erreichbar): „✖ Die Liste ist eingelesen, aber das Update-Programm
  dieses PCs hat sie noch nicht übernommen. Der Alarm funktioniert unverändert. Sie wird beim nächsten Start erneut übergeben.
  Klappt das nicht, wenden Sie sich an Ihre IT …“.

## 10. Mehrere PCs mit Admin-Rechten

- Sind mehrere PCs mit Admin-Rechten eingerichtet, gleichen sie beim Start ihren Stand ab. Der Bereich „Updates“ zeigt dann unter Schritt 3,
  von welchen PCs die Update-Datei geholt werden kann („Verfügbar auf 2 PCs mit Admin-Rechten“).
- **Gibt ein zweiter Admin zeitgleich anders frei**, zeigt der Bereich: „! Zwei Freigaben gleichzeitig. Alle PCs folgen einer davon. Bitte
  prüfen Sie, welche gilt, und geben Sie bei Bedarf neu frei.“ Der Alarm funktioniert unverändert; es wird nichts doppelt eingespielt.
- Wird ein PC mit Admin-Rechten ersetzt, holt der neue den Stand der anderen automatisch, bevor er etwas bestätigt. Solange kein anderer
  PC mit Admin-Rechten erreichbar ist, steht dort: „Dieser PC gleicht gerade seinen Stand ab. Der Alarm funktioniert unverändert. Bitte
  schalten Sie einen weiteren PC mit Admin-Rechten ein.“

## 11. Meldungen im Bereich

| Anlass | Text für alle | Technische Details (für die IT) |
|---|---|---|
| Kein PC mit Admin-Rechten erreichbar, PC will aktualisieren | „Der Alarm funktioniert unverändert. Dieser PC wartet auf einen PC mit Admin-Rechten, von dem er die neue Version holen kann. Er versucht es von selbst wieder, sobald einer eingeschaltet ist.“ | „Kein Admin-PC erreichbar auf Port 51506; Wiederholung bei Ereignissen, nie im festen Takt.“ |
| PC aktualisiert nicht, weil die Verteilung angehalten ist | „Der Alarm funktioniert unverändert. Die Verteilung ist angehalten. Dieser PC bleibt vorerst auf seinem Stand.“ | „Freigabe gestoppt oder angehalten (Nummer, Epoche).“ |
| Update abgelehnt, weil der Stand der Freigabe nicht bestätigt werden konnte | „Der Alarm funktioniert unverändert. Das Update wurde nicht eingespielt, weil kein PC mit Admin-Rechten bestätigt hat, dass die Freigabe noch gilt. Es versucht es später erneut.“ | „Aktualitätsantwort fehlt oder abgelehnt.“ |

## Zuordnung zur Logik (für die Umsetzung nach der Abnahme)

| Oberfläche | Logik (HaelpMi.Core/UpdateDistribution) |
|---|---|
| Abschnitt 2 Einlesen | `PackageStore.Import` |
| Abschnitt 3, 4 Freigeben | `ApprovalIssuer.Issue` (Umfang „ThisDevice“ bzw. „AllDevices“) |
| Abschnitt 5 Anhalten | `ApprovalIssuer.Stop`, `WaveHalt`, `WaveHaltEvaluator` |
| Abschnitt 6 Neu bestätigen | `ApprovalIssuer.NeedsResign`, `ApprovalIssuer.Resign` |
| Abschnitt 7, Tabelle | `UpdateOverview.Build`, `UpdateFailureAdvice.For`, `ReportBook` |
| Abschnitt 8 Hinweis | `UpdateGate`, `UpdateCoordinator.OnNoticeAnsweredAsync` |
| Abschnitt 9 Sicherheitsliste | `TrustListSync.AcceptAsync` |
| Abschnitt 10 Abgleich | `ApprovalReconciler`, `ApprovalStore.Offer` (Widerspruch) |

## Entscheidungen, die Hannes treffen soll

1. **Anzahl „Später“ und Dauer:** vorgeschlagen 3 Mal je 1 Stunde (einstellbar im Code). Danach beginnt das Update nach Ablauf ohne Frage.
2. **Zwei Knöpfe zum Anhalten:** Das automatische Anhalten braucht keine Bestätigung; der Admin bestätigt es nur, damit auch ausgeschaltete PCs
   es erfahren (Abschnitt 5). Reicht das so, oder soll das Bestätigen entfallen?
3. **„Später“ wird nicht protokolliert** (Datenschutz, kein Nutzerverhalten). Einverstanden?
4. **Nicht zugelassene PCs** (aus AP 4) werden aktualisiert, aber nicht gezählt. Alternative: Sie bekommen erst nach dem ersten Erfolg
   und nach allen zugelassenen PCs die Version (vorgeschlagen, so ist es in der Logik). Bis AP 4 gemerged ist, gelten alle PCs als zugelassen.
5. **Kein Zeitfenster** (z. B. nur nachts): bewusst nicht enthalten (Ticket „Nicht enthalten“).
