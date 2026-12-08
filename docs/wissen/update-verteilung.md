# Update-Verteilung (AP 7, #324)

Logik in `src/HaelpMi.Core/UpdateDistribution/`, Tests in `tests/HaelpMi.Core.Tests/UpdateVerteilung/`. Die Oberfläche ist nur als
Mockup entworfen (`docs/wissen/mockup-updates.md`) und noch nicht gebaut.

## Ablauf
1. Admin liest Manifest und Update-Datei ein (`PackageStore.Import`, prüft Anbieter-Signatur und Hash).
2. Freigabe zuerst nur für den eigenen PC (`ApprovalIssuer`, Umfang `ThisDevice`); für alle (`AllDevices`) erst, wenn der eigene PC die neueste Version betreibt. Jede Freigabe trägt Nummer (höchste + 1) und Epoche der Vertrauensliste.
3. Bekanntgabe per Boot-Call (neues optionales Feld `UpdateAnnouncement`: Epoche, Nummer, Stopp, Stand der Vertrauensliste). Kein Heartbeat; der Abruf passiert nur bei neuerem Stand.
4. Jeder PC holt Freigabe, Vertrauensliste, Manifest und Paket **von einem Admin-PC** (TCP 51506). User-PCs betreiben keinen Listener und geben nichts weiter.
5. Wellenregel (`WavePolicy`): Rang je PC aus SHA256(Freigabe-Hash:Geräte-ID); Breite = max(1, bereits erfolgreiche bestätigte Geräte). Erste Welle ein Gerät. Nur im Geräteverzeichnis bestätigte Geräte zählen.
6. Halt nach 3 gescheiterten bestätigten Geräten (`WaveHaltEvaluator`, `WaveHalt`); gilt bis zu einer höheren Freigabenummer.
7. Hinweis mit „Später“ (`UpdateGate`, 3 × 1 h), nie während eines Alarms; danach Jitter, dann Übergabe an den Dienst (`UpdateServiceLink`) mit Aktualitätsprüfung (Challenge, vom Admin-PC mit Geräteschlüssel signiert).
8. Ergebnis geht einmalig als signierte Meldung (`UpdateReport`, Sequenz gegen Replay) an einen Admin-PC; das Dashboard zeigt es (`UpdateOverview`).

## Protokoll Port 51506
Rahmen wie die Pipe (2 Byte Art, 4 Byte Länge, max. 1 MiB, Paket in 64-KiB-Blöcken). Anfrage beginnt mit Kundengruppe und Absender; fremde Kundengruppe: keine Antwort. Höchstens 3 gleichzeitige Paket-Ströme (sonst „besetzt“), Abruf fortsetzbar ab Länge der Teil-Datei. Der Client glaubt der Gegenstelle nichts: Freigabe, Manifest, Hash und Meldungen werden lokal geprüft.

## Mehrere Admin-PCs
`ApprovalStore.Offer` nimmt nur höhere Stände an; bei gleichem Stand und anderem Inhalt gewinnt der kleinere Inhalts-Hash. Ein Ersatz-Admin gleicht beim Start ab (`ApprovalReconciler`) und stellt erst danach Freigaben aus; die Nummer läuft bei der höchsten bekannten weiter.

## Firewall und Installer (für #346)
Port **51506/TCP eingehend** muss auf PCs mit Admin-Rolle geöffnet sein. Die Regel ist programmbezogen (`HaelpMi.Agent.exe`) wie die bestehende Agent-Regel (`installer/HaelpMiGemeinsam.iss.inc`, `RunNetsh`); sie ist dort bereits ohne Portliste angelegt, eine zusätzliche Regel ist nur nötig, wenn der Installer sie portbezogen anlegt. User-PCs brauchen keine eingehende Regel. Installer-Änderungen werden hier nicht gemacht, sondern in #346 geprüft.

## Offene Punkte
- Verdrahtung im Agent (`App.xaml.cs`: Boot-Call-Provider, Event `PeerUpdateAnnouncementObserved`, Server-Start auf Admin-PCs, `UpdateCoordinator`) fehlt noch; sie wird mit der Oberfläche nach Abnahme des Mockups umgesetzt.
- `IConfirmedDevices` ↔ Geräteverzeichnis aus #321: bis dahin gelten alle Geräte als bestätigt. Wer zuletzt merged, baut es ein.
- Ein Gerät, das mitten im Update ausfällt, blockiert die Welle bis zur Meldung oder Neufreigabe.

## Bekannte Grenzen (aus dem Review, bewusst offen)
- Ein langsamer oder nicht lesender Client kann Paket-Slots (3) und Verbindungen (32) belegen; betroffen ist nur die Verfügbarkeit des Updates, nie der Alarm. Mögliche Härtung: Gesamtfrist je Verbindung, Slot je Gegenstellen-IP, nur bestätigte Geräte bedienen (nach #321).
- Boot-Calls mit Update-Feld lösen bei wartenden PCs je einen Durchlauf aus, ohne Mindestabstand; Drosselung ist nach der Verdrahtung im Agent zu messen.
- Ein Gerät, das sich meldet und danach ausfällt, kann die Welle bis zur Meldung oder Neufreigabe aufhalten; eine Frist je Gerät ist eine Entscheidung des Auftraggebers.
- Meldungs-Sequenz beginnt nach Datenverlust wieder bei 1; das Gerät zählt dann erst nach mehreren Läufen.
- Die Gegenstelle ist im Abgleich nicht authentifiziert („kein Freigabestand“ gilt als erreicht), Restrisiko laut Plan.
