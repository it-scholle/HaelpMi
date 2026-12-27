---
id: admin-updates
titel: Updates verteilen
kapitel: Verwaltung
reihenfolge: 30
zielgruppe: admin
ab_version: 1.0.0
schlagworte: [update, freigabe, aktualisieren, anhalten, stoppen, sicherheitsliste, rückweg, update-dienst]
siehe_auch: [admin-pcs-zulassen, admin-schluesselverlust, nutzer-update-hinweis]
---

# Updates verteilen

Im Dashboard unter „Geräte / Updates“ sehen Sie, welche HälpMi-Fassung auf den PCs läuft, und geben neue Fassungen frei. Der Alarm funktioniert
im Normalbetrieb unverändert; nur während des kurzen Neustarts (10 bis 40 Sekunden) kann ein PC nichts senden und empfangen. Der Kasten über der Geräteliste führt Schritt für Schritt; hier steht der Ablauf im Überblick.
Einlesen, Freigeben und Anhalten gehen nur an einem **Admin-PC** und nur im Windows-Konto, das bei der Installation als Zugang zum Dashboard bestätigt wurde. Auf allen anderen PCs ist der Bereich eine reine Anzeige.

## So läuft ein Update

1. **Update einlesen:** Wählen Sie die Update-Dateien aus, die Sie von Ihrem Installationspartner bekommen haben (er erstellt und signiert sie) (eine Programmdatei und die Echtheitsdatei des Anbieters). HälpMi prüft die Echtheit und die Vollständigkeit. Passen die Dateien nicht, nennt HälpMi den Grund.
2. **Aktualisieren** (in der Zeile Ihres PCs): Ihr Admin-PC wird zuerst aktualisiert. Dazu signiert er eine Freigabe, die nur für ihn gilt. Der Update-Dienst des PCs installiert das Update und prüft danach selbst, ob HälpMi richtig läuft. War das Dashboard dabei offen, schließt es sich und öffnet sich nach Erfolg oder Fehlschlag von selbst wieder.
3. **Alle aktualisieren:** gibt das Update für alle PCs frei, sobald Ihr PC es erfolgreich hinter sich hat. Ist Ihr PC noch nicht aktuell, aktualisiert derselbe Knopf zuerst nur ihn; drücken Sie ihn danach erneut. Lassen Sie ihn vorher einige Zeit arbeiten, empfohlen sind 30 Minuten ohne Fehler (nur ein Hinweis, kein Zwang). Sind schon alle PCs aktuell, gibt es den Knopf nicht.
   Danach holen sich die PCs das Update selbst von einem Admin-PC. Ist der freigebende Admin-PC aus, springt ein anderer verifizierter Admin-PC ein, sofern beide vor der Freigabe gleichzeitig eingeschaltet waren und der zweite da schon verifiziert war.

**Nur ein Admin-PC an?** Kurz nach dem Start steht im Kasten „Stand wird abgeglichen …“. Antwortet kein anderer Admin-PC, können Sie trotzdem einlesen, freigeben und verteilen. Beachten Sie: Einen Stopp oder eine neuere Freigabe eines ausgeschalteten Admin-PCs kennt dieser PC dann nicht.

> **Hinweis bei „Aktualisieren“ am eigenen PC:** Läuft auf Ihrem PC ein Alarm (oder endete er vor weniger als 2 Minuten), wartet HälpMi mit dem Update und beginnt danach von selbst. Das Update beendet alle HälpMi-Programme Ihres PCs; der PC ist anschließend etwa 10 bis 40 Sekunden nicht alarmbereit.
> Wählen Sie dennoch einen ruhigen Zeitpunkt und sagen Sie den Kollegen vorher Bescheid.

Die Freigabe gilt für genau diese Update-Dateien. Ein Update lässt sich nur von Hand und mit Ihrer Bestätigung freigeben, nie automatisch.

## Was die Symbole hinter der Version heißen

| Symbol | Bedeutung |
|---|---|
| keines | nichts zu tun (der PC ist aktuell, oder es ist gerade keine Verteilung offen) |
| Sanduhr | wartet; der Grund steht in der Kurzhilfe (Maus oder Tabulator-Taste) |
| drehende Pfeile | Der PC wird gerade aktualisiert. PCs, deren bisherige Version den Beginn noch nicht meldet, zeigen bis zum Ende die Sanduhr. |
| Warnzeichen „keine Rückmeldung“ | Der PC hat mit dem Update begonnen, aber seit über 5 Minuten kein Ergebnis gemeldet. Vielleicht ist er schon fertig: prüfen Sie, ob er eingeschaltet und im Netz ist. |
| Warnzeichen | das Update hat nicht geklappt; anklicken zeigt die Lösung |

## Wie die PCs vorgehen

- **Nacheinander, nie alle gleichzeitig.** Zuerst genau ein PC. Erst wenn er den Erfolg gemeldet hat, folgen weitere; die Zahl der PCs, die gleichzeitig dran sind, wächst mit der Zahl der schon aktualisierten.
  Nur verifizierte PCs zählen dabei (siehe „PCs verifizieren und sperren“). Nicht verifizierte PCs kommen zuletzt.
- **Nie mitten im Alarm.** Während eines Alarms und 2 Minuten danach wird auf keinem PC ein Update gestartet; der Dienst fragt unmittelbar vor dem Beenden von HälpMi noch einmal nach. Die Sperrzeit steht nur im Arbeitsspeicher und gilt nach einem Neustart von HälpMi nicht mehr.
- **Kurze Unterbrechung.** Ein PC ist während des Updates etwa 10 bis 40 Sekunden nicht alarmbereit und kann in dieser Zeit selbst keinen Alarm auslösen. Ein Alarm, der in dieser Zeit eintrifft, wird alle paar Sekunden bis zu fünf Minuten lang wiederholt und erreicht den PC danach.
- **Ausgeschaltete PCs** holen das Update nach, sobald sie wieder laufen und jemand angemeldet ist. Ist niemand angemeldet, läuft kein Agent und es wird nichts geladen.
- **Neue PCs** starten mit dem Stand ihres Installers und aktualisieren sich danach selbst. Dazu halten die Admin-PCs Update und Freigabe bereit.

## Wenn etwas nicht klappt

- **Ein PC schafft das Update nicht:** Er stellt den alten Zustand selbst wieder her (automatischer Rückweg) und meldet den Fehler. Am PC bleibt unten rechts eine Meldung mit Version, Uhrzeit und Grund stehen. Hinter seiner Version steht ein Warnzeichen; ein Klick darauf zeigt den Lösungsweg. Dasselbe Update versucht dieser PC nicht noch einmal; es hilft ein nächstes Update des Anbieters mit höherer Version. Nur wenn der PC „Der alte Stand ließ sich nicht sicher wiederherstellen“ meldet oder unter „Technische Details“ ein Fehlercode mit RueckwegGescheitert steht, ist eine Reparatur-Installation an diesem PC nötig: mit einem Installer, der mindestens die installierte Version hat (Admin-PC: Admin-Installer, User-PC: User-Installer). Ein älterer Installer bricht ab. Haben Sie keinen passenden, deinstallieren Sie HälpMi vorher und beantworten die Frage nach dem Entfernen der Einstellungen mit „Nein“.
- **Ein PC bleibt auf dem alten Stand:** Prüfen Sie zuerst: Ist er verifiziert? Wurde schon „Alle aktualisieren“ gedrückt? Ist die Verteilung angehalten (Hinweis über dem Kasten)? Steht ein Warnzeichen hinter seiner Version? Sonst: Meist läuft dort gerade ein Alarm oder die Sperrzeit von 2 Minuten danach (das Update versucht es nach 60 Sekunden bzw. am Alarmende erneut), der PC ist aus oder niemand ist angemeldet.
- **Die Verteilung hält von selbst an,** wenn zu viele bestätigte PCs scheitern: bei 3 gescheiterten PCs oder bei 10 % der verifizierten PCs, je nachdem, was zuerst eintritt (bis 10 PCs also schon beim ersten, ab 21 PCs bei 3). Der Admin-PC liefert dann nichts mehr aus.
  Der Bereich zeigt „Von selbst angehalten am …“. Fortgesetzt wird nur mit einer neuen, bewusst erteilten Freigabe.
- **Verteilung anhalten:** Sie können die Verteilung jederzeit selbst stoppen. Der Admin-PC liefert sofort nichts mehr aus und bestätigt keine Aktualität mehr; mit „Anhalten für alle PCs bestätigen“ signieren Sie den Stopp für alle PCs. Ein Stopp gilt immer vor einer gleichzeitigen Freigabe gleicher Nummer.
- **Erneut freigeben:** Verlangt der Bereich das (zum Beispiel nach einer neuen Sicherheitsliste), signieren Sie die laufende Freigabe mit „Erneut freigeben“ noch einmal. Eine Frist dafür gibt es nicht.
- **Sicherheitsliste einlesen:** nur nötig, wenn der Bereich dazu auffordert. Die Liste kommt vom Anbieter und nennt Geräte, denen nicht mehr zu trauen ist. In 1.0 kann der Anbieter noch keine Sicherheitslisten erzeugen, siehe „Schlüsselverlust und Sperren“.

## Auf den PCs der Nutzer

Das Update läuft nach Ihrer Freigabe still im Hintergrund, ohne Dialog. Die Nutzer sehen nur kurz zwei kleine Meldungen unten rechts. Während eines Alarms und 2 Minuten danach beginnt es nie. Der Zeitpunkt liegt bei Ihnen: Die Nutzer können das Update nicht verschieben. Klappt es nicht, bleibt bei ihnen eine Meldung stehen (siehe „Update am PC“). Es werden nur Gerät, Version und Ergebnis gemeldet und im Betriebs-Log festgehalten, keine Namen oder Inhalte; wählen Sie den Zeitpunkt der Freigabe außerhalb kritischer Zeiten und sagen Sie den Kollegen vorher Bescheid.

## Wenn Sie das eingebaute Administratorkonto nutzen

Beim eingebauten Windows-Konto „Administrator“ läuft das Hintergrundprogramm HälpMi nach dem Update mit erhöhten Rechten, weil es dort kein eingeschränktes Konto gibt. Die Autostart-Aufgabe verhält sich genauso.

## Was Updates nicht können

- Ohne passende Freigabe eines Admin-PCs installiert kein PC ein Update, auch kein echtes des Anbieters.
- Ein Update, das nicht vom Anbieter stammt, wird nie installiert.
- Ein Admin-PC, der eine Sperre oder einen Stopp noch nicht kennt (zum Beispiel weil er lange aus war), kann eine alte Freigabe noch bestätigen. Installiert wird auch dann nur ein echtes Anbieter-Update.

Wenn etwas nicht klappt, nennt der Bereich den Kontakt Ihres Installationspartners. Das Programm kennt diesen Kontakt noch nicht: Dort steht, dass er in den Unterlagen zur Installation zu finden ist.
