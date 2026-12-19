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

Im Dashboard unter „Updates“ sehen Sie, welche HälpMi-Fassung auf den PCs läuft, und geben neue Fassungen frei. Der Alarm funktioniert
im Normalbetrieb unverändert; nur während des kurzen Neustarts (10 bis 40 Sekunden) kann ein PC nichts senden und empfangen. Die Texte im Bereich führen Schritt für Schritt; hier steht der Ablauf im Überblick.
Einlesen, Freigeben und Anhalten gehen nur an einem **Admin-PC** und nur im Windows-Konto, das bei der Installation als Zugang zum Dashboard bestätigt wurde. Auf allen anderen PCs ist der Bereich eine reine Anzeige.

## So läuft ein Update

1. **Update einlesen:** Wählen Sie die Update-Dateien aus, die Sie von Ihrem Installationspartner bekommen haben (er erstellt und signiert sie) (eine Programmdatei und die Echtheitsdatei des Anbieters). HälpMi prüft die Echtheit und die Vollständigkeit. Passen die Dateien nicht, nennt HälpMi den Grund.
2. **Nur diesen PC aktualisieren:** Ihr Admin-PC wird zuerst aktualisiert. Dazu signiert er eine Freigabe, die nur für ihn gilt. Der Update-Dienst des PCs installiert das Update und prüft danach selbst, ob HälpMi richtig läuft.
3. **Für alle PCs freigeben:** erst möglich, wenn Ihr PC das Update erfolgreich hinter sich hat. Lassen Sie ihn vorher einige Zeit arbeiten; vor der Freigabe zeigt der Bereich Laufzeit und Fehlerzahl des PCs an, empfohlen sind 30 Minuten ohne Fehler (nur ein Hinweis, kein Zwang).
   Danach holen sich die PCs das Update selbst von einem Admin-PC.

> **Achtung bei „Nur diesen PC aktualisieren“ (gilt für 1.0):** Starten Sie diesen Schritt **nie, während auf Ihrem PC ein Alarm läuft** oder gerade einer erwartet wird.
> Anders als bei der Verteilung an die anderen PCs prüft HälpMi hier nicht, ob ein Alarm läuft. Das Update beendet alle HälpMi-Programme Ihres PCs. Ein laufender Alarm endet dann an Ihrem PC: Das Absender-Fenster verschwindet und Rückmeldungen („Bin unterwegs“) gehen verloren. Der PC ist anschließend etwa 10 bis 40 Sekunden nicht alarmbereit.
> Wählen Sie für das Update einen ruhigen Zeitpunkt und sagen Sie den Kollegen vorher Bescheid. Eine Sperre im Programm ist geplant, aber noch nicht umgesetzt.

Die Freigabe gilt für genau diese Update-Dateien. Ein Update lässt sich nur von Hand und mit Ihrer Bestätigung freigeben, nie automatisch.

## Wie die PCs vorgehen

- **Nacheinander, nie alle gleichzeitig.** Zuerst genau ein PC. Erst wenn er den Erfolg gemeldet hat, folgen weitere; die Zahl der PCs, die gleichzeitig dran sind, wächst mit der Zahl der schon aktualisierten.
  Nur zugelassene PCs zählen dabei (siehe „PCs zulassen und sperren“). Nicht zugelassene PCs kommen zuletzt.
- **Nie mitten im Alarm (nur bei der Verteilung an andere PCs).** Während eines Alarms wird auf diesen PCs weder ein Hinweis gezeigt noch ein Update gestartet. Für „Nur diesen PC aktualisieren“ an Ihrem Admin-PC gilt das in 1.0 nicht, siehe Achtung oben.
- **Kurze Unterbrechung.** Ein PC ist während des Updates etwa 10 bis 40 Sekunden nicht alarmbereit und kann in dieser Zeit selbst keinen Alarm auslösen. Ein Alarm, der in dieser Zeit eintrifft, wird alle paar Sekunden bis zu fünf Minuten lang wiederholt und erreicht den PC danach.
- **Ausgeschaltete PCs** holen das Update nach, sobald sie wieder laufen und jemand angemeldet ist. Ist niemand angemeldet, läuft kein Agent und es wird nichts geladen.
- **Neue PCs** starten mit dem Stand ihres Installers und aktualisieren sich danach selbst. Dazu halten die Admin-PCs Update und Freigabe bereit.

## Wenn etwas nicht klappt

- **Ein PC schafft das Update nicht:** Er stellt den alten Zustand selbst wieder her (automatischer Rückweg) und meldet den Fehler. Der Bereich zeigt den PC als „fehlgeschlagen“ mit Lösungsweg. Dasselbe Update versucht dieser PC nicht noch einmal; es hilft ein nächstes Update des Anbieters mit höherer Version. Nur wenn der Bereich „Rückweg gescheitert“ meldet, ist eine Reparatur-Installation an diesem PC nötig (derselbe Installer, mit dem der PC eingerichtet wurde).
- **Ein PC bleibt auf dem alten Stand:** Meist läuft dort gerade ein Alarm oder die Sperrzeit von 2 Minuten danach (das Update versucht es nach 60 Sekunden bzw. am Alarmende erneut), der PC ist aus oder niemand ist angemeldet. Auf PCs mit Version 1.0.0 bis 1.0.2 wartet zusätzlich der alte Hinweis auf die Antwort des Nutzers (dreimal Aufschub, danach beginnt das Update von selbst).
- **Die Verteilung hält von selbst an,** wenn zu viele bestätigte PCs scheitern: bei 3 gescheiterten PCs oder bei 10 % der zugelassenen PCs, je nachdem, was zuerst eintritt (bis 10 PCs also schon beim ersten, ab 21 PCs bei 3). Der Admin-PC liefert dann nichts mehr aus.
  Der Bereich zeigt „Angehalten von selbst am …“. Fortgesetzt wird nur mit einer neuen, bewusst erteilten Freigabe.
- **Verteilung anhalten:** Sie können die Verteilung jederzeit selbst stoppen. Der Admin-PC liefert sofort nichts mehr aus und bestätigt keine Aktualität mehr; mit „Anhalten für alle PCs bestätigen“ signieren Sie den Stopp für alle PCs. Ein Stopp gilt immer vor einer gleichzeitigen Freigabe gleicher Nummer.
- **Erneut freigeben:** Verlangt der Bereich das (zum Beispiel nach einer neuen Sicherheitsliste), signieren Sie die laufende Freigabe mit „Erneut freigeben“ noch einmal. Eine Frist dafür gibt es nicht.
- **Sicherheitsliste einlesen:** nur nötig, wenn der Bereich dazu auffordert. Die Liste kommt vom Anbieter und nennt Geräte, denen nicht mehr zu trauen ist. In 1.0 kann der Anbieter noch keine Sicherheitslisten erzeugen, siehe „Schlüsselverlust und Sperren“.

## Auf den PCs der Nutzer

Das Update läuft nach Ihrer Freigabe still im Hintergrund, ohne Dialog. Die Nutzer sehen nur kurz zwei kleine Meldungen unten rechts. Während eines Alarms und 2 Minuten danach beginnt es nie. Geräte mit Version 1.0.0 bis 1.0.2 zeigen beim ersten Schritt noch den alten Hinweis mit „Jetzt aktualisieren“; Details unter „Update am PC“. Der Zeitpunkt liegt bei Ihnen: Die Nutzer können das Update ab 1.0.3 nicht verschieben. Es werden nur Gerät, Version und Ergebnis gemeldet und im Betriebs-Log festgehalten, keine Namen oder Inhalte; wählen Sie den Zeitpunkt der Freigabe außerhalb kritischer Zeiten und sagen Sie den Kollegen vorher Bescheid.

## Wenn Sie das eingebaute Administratorkonto nutzen

Beim eingebauten Windows-Konto „Administrator“ läuft das Hintergrundprogramm HälpMi nach dem Update mit erhöhten Rechten, weil es dort kein eingeschränktes Konto gibt. Die Autostart-Aufgabe verhält sich genauso.

## Was Updates nicht können

- Ohne passende Freigabe eines Admin-PCs installiert kein PC ein Update, auch kein echtes des Anbieters.
- Ein Update, das nicht vom Anbieter stammt, wird nie installiert.
- Ein Admin-PC, der eine Sperre oder einen Stopp noch nicht kennt (zum Beispiel weil er lange aus war), kann eine alte Freigabe noch bestätigen. Installiert wird auch dann nur ein echtes Anbieter-Update.

Wenn etwas nicht klappt, nennt der Bereich den Kontakt Ihres Installationspartners. Das Programm kennt diesen Kontakt noch nicht: Bis er hinterlegt ist, steht im Bereich ein Platzhalter.
