# Update-Verteilung (AP 7, #324)

Logik in `src/HaelpMi.Core/UpdateDistribution/`, Tests in `tests/HaelpMi.Core.Tests/UpdateVerteilung/`. Die Oberfläche ist nur als
Mockup entworfen (`docs/wissen/mockup-updates.md`) und noch nicht gebaut.

## Ablauf
1. Admin liest Manifest und Update-Datei ein (`PackageStore.Import`, prüft Anbieter-Signatur und Hash).
2. Freigabe zuerst nur für den eigenen PC (`ApprovalIssuer`, Umfang `ThisDevice`); für alle (`AllDevices`) erst, wenn der eigene PC die neueste Version betreibt. Jede Freigabe trägt Nummer (höchste + 1) und Epoche der Vertrauensliste. Dazu stehen im signierten Inhalt der Name des Admin-PCs (`issuedBy`) und die Uhrzeit (`issuedAt`, UTC); das gilt auch für Stopp und Neubestätigung, dort mit Name und Zeit des Signierenden. Beide Felder sind nur Anzeige, optional beim Lesen (ältere Freigaben ohne sie bleiben gültig, ältere PCs ignorieren sie) und streng geprüft: Name 1 bis 64 Zeichen ohne Steuerzeichen und ohne Leerraum am Rand, sonst lehnt die Prüfung die ganze Freigabe ab. Eine Änderung nach dem Signieren bricht die Signatur. Der Aussteller kürzt und bereinigt den Rechnernamen vorher selbst.
3. Bekanntgabe per Boot-Call (neues optionales Feld `UpdateAnnouncement`: Epoche, Nummer, Stopp, Stand der Vertrauensliste). Kein Heartbeat; der Abruf passiert nur bei neuerem Stand.
4. Jeder PC holt Freigabe, Vertrauensliste, Manifest und Paket **von einem Admin-PC** (TCP 51506). User-PCs betreiben keinen Listener und geben nichts weiter.
5. Wellenregel (`WavePolicy`): Rang je PC aus SHA256(Freigabe-Hash:Geräte-ID); Breite = max(1, bereits erfolgreiche bestätigte Geräte). Erste Welle ein Gerät. Nur im Geräteverzeichnis bestätigte Geräte zählen.
6. Halt bei **3 gescheiterten bestätigten Geräten oder 10 % der bestätigten PCs, je nachdem, was zuerst eintritt** (`WavePolicy.HaltThreshold`, `WaveHaltEvaluator`, `WaveHalt`). Die Schwelle ist der kleinere Wert aus 3 und 10 % der bestätigten PCs, aufgerundet, mindestens 1 (bis 10 PCs: 1, 11 bis 20 PCs: 2, ab 21 PCs: 3). Grundlage ist die Zahl der Geräte im Geräteverzeichnis (`IConfirmedDevices.Count`); ist sie unbekannt (0), gilt nur „3“. Wellenentscheid und Evaluator rechnen gleich. Bewusste Folge: In Installationen bis 10 PCs hält ein einziger bestätigter Fehlschlag die Verteilung an. Der Halt gilt bis zu einer höheren Freigabenummer; `WaveHalt.Info` liefert Zeitpunkt, Version und Zahl für die Anzeige „Angehalten von selbst am …“.
7. Kein Hinweis am PC: nie während eines Alarms und 2 Minuten danach (`UpdateGate`); danach Jitter, dann Übergabe an den Dienst (`UpdateServiceLink`) mit Aktualitätsprüfung (Challenge, vom Admin-PC mit Geräteschlüssel signiert).
8a. Vor „Für alle freigeben“ zeigt das Dashboard Laufzeit und Fehlerzahl des eigenen PCs (`OwnPcRunStatus.Build`): Laufzeit seit dem erfolgreichen Selbsttest des Update-Dienstes (`ServiceStatus.LastResult`), Fehler als FEHLER-Einträge im Betriebs-Log seit dann (`BetriebsLogFehlerZaehler`, liest alle Prozess-Logs und Archive). Alles lokal, keine Netznachricht. Empfohlene Mindestlaufzeit `OwnPcRunStatus.MinimumRuntime` = 30 Minuten; nur Hinweis (`ShouldWarn`), nie Zwang. Ist die Laufzeit unbekannt (z. B. von Hand installiert), gilt das als Hinweis, nicht als Sperre.
8. Ergebnis geht einmalig als signierte Meldung (`UpdateReport`, Sequenz gegen Replay) an einen Admin-PC; das Dashboard zeigt es (`UpdateOverview`).

9. Beginn-Meldung (`UpdateStart`): Vor der Antwort auf `AlarmQuery` (also bevor der Dienst den Agent beendet) schickt der PC allen Admin-PCs eine mit dem Geräteschlüssel signierte Meldung (gleicher Umschlag `Updatemeldung`, gleicher Rahmen `PostReport`), höchstens `StartSendTimeout` (3 s) lang mit Wiederholung; nicht zugestellt, stellt sie der neue Agent nach, solange der Dienst noch arbeitet. Lehnt der Dienst danach ab, folgt eine Rücknahme (nicht zugestellt: vorgemerkt und nachgestellt). Der Admin-PC nimmt sie nur mit gültiger Signatur, eigener Geräte-ID, derselben Epoche und einer Version aus der geltenden Freigabe an; sie zählt nie in Wellen oder Anhalten und wird nicht weitergegeben. Ein Ergebnis mit mindestens derselben Sequenz löst sie ab. Ohne Ergebnis zeigt das Dashboard nach `StartReportTimeout` (5 min ab Empfang) „keine Rückmeldung“; nennt der PC dann schon die neue Version, steht dort „wird geprüft“. Ältere Admin-PCs lehnen sie als unlesbar ab. Kein Takt: gesendet wird nur bei diesem Ereignis.

## Protokoll Port 51506
Rahmen wie die Pipe (2 Byte Art, 4 Byte Länge, max. 1 MiB, Paket in 64-KiB-Blöcken). Anfrage beginnt mit Kundengruppe und Absender; fremde Kundengruppe: keine Antwort. Höchstens 3 gleichzeitige Paket-Ströme (sonst „besetzt“), Abruf fortsetzbar ab Länge der Teil-Datei. Der Client glaubt der Gegenstelle nichts: Freigabe, Manifest, Hash und Meldungen werden lokal geprüft.

## Mehrere Admin-PCs
`ApprovalStore.Offer` nimmt nur höhere Stände an; bei gleichem Stand und anderem Inhalt gewinnt der kleinere Inhalts-Hash. Ein Ersatz-Admin gleicht beim Start ab (`ApprovalReconciler`) und stellt erst danach Freigaben aus; die Nummer läuft bei der höchsten bekannten weiter.

## Firewall und Installer (für #346)
Port **51506/TCP eingehend** muss auf PCs mit Admin-Rolle geöffnet sein. Die Regel ist programmbezogen (`HaelpMi.Agent.exe`) wie die bestehende Agent-Regel (`installer/HaelpMiGemeinsam.iss.inc`, `RunNetsh`); sie ist dort bereits ohne Portliste angelegt, eine zusätzliche Regel ist nur nötig, wenn der Installer sie portbezogen anlegt. User-PCs brauchen keine eingehende Regel. Installer-Änderungen werden hier nicht gemacht, sondern in #346 geprüft.

## Bewusst nicht enthalten
- Keine Frist und keine Erinnerung bei offener Neubestätigung nach einer neuen Epoche (PO-Entscheidung): PCs warten, der Alarm läuft.
- Keine Meldung „wegen Alarm verschoben“ (PO-Entscheidung, nicht in 1.0): Der Admin sieht den PC als „wartet“. Folgeticket für 1.1.

## Offene Punkte
- Verdrahtung im Agent (`App.xaml.cs`: Boot-Call-Provider, Event `PeerUpdateAnnouncementObserved`, Server-Start auf Admin-PCs, `UpdateCoordinator`) fehlt noch; sie wird mit der Oberfläche nach Abnahme des Mockups umgesetzt.
- Ein Gerät, das mitten im Update ausfällt, blockiert die Welle bis zur Meldung oder Neufreigabe.

## Bekannte Grenzen (aus dem Review, bewusst offen)
- Ein langsamer oder nicht lesender Client kann Paket-Slots (3) und Verbindungen (32) belegen; betroffen ist nur die Verfügbarkeit des Updates, nie der Alarm. Mögliche Härtung: Gesamtfrist je Verbindung, Slot je Gegenstellen-IP, nur bestätigte Geräte bedienen (nach #321).
- Boot-Calls mit Update-Feld lösen bei wartenden PCs je einen Durchlauf aus, ohne Mindestabstand; Drosselung ist nach der Verdrahtung im Agent zu messen.
- Ein Gerät, das sich meldet und danach ausfällt, kann die Welle bis zur Meldung oder Neufreigabe aufhalten; eine Frist je Gerät ist eine Entscheidung des Auftraggebers.
- Meldungs-Sequenz beginnt nach Datenverlust wieder bei 1; das Gerät zählt dann erst nach mehreren Läufen.
- Die Gegenstelle ist im Abgleich nicht authentifiziert („kein Freigabestand“ gilt als erreicht), Restrisiko laut Plan.

## Bereich „Updates“ im Dashboard (AP 7, #324)

Texte: `src/HaelpMi.Core/UpdateArea/UpdateTexts.resx` (Wortlaut nach `docs/wissen/mockup-updates.md`, Prüfung auf Fachwörter in `BereichTexteTests`).
Der Dashboard-Prozess spricht nie selbst mit Schlüsseln oder Netz: Er sendet `IpcCommandType.UpdateArea` (JSON `UpdateAreaRequest`) an den Agent und bekommt
`UpdateAreaReply` zurück. Der Agent (`UpdateDistributionHost`) hält Freigabe, Ablage, Meldungen und signiert mit dem Admin-Schlüssel.

- Aktionen: Update einlesen, Sicherheitsliste einlesen, nur diesen PC aktualisieren, für alle PCs freigeben, Verteilung anhalten, Aktualisieren der Anzeige.
- Automatisches Anhalten: `WavePolicy.HaltThreshold` (höchstens 3, mindestens 1, sonst 10 % der bestätigten PCs, aufgerundet).
- Stilles Update (#445): Kein Dialog am PC. Zwei kleine Meldungen unten rechts (`UpdateResultToastWindow`: „Neue Version wird eingespielt“ kurz vor dem Beenden, „Aktualisiert“ nach dem Neustart; Fehler-Meldung nur, wenn die Startmeldung gezeigt wurde). Alarmschutz: Der Dienst fragt unmittelbar vor dem Beenden des Agents per Pipe (`FrameType.AlarmQuery`/`AlarmAnswer`) nach einem aktiven Alarm bzw. der Sperrzeit von 2 Minuten nach Alarmende (`UpdateGateOptions.QuietAfterAlarm`) und lehnt sonst mit `RejectionKind.AlarmActive` ab; der Agent versucht es nach 60 s bzw. beim Alarmende erneut. Abwärtskompatibilität: Es entscheidet die installierte Version; Geräte 1.0.0 bis 1.0.2 zeigen beim ersten Schritt noch den alten Hinweis (höchstens dreimal Aufschub). Die Wellenregel (Punkt 5) hält die PCs einer Gruppe auseinander.
- Bestätigte PCs: dieser PC und alle PCs im signierten Geräteverzeichnis (#321), die nicht gesperrt, als deinstalliert markiert oder gelöscht sind (`ApprovedDevices`); ohne gültige signierte Konfiguration zählt nur dieser PC. Nicht zugelassene PCs bekommen ihr Update nach den zugelassenen und zählen weder für die Wellen noch für die Anhalte-Schwelle.
- Ohne Kundenwurzel in der Installation bleibt es beim manuellen Update; der Host wird nicht gebaut.
