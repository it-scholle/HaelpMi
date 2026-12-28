# Signierte Konfiguration (AP 4, #321, #15)

Konfiguration, Gerätestatus (Deaktivierung, „deinstalliert“) und Geräteverzeichnis gelten nur noch, wenn ein Admin-Gerät
dieses Kunden sie signiert hat. Grundlage: `sicherheit-update-1.0.md` (Abschnitt A, D) und `vertrauenskern.md`.

## Was signiert wird

Umschlag der Art 1 (Konfiguration). Der Inhalt ist JSON (`KonfigurationsInhalt`):

| Feld | Bedeutung |
|---|---|
| `zeitpunkt` | Zeitpunkt der Signatur laut Admin-Gerät. Entscheidet nur bei Gleichstand (#184), wird nie mit der eigenen Uhr verglichen |
| `epoche` | Epoche der Vertrauensliste, mit der signiert wurde |
| `konfiguration` | `SharedConfig` (Gruppen, Alarm-Profile, Zuordnungen, Update-Rollout). `ConfigVersion` ist der signierte Zähler |
| `geraete` | Geräteverzeichnis: Geräte-ID → Fingerabdruck des Gerätezertifikats, nur von einem Admin bestätigte Geräte |
| `status` | Gerätestatus: Geräte-ID → Lizenz-Override und „deinstalliert“, jeweils mit Zeitpunkt |

Der Stand ist `(Epoche, Zähler, Zeitpunkt, Geräte-ID des Unterzeichners)` (`KonfigurationsStand`). Er steht im signierten Inhalt,
nicht in der Ankündigung. Die Versionsnummer in Boot-Call und Ankündigung bleibt ein ungeprüfter Hinweis, der nur einen
Abruf auslöst.

## Wo geprüft wird

| Stelle | Prüfung |
|---|---|
| Empfang (Abruf per TCP) | Umschlag prüfen (Größe, Rahmen, Ausweis, Signatur, Rolle Admin, Sperre), Inhalt lesen, Zähler gegen `ConfigVersion`, Stand gegen die geltende Konfiguration |
| Laden von der Platte (`SharedConfigStore`) | derselbe Umschlag, Stand wird aus der Datei selbst gelesen, daher gilt eine alte Datei auch nach einem Neustart nicht als neuer |
| Weitergabe | nur der Umschlag, unverändert; eine Konfiguration eines inzwischen gesperrten Admins bleibt in Betrieb, wird aber nicht weitergegeben |

Die Datei heißt `shared-config.signiert`. Existiert sie, gilt `shared-config.json` nie wieder (kein Zurückfallen auf eine
unsignierte Konfiguration). Ist sie beschädigt oder unsigniert, arbeitet das Gerät mit einer leeren Konfiguration weiter, schreibt
eine Warnung ins Betriebs-Log und holt beim nächsten Abgleich die Konfiguration neu.

Installationen ohne Kundenwurzel (Test-Installer, die direkt mit ISCC gebaut wurden) kennen keine Signaturen und verhalten sich wie
0.46.1. Die Datei `deployment.json` liegt im Programmordner und ist für normale Nutzer nicht beschreibbar.

## Gerätestatus

- Gossip (`KnownDeviceSummary.Override`/`Removed`) und Selbstberichte werden auf Geräten mit Kundenwurzel nicht mehr übernommen.
  `Role` dient nur noch der Anzeige.
- Maßgeblich ist `status` der signierten Konfiguration. Beim Übernehmen schreibt der Empfänger ihn in seine Geräteliste und
  meldet ihn für das eigene Gerät über dieselben Ereignisse wie bisher (`OwnLicenseOverrideObserved`, `OwnDeviceRemovedObserved`).
- Für 0.46.1-Geräte sendet das Dashboard die Deaktivierung zusätzlich auf dem alten Weg.
- Die signierte Selbstabmeldung bei der Deinstallation ist ein Umschlag der neuen Art 6 (`Abmeldung`), signiert mit dem
  Geräteschlüssel. Sie hängt als Feld `SignierteAbmeldung` (höchstens 6000 Zeichen) am Boot-Call und passt damit in die 8 KiB
  der Altgeräte. Sie wirkt nur, wenn das Gerät im Geräteverzeichnis bestätigt ist; sonst kann jeder mit dem User-Installer
  eine fremde Geräte-ID abmelden.

## Geräteverzeichnis und Bestätigung

- Ein neues Gerät steht in der Liste als „nicht bestätigt“. Das Dashboard holt dessen Ausweis per TCP beim Gerät
  (Abruf mit `NurAusweis: true`, Antwort mit `Geraeteausweis` und `Zwischenstelle`), prüft ihn und
  zeigt Name, Raum und Fingerabdruck. Mit der Bestätigung trägt der Admin Geräte-ID und Fingerabdruck in `geraete` ein und
  signiert neu.
- Das Verzeichnis bestätigt nur Geräte der Rolle User. Ein Admin kann sich nicht selbst bestätigen.
- Ein anderer Schlüssel für eine bestätigte Geräte-ID führt zur Ablehnung (Kern: `AndererSchluesselImVerzeichnis`).

## Gemischter Betrieb mit 0.46.1

| Richtung | Verhalten |
|---|---|
| Abruf 1.0 → 1.0 | Anfrage trägt `signiert: true`, Antwort enthält nur den Umschlag (`signierteKonfiguration`, Base64) |
| Abruf 0.46.1 → 1.0 | Anfrage ohne Kennzeichen: Antwort enthält nur die alte Form (`config`, ohne `geraete` und `status`) |
| Konfiguration 0.46.1 → 1.0 | wird ignoriert (Admin-PCs zuerst aktualisieren) |
| größere Konfiguration | Der Umschlag darf bis etwa 1,4 MiB groß sein (Antwortzeile des Abrufs bis 2 MiB); Altgeräte lesen höchstens 8 KiB und verwerfen mehr ohne Meldung. Passt die alte Form nicht, warnt das Dashboard |

- Gelöschte Geräte stehen als Grabstein (`DeletedAtUtc`) im signierten Status; der Zeitstempel verhindert, dass ein älterer
  Eintrag das Gerät wieder einführt. Die Statusübernahme ist idempotent und nimmt den neuesten Zeitstempel.

## Entscheidungen von AP 4 (ohne Vorgabe im Plan)

- Auf Installationen mit Kundenwurzel gibt es kein Zurückfallen auf unsignierte Konfiguration und keinen Gossip-Status.
- Die Anzeigekopie `shared-config.json` bleibt, damit Werkzeuge sie lesen können; maßgeblich ist sie nie.
- Gerätedaten (Override, Deinstallation, Löschen) veröffentlicht der Admin ohne Eintrag in der Änderungshistorie. Zulassen und Sperren haben ein eigenes Protokoll (nächster Abschnitt).
- Die Oberfläche (Erstbestätigung, Zulassen) ist nach dem freigegebenen Mockup gebaut, siehe Abschnitt „Oberfläche“.

## Protokoll von Zulassen und Sperren (#343)

Jede Zulassung und jede Sperre steht mit Wer, Wann, Gerät und Prüfnummer in `SharedConfig.DeviceApprovalLog` (`DeviceApprovalEntry`).
Es ist Teil der signierten Konfiguration und nicht in der Form für 0.46.1 enthalten.

| Aktion | Wirkung | Eintrag |
|---|---|---|
| `Approve` (Zulassen) | Gerät ins Geräteverzeichnis | Prüfnummer |
| `Block` (Sperren) | Eintrag aus dem Verzeichnis, `DeviceStatus.Blocked` mit Zeitpunkt und gemeldeter Prüfnummer | Prüfnummer, bei geändertem Schlüssel auch die bisherige |
| `Unblock` (Wieder-Zulassen) | Sperre weg, Gerät ins Verzeichnis; bei anderem Schlüssel als beim Sperren nur mit „neu aufgesetzt“-Bestätigung | Prüfnummer, ggf. die bisherige, Bestätigung |
| `ApproveNewKey` („Neues Gerät zulassen“) | Schlüssel im Verzeichnis ersetzen; nur mit „neu aufgesetzt“-Bestätigung | neue und bisherige Prüfnummer, Bestätigung |

- Felder: laufende Nummer, Zeitpunkt (UTC, Uhr des Admin-PCs), Aktion, Geräte-ID, Rechnername, voller Fingerabdruck, ggf. bisheriger
  Fingerabdruck, Bestätigung, Geräte-ID, Rechnername des Admin-PCs (das Windows-Konto wird bewusst nicht aufgenommen: Das Protokoll liegt auf allen PCs, Klarnamen brauchen vorher die Abstimmung mit dem Personalrat; das Feld `ActorUser` bleibt leer). Keine Raum-, Adress- oder Personendaten des Geräts;
  Namen werden von Steuer- und Formatzeichen (auch Umkehr der Leserichtung) befreit und auf 64 Zeichen gekürzt.
- Alle Änderungen laufen durch `GeraeteZulassung.Anwenden` (`ConfigSyncService.PublishDeviceApprovalAsync`): Prüfung, Änderung und Eintrag
  entstehen in einer Kopie und werden gemeinsam signiert. Es gibt keine Zulassung ohne Eintrag; `GeraeteDaten.Bestaetige` ist nicht
  mehr öffentlich. Zusätzlich lehnt `ConfigSyncService` jede Veröffentlichung ab, die Verzeichnis oder Sperren ohne neuen Protokolleintrag
  ändert (`GeraeteZulassung.PruefeProtokollpflicht`; Ausnahme „Endgültig löschen“). Wer handelt, bestimmt der PC selbst (Identität), nicht
  die Anfrage. Unzulässig sind u. a. ein PC, der sich selbst zulässt oder sperrt, doppeltes Zulassen/Sperren und ein Schlüsselwechsel
  ohne Bestätigung. Die Meldungen sind für Nutzer geschrieben (`GeraeteZulassungException`).
- **Manipulationsschutz in zwei Schichten:** (1) Die Admin-Signatur der Konfiguration; jede Änderung an einem Eintrag auf der Platte oder
  im Netz macht sie ungültig (Test: ein Zeichen im Rechnernamen). (2) Eine Hash-Kette (SHA-256 über alle Felder und den Vorgänger-Hash,
  lückenlose Nummern): Sie zeigt, wenn ein Admin-PC, der selbst signieren darf, Einträge entfernt, ändert oder die Kette neu aufbaut.
  Beim Übernehmen prüft jeder PC, ob das neue Protokoll das bisherige nur fortschreibt (`GeraeteProtokoll.SchreibtFort`) und in sich stimmt
  (`IstUnversehrt`); sonst steht eine Warnung im Betriebs-Log (Modul „Konfiguration“) und im Audit-Log. Die Konfiguration bleibt trotzdem
  gültig, damit ein Fehler im Protokoll den Abgleich nicht blockiert; ein Admin mit gültigem Schlüssel bleibt Teil des Vertrauensmodells.
- Das Protokoll wird auf die letzten 500 Einträge gekürzt; der Hash des zuletzt entfernten bleibt als Anker (`AnchorHash`). Eine Kette gilt nur
  als unversehrt, wenn Kürzung und Anker zusammenpassen (gekürzt = genau 500 Einträge mit Anker; nicht gekürzt = kein Anker).
- Rückgängig machen (Undo) einer Gruppen- oder Profiländerung lässt Protokoll, Verzeichnis und Sperren unverändert.
- **Fehlversuche** (unzulässige Anfrage, PC darf nicht signieren) stehen nicht im signierten Protokoll, denn es gäbe keine Signatur, die
  sie trägt, und ein Fehlversuch dürfte sonst jeden Admin-PC Platz im Protokoll kosten. Sie stehen im lokalen Audit-Log
  (`geraetezulassung fehlgeschlagen …`) und als Warnung im Betriebs-Log. Die Meldung „Zulassen fehlgeschlagen“ im Mockup zeigt daher nur den
  lokalen Fehlversuch dieses PCs, nicht den anderer PCs.
- **Anzeige:** `GeraeteProtokoll.Anzeige(konfiguration)` liefert die Zeilen; `AenderungsListe.Baue` führt sie mit dem Änderungsverlauf zusammen
  (Reiter „Änderungen“ im Dashboard, Prüfwörter und Prüfnummer je Zeile).
- **Wirkung der Sperre:** Ein gesperrtes Gerät steht nicht mehr in den Empfängerlisten (`RecipientResolver.OnlyActive`), sein Abruf der
  Einstellungen wird abgewiesen, und es sendet selbst nicht mehr (Hinweis `SendBlockNotice`). Lücke bis AP 10/11: Ein gesperrtes Gerät nimmt einen
  Alarm, den ihm jemand trotzdem zusendet, noch an, weil Alarme noch nicht signiert sind. „Endgültig löschen“ entfernt die Zulassung weiterhin
  ohne Protokolleintrag.

## Oberfläche (Fenster nach dem freigegebenen Mockup)

| Fenster oder Bereich | Code | Hinweis |
|---|---|---|
| Erstbestätigung | entfallen (19.12.2026); die erste Signatur läuft still mit Protokolleintrag (`ConfigSyncService.ErsteSignaturKonfiguration`) | – |
| Spalte „Zulassung“, Hinweise, Sammelknopf, Meldungen | `AdminDashboardWindow.Freigabe.cs`, `GeraeteFreigabe`, `FreigabeTexte` | Symbol und Text, Screenreader-Name; Hinweise nennen zuerst die Alarm-Auswirkung |
| PC zulassen, Gesperrten PC wieder zulassen | `ZulassenWindow` über `ZulassenDialog` und `WiederZulassenDialog` | Zulassen nur bei „Ja, sie stimmt überein.“; Fokus auf dem sicheren Knopf |
| Sammelzulassung (höchstens 5) | `SammelzulassungWindow` | Knopf erst bedienbar, wenn die Liste bis zum Ende sichtbar war |
| Gerät hat sich verändert, Neues Gerät zulassen | `GeraetVeraendertWindow`, `NeuesGeraetWindow` | Standardknopf „Gerät sperren“ mit Rückfrage; „Neues Gerät“ nur mit Haken |
| Gerät verifizieren im Agent (HälpMi-Symbol → Gerät verifizieren) | `VerifizierenWindow`, `Pruefanzeige` | Umschalter Wörter, Emojis, Zeichen; Wahl in `OwnSettings.PruefAnsicht` |

- Das Dashboard holt den Ausweis eines PCs (`HoleGeraeteschluesselAsync`) beim Öffnen eines Dialogs und für bereits zugelassene PCs beim Öffnen des
  Geräte-Tabs. Zugelassen wird genau die Prüfnummer, die der Dialog angezeigt hat. Kein Abfragen im Leerlauf.
- Zulassen, Sperren und Wieder-Zulassen laufen über `ConfigSyncService.PublishDeviceApprovalAsync`.

## Konfliktregel (#184)

Zwei Konfigurationen mit gleichem Zähler: höhere Epoche gewinnt, dann der spätere signierte Zeitpunkt, dann die größere
Geräte-ID des Unterzeichners. Die Entscheidung hängt nie an der PC-Uhr.

## Stand im Netz: (Epoche, Zähler)

Ob ein Gerät eine Konfiguration abruft, entscheidet der Vergleich von (Epoche, Zähler), erst die Epoche, dann der Zähler. Dafür tragen
die UDP-Ankündigung (`Epoche`) und der Boot-Call (`ConfigEpoche`) die Epoche der übernommenen signierten Konfiguration; lokal steht sie in
`settings.json` (`AppliedConfigEpoche`). Fehlt das Feld (0.46.1) oder ist es 0, gilt die Konfiguration als unsigniert und verliert gegen
jede signierte, egal wie groß ihre Version ist. Ein 0.46.1-Gerät mit riesiger Version kann den Admin deshalb weder zu Abrufen verleiten
noch ausbremsen. Der Zähler beginnt bei einer neuen Epoche nicht von vorn, damit 0.46.1-Geräte (reiner Zahlenvergleich) im gemischten
Betrieb weiter nachziehen. Das ist eine Protokolländerung; Altgeräte ignorieren die neuen Felder.

## Fail-closed und erste Signatur

- Hat die Installation eine Kundenwurzel, ist aber `deployment.json` unlesbar oder die Vertrauensliste fehlt oder gilt nicht, ist das Gerät
  gesperrt: Es lehnt alle signierten Angaben ab und fällt nie auf den Stand von 0.46.1 zurück (Warnung im Betriebs-Log). Der Zustand wird
  alle 15 s neu geprüft. Fehlt `deployment.json` ganz, gilt das als Umgebung ohne Kundenwurzel.
- Die erste Signatur einer bisher unsignierten Konfiguration (aus der 0.46.1-Zeit oder lokal geschrieben) übernimmt ein PC mit
  Admin-Schlüssel beim ersten Speichern still (Entscheidung Hannes, 19.12.2026, statt der früheren Erstbestätigung). Der Eintrag
  „Vorhandene Einstellungen übernommen“ (wer, wann, welcher PC) steht im Änderungsprotokoll. Ohne Admin-Schlüssel signiert nichts.
  Das gilt auch, wenn jemand `shared-config.signiert` löscht: Der Admin-PC übernimmt dann den Stand der Anzeigekopie, protokolliert.
- Eine signierte Abmeldung gilt nur, wenn ihr Zeitpunkt höchstens 10 Minuten von der eigenen Uhr abweicht (kein Wiedereinspielen nach einer Neuinstallation).

## Bekannte Grenzen

- Lokale Nutzer können eine ältere, gültig signierte Konfiguration zurücklegen. Der nächste Abgleich ersetzt sie (Plan, Abschnitt A).
- Signierte Alarme und Boot-Calls folgen mit AP 10 und 11. Bis dahin kann ein Gerät weiter falsche Alarme senden.
- Zwei Prozesse (Agent und Dashboard) schreiben die Datei ohne gemeinsame Sperre; ein Rollback-Fenster bis zum nächsten Abgleich ist möglich. Zwei Admins, die gleichzeitig Gerätestatus veröffentlichen, entscheiden über die Gleichstandregel; der Verlierer wiederholt seine Änderung.
- Die Admin-Peers für die Bearbeitungssperre stammen weiter aus der unsignierten Rolle (Anzeige); ein Nutzergerät kann Sperren verzögern, aber nichts signieren (AP 10/11).
- Eine unsignierte UDP-Ankündigung kann einen Abruf (bis 2 MiB) bei dem genannten Gerät auslösen; ein Limit je Peer folgt gesondert.
