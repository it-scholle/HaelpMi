# AP 0: Machbarkeit unter Windows (#317)

- Stand: 2026-12-07, Produktstand `develop` v0.48.22
- Grundlage: `docs/plan/sicherheit-update-1.0.md` (PR #314), Abschnitte C, D und E
- Probecode: `spike/317/` auf Branch `spike/317-machbarkeit` (PR #332, nicht gemergt; der Branch bleibt als Referenz)
- Entscheidung: Die Projektleitung hat die neun Planänderungen am 2026-12-07 angenommen; sie sind in den Plan eingearbeitet

## Ergebnis

Keine Grundannahme des Plans ist widerlegt. Zwei tragen nur mit einer Anpassung (Ausweisprüfung,
Update-Installer), vier Punkte sind offen. Mehraufwand: geschätzt 3–4 h, verteilt auf AP 3, 5, 6 und 8.

| Annahme | Ergebnis |
|---|---|
| Schlüssel im Windows-Speicher, nicht exportierbar, Rechte je Konto | **belegt** |
| X.509-Prüfung gegen eine eigene Wurzel, ohne Netz und ohne Uhr | **belegt mit Anpassung** (Rolle nicht kritisch, Kettenlänge selbst prüfen) |
| Stiller Update-Installer als SYSTEM | **belegt mit Anpassung** (muss den Deinstallations-Code mitbringen) |
| `RedirectionGuard` schützt vor umgeleiteten Ordnern | **belegt**, auch für einen .NET-Helfer |
| Installation mit fremdem Administratorkonto | **belegt in nachgestellter Form**, echter UAC-Dialog **offen** |
| Agent-Start je Benutzersitzung durch SYSTEM | **belegt für aktive Sitzungen** (zwei auf Windows Server, eine auf Windows 11); getrennte Sitzung („Benutzer wechseln“) **offen** |
| Unterbrechung beim Update 10–40 s | **belegt**: gemessen 8–12 s, Selbsttest und Dienst nicht enthalten |
| Signieren und Prüfen je unter 1 ms | **belegt**: Median 0,12–0,21 ms |
| Ausweiskette beim ersten Mal „wenige ms“ | **etwas höher**: 11–17 ms, danach rund 2 ms (ein Erstwert je Umgebung). Die Vorgabe für den ganzen Alarm (50 ms) ist mit Vorwärmen voraussichtlich einhaltbar, gemessen wird sie erst in AP 10 |

## Umgebung und Läufe

| Umgebung | Lauf | Ergebnis |
|---|---|---|
| Windows Server 2022 und 2025 (GitHub-Runner) | [47884829216](https://github.com/it-scholle/HaelpMi/actions/runs/47884829216) | grün |
| Windows 11 (Build 26300), E2E-VM B (9102) | [47886591138](https://github.com/it-scholle/HaelpMi/actions/runs/47886591138) | **rot** wegen S0: keine zweite Sitzung herstellbar, siehe „Offen“. Alle übrigen Prüfungen bestanden |

Frühere Läufe: [47879803135](https://github.com/it-scholle/HaelpMi/actions/runs/47879803135) (rot: falsche Erwartungen bei K11/K12 und S2/S4
sowie der Befund zur Deinstallation), [47881710302](https://github.com/it-scholle/HaelpMi/actions/runs/47881710302) und
[47883330304](https://github.com/it-scholle/HaelpMi/actions/runs/47883330304) (grün, aber Rückweg-Zeiten ungültig: Es wurde kaum etwas kopiert).
Alle Schlüssel, Zertifikate und Konten entstanden im Lauf; der Probecode entfernt sie am Ende. Auf VM B bleiben bis zum nächsten Zurücksetzen
(Beginn jedes E2E-Laufs) RDP eingeschaltet und die Profilordner der Wegwerfkonten liegen. Die Nummern (K1, X9 …) stehen in der
Zusammenfassung des jeweiligen Laufs.

## Befunde im Einzelnen

### Schlüsselrechte (K1–K15)

- P-256 im Maschinenspeicher, Export verboten, eigene Zugriffsliste beim Anlegen.
- Geräteschlüssel: SYSTEM und jeder interaktiv angemeldete Nutzer können signieren. Standardnutzer können ihn nicht
  exportieren, die Exportrichtlinie nicht lockern und ihn nicht löschen.
- Admin-Schlüssel: nur das eingetragene Konto (SID) signiert, ein anderer Standardnutzer nicht. Auch das berechtigte
  Konto kann die Rechte nicht ändern.
- Ein Standardnutzer kann vor der Installation keinen Schlüssel unter dem geplanten Namen unterschieben (Zugriff verweigert).
- Zu beachten (AP 3): Wer kein Recht hat, bekommt „Keyset does not exist“ (0x80090016), nicht „Zugriff verweigert“. Der Agent
  darf daraus nie „Schlüssel fehlt, neu anlegen“ ableiten.
- Grenze: Die Gruppe Administratoren behält in der Probe Vollzugriff (Reparatur, Deinstallation), erhöhte Administratoren
  können also auch mit dem Admin-Schlüssel signieren. Das weicht vom Wortlaut des Plans ab („nur für den Windows-Nutzer mit
  Dashboard-Zugang“), passt aber zu seinem Angreifermodell: Lokale Administratoren gelten dort als nicht abwehrbar.

### Ausweisprüfung ohne Netz (X1–X12)

- Mit den Optionen aus dem Plan werden abgelehnt: eine gleichnamige fremde Wurzel, auch wenn sie im
  Windows-Speicher als vertrauenswürdig steht, eine zusätzliche Zwischenstelle und ein Ausweis, der selbst Ausweise ausstellt.
- Abgelaufene und noch nicht gültige Ausweise, Zwischenstellen und (abgelaufene) Wurzeln werden angenommen, wie geplant.
- Kein Netzabruf, obwohl die Ausweise Adressen für Aussteller und Sperrlisten nennen: 0 Anfragen am Testserver und 0 Einträge im
  Windows-Protokoll CAPI2. Gegenprobe mit erlaubten Abrufen: 3 Anfragen.
- Nicht geprüft und als Unit-Tests für AP 1 vorzusehen: eine *anders benannte* fremde Wurzel im Windows-Speicher und ein
  Geräteausweis mit `CA=true` als Endglied.
- **Anpassung 1 (X9):** Eine *kritisch* markierte eigene Rollen-Erweiterung lehnt Windows ab. Sie muss nicht kritisch sein, und der
  eigene Code muss sie verlangen.
- **Anpassung 2 (X10):** `X509Chain` nimmt auch einen Ausweis an, den die Wurzel direkt ausgestellt hat (zwei Glieder). „Genau drei
  Glieder“ muss der eigene Code prüfen.

### Installer als SYSTEM (R3, U1–U13)

- Ein Prototyp des Update-Installers mit der echten Nutzlast (60 MB) lief als SYSTEM je Umgebung sechsmal fehlerfrei.
  `deployment.json`, `installed-by.json` und Geräte-ID blieben gleich, die Version unter „Installierte Apps“ stimmte.
- `[Run]`-Einträge laufen dabei als SYSTEM in Sitzung 0, **auch mit `runasoriginaluser`**. Der Plan ist hier richtig: Der
  Update-Installer darf den Agent nicht starten.
- Persönliche Ordner wie `{userprograms}` zeigen auf das Profil von SYSTEM. Der Update-Installer darf keine persönlichen
  Verknüpfungen anlegen.
- **Anpassung 3 (U9–U13):** Das Update ersetzt den Deinstallations-Code des Produkts durch seinen eigenen. Fehlt er, bleiben nach
  einer späteren Deinstallation Datenordner, Autostart-Aufgabe und Reste des Programmordners zurück, auf einem Runner auch ein
  laufender Agent. Mit demselben Code wie im Produkt-Installer blieb nichts zurück; dabei lief aber
  kein Agent, anders als im Normalfall nach einem Update. `HaelpMi-Update.iss` muss diesen Teil
  deshalb aus einer gemeinsamen Datei einbinden.

### RedirectionGuard (R0–R7)

- Eine Standardnutzerin legt in einem für Nutzer beschreibbaren Probeordner eine Umleitung (Junction) auf einen geschützten
  Ordner an. Der echte Ordner `%ProgramData%\HaelpMi` wurde dafür nicht benutzt. Ohne Schutz
  schreibt der SYSTEM-Installer dorthin (Gegenprobe), mit `RedirectionGuard=yes` bricht er mit Exit-Code 5 ab.
- Der Schutz wirkt ebenso in einem .NET-Programm, das ihn selbst per `SetProcessMitigationPolicy` einschaltet. Ohne den
  Aufruf folgt es der Umleitung: Der Helfer und der Dienst brauchen ihn also selbst.
- Umleitungen, die ein Administrator angelegt hat, bleiben erlaubt.
- Kindprozesse des SYSTEM-Installers erben den Schutz. Ob ihn auch ein Agent erbt, den ein geschützter Helfer in der
  Benutzersitzung startet, ist nicht geprüft (siehe „Offen“).

### Fremdes Administratorkonto (F1–F5)

- Nachgestellt: Installer läuft erhöht unter einem zweiten Administratorkonto in der Sitzung der angemeldeten Person.
- `{username}` liefert dann das **fremde** Konto, und `{userprograms}` zeigt auf dessen Startmenü. So verhalten sich
  `installed-by.json` und die Dashboard-Verknüpfung auch im heutigen Admin-Installer: Die angemeldete Person sieht das Dashboard nicht.
- Die angemeldete Person ist über die Sitzung des Installers zuverlässig zu ermitteln (`WTSQuerySessionInformation`), ihre SID auch.
  Der Admin-Installer sollte dieses Konto vorschlagen.

### Agent je Sitzung (S1–S4)

- SYSTEM startet Prozesse in jeder aktiven Sitzung mit den Rechten des jeweiligen Nutzers, auf dessen Desktop und nicht erhöht.
  Beide Wege gehen: direkt (`WTSQueryUserToken`, `CreateProcessAsUser`) und über eine der
  Autostart-Aufgabe nachgebaute Aufgabe mit Sitzungs-ID.
- Empfehlung: der direkte Weg. Nur dort kennt der Helfer den gestarteten Prozess und kann ihm den Einmalwert für „Bereit“ geben.
- Ein Konto ohne eingeschränktes Token (eingebautes Administratorkonto) bekommt einen erhöhten Agent. Die Autostart-Aufgabe
  verhält sich genauso.

## Messwerte

| | Server 2022 | Server 2025 | Windows 11 (VM B) |
|---|---|---|---|
| Unterbrechung beim Update, Median (max), n=5 | 9,2 s (11,0 s) | 8,4 s (9,0 s) | 11,1 s (11,8 s) |
| Unterbrechung beim Rückweg, Median (max), n=5 | 1,7 s (1,9 s) | 1,3 s (1,4 s) | 2,6 s (2,8 s) |
| Programmordner sichern (Agent läuft weiter) | 0,4–0,5 s | 0,3–0,4 s | 0,4 s |

Signieren und Prüfen, Median:

| | Server 2022 | Server 2025 | Windows 11 (VM B) |
|---|---|---|---|
| Signieren / Prüfen P-256 | 0,21 / 0,21 ms | 0,12 / 0,12 ms | 0,16 / 0,14 ms |
| Schlüssel öffnen und erste Signatur | 11 ms | 10 ms | 10 ms |
| Ausweiskette: erste Prüfung / danach | 13 / 2,2 ms | 11 / 1,9 ms | 17 / 2,5 ms |
| Ed25519 prüfen (BouncyCastle) | 0,41 ms | 0,27 ms | 0,36 ms |
| SHA-256 über 100 MB | 0,11 s | 0,08 s | 0,08 s |

- Unterbrechung heißt: Der Alarm-Port 51501 lauscht nicht. Sie enthält Beenden, Kopieren, Firewall-Schritt und Agent-Start, **nicht** den
  Dienstwechsel und den Selbsttest aus dem Plan.
- Der gemessene Rückweg stellt nur den Programmordner wieder her (Inhalt per Prüfsumme bestätigt). Registry-Eintrag, Journal und die
  Aufgabe „beim Hochfahren fortsetzen“ fehlen in der Probe und sind nicht geprüft.
- Der erste Update-Lauf auf VM B dauerte insgesamt 24 s statt rund 10 s, davon etwa 14 s vor dem Beenden des Agents (Ursache nicht
  untersucht). Die Unterbrechung blieb bei 11,8 s. Beim Kunden ist jedes Update ein erster Lauf: Zeitlimits in AP 6 großzügig wählen.
- Zusammensetzung auf Windows 11: rund 5 s Dateien ersetzen, 3–4 s Firewall-Regeln, rund 2 s Agent-Start.
- Möglich, aber nicht nötig: Bleiben Programmpfad und Regeln gleich, könnte der Update-Installer den Firewall-Schritt auslassen und
  3–4 s sparen. Dann müsste der Selbsttest die Regel prüfen.
- Die Testrechner haben schnelle Datenträger. Auf alten PCs mit Festplatte oder strengem Virenschutz dauert es länger; die Spanne
  10–40 s im Plan sollte deshalb bleiben.

## Änderungen am Plan (angenommen)

| Nr. | Änderung | AP | Mehraufwand (Schätzung) |
|---|---|---|---|
| 1 | Abschnitt A: Rolle als **nicht kritische** Erweiterung, Pflichtprüfung im eigenen Code; Kettenlänge genau drei und `CA=false` am Geräteausweis im eigenen Code; je ein Unit-Test | 1 | keiner, wenn jetzt berücksichtigt |
| 2 | Abschnitt C: Der Update-Installer bindet den Deinstallations-Code des Produkts aus einer gemeinsamen Datei ein; legt keine persönlichen Verknüpfungen an; E2E-Fall „Deinstallation nach Auto-Update mit laufendem Agent“ | 5, 8 | 1,5 h |
| 3 | Abschnitt C: Dienst und Helfer schalten RedirectionGuard selbst ein und prüfen ihn beim Start; Vererbung an den Agent klären | 6 | 1 h |
| 4 | Abschnitt D: Als Konto wird die Person der Sitzung vorgeschlagen, nicht `{username}`; die Dashboard-Verknüpfung muss in deren Startmenü | 3 | 0,5–1 h |
| 5 | Abschnitt D: „Keyset does not exist“ heißt auch „kein Recht“ und löst nie eine Neuanlage aus | 3 | keiner |
| 6 | Abschnitt B, Latenz: erste Prüfung der Ausweiskette 11–17 ms statt „wenige ms“, Schlüssel öffnen und erste Signatur rund 10 ms. Die Summe „LAN unter 10 ms“ gilt nur nach dem Vorwärmen beim Agent-Start | 10 | keiner |
| 7 | Abschnitt C, Helfer Schritt 4: Agent direkt per `CreateProcessAsUser` starten; festlegen, ob „zuvor aktive“ auch getrennte Sitzungen meint (Vorschlag: jede Sitzung, in der vorher ein Agent lief) | 6 | 0,5 h |
| 8 | Abschnitt D: klarstellen, dass SYSTEM und Administratoren Zugriff auf beide Schlüssel behalten (Vorschlag: hinnehmen) | 3 | keiner |
| 9 | Abschnitt C: Beim eingebauten Administratorkonto läuft der Agent erhöht, entgegen „rechtelos“ in `AGENTS.md`. Vorschlag: hinnehmen und im Handbuch nennen, weil der Autostart sich gleich verhält | 6, 9 | keiner |

## Offen

Die Punkte stehen als Akzeptanzkriterien in #320 (AP 3), #323 (AP 6) und #325 (AP 8).

| Punkt | Warum offen | Vorschlag |
|---|---|---|
| Zwei angemeldete Nutzer auf Windows 11, einer davon getrennt („Benutzer wechseln“) | Auf den Servern waren beide Sitzungen aktiv. Die automatische zweite Anmeldung (RDP des PCs mit sich selbst) kam auf der VM nicht zustande; Ursache nicht untersucht | in AP 8 (Fall „zwei Sitzungen auf einem PC“), vorher kurzer Handtest mit „Benutzer wechseln“ |
| Echter UAC-Dialog mit Anmeldedaten eines fremden Administrators | Der Dialog läuft auf dem geschützten Desktop und ist nicht automatisierbar. Insbesondere `runasoriginaluser` ist so ungeprüft | Handtest in AP 3, rund 10 min |
| Vollständiger Rückweg mit Registry-Eintrag, Journal und Neustart | nicht Teil des Prototyps | AP 6, E2E in AP 8 |
| Erbt der Agent RedirectionGuard von einem geschützten Helfer? | Im Update-Prototyp war der Schutz im Helfer nicht eingeschaltet | erster Schritt in AP 6 |

Nicht geprüft: Domänen- und Entra-Konten, Windows 10, ARM64, fremder Virenschutz und AppLocker, Stromausfall während der
Installation (AP 8), der echte Update-Dienst.
