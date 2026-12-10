# 0013 – Umsetzung von 1.0: Abweichungen und Festlegungen gegenüber dem Plan

- Datum: 2026-12-10
- Status: angenommen. Punkte mit **PL** hat die Projektleitung innerhalb des Auftrags der Arbeitspakete festgelegt (Rückmeldung an den Repo-Owner über den Leitstand); Punkte mit **RO** hat der Repo-Owner entschieden (Mockup-Freigaben bzw. Auftrag zum Mockup). Widerspricht der Repo-Owner, wird nachgearbeitet.
- Entschieden von: Repo-Owner (RO) und Projektleitung (PL), siehe Punkte
- Bezug: ergänzt 0012; Plan `docs/plan/sicherheit-update-1.0.md`, Stand der Umsetzung nach AP 0 bis 7 auf `develop` v0.48.34

## Kontext
0012 hat den Plan beschlossen. Bei der Umsetzung der Arbeitspakete 0 bis 7 (#317 bis #324; AP 8 ist noch nicht abgeschlossen) fielen Entscheidungen, die der Plan offen ließ
oder anders löst. Sie stehen hier an einer Stelle. Bei Widerspruch zwischen Plan und dieser Datei gilt diese Datei, bei Widerspruch zum Code der Code.

## Entscheidung

**Update-Paket und Dienst (AP 5, AP 6)**

1. **Zwei Dateien statt einer (PL):** Update-Installer und signiertes Manifest bleiben getrennt. Die Freigabe nennt Hash des Manifests und des Pakets. Ein Manifest (unter 4 KiB) lässt sich so oft prüfen und verteilen, ohne 60 MB zu bewegen. Ein Container bleibt ohne Formatbruch möglich.
2. **Die Sicherung ist der Helfer (PL):** Der Helfer ist keine zweite Kopie, sondern der Dienst aus der Sicherung des Programmordners (`HaelpMi-Update\backup\HaelpMi.UpdateService.exe`, mit eigener .NET-Laufzeit). Sicherung und Journal entstehen noch im alten Dienst, damit der Helfer beim Start existiert.
3. **Format der Freigabe und der Aktualitätsantwort (PL):** festgelegt in AP 6, weil der Dienst sie prüft (`docs/wissen/update-dienst.md`). Spätere Angaben stehen in `required`; ältere Prüfer lehnen sie ab.
4. **Nach einem Neustart wird nie blind installiert (PL):** In den Stufen `Prepared` und `BackedUp` bricht der Wiederanlauf ab; das Update läuft nur nach neuer Anfrage. Der Rückweg wird höchstens dreimal versucht, danach bleibt das Journal liegen und das Ergebnis lautet `…:RueckwegGescheitert`.
5. **Eine gescheiterte Version wird auf diesem PC nie wiederholt (PL):** `FailedVersions` bleibt dauerhaft; eine neue Freigabe derselben Version hebt es nicht auf. Es hilft ein neues Update mit höherer Version; die Reparatur-Installation ist nur bei „Rückweg gescheitert“ nötig und hebt den Eintrag nicht auf.
6. **Der Rückweg stellt nur Programmordner und Registry-Eintrag her (PL):** Ändert ein Paket Dienst-Konfiguration, Aufgaben oder Firewall, bleibt das stehen.
7. **Der Dienst gehört auch auf User-PCs (PL, #346):** Auch ein User-PC lässt sich nur über seinen lokalen Dienst aktualisieren. Der Installer wartet den Dienststart nicht ab (Fehler 1053 auf den Test-VMs, Ursache offen, #352); scheitert er, steht nur eine Warnung im Setup-Log.
8. **Eingebaute Anbieterschlüssel sind Platzhalter (PL), bis der Repo-Owner die echten erzeugt und einträgt:** Ein Release-Build bricht ohne sie ab (Release-Gate).
9. **Der stillgelegte Swap-Code bleibt zunächst im Repo (PL):** Er ist nirgends aufgerufen und wird in einem Folgeticket entfernt. Die Entscheidung ersetzt die Swap-Pipeline vollständig (0012, Punkt 2); der Code ist kein vorgesehener Weg.

**Zulassen und signierte Konfiguration (AP 3, AP 4)**

10. **Admin-Selbstauskunft gilt konservativ (PL, nach Review):** In der Geräteliste gilt als Admin-PC nur der eigene PC. Ein anderer PC, der sich als Admin meldet, steht als „noch nicht zugelassen“, weil die Rolle in Boot-Calls weiter eine Selbstauskunft ist. Die Prüfung der Rolle anderer Admin-PCs (Admin-Ausweis) bleibt ein Folgeticket. Alarme und Einstellungen sind davon nicht betroffen.
11. **Das Windows-Konto steht nicht im Zulassungsprotokoll (PL):** Das Protokoll liegt auf allen PCs; Klarnamen brauchen vorher die Abstimmung mit dem Personalrat (`AGENTS.md` Teil B „Datenschutz“). Es nennt Rechnername und Geräte-ID des Admin-PCs; das Feld `ActorUser` bleibt leer.
12. **Fehlversuche beim Zulassen und Sperren stehen nur im lokalen Audit-Log des PCs (PL):** nicht im signierten Protokoll, denn ein Fehlversuch dürfte sonst jeden Admin-PC Platz im Protokoll kosten.
13. **Zulassen über Prüfwörter statt 12 Zeichen (RO, Anregung vom 2026-12-08):** 6 Wörter (66 Bit), Umschalter auf 8 Emojis (48 Bit) und Zeichen. Der Entwurf der Wortliste (v1) ist nicht freigegeben; ein Release mit Prüfwörtern setzt die Freigabe der Liste voraus (`docs/wissen/pruefwoerter-liste.md`).
14. **Sammelzulassung höchstens 5 PCs, Erstbestätigung einmalig, keine Umgehungen (PL, Mockup-Runden 3 bis 5; das Mockup hat der Repo-Owner freigegeben):** Geräte mit „Gerät hat sich verändert“ gehen nie in die Sammelzulassung; „Neues Gerät zulassen“ braucht eine zweite Rückfrage und einen Protokolleintrag, aber kein Vier-Augen-Prinzip.
15. **Abweichungen der Fenster vom Mockup (PL):** Inline-Rückfrage bei „Gerät sperren“; Fehlermeldung beim Wieder-Zulassen um Alarm-Auswirkung und Lösungsweg ergänzt (`AGENTS.md` Teil A); „Erstmals bemerkt am“ gilt nur, solange das Dashboard offen ist; der Abruf der Ausweise zugelassener PCs geschieht nur beim Öffnen des Geräte-Tabs; der Kontakt des Installationspartners ist noch ein Platzhalter; das Hinweisfenster „PC antwortet nicht“ nutzt noch „OK“ (offen).
16. **Konfliktregel (#184) und Standvergleich:** Verglichen wird (Epoche, Zähler), bei Gleichstand der signierte Zeitpunkt, dann die größere Geräte-ID; Entscheidungen hängen nie an der PC-Uhr. Auf Installationen mit Kundenwurzel gibt es kein Zurückfallen auf unsignierte Konfiguration und keinen Gossip-Status (PL).

**Verteilung und Oberfläche der Updates (AP 7)**

17. **Anhalten bei 3 Fehlern oder 10 % der bestätigten PCs (RO, Entscheidung L1 zum Mockup):** Der Plan nannte nur drei gescheiterte Geräte. Bis 10 PCs hält schon ein einziger bestätigter Fehlschlag die Verteilung an. Solange die Zahl bestätigter PCs unbekannt ist, gilt nur „3“.
18. **Name und Uhrzeit in der signierten Freigabe (RO, L2):** `issuedBy` und `issuedAt` sind nur Anzeige, beim Lesen optional und streng geprüft (Format wird vor der ersten Auslieferung festgelegt).
19. **Laufzeit und Fehlerzahl des eigenen PCs als Hinweis vor „Für alle PCs freigeben“ (RO, L4):** empfohlen 30 Minuten, nie Zwang.
20. **Nicht in 1.0 (RO):** die Meldung „wegen Alarm verschoben“ (L3, Folgeticket für 1.1) und eine Frist für die Neubestätigung (L5, bewusst keine).
21. **Abweichungen der Oberfläche vom Mockup (PL):** zusätzliche Texte für Fehler- und Zwischenzustände; „gemeldet am“ in der PC-Liste und der Zustand „Alarm läuft“ fehlen (keine Datenquelle); der alte, ausgeblendete Reiter ist ersetzt; „Was bedeutet das?“ wird je PC gemerkt; das Aktualisieren-Symbol ist der Text ⟳; Wartezeiten des Hinweises (3 × 1 Stunde) stehen als Standard im Code. Die Schaltfläche „Update-Paket erstellen“ im Install-Creator ist nur als Mockup vorgeschlagen und nicht gebaut.
22. **Die Version eines PCs im Dashboard** gilt als die eigene Version, wenn der PC sich gemeldet hat und nie als abweichend gemeldet wurde.

## Folgen
- Einige Punkte sind Annahmen und stehen mit Fundstelle in `docs/STATUS.md`.
- Punkte 10 und 20 lassen Lücken, die in 1.1 geschlossen werden (Rolle anderer Admin-PCs, signierte Alarme, Sperren).
- Der Plan wird nicht rückwirkend geändert; er bleibt der Stand vom 2026-12-07.
