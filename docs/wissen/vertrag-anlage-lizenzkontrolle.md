# Anlage „Lizenzkontrolle“ (technische Beschreibung)

Stand: HälpMi 0.48.38 (Vorbereitung auf 1.0; Lizenzlogik unverändert seit 0.48.37), Stand der Beschreibung 2026-12-10.
Diese Datei beschreibt nur das technische Verhalten der Software. Sie enthält keine Vertragsformulierung und keine
Rechtsaussagen; Verträge, Kunden und Preise gehören nicht ins Repo.

Aufbau: Teil 1 ist der Text für die Anlage (ohne Verweise auf den Code). Teil 2 nennt die Geltung für Version 1.0 und
die geplante Änderung. Teil 3 ist für Entwickler: Fundstelle im Code zu jeder Aussage. Teil 4 listet offene Punkte.

Wird die Lizenzlogik geändert, muss diese Datei im selben PR angepasst und der Stand oben aktualisiert werden.

## Teil 1 – Text für die Anlage

### 1. Lizenzdatei

1.1 Die Lizenz ist ein Lizenzschlüssel, den der Anbieter für genau eine Kundengruppe ausstellt. Der Admin fügt ihn im
Dashboard ein („Lizenz einspielen“). HälpMi legt ihn auf dem Gerät als Lizenzdatei ab.

1.2 Der Schlüssel enthält: die Kennung der Kundengruppe, das Paket, die Zahl der erlaubten Arbeitsplätze (beim Paket XL
unbegrenzt), den Ausstellungszeitpunkt und den Ablaufzeitpunkt (in UTC). Er ist mit einer digitalen Signatur (Ed25519)
des Anbieters versehen. Ein verändertes oder für eine andere Kundengruppe ausgestelltes Exemplar wird nicht anerkannt.

1.3 Die Pakete haben diese Obergrenzen: XS/Trial 10, S 25, M 75, L 150 Arbeitsplätze, XL unbegrenzt. Beim Paket
„Custom“ legt der Anbieter die Zahl frei fest.

### 2. Prüfung und benötigte Verbindungen

2.1 Die Prüfung läuft ausschließlich auf dem jeweiligen Gerät. Es gibt keine Verbindung zum Anbieter, keinen
Lizenzserver, keine Online-Aktivierung, keine Telemetrie und keine Fernabschaltung. Es wird keine Zeit aus dem Internet
abgefragt.

2.2 Die Arbeitsplätze einer Kundengruppe reichen einen eingespielten Lizenzschlüssel untereinander im lokalen Netz weiter
(siehe Abschnitt 9). Der Schlüssel (Kundengruppe, Paket, Zahl, Zeitpunkte, Signatur) wird dabei unverschlüsselt in den
Ankündigungen der Geräte mitgesendet. Dafür ist keine zusätzliche Verbindung nötig; es ist dieselbe Verbindung, die HälpMi ohnehin
zwischen den Arbeitsplätzen verwendet.

### 3. Prüfzeitpunkte

3.1 Die Lizenz wird geprüft:
- beim Start von HälpMi,
- einmal, sobald weniger als 31 Tage bis zum Ablauf bleiben,
- eine Sekunde nach dem Ablaufzeitpunkt,
- spätestens 24 Stunden nach der letzten Prüfung,
- nach dem Aufwachen aus dem Standby und nach einer Änderung der Systemuhr,
- nach dem Einspielen eines Lizenzschlüssels und nach der Übernahme eines Schlüssels von einem anderen Arbeitsplatz,
- beim Öffnen des Dashboards.

3.2 Ein Neustart von HälpMi ist für diese Prüfungen nicht nötig.

### 4. Warnungen

4.1 Sobald bis zum Ablaufzeitpunkt weniger als 31 Tage bleiben (Resttage abgerundet höchstens 30), gilt die Lizenz als „läuft bald ab“. Die Lizenz bleibt
dabei vollständig nutzbar.

4.2 In der Windows-Sitzung, die das Dashboard öffnen darf (Gerät mit Admin-Rolle und das bei der Installation festgelegte
Windows-Konto), erscheint ein Hinweisfenster („Lizenz läuft in
N Tag(en) ab. Bitte rechtzeitig eine neue Lizenz einspielen.“) mit den Knöpfen „Dashboard öffnen“ und „Später
erinnern“. Im Dashboard steht derselbe Text als Banner. In allen anderen Sitzungen erscheint vor dem
Ablauf kein Hinweis.

4.3 „Später erinnern“ unterdrückt das Hinweisfenster beim nächsten Start von HälpMi für 24 Stunden. Wechselt die Lizenz
im laufenden Betrieb in eine neue Stufe (z. B. von „läuft bald ab“ zu „abgelaufen“), erscheint der Hinweis trotzdem.
Schließen mit „X“ oder Ignorieren unterdrückt nichts.

4.4 Nach dem Ablauf erscheint in der Dashboard-berechtigten Sitzung ein Hinweis „Lizenz seit N Tag(en) abgelaufen. Bitte eine neue Lizenz
einspielen.“ mit dem Kontakt des Anbieters. In allen anderen Sitzungen erscheint ein Hinweis, dass die
Lizenz abgelaufen ist, dass das Gerät Alarme weiter sendet und empfängt und dass ein Admin eine neue Lizenz einspielen
muss. In beiden Fällen sowie bei fehlender oder ungültiger Lizenz steht zusätzlich, dass die Bearbeitung im Dashboard gesperrt ist und
die laufende Konfiguration aktiv bleibt. Die Tageszahl wird abgerundet und erscheint dadurch um bis zu einen Tag höher (z. B. nach 25 Stunden „2 Tag(en)“).

### 5. Verhalten bei Ablauf

5.1 Die Lizenz gilt als abgelaufen, sobald der Ablaufzeitpunkt überschritten ist.

5.2 Nach dem Ablauf bleibt unverändert in Betrieb: Alarme senden und empfangen auf allen Arbeitsplätzen, die laufende
Konfiguration, Gruppen, Alarm-Profile, Geräteliste und die Verteilung von Änderungen unter den Geräten. Bereits
erfasste Daten werden nicht gelöscht oder verändert.

5.3 Gesperrt ist ausschließlich die Bearbeitung im Dashboard: Gruppen und Alarm-Profile lassen sich nicht anlegen,
ändern oder löschen. Die Reiter bleiben sichtbar und bedienbar, das Einspielen einer Lizenz und der Reiter „Geräte /
Lizenz“ sind nicht gesperrt. Sobald eine gültige Lizenz vorliegt, ist die Bearbeitung ohne Neustart von HälpMi wieder frei; ein bereits geöffnetes Dashboard
übernimmt den neuen Stand beim erneuten Öffnen (nur nach dem Einspielen im Dashboard selbst sofort).

5.4 In Version 1.0 gibt es keine Sperre der Alarmierung wegen eines abgelaufenen Ablaufzeitpunkts (siehe Teil 2).

### 6. Fehlende oder ungültige Lizenz, nicht lesbare Lizenzdatei

6.1 Fehlt die Lizenzdatei oder ist sie ungültig (beschädigt, Signatur falsch, für eine andere Kundengruppe
ausgestellt), gilt Folgendes:
- Arbeitsplätze ohne Admin-Rolle senden und empfangen keine Alarme. Sie zeigen den Hinweis „Keine gültige Lizenz“ mit
  dem Weg zur Lösung (ein Admin spielt im Dashboard eine Lizenz ein).
- Geräte mit Admin-Rolle bleiben bedienbar und senden und empfangen weiter, damit eine Lizenz eingespielt werden kann.
- Die Bearbeitung im Dashboard ist gesperrt wie nach dem Ablauf (5.3).
- Im Dashboard erscheint ein Banner mit dem Hinweis und dem Kontakt des Anbieters; in der Dashboard-berechtigten Sitzung
  zusätzlich beim Start das Hinweisfenster (4.2).

6.2 Ist die Lizenzdatei vorhanden, aber vorübergehend nicht lesbar (z. B. von einem anderen Programm gesperrt), liest
HälpMi sie mehrfach neu. Bis zu 10 Minuten gilt der zuletzt bekannte Stand weiter. Danach gilt die Lizenz als fehlend (6.1).
Ohne einen zuvor bekannten Stand (Programmstart) wartet HälpMi etwa 3 Sekunden und wertet die Datei dann als fehlend. Eine
unvollständig geschriebene, nicht lesbare Datei gilt sofort als ungültig, ohne Frist.

6.3 Eine fehlerhafte Prüfung ändert keine Daten und löst keine Fernaktion aus.

### 7. Zahl der Arbeitsplätze

7.1 Jedes Gerät, das HälpMi in der Kundengruppe nutzt, belegt einen Platz, auch ein Gerät mit Admin-Rolle. Als deinstalliert
markierte Geräte belegen ihren Platz weiter (außer sie waren vorher deaktiviert), bis ein Admin sie im Dashboard löscht. Deaktivierte Geräte (7.3), auch ein deaktiviertes Admin-Gerät, belegen keinen.

7.2 Geräte mit Admin-Rolle sind immer aktiv und werden nie wegen der Platzzahl gesperrt, auch nicht ohne gültige Lizenz;
sie zählen aber mit (Ausnahme: ein Admin-Gerät, das sich an sich selbst deaktiviert hat, 7.3). Die Platzzahl begrenzt damit die Geräte ohne Admin-Rolle: Sie bekommen die Plätze, die nach Abzug der
Admin-Geräte übrig sind, in der Reihenfolge ihrer ersten Anmeldung. Die zuletzt angemeldeten sind gesperrt, sie senden
und empfangen keine Alarme und zeigen den Hinweis „Lizenz ausgeschöpft“ mit dem Weg zur Lösung (ein Admin aktiviert das Gerät im Dashboard, sobald ein Platz frei ist, oder spielt eine größere Lizenz ein). Kommt ein weiteres Admin-Gerät hinzu, kann dadurch das zuletzt angemeldete,
bisher aktive Gerät ohne Admin-Rolle seinen Platz verlieren.

7.3 Ein Admin kann im Dashboard Geräte aktivieren und deaktivieren. Ein deaktiviertes Gerät, auch ein Admin-Gerät, belegt keinen Platz und sendet
und empfängt nicht. Ein weiteres Gerät lässt sich nur aktivieren, wenn noch ein Platz frei ist. Bei als deinstalliert markierten Geräten ist der Schalter gesperrt. Ein Admin-Gerät lässt sich nur an diesem Gerät selbst
deaktivieren, im dort geöffneten Dashboard, nicht von einem anderen Admin-Gerät aus. Das Dashboard bleibt dort nutzbar, damit das Gerät wieder
aktiviert werden kann. Im Programm heißt der Zustand „Gerät deaktiviert“. Admin-Geräte, die nicht deaktiviert sind, zählen weiter mit (7.2).

7.4 Beim Paket XL gibt es keine Obergrenze.

7.5 Jedes Gerät berechnet das Kontingent selbst aus den Geräten, die es kennt. Ein noch nicht bekanntes Gerät zählt erst
nach dem ersten Kontakt mit.

### 8. Systemzeit

8.1 Die Prüfung verwendet die Systemuhr (UTC) des jeweiligen Geräts; jedes Gerät entscheidet nach seiner eigenen Uhr, Geräte mit abweichender Uhr können
verschieden urteilen. Es gibt keine zweite Zeitquelle und keinen Schutz
gegen eine zurückgestellte Uhr.

8.2 Ist die Uhr eines Geräts vorgestellt, sieht dieses Gerät die Lizenz früher als abgelaufen oder als „läuft bald ab“.
Folgen: früher die Hinweise und früher die Sperre der Bearbeitung im Dashboard (5.3) auf diesem Gerät. Alarme laufen
weiter. Auch ein manuell eingespielter, noch gültiger Schlüssel kann dort als „abgelaufen“ abgelehnt werden (9.2); beim Übernehmen von
anderen Geräten (9.3) gilt „gültig vor abgelaufen“ nach der eigenen Uhr.

8.3 Ist die Uhr zurückgestellt, sieht das Gerät den Ablauf entsprechend später.

8.4 Eine Änderung der Systemuhr löst sofort eine neue Prüfung aus (3.1).

8.5 Ein Zeitfehler als eigene Fehlerart existiert nicht; es gibt nur die Zustände gültig, läuft bald ab, abgelaufen,
ungültig und fehlend.

### 9. Verlängerung

9.1 Der Admin spielt den neuen Lizenzschlüssel im Dashboard ein („Lizenz einspielen“). Er gilt auf diesem Gerät sofort,
ohne Neustart. Hinweisfenster zur alten Lizenz verschwinden.

9.2 Beim manuellen Einspielen wird ein Schlüssel abgelehnt, wenn er nicht als Lizenzschlüssel erkannt wird, für eine
andere Kundengruppe ausgestellt ist oder bereits abgelaufen ist. Abgelehnt wird er auch, wenn die aktive Lizenzdatei gerade nicht lesbar ist. Die bisherige Lizenz bleibt dann unverändert.
Hinweis: Ein manuell eingespielter Schlüssel mit gleicher oder größerer Platzzahl ersetzt die aktive Lizenz auf diesem Gerät
immer, auch wenn er früher ausgestellt wurde oder früher abläuft; andere Geräte übernehmen ihn dann nicht (9.3).

9.3 Die anderen Arbeitsplätze der Kundengruppe übernehmen den Schlüssel selbst: Das Gerät meldet ihn sofort im lokalen
Netz, die anderen prüfen Signatur und Kundengruppe und übernehmen ihn ohne Neustart, wenn er besser ist als ihr eigener
(eine gültige Lizenz schlägt eine abgelaufene, bei gleichem Zustand gewinnt der später ausgestellte). Geräte, die
gerade nicht erreichbar oder ausgeschaltet sind, übernehmen ihn beim nächsten Kontakt mit einem Gerät, das ihn kennt.

9.4 Bietet der neue Schlüssel weniger Arbeitsplätze als die laufende, noch gültige Lizenz, wird er nur vorgemerkt. Die
bisherige Lizenz läuft bis zu ihrem Ablaufzeitpunkt weiter, danach wechselt HälpMi automatisch (ohne vorherige Prüfung, ob die vorgemerkte Lizenz selbst noch gültig ist). Die Vormerkung wird
ebenfalls an die anderen Geräte verteilt. Ein weiterer Schlüssel mit weniger Plätzen ersetzt die Vormerkung, einer mit gleicher oder
größerer Zahl löscht sie. Ist keine aktive Lizenz lesbar, wird die Vormerkung sofort aktiv.

9.5 Wird die Lizenz erneuert, wird das Kontingent (Abschnitt 7) neu berechnet; Sperren wegen „Lizenz ausgeschöpft“ oder
„Keine gültige Lizenz“ fallen weg, soweit die neue Lizenz die Geräte abdeckt.

### 10. Auswirkungen auf laufende Meldungen und Daten

10.1 Der Ablauf der Lizenz unterbricht keinen laufenden Alarm und löscht keine Daten.

10.2 Die Lizenzprüfung schreibt nur die Lizenzdatei, eine vorgemerkte Lizenz, den Zustand von „Später erinnern“ und
Einträge im Betriebs-Log (Status, Warnstufe, Zeitpunkte; nie Schlüssel oder Signatur). Im Audit-Log stehen die Übernahme eines
Schlüssels von einem anderen Gerät (Geräte-Kennung, Ausstellungszeitpunkt) und nicht gesendete Alarme mit dem Sperrgrund.

## Teil 2 – Geltung für 1.0 und geplante Änderung

Dieser Teil ist kein Bestandteil des Anlagentextes, sondern erklärt den Stand.

**Stand 1.0:** Wie in Teil 1 beschrieben. Eine abgelaufene Lizenz sperrt die Alarmierung nicht, sondern nur die
Bearbeitung im Dashboard.

**Geplante Änderung:** Eine Sperre der Alarmierung eine feste Frist nach dem Ablauf ist **nicht Teil von 1.0**. Sie ist
in #353 vorgesehen (Zeitpunkt, Wirkung und Aufheben stehen dort). Sobald #353 umgesetzt ist, müssen die Abschnitte 4, 5,
8 und 9 dieser Anlage angepasst werden (Hinweistexte nennen dann das Sperrdatum, die Prüfzeitpunkte bekommen einen
weiteren Zeitpunkt, die Systemuhr kann die Sperre vorzeitig auslösen). 1.0 enthält keine solche Sperre.

## Teil 3 – Entwicklerabschnitt: Fundstellen

Pfade relativ zu `src/`. Tests: `tests/HaelpMi.Core.Tests/`.

| Abschnitt | Aussage | Fundstelle |
|---|---|---|
| 1.1 | Lizenz wird im Dashboard als Text eingefügt und als Datei abgelegt (`lizenz.json` im Datenordner) | `HaelpMi.Core/Licensing/LicenseImporter.cs` (`ImportFromKeyText`), `HaelpMi.Core/Storage/AppPaths.cs` (`LicenseFilePath`), `HaelpMi.Config/App.xaml.cs` (`ImportLicenseKeyText`) |
| 1.2 | Felder Kundengruppe, Paket, Geräteanzahl, Ausstellung, Ablauf (UTC), Signatur | `HaelpMi.Core/Licensing/License.cs` (`GetSigningPayload`) |
| 1.2 | Ed25519-Prüfung; Prüfschlüssel je Kundengruppe aus `deployment.json`; falsche Gruppe = ungültig | `LicenseReader.cs` (`TryVerifySignature`, `Classify`), `HaelpMi.Core/Models/DeploymentInfo.cs` (`LicensePublicKeyHex`) |
| 1.3 | Pakete und Obergrenzen (XL = `null`, Custom frei) | `HaelpMi.InstallCreator/Controls/LicenseTier.cs` (`LicenseTierLimits.GetUserLimit`), `HaelpMi.Core/Licensing/LicenseTier.cs` |
| 2.1 | Kein Netzzugriff in der Lizenzprüfung; Zeit nur `DateTime.UtcNow` | `HaelpMi.Core/Licensing/*` (kein HttpClient, NTP o. Ä.; geprüft per Suche), `LicenseReader.Classify` |
| 2.2 | Weitergabe per Boot-Call im lokalen Netz, Schlüsseltext unverschlüsselt in der Nachricht (`DiscoveryService.BuildMessage`) | `HaelpMi.Core/Networking/DiscoveryService.cs` (`PeerLicenseObserved`, `PeerPendingLicenseObserved`), `HaelpMi.Agent/App.xaml.cs` (`OnPeerLicenseObserved`) |
| 3.1 | Zeitplan: 24 h, Warnschwelle, 1 s nach Ablauf, 1 min bei Lesefehler | `LicenseRecheckSchedule.cs` (`NextCheckUtc`, `MaxInterval`, `StaleRetryDelay`), Test `LicenseRecheckTests.cs` |
| 3.1 | Start, Standby, Uhrumstellung, Import, Peer-Übernahme, Dashboard öffnen | `HaelpMi.Agent/App.xaml.cs` (`OnPowerModeChanged`, `OnSystemTimeChanged`, `HandleLicenseRenewedRequestAsync`, `OnPeerLicenseObserved`, `ReloadLicense`), `HaelpMi.UI/Windows/AdminDashboardWindow.xaml.cs` (`RefreshLicenseBanner`) |
| 4.1 | 30 Tage, Resttage abgerundet | `LicenseWarningEvaluator.cs` (`WarningWindowDays`, `DaysRemaining`) |
| 4.4 | Tageszahl `Math.Floor` der Restzeit (bei Ablauf um bis zu 1 Tag höher) | `LicenseWarningEvaluator.DaysRemaining` |
| 4.2, 4.4 | Hinweistexte, Kontakt, Admin- und User-Text | `LicenseWarningTextFormatter.cs` (`Format`, `FormatForUserDevice`), `ProviderContact.cs` |
| 4.2 | Dashboard-berechtigte Sitzung (Rolle Admin und gebundenes Windows-Konto) zeigt jede Stufe, User-Sitzung nur „abgelaufen“ | `LicenseReminderTrigger.cs` (`ShouldShow`), `HaelpMi.Agent/App.xaml.cs` (`ShowLicenseReminderToastIfNeeded`), `HaelpMi.Core/Runtime/DashboardAccessGuard.cs` (`CurrentUserMayOpenDashboard`) |
| 4.2, 4.3 | Knöpfe „Dashboard öffnen“, „Später erinnern“ | `HaelpMi.UI/Windows/LicenseReminderToastWindow.xaml(.cs)` |
| 4.3 | 24 h, nur beim Start wirksam, neue Stufe zeigt trotzdem | `LicenseReminderStateStore.cs` (`SnoozeDuration`), `LicenseReminderTrigger.cs` (`snoozed`), Test `LicenseReminderTests.cs` |
| 5.1 | Abgelaufen = `ExpiryDateUtc < jetzt` | `LicenseReader.Classify` |
| 5.2, 10.1 | Abgelaufene Lizenz liefert weiter das reale Kontingent; kein Eingriff in den Alarmweg | `LicenseLimitGuard.cs` (`EffectiveUserLimit`), `LicenseStatus.cs` (`Expired`), T9 Stufe L4, T17 in `docs/wissen/test-strategie.md` |
| 5.3 | Bearbeitungssperre für Gruppen und Profile bei Missing, Invalid, Expired; Banner bleibt, Geräte-Tab nicht betroffen | `LicenseEditLockEvaluator.cs`, `AdminDashboardWindow.xaml.cs` (`ApplyLicenseEditLock`), Test `LicenseEditLockEvaluatorTests.cs` |
| 6.1 | Ohne gültige Lizenz Kontingent 0 für Nicht-Admin; Admin-Geräte „immer aktiv“ | `LicenseLimitGuard.cs` (`HasNoValidLicense`, `EffectiveUserLimit`, `EffectiveOverride`), Test `LicenseLimitGuardTests.cs` |
| 6.1 | Sperre wirkt auf Senden und Empfangen, Hinweis „Keine gültige Lizenz“ | `HaelpMi.Agent/AlarmFlowCoordinator.cs` (Sendepfad, `SendSelfTestAsync`), `HaelpMi.Core/Networking/AlarmTcpListener.cs` (`_isOwnDeviceLicenseDisabled`), `LicenseBlockTexts.cs`, `SendBlockNotice.cs` |
| 6.1 | Dashboard-Banner mit Kontakt; Hinweisfenster auch bei Missing/Invalid | `LicenseWarningTextFormatter.Format`, `AdminDashboardWindow.RefreshLicenseBanner`, `LicenseReminderTrigger.ShouldShow` |
| 6.3 | Prüfung ändert nur die genannten Dateien | `LicenseReader`, `LicenseImporter`, `PendingLicenseSwitch`, `LicenseReminderStateStore` |
| 6.2 | Nicht parsbare Datei = sofort ungültig (`JsonException`); 5 Leseversuche à 50 ms, beim Start 60, 10 min Gnadenfrist, danach fehlend | `LicenseReader.cs` (`DefaultReadAttempts`, `ReadWithRetry`), `LicenseRuntime.cs` (`ReadFailureGracePeriod`, `FirstReadAttempts`), Test `LicenseReadFailureTests.cs` |
| 7.1 | Admin-Geräte zählen mit; `Removed` wird nicht herausgefiltert, deaktivierte Geräte belegen keinen Platz | `LicenseLimitGuard.cs` (`BuildKnownDevices`), `LicenseLimitEvaluator.cs` (`RankedPool`, `EffectiveLimit`), `AdminDashboardWindow.RefreshDevicesTab` |
| 7.2 | Admin immer aktiv (auch bei Limit 0), Rangfolge nach `FirstSeenUtc` nur unter Nicht-Admin-Geräten, späteres Admin-Gerät senkt das Restlimit | `LicenseLimitGuard.EffectiveOverride`, `LicenseLimitEvaluator.cs`, Tests `LicenseLimitEvaluatorTests.cs`, `LicenseLimitGuardTests.cs` (`IsOwnDeviceDisabled_False_ForAdminRoleDevice_EvenWhenOverLimit`) |
| 7.3 | Aktivieren nur bei freiem Platz; Admin-Gerät nur selbst deaktivierbar | `DeviceActivationGate.cs`, `AdminDashboardWindow.RefreshDevicesTab` (`canToggle`) |
| 7.5 | Lokale Berechnung aus bekannter Geräteliste | `LicenseLimitGuard.BuildKnownDevices` |
| 9.5 | Kontingent und Sperren werden nach dem Laden neu bewertet | `HaelpMi.Agent/App.xaml.cs` (`RefreshLicenseLimitState`, `ReloadLicense`) |
| 10.2 | Audit-Zeilen bei Peer-Übernahme und nicht gesendetem Alarm | `HaelpMi.Agent/App.xaml.cs` (`OnPeerLicenseObserved`), `AlarmFlowCoordinator.cs` (`alarm not sent`) |
| 7.4 | Kein Limit bei `UserLimit = null` | `LicenseLimitEvaluator.IsWithinLimit` |
| 8.1–8.3 | Nur `DateTime.UtcNow`, kein Rückdrehschutz | `LicenseReader.Classify`, `LicenseWarningEvaluator`, `LicenseRecheckSchedule` |
| 8.2 | Import lehnt „abgelaufen“ nach lokaler Uhr ab | `LicenseImporter.ImportFromKeyText` |
| 8.4 | Systemereignis löst Prüfung aus | `HaelpMi.Agent/App.xaml.cs` (`OnSystemTimeChanged`) |
| 8.5 | Nur die vier Stati Missing, Invalid, Expired, Valid | `LicenseStatus.cs` |
| 5.3, 9.1 | Ein offenes Dashboard liest den Stand nur beim Öffnen und nach dem Einspielen neu | `AdminDashboardWindow.xaml.cs` (`RefreshLicenseBanner`) |
| 9.1 | Sofort ohne Neustart, offenes Hinweisfenster schließt, sofortiger Announce | `HaelpMi.Agent/App.xaml.cs` (`HandleLicenseRenewedRequestAsync`) |
| 9.2 | Ablehnungsgründe inkl. aktive Datei nicht lesbar; kein Vergleich von Ausstellung oder Ablauf, nur Downgrade-Prüfung | `LicenseImporter.cs` (`LicenseImportOutcome`, `ImportFromKeyText`) |
| 9.3 | Übernahme vom Peer: gültig vor abgelaufen, dann neuere Ausstellung | `LicenseImporter.TryAdoptFromPeer`, `IsBetterThan`; T14 |
| 9.4 | Downgrade wird vorgemerkt und beim Ablauf der aktiven Lizenz ohne eigene Ablaufprüfung angewendet, auch verteilt | `LicensePackageComparer.cs`, `PendingLicenseSwitch.cs`, `LicenseImporter.TryAdoptPendingFromPeer`, Test `PendingLicenseSwitchTests.cs` |
| 10.2 | Betriebs-Log ohne Schlüssel, Signatur, Kundengruppe | `LicenseCheckLog.cs`; Dateien in `AppPaths.cs` (`LicenseFilePath`, `PendingLicenseFilePath`, `LicenseReminderStateFilePath`) |

## Teil 4 – Offene Punkte (Klärung durch die Projektleitung)

- **A – Begriff Arbeitsplatz (geklärt, #368):** Das Ticket #354 sah vor, dass ein reiner Admin-Rechner kein Arbeitsplatz ist.
  Entscheidung der Projektleitung: Der Vertrag bleibt, wie er ist. Jedes Admin-Gerät, das nicht deaktiviert ist, zählt weiter
  zum Kontingent, ist immer aktiv und wird nie gesperrt. Ein Admin-Gerät lässt sich nur an diesem Gerät selbst im dort geöffneten
  Dashboard deaktivieren; dann belegt es keinen Platz, sendet und empfängt nicht, das Dashboard bleibt nutzbar (7.3,
  Zustand „Gerät deaktiviert“, `LicenseBlockTexts`). Eine Unterscheidung „nur Administration“ gibt es nicht.
- **B – Gelöschte Geräte:** Geklärt durch Review: als deinstalliert markierte Geräte belegen weiter einen Platz, bis ein
  Admin sie löscht (7.1). Ob das gewollt ist, entscheidet die Projektleitung; ein Test dafür fehlt.
- **C – Laufender Alarm bei Sperre:** Die Sperrprüfung sitzt beim Auslösen (`TriggerAlarmProfile`) und beim Selbsttest.
  Ob wiederholte Wellen einer schon laufenden Sitzung nach einer Sperre weiterlaufen, ist nicht geprüft. Die Anlage sagt
  dazu nur, dass der Ablauf der Lizenz keinen Alarm unterbricht (10.1).
- **D – Sperre nach Frist (#353):** nicht Teil von 1.0; siehe Teil 2. Danach ist diese Datei zu ändern.
- **E – Import ohne Vergleich:** Ein manuell eingespielter, früher ausgestellter oder früher ablaufender Schlüssel ersetzt
  lokal die aktive Lizenz, die anderen Geräte übernehmen ihn nicht (9.2). Ob das so bleiben soll, ist offen.
- **F – Vormerkung ohne Ablaufprüfung:** Eine vorgemerkte Lizenz wird bei Fälligkeit aktiviert, auch wenn sie selbst
  schon abgelaufen ist (9.4).
- **G – Prüfung durch frische Instanz:** erfolgt (Funde eingearbeitet); Ergebnis steht im PR.
- **H – Dateiname und Öffentlichkeit:** Der Dateiname nennt „vertrag“ (Vorgabe aus #354). Das Repo ist öffentlich; die Datei
  enthält nur Technik, keine Vertragsinhalte.
