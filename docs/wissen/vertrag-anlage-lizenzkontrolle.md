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
(siehe Abschnitt 9). Dafür ist keine zusätzliche Verbindung nötig; es ist dieselbe Verbindung, die HälpMi ohnehin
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

4.1 Ab 30 Tagen vor dem Ablaufzeitpunkt (abgerundete Resttage) gilt die Lizenz als „läuft bald ab“. Die Lizenz bleibt
dabei vollständig nutzbar.

4.2 Auf Geräten, an denen das Dashboard geöffnet werden darf (Admin), erscheint ein Hinweisfenster („Lizenz läuft in
N Tag(en) ab. Bitte rechtzeitig eine neue Lizenz einspielen.“) mit den Knöpfen „Dashboard öffnen“ und „Später
erinnern“. Im Dashboard steht derselbe Text als Banner. Auf Arbeitsplätzen ohne Dashboard-Recht erscheint vor dem
Ablauf kein Hinweis.

4.3 „Später erinnern“ unterdrückt das Hinweisfenster beim nächsten Start von HälpMi für 24 Stunden. Wechselt die Lizenz
im laufenden Betrieb in eine neue Stufe (z. B. von „läuft bald ab“ zu „abgelaufen“), erscheint der Hinweis trotzdem.
Schließen mit „X“ oder Ignorieren unterdrückt nichts.

4.4 Nach dem Ablauf erscheint auf Admin-Geräten ein Hinweis „Lizenz seit N Tag(en) abgelaufen. Bitte eine neue Lizenz
einspielen.“ mit dem Kontakt des Anbieters. Auf Arbeitsplätzen ohne Dashboard-Recht erscheint ein Hinweis, dass die
Lizenz abgelaufen ist, dass das Gerät Alarme weiter sendet und empfängt und dass ein Admin eine neue Lizenz einspielen
muss.

### 5. Verhalten bei Ablauf

5.1 Die Lizenz gilt als abgelaufen, sobald der Ablaufzeitpunkt überschritten ist.

5.2 Nach dem Ablauf bleibt unverändert in Betrieb: Alarme senden und empfangen auf allen Arbeitsplätzen, die laufende
Konfiguration, Gruppen, Alarm-Profile, Geräteliste und die Verteilung von Änderungen unter den Geräten. Bereits
erfasste Daten werden nicht gelöscht oder verändert.

5.3 Gesperrt ist ausschließlich die Bearbeitung im Dashboard: Gruppen und Alarm-Profile lassen sich nicht anlegen,
ändern oder löschen. Die Reiter bleiben sichtbar und bedienbar, das Einspielen einer Lizenz und der Reiter „Geräte /
Lizenz“ sind nicht gesperrt. Sobald eine gültige Lizenz vorliegt, ist die Bearbeitung ohne Neustart wieder frei.

5.4 In Version 1.0 gibt es keine Sperre der Alarmierung wegen eines abgelaufenen Ablaufzeitpunkts (siehe Teil 2).

### 6. Fehlende oder ungültige Lizenz, nicht lesbare Lizenzdatei

6.1 Fehlt die Lizenzdatei oder ist sie ungültig (beschädigt, Signatur falsch, für eine andere Kundengruppe
ausgestellt), gilt Folgendes:
- Arbeitsplätze ohne Admin-Rolle senden und empfangen keine Alarme. Sie zeigen den Hinweis „Keine gültige Lizenz“ mit
  dem Weg zur Lösung (ein Admin spielt im Dashboard eine Lizenz ein).
- Geräte mit Admin-Rolle bleiben bedienbar und senden und empfangen weiter, damit eine Lizenz eingespielt werden kann.
- Die Bearbeitung im Dashboard ist gesperrt wie nach dem Ablauf (5.3).
- Im Dashboard erscheint ein Banner mit dem Hinweis und dem Kontakt des Anbieters.

6.2 Ist die Lizenzdatei vorhanden, aber vorübergehend nicht lesbar (z. B. von einem anderen Programm gesperrt), liest
HälpMi sie mehrfach neu. Bis zu 10 Minuten gilt der zuletzt bekannte Stand weiter. Danach gilt die Lizenz als fehlend (6.1).
Ohne einen zuvor bekannten Stand (Programmstart) wartet HälpMi dafür etwa 3 Sekunden.

6.3 Eine fehlerhafte Prüfung ändert keine Daten und löst keine Fernaktion aus.

### 7. Zahl der Arbeitsplätze

7.1 Als Arbeitsplatz zählt jedes Gerät, das in der Kundengruppe angemeldet ist (siehe offener Punkt A in Teil 4: Admin-Geräte).

7.2 Überschreiten mehr Geräte die erlaubte Zahl, bleiben die zuerst angemeldeten Geräte lizenziert. Die danach
hinzugekommenen Geräte sind gesperrt: Sie senden und empfangen keine Alarme und zeigen den Hinweis „Lizenz
ausgeschöpft“ mit dem Weg zur Lösung (Gerät auf einem anderen Platz deaktivieren oder größere Lizenz einspielen).
Bereits lizenzierte Geräte werden dadurch nie verdrängt.

7.3 Ein Admin kann im Dashboard Geräte aktivieren und deaktivieren. Ein deaktiviertes Gerät belegt keinen Platz und
sendet und empfängt nicht. Ein weiteres Gerät lässt sich nur aktivieren, wenn noch ein Platz frei ist. Die Zahl der
Plätze lässt sich damit nicht umgehen.

7.4 Beim Paket XL gibt es keine Obergrenze.

### 8. Systemzeit

8.1 Die Prüfung verwendet die Systemuhr (UTC) des jeweiligen Geräts. Es gibt keine zweite Zeitquelle und keinen Schutz
gegen eine zurückgestellte Uhr.

8.2 Ist die Uhr eines Geräts vorgestellt, sieht dieses Gerät die Lizenz früher als abgelaufen oder als „läuft bald ab“.
Folgen: früher die Hinweise und früher die Sperre der Bearbeitung im Dashboard (5.3) auf diesem Gerät. Alarme laufen
weiter. Auch ein manuell eingespielter, noch gültiger Schlüssel kann dort als „abgelaufen“ abgelehnt werden (9.2).

8.3 Ist die Uhr zurückgestellt, sieht das Gerät den Ablauf entsprechend später.

8.4 Eine Änderung der Systemuhr löst sofort eine neue Prüfung aus (3.1).

8.5 Ein Zeitfehler als eigene Fehlerart existiert nicht; es gibt nur die Zustände gültig, läuft bald ab, abgelaufen,
ungültig und fehlend.

### 9. Verlängerung

9.1 Der Admin spielt den neuen Lizenzschlüssel im Dashboard ein („Lizenz einspielen“). Er gilt auf diesem Gerät sofort,
ohne Neustart. Hinweisfenster zur alten Lizenz verschwinden.

9.2 Beim manuellen Einspielen wird ein Schlüssel abgelehnt, wenn er nicht als Lizenzschlüssel erkannt wird, für eine
andere Kundengruppe ausgestellt ist oder bereits abgelaufen ist. Die bisherige Lizenz bleibt dann unverändert.

9.3 Die anderen Arbeitsplätze der Kundengruppe übernehmen den Schlüssel selbst: Das Gerät meldet ihn sofort im lokalen
Netz, die anderen prüfen Signatur und Kundengruppe und übernehmen ihn ohne Neustart, wenn er besser ist als ihr eigener
(eine gültige Lizenz schlägt eine abgelaufene, bei gleichem Zustand gewinnt der später ausgestellte). Geräte, die
gerade nicht erreichbar oder ausgeschaltet sind, übernehmen ihn beim nächsten Kontakt mit einem Gerät, das ihn kennt.

9.4 Bietet der neue Schlüssel weniger Arbeitsplätze als die laufende, noch gültige Lizenz, wird er nur vorgemerkt. Die
bisherige Lizenz läuft bis zu ihrem Ablaufzeitpunkt weiter, danach wechselt HälpMi automatisch. Die Vormerkung wird
ebenfalls an die anderen Geräte verteilt.

9.5 Wird die Lizenz erneuert, wird das Kontingent (Abschnitt 7) neu berechnet; Sperren wegen „Lizenz ausgeschöpft“ oder
„Keine gültige Lizenz“ fallen weg, soweit die neue Lizenz die Geräte abdeckt.

### 10. Auswirkungen auf laufende Meldungen und Daten

10.1 Der Ablauf der Lizenz unterbricht keinen laufenden Alarm und löscht keine Daten.

10.2 Die Lizenzprüfung schreibt nur die Lizenzdatei, eine vorgemerkte Lizenz, den Zustand von „Später erinnern“ und
Einträge im Betriebs-Log (Status, Warnstufe, Zeitpunkte; nie Schlüssel oder Signatur).

## Teil 2 – Geltung für 1.0 und geplante Änderung

Dieser Teil ist kein Bestandteil des Anlagentextes, sondern erklärt den Stand.

**Stand 1.0:** Wie in Teil 1 beschrieben. Eine abgelaufene Lizenz sperrt die Alarmierung nicht, sondern nur die
Bearbeitung im Dashboard.

**Geplante Änderung:** Eine Sperre der Alarmierung eine feste Frist nach dem Ablauf ist **nicht Teil von 1.0**. Sie ist
in #353 vorgesehen (Zeitpunkt, Wirkung und Aufheben stehen dort). Sobald #353 umgesetzt ist, müssen die Abschnitte 4, 5,
8 und 9 dieser Anlage angepasst werden (Hinweistexte nennen dann das Sperrdatum, die Prüfzeitpunkte bekommen einen
weiteren Zeitpunkt, die Systemuhr kann die Sperre vorzeitig auslösen). Bis dahin darf der Vertrag keine Sperre der
Alarmierung vor dem vereinbarten Nutzungsende verlangen – 1.0 enthält keine.

## Teil 3 – Entwicklerabschnitt: Fundstellen

Pfade relativ zu `src/`. Tests: `tests/HaelpMi.Core.Tests/`.

| Abschnitt | Aussage | Fundstelle |
|---|---|---|
| 1.1 | Lizenz wird im Dashboard als Text eingefügt und als Datei abgelegt (`lizenz.json` im Datenordner) | `HaelpMi.Core/Licensing/LicenseImporter.cs` (`ImportFromKeyText`), `HaelpMi.Core/Storage/AppPaths.cs` (`LicenseFilePath`), `HaelpMi.Config/App.xaml.cs` (`ImportLicenseKeyText`) |
| 1.2 | Felder Kundengruppe, Paket, Geräteanzahl, Ausstellung, Ablauf (UTC), Signatur | `HaelpMi.Core/Licensing/License.cs` (`GetSigningPayload`) |
| 1.2 | Ed25519-Prüfung; Prüfschlüssel je Kundengruppe aus `deployment.json`; falsche Gruppe = ungültig | `LicenseReader.cs` (`TryVerifySignature`, `Classify`), `HaelpMi.Core/Models/DeploymentInfo.cs` (`LicensePublicKeyHex`) |
| 1.3 | Pakete und Obergrenzen (XL = `null`, Custom frei) | `HaelpMi.InstallCreator/Controls/LicenseTier.cs` (`LicenseTierLimits.GetUserLimit`), `HaelpMi.Core/Licensing/LicenseTier.cs` |
| 2.1 | Kein Netzzugriff in der Lizenzprüfung; Zeit nur `DateTime.UtcNow` | `HaelpMi.Core/Licensing/*` (kein HttpClient, NTP o. Ä.; geprüft per Suche), `LicenseReader.Classify` |
| 2.2 | Weitergabe per Boot-Call im lokalen Netz | `HaelpMi.Core/Networking/DiscoveryService.cs` (`PeerLicenseObserved`, `PeerPendingLicenseObserved`), `HaelpMi.Agent/App.xaml.cs` (`OnPeerLicenseObserved`) |
| 3.1 | Zeitplan: 24 h, Warnschwelle, 1 s nach Ablauf, 1 min bei Lesefehler | `LicenseRecheckSchedule.cs` (`NextCheckUtc`, `MaxInterval`, `StaleRetryDelay`), Test `LicenseRecheckTests.cs` |
| 3.1 | Start, Standby, Uhrumstellung, Import, Peer-Übernahme, Dashboard öffnen | `HaelpMi.Agent/App.xaml.cs` (`OnPowerModeChanged`, `OnSystemTimeChanged`, `HandleLicenseRenewedRequestAsync`, `OnPeerLicenseObserved`, `ReloadLicense`), `HaelpMi.UI/Windows/AdminDashboardWindow.xaml.cs` (`RefreshLicenseBanner`) |
| 4.1 | 30 Tage, Resttage abgerundet | `LicenseWarningEvaluator.cs` (`WarningWindowDays`, `DaysRemaining`) |
| 4.2, 4.4 | Hinweistexte, Kontakt, Admin- und User-Text | `LicenseWarningTextFormatter.cs` (`Format`, `FormatForUserDevice`), `ProviderContact.cs` |
| 4.2 | Admin-Sitzung zeigt jede Stufe, User-Sitzung nur „abgelaufen“ | `LicenseReminderTrigger.cs` (`ShouldShow`), `HaelpMi.Agent/App.xaml.cs` (`ShowLicenseReminderToastIfNeeded`) |
| 4.2, 4.3 | Knöpfe „Dashboard öffnen“, „Später erinnern“ | `HaelpMi.UI/Windows/LicenseReminderToastWindow.xaml(.cs)` |
| 4.3 | 24 h, nur beim Start wirksam, neue Stufe zeigt trotzdem | `LicenseReminderStateStore.cs` (`SnoozeDuration`), `LicenseReminderTrigger.cs` (`snoozed`), Test `LicenseReminderTests.cs` |
| 5.1 | Abgelaufen = `ExpiryDateUtc < jetzt` | `LicenseReader.Classify` |
| 5.2, 10.1 | Abgelaufene Lizenz liefert weiter das reale Kontingent; kein Eingriff in den Alarmweg | `LicenseLimitGuard.cs` (`EffectiveUserLimit`), `LicenseStatus.cs` (`Expired`), T9 Stufe L4, T17 in `docs/wissen/test-strategie.md` |
| 5.3 | Bearbeitungssperre für Gruppen und Profile bei Missing, Invalid, Expired; Banner bleibt, Geräte-Tab nicht betroffen | `LicenseEditLockEvaluator.cs`, `AdminDashboardWindow.xaml.cs` (`ApplyLicenseEditLock`), Test `LicenseEditLockEvaluatorTests.cs` |
| 6.1 | Ohne gültige Lizenz Kontingent 0 für Nicht-Admin; Admin-Geräte „immer aktiv“ | `LicenseLimitGuard.cs` (`HasNoValidLicense`, `EffectiveUserLimit`, `EffectiveOverride`), Test `LicenseLimitGuardTests.cs` |
| 6.1 | Sperre wirkt auf Senden und Empfangen, Hinweis „Keine gültige Lizenz“ | `HaelpMi.Agent/AlarmFlowCoordinator.cs` (Sendepfad, `SendSelfTestAsync`), `HaelpMi.Core/Networking/AlarmTcpListener.cs` (`_isOwnDeviceLicenseDisabled`), `LicenseBlockTexts.cs`, `SendBlockNotice.cs` |
| 6.1 | Dashboard-Banner mit Kontakt | `LicenseWarningTextFormatter.Format`, `LicenseBlockTexts.DashboardBannerTitle` |
| 6.2 | 5 Leseversuche à 50 ms, beim Start 60, 10 min Gnadenfrist, danach fehlend | `LicenseReader.cs` (`DefaultReadAttempts`, `ReadWithRetry`), `LicenseRuntime.cs` (`ReadFailureGracePeriod`, `FirstReadAttempts`), Test `LicenseReadFailureTests.cs` |
| 7.2 | Rangfolge nach erster Sichtung, Überzählige gesperrt, Bestandsgeräte nie verdrängt | `LicenseLimitEvaluator.cs`, Test `LicenseLimitEvaluatorTests.cs` |
| 7.1, 7.3 | Admin-Geräte belegen einen Platz; deaktivierte Geräte nicht; Aktivieren nur bei freiem Platz | `LicenseLimitGuard.cs` (`BuildKnownDevices`), `DeviceActivationGate.cs`, Test `LicenseLimitGuardTests.cs` |
| 7.4 | Kein Limit bei `UserLimit = null` | `LicenseLimitEvaluator.IsWithinLimit` |
| 8.1–8.3 | Nur `DateTime.UtcNow`, kein Rückdrehschutz | `LicenseReader.Classify`, `LicenseWarningEvaluator`, `LicenseRecheckSchedule` |
| 8.2 | Import lehnt „abgelaufen“ nach lokaler Uhr ab | `LicenseImporter.ImportFromKeyText` |
| 8.4 | Systemereignis löst Prüfung aus | `HaelpMi.Agent/App.xaml.cs` (`OnSystemTimeChanged`) |
| 8.5 | Nur die vier Stati Missing, Invalid, Expired, Valid | `LicenseStatus.cs` |
| 9.1 | Sofort ohne Neustart, offenes Hinweisfenster schließt, sofortiger Announce | `HaelpMi.Agent/App.xaml.cs` (`HandleLicenseRenewedRequestAsync`) |
| 9.2 | Ablehnungsgründe beim Einspielen | `LicenseImporter.cs` (`LicenseImportOutcome`) |
| 9.3 | Übernahme vom Peer: gültig vor abgelaufen, dann neuere Ausstellung | `LicenseImporter.TryAdoptFromPeer`, `IsBetterThan`; T14 |
| 9.4 | Downgrade wird vorgemerkt und beim Ablauf der aktiven Lizenz angewendet, auch verteilt | `LicensePackageComparer.cs`, `PendingLicenseSwitch.cs`, `LicenseImporter.TryAdoptPendingFromPeer`, Test `PendingLicenseSwitchTests.cs` |
| 10.2 | Betriebs-Log ohne Schlüssel, Signatur, Kundengruppe | `LicenseCheckLog.cs`; Dateien in `AppPaths.cs` (`LicenseFilePath`, `PendingLicenseFilePath`, `LicenseReminderStateFilePath`) |

## Teil 4 – Offene Punkte (Klärung durch die Projektleitung)

- **A – Begriff Arbeitsplatz (Widerspruch zu #354):** Das Ticket sieht vor, dass ein reiner Admin-Rechner kein Arbeitsplatz
  ist und erst beim Auslösen oder Empfangen von Alarmen zählt. Im Code zählt jedes Gerät mit Admin-Rolle immer zum
  Kontingent (`LicenseLimitGuard.EffectiveOverride`, `BuildKnownDevices`; gewollt, Nutzerentscheidung 07.09.2026 laut Code-Kommentar) und ist immer aktiv. Es gibt
  keine Nutzung, die einen Admin-Rechner „nur Administration“ von „auch Alarme“ trennt. Die Anlage beschreibt den
  Code-Stand (Abschnitt 7.1). Soll das Ticket gelten, ist das eine Code-Änderung; der Vertrag darf es bis dahin nicht
  zusagen.
- **B – Gelöschte („deinstallierte“) Geräte:** `LicenseLimitGuard` filtert `DeviceEntry.Removed` nicht heraus. Ob ein im
  Dashboard entfernte Gerät weiter einen Platz belegt, ist aus dem Code allein nicht sicher; die Anlage sagt dazu nichts.
  Prüfen und ggf. ein Test.
- **C – Laufender Alarm bei Sperre:** Wird ein Gerät mitten in einem Alarm gesperrt (fehlende Lizenz, Kontingent), ist das
  Verhalten nicht belegt. Beim bloßen Ablauf greift keine Sperre (10.1). Die Anlage sagt nur Letzteres.
- **D – Anzeige „seit N Tag(en)“:** Die Resttage werden abgerundet; unmittelbar nach dem Ablauf steht „seit 1 Tag(en)“.
  Für den Vertrag unerheblich, nur der Vollständigkeit halber.
- **E – Sperre nach Frist (#353):** nicht Teil von 1.0; siehe Teil 2. Nach der Umsetzung ist diese Datei zu ändern.
- **F – Prüfung durch frische Instanz:** steht noch aus (Akzeptanz in #354); wird im PR vermerkt.
- **G – Anbieterkontakt:** Name und Firma des Anbieters sind fest im Programm hinterlegt (`ProviderContact.cs`). Die
  Anlage nennt sie bewusst nicht.
