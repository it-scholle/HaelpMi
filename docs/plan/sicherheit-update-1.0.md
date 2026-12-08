# Plan: Auto-Update und Absicherung für 1.0 (#4, #15, #14)

- Stand: 2026-12-07, gelesen auf `develop` v0.48.6 (`9bd9b36`)
- Status: beschlossen am 2026-12-07 durch den Repo-Owner (Vorgang v-bf37c0348d0f, Entscheidungen A/A/A, siehe
  Abschnitt F). Umgesetzt: AP 1 (#318), noch ohne Wirkung im Produkt.
- Machbarkeit unter Windows geprüft (AP 0, #317): `docs/plan/ap0-machbarkeit.md`. Die neun Änderungen daraus hat die
  Projektleitung am 2026-12-07 angenommen; sie sind hier eingearbeitet.
- Auftrag: Auto-Update soll ab 1.0 so vorbereitet sein, dass künftig nur noch **ein** Admin-Gerät
  von Hand aktualisiert wird. Updates dürfen sich nicht von außen einschleusen lassen.

## Kurzfassung

1. **Heute:** Konfiguration, Geräte-Deaktivierung und Alarme tragen keine Signatur. Nur Lizenzen sind
   signiert. Das Auto-Update ist abgeschaltet und im jetzigen Zustand nicht einsetzbar (Abschnitt 1).
2. **Ziel:** Ein Gerät installiert ein Update nur, wenn **zwei** Unterschriften stimmen: die des
   Anbieters (Programm ist echt) und die eines Admin-Geräts dieses Kunden (Freigabe).
3. **Zwingend in 1.0** ist alles, was später nicht ohne Besuch an jedem PC nachrüstbar wäre:
   Schlüssel und Geräteausweise, der Update-Dienst mit Rückweg und der Abruf der Updates.
4. **Dringend empfohlen in 1.0:** die signierte Konfiguration einschließlich Deaktivierung (#15).
5. **In 1.1**, als erstes automatisch verteiltes Update: signierte Alarme. So bleibt der frisch
   stabilisierte Alarmweg in 1.0 unverändert. Verschlüsselung (#14) folgt danach.
6. **Aufwand:** Hintergrundprozess in 1.0 etwa 24 Sessions (98 h), mit #15 etwa 28 Sessions (114 h).

### Begriffe

| Begriff | Bedeutung |
|---|---|
| Signatur | digitale Unterschrift: Nur wer den geheimen Schlüssel hat, kann sie erzeugen; prüfen kann jeder |
| Geräteausweis | Zertifikat, das einen Schlüssel an ein Gerät, einen Kunden und eine Rolle bindet |
| Replay | eine echte, alte Nachricht wird aufgezeichnet und später noch einmal gesendet |
| Downgrade | Zurückstufen auf eine alte Version, deren Fehler bekannt sind |
| Challenge | Zufallszahl des Empfängers, die der Absender mitsignieren muss; beweist, dass er gerade jetzt sendet |

## 1. Ausgangslage im Code

### Antwort auf die Frage „Ist die Konfig-Signatur durch Admins umgesetzt?“

**Nein.** Die Rolle „Admin“ ist eine Selbstauskunft des Geräts. Konfiguration und Deaktivierung werden
ohne Herkunftsnachweis übernommen (#15), Alarme und Rückmeldungen ebenso (#14). Eine Prüfung der
Admin-Rolle gab es nur im alten Stand `legacy/main-0.39.x`. Deren Schlüsselverteilung nach dem Prinzip
„der Erste gewinnt“ wird hier nicht übernommen.

### Was vom vorhandenen Auto-Update brauchbar ist

Der Code läuft auf keinem Kundenrechner. Die folgenden Punkte sind also keine offenen Lücken, müssen
aber vor der Reaktivierung gelöst sein. #122 und #123 wurden geschlossen, weil der Dienst nicht
ausgeliefert wird; der Code selbst ist unverändert.

| Befund | Folge | Im Plan |
|---|---|---|
| `UpdatePackageVerifier` signiert nur den Hash des Pakets, nicht die Versionsnummer im Manifest | altes, echtes Paket lässt sich als neue Version ausgeben | Manifest v2, ganz signiert |
| `UpdateServiceWorker.InstallAsync` prüft keine Signatur und kein Versionsformat (#122) | lokaler Nutzer könnte SYSTEM-Rechte erlangen | Dienst prüft selbst, auf eigener Kopie |
| Eingebauter Update-Schlüssel ist ein Wegwerfschlüssel, ein CI-Gate fehlt (#123) | Signatur wertlos | echter Schlüssel, Reserveschlüssel, CI-Gate |
| Dienst startet den neuen Agent per `Process.Start` | Agent liefe als SYSTEM in Sitzung 0, ohne sichtbares Alarmfenster | Start in jeder Benutzersitzung |
| Dateitausch verschiebt auch `installed-by.json` und `unins000.*` und löscht sie danach | Dashboard gesperrt, Deinstallation defekt | Installer statt Dateitausch |
| Dateitausch lässt die Versionsnummer in der Registry stehen | Downgrade-Prüfung des Installers (#267) arbeitet falsch | Installer statt Dateitausch |
| Nach dem Tausch wird die Altversion sofort gelöscht, der Dienst kann sich nicht selbst ersetzen | kein Rückweg nach dem Tausch | Sicherung und eigener Helfer |
| Freigabe steht ungeschützt in `SharedConfig.UpdateRollout` | jedes Gerät könnte freigeben | signierte Freigabe |
| Wellen nach `AGENTS.md` sind nicht umgesetzt, `IsMyTurn` nutzt noch die alte Quote | Freigabe müsste stufenweise erfolgen | Wellen neu, siehe C |
| Paket wird komplett in den Speicher geladen, Zeitlimit 60 s | scheitert bei langsamem WLAN | auf Platte streamen, Zeitlimit je Datenblock |

Wiederverwendbar sind das Muster des Abrufs (Port 51506), das Muster von `UpdateLockoutStore` (Speicherort muss zum Dienst), das der
Named-Pipe-Kommunikation und der numerische Versionsvergleich.

### Vor wem wir schützen

| Angreifer | Ziel dieses Plans |
|---|---|
| Fremdes Gerät im selben Netz, kann mitlesen und senden | kann weder Updates, Konfiguration, Deaktivierung noch (ab 1.1) Alarme fälschen |
| Übernommener User-PC des Kunden | keine Updates, keine Konfiguration; Alarme ab 1.1 nur im eigenen Namen, sobald ein Admin die Geräte bestätigt hat (siehe A) |
| Normaler Windows-Nutzer an einem HälpMi-PC | kommt weder an SYSTEM-Rechte noch an den Admin-Schlüssel |
| Übernommenes Admin-Gerät | kann Konfiguration ändern und echte Updates freigeben, aber **kein eigenes Programm** verteilen; sperrbar |

Nicht abwehrbar: ein lokaler Windows-Administrator auf seinem eigenen PC, Stören des Netzes (Kabel
ziehen, Pakete verwerfen) und das Zurückhalten von Updates. Solche Ausfälle müssen sichtbar werden. Mitlesen bleibt bis zur
Verschlüsselung (#14) möglich.

**Bis 1.1 bleibt offen:** Alarme, Quittungen und Adressangaben der Geräte sind in 1.0 weiterhin
ungeprüft. „Empfangen: 1 von 1“ ist bis dahin kein Beweis.

## A. Vertrauensmodell: Wer signiert was?

### Schlüssel

| Schlüssel | Geheimer Teil liegt | Öffentlicher Teil liegt | Signiert |
|---|---|---|---|
| **Anbieter-Update** (Ed25519, wie vorhanden) | Vaultwarden, eigener Eintrag | fest im Programm | Update-Manifest |
| **Anbieter-Reserve** (Ed25519) | offline, getrennt von Vaultwarden | fest im Programm | Update-Manifest, nur im Notfall |
| **Kundenwurzel**, je Kundengruppe (ECDSA P-256) | Vaultwarden (#248) | `deployment.json` in „Programme“ | Beitrittsschlüssel, Vertrauensliste |
| **Beitritt User**, je Kundengruppe | im User-Installer | durch Kundenwurzel zertifiziert | Geräteausweise mit Rolle User |
| **Beitritt Admin**, je Kundengruppe | im passwortverschlüsselten Admin-Installer | durch Kundenwurzel zertifiziert | Admin-Ausweise |
| **Geräteschlüssel**, je PC (ECDSA P-256) | Windows-Schlüsselspeicher, nicht exportierbar | Geräteausweis | Alarme, Quittungen, Rückmeldungen |
| **Admin-Schlüssel**, je Admin-PC (ECDSA P-256) | Windows-Schlüsselspeicher, nur für den berechtigten Windows-Nutzer | Admin-Ausweis | Konfiguration, Gerätestatus, Update-Freigabe |
| **Lizenz** (Ed25519) | Vaultwarden (#248) | `deployment.json` | nur Lizenzen, unverändert |

- Die Trennung aus `docs/entscheidungen/0006-schluessel-trennung-und-aufbewahrung.md` bleibt: Der
  Lizenzschlüssel signiert nie Konfiguration oder Updates.
- **Warum ECDSA P-256 für Geräte:** .NET 10 bietet es ohne Zusatzbibliothek, Windows speichert den
  Schlüssel nicht exportierbar, und TLS kann ihn später direkt nutzen. Ed25519 ist in .NET 10 nicht
  eingebaut und bleibt auf Anbieter- und Lizenzsignatur beschränkt (BouncyCastle, vorhanden).
- **Ausweise sind normale X.509-Zertifikate**, erzeugt mit `CertificateRequest`, geprüft mit
  `X509Chain` gegen genau eine eigene Wurzel (`CustomRootTrust`), ohne Windows-Zertifikatspeicher und
  ohne Netzabrufe.
- **Die Rolle kommt aus der ausstellenden Zwischenstelle**, nie aus einer Angabe im Geräteausweis. Wer
  nur den User-Installer hat, kann deshalb keinen Admin-Ausweis erzeugen. Die Kette hat genau drei
  Glieder: Kundenwurzel, Zwischenstelle (`pathLen=0`, Rolle als Erweiterung), Geräteausweis (`CA=false`).
- **Was der eigene Code zusätzlich prüft:** Die Rollen-Erweiterung ist **nicht kritisch** markiert, weil Windows
  unbekannte kritische Erweiterungen ablehnt; der eigene Code verlangt sie. Er prüft auch, dass die Kette genau
  drei Glieder hat (`X509Chain` nimmt auch zwei an) und der Geräteausweis `CA=false` trägt.
- **Uhr und Netz:** Die Prüfung ignoriert die Gültigkeitszeit (`IgnoreNotTimeValid`), ruft keine
  Sperrlisten ab (`NoCheck`) und lädt keine Zertifikate nach (`DisableCertificateDownloads`).
- **Geräteverzeichnis:** Mit dem User-Installer lässt sich ein Ausweis auf jede beliebige Geräte-ID
  ausstellen. Maßgeblich ist deshalb die Zuordnung Geräte-ID → Schlüssel im admin-signierten Verzeichnis
  der Konfiguration (AP 4). Neue Geräte gelten als „nicht bestätigt“, bis ein Admin sie übernimmt;
  Widersprüche sieht der Admin im Dashboard. Das Verzeichnis bestätigt nur User-Geräte, nie Admins.

### Signierter Umschlag

Konfiguration, Freigabe, Aktualitätsantwort, Update-Meldung und Vertrauensliste nutzen dasselbe Format: die **Original-Bytes**
des Inhalts, Art, Formatversion, Ausweis des Unterzeichners und Signatur. Signiert werden Art,
Formatversion, Kundengruppen-ID, Inhalt und Ausweis samt Zwischenstelle gemeinsam, jedes Feld mit
Längenangabe. Regeln:

- Erst Größe begrenzen, dann Signatur prüfen, erst danach den Inhalt auswerten.
- Eine Freigabe kann nie als Konfiguration gelten und umgekehrt, weil die Art mitsigniert ist.
- Niemand kann einer echten Nachricht einen anderen Absender anhängen, auch nicht mit einem
  Beitrittsschlüssel, weil der Ausweis mitsigniert ist.
- Größengrenzen je Art, Kennung der Rollen-Erweiterung, Sperren nach Schlüssel-Hash und das Verhalten des
  Geräteverzeichnisses nach einer Admin-Sperre: `docs/wissen/vertrauenskern.md`.
- Geprüft wird beim Empfang **und** beim Laden von der Platte, denn `%ProgramData%\HaelpMi` ist für
  normale Nutzer beschreibbar.
- Unbekannte Formatversionen und unbekannte Pflichtangaben werden abgelehnt.
- Deshalb bleiben Freigabe, Manifest und Vertrauensliste dauerhaft im Format von 1.0 lesbar. Ein neues
  Konfigurationsformat wird erst geschrieben, wenn alle Geräte es verstehen. Sonst kämen ältere PCs nicht
  mehr an das Update.

### Schutz im Einzelnen

| Gefahr | Schutz |
|---|---|
| Alte Konfiguration erneut gesendet | signierter Stand (Epoche, Zähler), auch in Ankündigung und Boot-Call (Epoche 0 = unsigniert); nur ein höherer Stand gilt. Bei Gleichstand entscheiden signierter Zeitpunkt und Geräte-ID (löst #184) |
| Alte Update-Freigabe erneut gesendet | Vergleich nach (Epoche, Nummer); der Dienst merkt sich den höchsten Stand an einer nur für SYSTEM beschreibbaren Stelle. Bei Gleichstand gewinnt „gestoppt“. Zusätzlich Aktualitätsprüfung beim Admin-Gerät, die auch frisch installierte PCs schützt (siehe C, Schritt 7, mit Restrisiko) |
| Downgrade | Version steht im signierten Manifest und muss höher sein als die installierte |
| Gefälschte Admin-Rolle | Rechte nur über den Admin-Ausweis, das Feld `Role` dient nur noch der Anzeige |
| Echter Nachricht wird ein anderer Absender-Ausweis angehängt | der Ausweis ist Teil der signierten Bytes |
| Fremder Ausweis für eine bekannte Geräte-ID | es gilt der Schlüssel im Geräteverzeichnis; ein Wechsel braucht die Bestätigung eines Admins |
| Admin-PC gestohlen oder Beitrittsschlüssel bekannt | **Vertrauensliste**, signiert von der Kundenwurzel: gesperrte Ausweise, gültige Epoche |
| Falsch gehende PC-Uhr | keine Entscheidung hängt allein an der Uhr; Ausweise laufen nicht zeitgesteuert ab, sie werden gesperrt |

Die **Epoche** ist eine Zahl in der Vertrauensliste. Konfigurationen und Freigaben werden nach (Epoche,
Zähler) verglichen; ihre Epoche darf nie höher sein als die der geltenden Vertrauensliste. Freigaben müssen
ihr genau entsprechen. So lässt sich ein absichtlich extrem hochgezählter Stand eines gesperrten Admins
überholen. Die Vertrauensliste selbst hat eine eigene, nur steigende Nummer, die der Dienst speichert.

**Sperren:**

- Wird der **Beitrittsschlüssel Admin** gesperrt, nennt die Vertrauensliste selbst die Fingerabdrücke aller
  weiter gültigen Admin-Ausweise. Nur die Kundenwurzel entscheidet, wer Admin bleibt. Ein Admin kann sich
  oder andere nicht selbst bestätigen, sonst wäre die Sperre wirkungslos.
- Wird der **Beitrittsschlüssel User** gesperrt, gelten Ausweise weiter, die im Geräteverzeichnis stehen,
  sofern es ein laut Vertrauensliste gültiger Admin signiert hat. Ein selbst angegebenes Ausstelldatum zählt nie.
- **Alarme laufen weiter:** Eine vor der Sperre angenommene Konfiguration des gesperrten Admins bleibt in
  Betrieb, bis ein gültiger Admin neu signiert. Sie wird nicht weitergegeben, und das Dashboard fordert zum
  Neusignieren auf.
- Sperren erstellt der Anbieter. **Bis AP 12 fertig ist, kann niemand sperren**; die Geräte verstehen und
  verteilen Sperren aber schon ab 1.0.

**Restrisiko:** Ein lokaler Nutzer kann auf seinem PC eine ältere, gültig signierte Konfiguration zurücklegen.
Der nächste Abgleich korrigiert das.

### Schlüsselverlust und Wechsel

| Fall | Vorgehen |
|---|---|
| Anbieter-Schlüssel verloren | Update mit dem Reserveschlüssel signieren; es bringt ein neues Schlüsselpaar mit (Brückenversion, siehe unten) |
| Anbieter-Schlüssel gestohlen | Dieb braucht zusätzlich die Freigabe eines Kunden-Admins. Sofort Update mit dem Reserveschlüssel, das den alten Schlüssel sperrt; Kunden warnen |
| Beide Anbieter-Schlüssel verloren | einmal von Hand auf allen PCs installieren |
| Admin-PC defekt | neuer Admin-PC mit Admin-Installer und Passwort; Altgerät sperren |
| Letztes Admin-Gerät weg | wie oben; die Konfiguration kommt signiert von einem beliebigen Gerät zurück |
| User-PC neu aufgesetzt | User-Installer, neue Geräte-ID wie heute |
| Kundenwurzel gestohlen | neue Wurzel über neue Installer auf allen PCs. Deshalb bleibt sie ausschließlich in Vaultwarden |
| Kundenwurzel verloren | laufender Betrieb und Updates gehen weiter; neue Beitrittsschlüssel und Sperren nicht mehr. Deshalb Sicherung des Tresors |

**Brückenversion:** Ein PC, der beim Schlüsselwechsel ausgeschaltet war, kennt die neuen Schlüssel nicht. Deshalb
trägt das Manifest ab 1.0 eine **Liste** von Signaturen; eine gültige Signatur eines bekannten, nicht
gesperrten Schlüssels genügt. Das Admin-Gerät hält Brückenversion und aktuelle Version vor, und die Freigabe
nennt beide. Der PC aktualisiert sich dann in zwei Schritten, gesteuert über die „kleinste Ausgangsversion“.
Das Format muss in 1.0 stimmen, später ist es nicht nachrüstbar.

## B. Alarme fälschungssicher machen

Vorgesehen für 1.1. Schlüssel und Ausweise liegen ab 1.0 auf jedem PC bereit.

### Ablauf

1. Der Sender öffnet die Verbindung wie heute und schickt den Alarm mit Protokollkennung,
   Geräteausweis und eigener Zufallszahl.
2. Der Empfänger antwortet mit einer Challenge.
3. Der Sender signiert Alarm, Challenge und Empfänger-ID gemeinsam.
4. Der Empfänger prüft Ausweis und Signatur und öffnet das Fenster.
5. Die **Quittung ist ebenfalls signiert** und an genau diesen Alarm gebunden. „Empfangen: 1 von 1“ ist damit
   ein Beweis, dass das richtige Gerät den Alarm angezeigt hat.

- Damit entfallen Uhrvergleich und gespeicherte Zähler: Ein aufgezeichneter Alarm kann die neue
  Challenge nicht beantworten.
- „Bin unterwegs“ muss vom meldenden Gerät signiert sein, das zu den Empfängern gehört. Statusmeldungen
  gelten nur, wenn sie der Auslöser desselben Alarms signiert hat, mit steigender laufender Nummer.
- Boot-Calls werden ebenfalls signiert, mit Geräte-ID, eigenen Adressen und steigender Nummer. Eine
  neue Adresse ersetzt die bekannte erst, wenn das Gerät dort eine Challenge beantwortet.
- Empfänger prüfen nicht, ob der Auslöser laut Konfiguration zu diesem Profil gehört. Sonst ginge ein
  echter Alarm verloren, wenn eine Seite einen älteren Konfigurationsstand hat.

### Latenz

| Schritt | Erwartung (Rechenzeiten in AP 0 gemessen, Netz und Summe geschätzt; Messung in AP 10) |
|---|---|
| Signieren und Prüfen mit P-256 in Software | je unter 1 ms (gemessen 0,12–0,21 ms) |
| Schlüssel öffnen und erste Signatur | rund 10 ms (gemessen), beim Agent-Start vorwegnehmen |
| Ausweiskette prüfen, beim ersten Mal | 11–17 ms, danach rund 2 ms (gemessen); Ergebnis danach im Speicher halten |
| Zusätzlicher Hin- und Rückweg | LAN unter 1 ms, WLAN 5–20 ms |
| Summe pro Empfänger, parallel | LAN unter 10 ms, WLAN unter 40 ms; gilt nur nach dem Vorwärmen beim Agent-Start |

Zum Vergleich: Vom Empfang bis zum sichtbaren Fenster dauert es heute 0,3–0,8 s (T26). Vorgaben:
höchstens 50 ms zusätzlich im Mittel und 150 ms in 95 % der Fälle. Schlüssel und Krypto-Bibliothek
werden beim Agent-Start vorgewärmt. Ein TPM-Chip wird für Alarme nicht genutzt, er wäre zu langsam.

### Ausfallsicherheit geht vor

- Ein fehlender Alarm ist schlimmer als ein falscher. Der Agent prüft daher bei jedem Start, ob er
  signieren und prüfen kann. Wenn nicht, meldet er das sichtbar mit Lösungsweg („HälpMi reparieren“).
- **Übergangsmodus** (Voreinstellung bei Bestandskunden): Alarme ohne Signatur werden weiter angezeigt,
  mit dem Hinweis „Absender nicht geprüft“. Steht für das angebliche Absendergerät schon ein Schlüssel im
  Verzeichnis, erscheint eine deutliche Warnung; unsignierte Quittungen und Rückmeldungen in seinem Namen
  zählen nicht. Sonst genügte es, die Signatur wegzulassen.
- **Strenger Modus:** Alarme ohne gültige Signatur werden verworfen und protokolliert. Der Admin
  schaltet ihn bewusst ein; das Dashboard nennt vorher alle Geräte, die noch nicht signieren. Die
  Einstellung steht in der signierten Konfiguration. Neue Kunden starten streng.
- Erst im strengen Modus sind gefälschte Alarme wirklich ausgeschlossen.

### Warum nicht gleich TLS?

TLS mit beidseitigen Zertifikaten löst auch das Mitlesen (#14), verträgt sich aber nicht mit älteren
Geräten auf demselben Port und hängt an Windows-Richtlinien des Kunden. Signierte Nachrichten lassen
alte und neue Geräte nebeneinander laufen. TLS folgt mit denselben Geräteschlüsseln als eigener Schritt.

Ein gemeinsamer Gruppenschlüssel (HMAC) scheidet aus: Jeder übernommene PC könnte damit im Namen aller
anderen senden.

## C. Ablauf des Auto-Updates

### Grundentscheidung: Installer statt Dateitausch

Empfohlen wird ein **kundenneutrales Update-Paket**: ein stiller Update-Installer (neue Variante
`HaelpMi-Update.iss`) mit signiertem Manifest. Er aktualisiert nur eine vorhandene Installation und lässt
Rolle, Kundengruppe, Geräte-ID und Schlüssel unverändert.

- **Deinstallation:** Das Update ersetzt den Deinstallations-Code des Produkts durch seinen eigenen. Fehlt er,
  bleiben bei einer späteren Deinstallation Datenordner, Autostart-Aufgabe und Programmreste zurück. Admin-,
  User- und Update-Installer binden ihn deshalb aus **einer gemeinsamen Datei** ein.
- **Keine persönlichen Verknüpfungen:** Ordner wie `{userprograms}` zeigen beim Lauf als SYSTEM auf dessen Profil.

| | Update-Installer (Empfehlung) | Dateitausch (bisherige Regel) |
|---|---|---|
| Firewall, Autostart, Registry, Deinstallation | wie bei jeder Installation, E2E-erprobt | alles nachzubauen |
| Pakete pro Version | eines für alle Kunden | eines für alle Kunden |
| Unterbrechung pro PC | geschätzt 10–40 s | wenige Sekunden |
| Probelauf vor der Übernahme | nein; dafür Prüfung danach und automatischer Rückweg | ja, prüft heute aber nur „startet“ |
| Aufwand | Grundlage dieser Schätzung | geschätzt 5–7 Sessions mehr |

Die Unterbrechung ist beim Empfang vertretbar: Ein Alarm wird alle 5 s bis zu 5 min lang wiederholt und
erreicht den PC danach, sofern er noch läuft; haben schon genug Personen reagiert, sieht dieser PC ihn
nicht. Während dieser Sekunden kann der PC aber selbst keinen Alarm auslösen. Deshalb
aktualisieren nie alle gleichzeitig, nie während eines laufenden Alarms, und der Nutzer sieht vorher
einen Hinweis mit „Später“ (begrenzt oft).

Das ändert eine „nicht verhandelbare“ Regel in `AGENTS.md` („ausschließlich über die Swap-Pipeline“);
der Repo-Owner hat zugestimmt (Entscheidung 2).

### Schritte

1. **Anbieter:** Der Install-Creator baut das Paket einmal pro Version und signiert das Manifest: Produkt,
   Version, kleinste Ausgangsversion, Architektur, Test oder Produktiv, Dateigröße, SHA-256.
   Dazu eine Liste von Signaturen, je mit Schlüsselkennung, über dieselben Manifest-Bytes. Ergebnis ist eine Datei.
2. **Admin liest die Datei ein:** im Dashboard unter „Updates“. Der Update-Dienst prüft die
   Anbieter-Signatur, **bevor** irgendetwas daraus ausgeführt wird.
3. **Admin-PC zuerst:** Der Admin signiert im Dashboard eine Freigabe mit Geltungsbereich „nur dieser PC“. Der
   Dienst prüft sie wie jede andere, die Aktualität bestätigt der eigene Agent. Eine Ausnahme ohne Freigabe
   gibt es nicht.
4. **Freigabe:** Nach erfolgreichem Selbsttest „Version X an alle Geräte verteilen“, mit höherer Nummer. Der
   Admin-Schlüssel signiert Kundengruppe, Geltungsbereich, eine **Liste** von Paketen (Version, Hash des
   Manifests, Hash des Pakets), Epoche, laufende Nummer, Zustand (freigegeben oder gestoppt) und die
   Geräteschlüssel der Admin-PCs, die verteilen dürfen. Signiert wird nur im Dashboard nach ausdrücklicher
   Bestätigung, nie automatisch. Die Liste enthält normalerweise ein Paket, nach einem Schlüsselwechsel
   zusätzlich die Brückenversion. Für den zweiten Schritt gilt dieselbe Nummer noch einmal, eine niedrigere nie.
5. **Bekanntgabe:** sofort per Broadcast und im Boot-Call. Kein Polling. Ausgeschaltete PCs erfahren es beim
   nächsten Start.
6. **Abruf:** Der Agent lädt das Paket **von einem Admin-Gerät** (Port 51506), höchstens drei PCs gleichzeitig,
   nach Abbruch fortsetzbar. In 1.0 geben User-PCs keine Pakete weiter.
7. **Prüfung durch den Dienst:** Der Agent sendet Paket, Manifest und Freigabe als Daten über die Named Pipe,
   keinen Pfad. Der Dienst schreibt sie in einen nur für SYSTEM beschreibbaren Ordner unter „Programme“ und
   prüft **diese Kopie**:
   - Anbieter-Signatur, Produkt, Architektur, Test oder Produktiv, Größe, Hash
   - Admin-Signatur, Admin-Ausweis nicht gesperrt, Kundengruppe, Geltungsbereich, Paket in der Liste, laufende Nummer, nicht gestoppt
   - Aktualität: Der Dienst erzeugt eine Challenge, der Agent reicht sie an ein in der Freigabe genanntes
     Admin-Gerät weiter. Dieses signiert mit seinem Geräteschlüssel Challenge, Kundengruppe,
     Geräte-ID des Anfragenden sowie Hash, Epoche und Nummer der aktuellen Freigabe. Die Challenge gilt einmal
     und kurz. Der Dienst prüft auch den Geräteausweis des Antwortenden. Ohne passende Antwort wird nicht
     installiert
   - Version höher als die installierte, Ausgangsversion passend, Version hier nicht schon gescheitert
8. **Installation:** siehe „Helfer und Rückweg“.
9. **Meldung:** Das Gerät sendet einen Boot-Call mit neuer Version bzw. Fehlercode. Das Dashboard zeigt je Gerät
   „aktuell“, „ausstehend“ oder „fehlgeschlagen“ mit Lösungsweg. Diese Meldung signiert das Gerät schon in
   1.0 mit seinem Geräteschlüssel.

**Mehrere Admin-PCs:** Sie gleichen ihren Freigabestand beim Start ab, bevor sie Aktualität bestätigen. Ein
Ersatz-Admin-PC übernimmt die höchste bekannte Nummer von den anderen Geräten und gibt neu frei. Eine Sperre
trifft immer beide Ausweise eines Admin-PCs. Nach jeder neuen Epoche muss der Admin die laufende Freigabe neu
signieren; das Dashboard fordert dazu auf.

**Restrisiko:** Ein Admin-PC, der einen Stopp oder eine Sperre noch nicht kennt, oder ein lokaler Nutzer an diesem
PC kann eine alte Freigabe bestätigen. Installiert wird auch dann nur ein echtes Anbieter-Update.

**Neue PCs:** Das Update-Paket ist kundenneutral und ersetzt den User-Installer auf dem Admin-PC nicht. Ein neuer
PC startet deshalb mit dem Stand dieses Installers und aktualisiert sich danach selbst. Das Admin-Gerät hält
Paket und Freigabe dafür dauerhaft vor. Nach einer Sperre des Beitrittsschlüssels liefert der Anbieter einen
neuen Admin-Installer.

### Update-Dienst

- Läuft als SYSTEM, spricht nie ins Netz und nimmt nur vier Befehle an: Status, Update prüfen und
  installieren, Vertrauensliste übernehmen, Agent meldet sich bereit.
- Die Named Pipe bleibt für angemeldete Nutzer offen, Zugriff über das Netz wird ausdrücklich verweigert.
  Der Dienst glaubt dem Aufrufer nichts: Wer ihn aufruft, kann höchstens ein echtes, freigegebenes, neueres
  Update starten.
- „Bereit“ zählt nur von dem Prozess, den der Helfer selbst gestartet hat, mit Einmalwert. Sonst könnte ein
  beliebiges Programm den Rückweg verhindern.
- Er nimmt keine Pfade, Argumente oder Versionsnummern des Aufrufers an. Größen und Häufigkeit sind begrenzt.
- Die Pipe wird mit `FirstPipeInstance`, kurzem Lese-Zeitlimit und mehreren Instanzen angelegt. Der Agent prüft,
  dass die Gegenstelle als SYSTEM läuft.
- **Fester Ort:** Dienst, Helfer, Vertrauensanker (Kopie der Kundenwurzel), Journal, Zähler, gescheiterte
  Versionen, Sicherung und Dienst-Log liegen immer unter `{commonpf64}`, schreibbar nur für SYSTEM und
  Administratoren. Der Dienst prüft diese Rechte beim Start und verweigert sonst Updates.
- **Kein SYSTEM-Zugriff auf `%ProgramData%\HaelpMi`:** Normale Nutzer können diesen Ordner ersetzen, etwa durch
  eine Umleitung (Junction) auf Systemordner. Dienst und Helfer lesen, schreiben und löschen dort nie. Auch
  `HaelpMi-Update.iss` fasst den Ordner beim Update nicht an und setzt `RedirectionGuard=yes` ausdrücklich. Der
  eingebundene Deinstallations-Code löscht ihn erst bei einer späteren Deinstallation und bleibt vollständig. Wie
  sich eine Deinstallation als SYSTEM (z. B. durch Softwareverteilung) verhalten soll, ist offen und in AP 5 zu klären.
  Das gilt auch für alle Programme, die mit SYSTEM-Rechten gestartet werden: `HaelpMi.Agent.exe` läuft nie als
  SYSTEM. Den Autostart richtet beim Update der Helfer ein, nicht wie heute `--register-autostart`.
- **`RedirectionGuard` in Dienst und Helfer:** Die Einstellung im Installer schützt die beiden nicht. Sie schalten den
  Schutz beim Start selbst ein (`SetProcessMitigationPolicy`) und prüfen, dass er wirkt. Ob ihn der vom Helfer gestartete
  Agent erbt, ist offen und wird als erster Schritt in AP 6 geklärt.
- Windows-Programme wie `netsh.exe` werden nur mit vollem Pfad und festem Arbeitsordner gestartet.

### Helfer und Rückweg

Der Installer ersetzt auch den Dienst. Deshalb überwacht ihn ein **Helfer**: eine Kopie der bisherigen,
funktionierenden Dienst-Version samt .NET-Laufzeit im geschützten Ordner. Er lädt nichts aus dem Programmordner.

1. Freien Speicherplatz prüfen; Programmordner und Registry-Eintrag sichern. JSON-Daten bleiben unberührt:
   Jede Version schreibt sie so, dass alle Versionen ab der „kleinsten Ausgangsversion“ ihres Manifests sie
   lesen können, auch nach einem Sprung über mehrere Versionen.
2. Zustand ins Journal schreiben und eine einmalige SYSTEM-Aufgabe „beim Hochfahren fortsetzen“ anlegen.
3. Installer still starten. Er startet selbst keinen Agent.
4. Dienst starten, Agent in **jeder** Benutzersitzung, in der vorher ein Agent lief, mit deren Rechten starten
   (löst #178). Das gilt auch für getrennte Sitzungen („Benutzer wechseln“). Der Helfer startet ihn direkt
   (`WTSQueryUserToken`, `CreateProcessAsUser`), nicht über die Autostart-Aufgabe: Nur so kennt er den Prozess und
   kann ihm den Einmalwert für „Bereit“ geben.
5. Selbsttest binnen 2 min: richtige Version, Konfiguration lesbar, Ports gebunden, Signieren und Prüfen
   gehen, Agent meldet sich bereit.
6. Erfolg: Sicherung bis zum nächsten Update behalten, Aufgabe entfernen.
7. Fehlschlag, Zeitüberschreitung oder Stromausfall: Sicherung zurückspielen, alten Stand starten, Version
   als gescheitert merken, Admin benachrichtigen.

Der Rückweg ist kein Downgrade von außen: Er nutzt nur die lokale, geschützte Sicherung.

**Hingenommen:** Beim eingebauten Administratorkonto läuft der Agent nach dem Update erhöht, weil es dort kein
eingeschränktes Token gibt. Die Autostart-Aufgabe verhält sich genauso. Das Handbuch nennt es (AP 9).
Das weicht von „läuft rechtelos im User-Kontext“ in `AGENTS.md` Teil B ab; die Klarstellung dort entscheidet der
Repo-Owner (Regel-Vorschlag #335).

### Wellen

- Der Admin gibt nach dem Update des eigenen PCs einmal für alle Geräte frei (Schritte 3 und 4). Die Reihenfolge ergibt sich wie in `AGENTS.md` beschrieben aus der
  Zahl bereits aktualisierter Geräte.
- Gezählt werden nur Geräte, die sich seit der Freigabe gemeldet haben. Sonst blockieren ausgeschaltete
  PCs alle hinter ihnen.
- Die erste Welle ist genau ein Gerät. Der Rest folgt erst nach dessen Erfolgsmeldung; damit bleibt die
  geforderte Peer-Bestätigung erhalten.
- Es zählen nur signierte Erfolgs- und Fehlermeldungen. Zusätzlich wartet jedes Gerät vor der Installation
  eine zufällige Zeit, die nicht von Meldungen anderer abhängt.
- Nach drei gescheiterten Geräten liefert das Admin-Gerät nichts mehr aus und bestätigt keine Aktualität mehr.
  Das geht ohne Admin-Schlüssel, also auch wenn der berechtigte Nutzer abgemeldet ist. Die signierte
  Stopp-Nachricht folgt, sobald er sie im Dashboard bestätigt. Manuell geht das jederzeit („Verteilung stoppen“).
- Restrisiko: Wer sich mit dem User-Installer viele Geräte ausstellt, kann Meldungen fälschen. Das ändert
  Tempo oder Abbruch der Verteilung, nie den Inhalt. Mit AP 4 zählen nur bestätigte Geräte.

### Minimum für 1.0 und was später kommt

| Baustein | 1.0 | Später |
|---|---|---|
| Anbieter- und Reserveschlüssel im Programm, Kundenwurzel in `deployment.json` | zwingend | |
| Geräte- und Admin-Schlüssel, Ausweise, Prüfung der Vertrauensliste | zwingend | |
| Update-Dienst mit Helfer, Selbsttest, Rückweg | zwingend | |
| Abruf, Freigabeprüfung und einfache Wellen im Agent | zwingend | |
| Dashboard: Datei einlesen, freigeben, stoppen, Stand je Gerät | zwingend, schlicht | schönere Übersicht |
| Vertrauensliste im Dashboard einlesen, an alle Geräte verteilen, an den Dienst übergeben | zwingend | |
| Manifest mit Signaturliste, Brückenversion | zwingend | |
| Erprobung 1.0.0 → 1.0.1 ohne Handarbeit | zwingend vor Auslieferung | |
| Sperren im Install-Creator erstellen (die Anfangsliste entsteht schon in AP 2) | | 1.1, betrifft nur das Entwickler-Werkzeug |
| Weitergabe durch User-PCs, Zeitfenster, Download aus dem Internet | | bei Bedarf |

Die Dashboard-Seite ließe sich technisch nachreichen, weil der Admin ohnehin von Hand aktualisiert wird.
Ohne sie wäre die Empfangsseite aber nie unter echten Bedingungen erprobt, und ein Fehler dort kostet
wieder einen Besuch an jedem PC.

Ist niemand angemeldet, läuft kein Agent und es wird nichts geladen; das Update kommt bei der nächsten
Anmeldung. Das folgt aus der Regel, dass nur der Agent ins Netz spricht.

## D. Migration 0.46.1 → 1.0

### Vorbereitung durch den Anbieter

1. #248 ist gemergt (v0.48.22); Bestandskunden importieren. Derselbe Kundenkreis und derselbe Lizenzschlüssel
   müssen erhalten bleiben (#62).
2. Anbieter- und Reserveschlüssel einmalig erzeugen; Reserve offline ablegen und die Wiederherstellung üben.
3. Beim ersten 1.0-Build eines Kunden erzeugt der Install-Creator Kundenwurzel und Beitrittsschlüssel,
   speichert sie im Tresor und bricht ab, wenn das Speichern scheitert. Jeder Installer enthält die beim Bau
   aktuelle Vertrauensliste.
4. Geheime Schlüssel und das Installer-Passwort gelangen als kurzlebige Datei in den Build, nie als
   Kommandozeilen-Argument (das Passwort heute noch per `/DInstallerPassword`). Schlüssel stehen nur unter
   `[Files]`, denn nur das verschlüsselt Inno.
5. Der Admin-Installer wird mit der eingebauten Inno-Verschlüsselung (`Encryption=yes`, XChaCha20,
   PBKDF2) gebaut. Das Passwort wird Pflicht und vom Install-Creator zufällig erzeugt (Entscheidung 3).
   Es geht auf getrenntem Weg an den Kunden.

Der Admin-Installer enthält den fertigen User-Installer. Dessen Beitrittsschlüssel ist nicht geheim vor dem
Kunden; wer die Datei hat, kann ein weiteres **User-Gerät** anmelden. Es erscheint im Dashboard und ist
sperrbar. Die Datei gehört deshalb nicht auf eine öffentlich zugängliche Ablage.

### Installationsordner

Der Zielordner ist heute frei wählbar. Außerhalb von „Programme“ könnten normale Nutzer oft Dateien austauschen.
1.0 gibt den Ordner deshalb fest vor (`DisableDirPage=yes`, `/DIR` außerhalb von „Programme“ wird abgelehnt).
Liegt eine Bestandsinstallation woanders, zieht der Installer sie um oder bricht mit Lösungsweg ab.

### Beim Kunden, einmalig von Hand

1. **Admin-PC zuerst:** Admin-Installer 1.0 über 0.46.1 installieren, Passwort eingeben. Ein Schritt mit
   Installationsrechten erzeugt Geräte- und Admin-Schlüssel, stellt die Ausweise aus und entfernt den
   Beitrittsschlüssel wieder.
2. Beim ersten Öffnen des Dashboards signiert der Admin die vorhandene Konfiguration. Vorher zeigt das
   Dashboard eine Zusammenfassung (Profile, Gruppen, Gerätestatus) zur Bestätigung, weil der alte
   Stand ungeschützt entstanden ist.
3. Weitere Admin-PCs, danach User-PCs mit dem exportierten User-Installer.
4. Das Dashboard zeigt, welche PCs noch auf 0.46.1 sind.

### Gemischter Betrieb

| Von → an | Verhalten |
|---|---|
| Alarm in allen Richtungen | unverändert; in 1.0 bleibt das Alarmprotokoll gleich |
| Konfiguration 1.0 → 0.46.1 | Neue Geräte kennzeichnen ihre Anfrage und bekommen nur den signierten Umschlag. Anfragen ohne Kennzeichen bekommen ausschließlich die alte Form |
| Konfiguration 0.46.1 → 1.0 | wird ignoriert. Deshalb Admin-PCs zuerst |
| Deaktivierung 1.0 → 0.46.1 | zusätzlich auf dem alten Weg |
| Deaktivierung 0.46.1 → 1.0 | wird ignoriert |

- Altgeräte lesen höchstens 8 KiB je Nachricht und verwerfen längere ohne Meldung. Deshalb nie beide Formen
  zusammen senden. Passt schon die alte Form nicht, warnt das Dashboard.
- Ein User-PC, der vor dem Admin aktualisiert wurde, nutzt seine vorhandene Konfiguration weiter, bis die
  erste signierte eintrifft. Danach gilt für ihn nie wieder eine unsignierte.
- Altgeräte bleiben bis zu ihrem Update angreifbar wie heute.
- Der Rückweg auf 0.46.1 ist wie bisher Deinstallation und Neuinstallation; vorher
  `%ProgramData%\HaelpMi` sichern.

### Schlüssel auf dem PC

- Schlüssel liegen im Windows-Schlüsselspeicher (CNG, Maschinenbereich), nicht exportierbar.
- Geräteschlüssel: nutzbar für angemeldete Nutzer, weil der Agent in deren Kontext läuft. Wer am PC sitzt,
  kann dort ohnehin einen Alarm auslösen.
- Admin-Schlüssel: nutzbar nur für den Windows-Nutzer mit Dashboard-Zugang, gebunden an dessen SID statt
  an den Namen wie heute in `installed-by.json`. Der Name ist nicht eindeutig, und bei einer Installation mit
  fremdem Administratorkonto kann es das falsche sein. Der Admin-Installer zeigt deshalb das Konto
  (Domäne\Name) und lässt es bestätigen oder ändern. #293 (Wechsel User → Admin) muss dieselbe Stelle nutzen.
- Vorgeschlagen wird die Person, in deren Sitzung der Installer läuft (`WTSQuerySessionInformation`), nicht
  `{username}`: Das liefert bei einer Installation mit fremdem Administratorkonto dieses fremde Konto. Die
  Dashboard-Verknüpfung kommt in das Startmenü des bestätigten Kontos.
- **Fehlendes Recht sieht aus wie ein fehlender Schlüssel:** Windows meldet in beiden Fällen „Keyset does not exist“
  (0x80090016). Der Agent legt daraufhin nie einen neuen Schlüssel an, sondern meldet den Fehler mit Lösungsweg.
- **Hingenommen:** SYSTEM und Administratoren behalten Zugriff auf beide Schlüssel (Reparatur, Deinstallation). Erhöhte
  Administratoren können also auch mit dem Admin-Schlüssel signieren; lokale Administratoren gelten als nicht
  abwehrbar (Abschnitt 1).
- Reparatur und Update behalten Schlüssel. Deinstallation mit „Daten entfernen“ löscht sie.

## E. Arbeitspakete

Schätzung in Sessions zu etwa 4 h einschließlich Unit-Tests, Review und Doku. Wartezeit auf E2E-Läufe und
Entscheidungen kommt hinzu. Tickets: AP 0 bis 9 sind #317 bis #326 (Sammel-Ticket #331), AP 10 bis 13 sind
#327 bis #330.

Die Stunden enthalten den Mehraufwand aus AP 0 (geschätzt 3–4 h, hier mit 4 h gerechnet): AP 3 +1 h, AP 5 +1 h,
AP 6 +1,5 h, AP 8 +0,5 h. Die Zahl der Sessions bleibt gleich.

### Für 1.0

| AP | Inhalt | Hängt ab von | Sessions | Stunden | Pflicht für Hintergrundprozess |
|---|---|---|---|---|---|
| 0 | Machbarkeit unter Windows: Schlüsselrechte, X.509-Prüfung ohne Netz, stiller Installer als SYSTEM, `RedirectionGuard`, Installation mit fremdem Administratorkonto, Agent-Start je Sitzung, Zeiten messen | Entscheidungen | 1 | 4 | ja |
| 1 | Vertrauenskern in Core: Umschlag, Ausweise, Rollenprüfung, Vertrauensliste, Angriffs-Unit-Tests | 0 | 2 | 8 | ja |
| 2 | Install-Creator: Kundenwurzel, Beitrittsschlüssel, Anfangs-Vertrauensliste, Schema v2 im Tresor, Pflichtpasswort mit Verschlüsselung | 1, #248 | 2 | 7 | ja |
| 3 | Installer und Agent: Schlüssel und Ausweise bei Installation, `deployment.json`, fester Ordner mit Rechten, Kontowahl (Vorschlag: Person der Sitzung), Deinstallations-Code in gemeinsamer Datei, Reparatur, Migration | 1, 2 | 3 | 13 | ja |
| 4 | **#15:** signierte Konfiguration mit Gerätestatus und Geräteverzeichnis (Bestätigung neuer Geräte), signierte Selbstabmeldung bei Deinstallation, Statusangaben aus unsignierten Boot-Calls ignorieren, Konfliktregel (#184), gemischter Betrieb, größere Konfigurationen | 1, 3 | 4 | 16 | nein, dringend empfohlen |
| 5 | Anbieter-Signatur: Manifest v2 mit Signaturliste, echte Schlüssel, `HaelpMi-Update.iss` mit gemeinsamem Deinstallations-Code, Signieren im Install-Creator, CI-Gate (#123) | 0, 2 | 2 | 9 | ja |
| 6 | Update-Dienst: Prüfung, Pipe-Härtung (#122), Helfer, `RedirectionGuard` in beiden, Selbsttest, Rückweg, Agent je Sitzung (#178) | 1, 3, 5 | 5 | 21,5 | ja |
| 7 | Agent und Dashboard: Freigabe, Aktualitätsprüfung, Abruf, Brückenversion, Wellen mit signierten Meldungen, Stopp, Vertrauensliste verteilen, Stand je Gerät; vorher Mockup | 1, 3, 5, 6 | 4 | 16 | ja |
| 8 | E2E einschließlich Angriffstests, Deinstallation nach Auto-Update, Generalprobe 0.46.1 → 1.0.0 → 1.0.1, Handtest | 3 bis 7 | 4 | 16,5 | ja |
| 9 | Handbuch (auch: erhöhter Agent beim eingebauten Administratorkonto), Betrieb, Entscheidungen, Regeländerungen nach Freigabe | laufend | 1 | 3 | ja |
| | **Summe Hintergrundprozess (ohne AP 4)** | | **24** | **98** | |
| | **Summe Empfehlung für 1.0 (mit AP 4)** | | **28** | **114** | |

Reihenfolge: 0 → 1 → 2 → 3, danach AP 4 parallel zu 5 → 6 → 7, zum Schluss 8 und 9. Höchstens zwei
Stränge gleichzeitig, weil nur ein E2E-Lauf zur Zeit möglich ist.

Der geplante Termin 08.01.2027 ist damit nicht seriös haltbar. Realistisch sind fünf bis sieben Wochen ab
Freigabe, einschließlich Generalprobe und Handtest.

### Nach 1.0, automatisch verteilt

| AP | Inhalt | Ziel | Sessions | Stunden |
|---|---|---|---|---|
| 10 | Signierte Alarme, Quittungen und Rückmeldungen, Übergangs- und strenger Modus | 1.1 | 4 | 16 |
| 11 | Signierte Boot-Calls und Bearbeitungssperre, Adresswechsel nur nach Challenge | 1.1 | 2 | 8 |
| 12 | Install-Creator: Sperren erstellen, Schlüsselwechsel | 1.1 | 2 | 7 |
| 13 | #14: TLS für alle TCP-Kanäle, Datensparsamkeit im Broadcast | 1.2 | 4 | 16 |

Sollen gefälschte Alarme schon in 1.0 ausgeschlossen sein, kommen AP 10 und 11 hinzu: 6 Sessions, 24 h, dazu
die erneuten Dauerläufe zu #136 (T10, T18, T19).

### Testplan

**Unit-Tests** mit Wegwerfschlüsseln:

- Umschlag: jedes Feld einzeln verändert, falsche Art, falsche Kundengruppe, fremde Wurzel, gesperrter
  Ausweis, getauschter Absender-Ausweis, User-Ausweis signiert Konfiguration, übergroße und abgeschnittene Eingaben
- Ausweiskette: Zwischenstelle ohne Rollen-Erweiterung, Kette mit zwei Gliedern, Geräteausweis mit `CA=true`, anders
  benannte fremde Wurzel im Windows-Speicher
- Sperre: Ausweis eines gesperrten Ausstellers mit selbst signiertem Verzeichnis wird abgelehnt; letzte
  Konfiguration eines gesperrten Admins bleibt in Betrieb; Freigabe mit zu hoher Epoche
- Konfiguration: alter Zähler, Gleichstand, neue Epoche, Neustart, veränderte Datei auf der Platte
- Update: verändertes Paket, umbenannte Version, Downgrade, gleiche Version, falsche Architektur, Testpaket
  auf Produktivgerät, Freigabe ohne Paket und umgekehrt, gestoppte und alte Freigabe, Reserveschlüssel
- Dienst: Datenordner als Junction, falsche Ordnerrechte, untergeschobene DLL, belegter Pipe-Name, gefälschtes
  „Bereit“, parallele Anfragen,
  Wiederanlauf aus jedem Journal-Zustand
- CI-Gate: Build mit Platzhalterschlüssel bricht ab

**E2E wie beim Kunden** (Nummern ab T41 bei der Umsetzung vergeben, Umgebung A = Admin, B und C = User):

| Fall | Bereich | Erwartet |
|---|---|---|
| Migration 0.46.1 → 1.0, Admin zuerst, mit großer Konfiguration knapp unter 8 KiB; Alarm in jedem Zwischenstand | Migration | Geräte-ID, Lizenz, Konfiguration erhalten; Alarme gehen |
| Auto-Update 1.0.0 → 1.0.1: nur A wird bedient | Update | B und C aktualisieren sich, Alarme danach in alle Richtungen |
| C ist bei der Freigabe aus | Update | C aktualisiert sich nach der nächsten Anmeldung |
| Neuer PC mit User-Installer 1.0.0 kommt in eine Umgebung auf 1.0.1 | Update | aktualisiert sich selbst |
| Schlüsselwechsel 1.0 → Brücke → neuer Schlüssel, C war bei der Brücke aus | Update | C geht beide Schritte selbst |
| Absichtlich defektes, echt signiertes Paket | Update | Rückweg auf B, Meldung auf A, C bleibt unberührt |
| Rückweg nach einem Sprung über mehrere Versionen; Konfigurationsänderung während der Verteilung | Update | alter Stand liest seine Daten; alle PCs übernehmen die Änderung |
| Stromausfall (VM hart aus) während der Installation | Update | nach dem Start läuft alter oder neuer Stand vollständig |
| Alarm während der Verteilung; zwei Sitzungen auf einem PC, eine davon getrennt („Benutzer wechseln“) | Update | kein Update im laufenden Alarm; Agent läuft in beiden Sitzungen |
| Deinstallation nach Auto-Update mit laufendem Agent | Update | Programmordner, Datenordner (bei „Daten entfernen“), Autostart-Aufgabe und Agent sind weg |
| **Angriff: gefälschtes Update** (fremd signiert, verändert, ohne Freigabe) | Angriff | nicht installiert, protokolliert |
| **Angriff: Downgrade** und umbenannte Altversion | Angriff | abgelehnt |
| **Angriff: gefälschte Konfiguration** und Deaktivierung durch User-Gerät B | Angriff | A und C unverändert (Testfall aus #15) |
| **Angriff: Replay** alter Konfiguration und alter Freigabe, auch an einen frisch installierten PC | Angriff | Freigabe abgelehnt; Konfiguration auf laufenden PCs abgelehnt, auf frischen nach dem nächsten Abgleich ersetzt |
| **Angriff: gesperrter Admin** gibt ein Update frei | Angriff | abgelehnt, Alarme gehen weiter |
| **Angriff: Datenordner durch Junction ersetzt**, vor Update und vor Rückweg | Angriff | keine Änderung außerhalb von HälpMi |
| **Angriff: lokaler Nutzer** spricht den Dienst direkt an, auch über das Netz | Angriff | keine Ausführung, kein Zugriff |
| **Angriff: gefälschter Alarm, gefälschte Quittung, Alarm-Replay** (mit AP 10) | Angriff | streng: kein Fenster, keine falsche Quittung; Übergang: Hinweis „nicht geprüft“ |
| Latenzvergleich signiert und unsigniert, 100 Alarme (mit AP 10) | Alarm | Vorgaben aus Abschnitt B |

Jeder Angriffstest enthält eine Gegenprobe: Dieselbe Nachricht mit gültiger Signatur muss wirken. Für
Fehler, die heute nachweisbar sind, kommt ein Negativtest auf dem Altstand hinzu. Vor 1.0 läuft die volle
Suite, dazu ein Handtest mit echtem Update-Paket.

## F. Risiken und Entscheidungen

### Risiken

| Risiko | Gegenmaßnahme |
|---|---|
| Fehler im Update-Weg von 1.0 erfordert wieder einen Besuch an jedem PC | Generalprobe, Rückweg, erste Welle mit einem Gerät |
| Virenschutz oder AppLocker blockiert den stillen Installer | vor Auslieferung beim Kunden klären; Windows-Programmsignatur (Authenticode) gesondert prüfen |
| Neuer SYSTEM-Dienst vergrößert die Angriffsfläche | kleine Schnittstelle, keine Netzfunktion, eigenes Sicherheitsreview |
| Vaultwarden fällt aus oder geht verloren | Sicherung des Tresors, Reserveschlüssel getrennt und offline |
| Große Installationen: Geräteliste und Konfiguration stoßen an Nachrichtengrenzen | Ausweise getrennt per TCP abrufen, Grenze beim Konfigurationsabruf erhöhen (AP 4) |

### Entscheidungen des Repo-Owners

Entschieden am 2026-12-07, Vorgang v-bf37c0348d0f:

| Frage | Gewählt |
|---|---|
| 1. Umfang von 1.0 | **A:** Update-Hintergrundprozess und signierte Konfiguration mit Deaktivierung (#15) |
| 2. Installation eines Updates | **A:** stiller Update-Installer mit Rückweg |
| 3. Einrichtung eines Admin-Geräts | **A:** Admin-Installer mit Pflichtpasswort |

Signierte Alarme (AP 10, 11) kommen in 1.1, #14 (AP 13) in 1.2. Zur Auswahl standen:

**1. Was kommt in 1.0?**

- A (Empfehlung): Update-Hintergrundprozess **und** signierte Konfiguration mit Deaktivierung. Signierte
  Alarme als erstes automatisches Update 1.1. Etwa 28 Sessions, 1.0 verschiebt sich auf fünf bis sieben
  Wochen nach Freigabe. Gefälschte Alarme bleiben bis 1.1 möglich.
- B: nur der Update-Hintergrundprozess, etwa 24 Sessions. Konfiguration bleibt bis 1.1 fälschbar.
- C: zusätzlich signierte Alarme, etwa 34 Sessions. Greift in den gerade stabilisierten Alarmweg ein.

**2. Wie installiert der Dienst ein Update?**

- A (Empfehlung): stiller Update-Installer mit Selbsttest und automatischem Rückweg. Ein PC ist dabei
  geschätzt 10–40 s nicht alarmbereit. `AGENTS.md` muss geändert werden.
- B: Dateitausch mit Probelauf wie bisher in `AGENTS.md`. Kürzere Unterbrechung, 5–7 Sessions mehr und
  mehr Sonderfälle.

**3. Wie wird ein PC zum Admin-Gerät?**

- A (Empfehlung): Admin-Installer mit Pflichtpasswort. Der Kunde kann selbst weitere Admins einrichten. Wer
  Datei und Passwort hat, wird Admin.
- B: Der Anbieter schaltet jedes Admin-Gerät einzeln mit einem Code frei. Strenger, aber jeder
  Gerätewechsel braucht den Anbieter.

### Review

Ein unabhängiger Agent hat den Entwurf am 2026-12-07 mit Sicherheitsblick gegen den Code geprüft: 5 schwere,
13 mittlere, 6 kleine Funde. Die Nachprüfung ergab keine schweren und 5 weitere mittlere. Alle sind eingearbeitet oder als Restrisiko genannt; der Aufwand stieg dadurch
um 4 (mit AP 4: 5) Sessions. Unter Windows wurde dabei nichts ausgeführt; die Annahmen dazu hat AP 0 geprüft (`docs/plan/ap0-machbarkeit.md`).
Zeiten und Aufwand sind Schätzungen.

### Nötige Regeländerungen nach der Entscheidung

Regeländerung vom Repo-Owner am 07.12.2026 angenommen (Vorgang v-bf37c0348d0f, Wahl A).
Umgesetzt in `AGENTS.md` Teil B und `docs/entscheidungen/0012-auto-update-und-vertrauensmodell.md`:

- Programm-Updates über Update-Installer statt Swap-Pipeline (Entscheidung 2, A)
- Verteilung in 1.0 nur durch Admin-Geräte statt durch jedes aktualisierte Gerät; ändert
  `docs/entscheidungen/0003-update-rollout.md`
- Admin-Signatur je Kundengruppe mit ECDSA P-256 statt Ed25519
- Schlüsselliste um Reserve-, Beitritts-, Geräte- und Admin-Schlüssel ergänzen
- Installer-Passwort für den Admin-Installer verpflichtend statt optional (Entscheidung 3, A)
- Audit-Ereignisse ergänzen: Freigabe, Stopp, Installation, Rückweg, Sperre, abgelehnte Signatur

Als direkte Folge des Plans nachgezogen (Festlegung der Projektleitung vom 2026-12-07 auf Grundlage desselben Vorgangs):

- Beitrittsschlüssel dürfen in den kundenspezifischen Installern liegen, nie im Repo oder in der Binary
- Rolle aus dem Geräteausweis; Admin-Schlüssel an das Windows-Konto gebunden
- Freigabe zuerst für den eigenen PC, dann einmal für alle; nach einer Sperre neu signieren
