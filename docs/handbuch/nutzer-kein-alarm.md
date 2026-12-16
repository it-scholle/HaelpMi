---
id: nutzer-kein-alarm
titel: Wann bekomme ich keinen Alarm?
kapitel: Alltag
reihenfolge: 20
zielgruppe: nutzer
ab_version: 1.0.0
schlagworte: [kein alarm, gesperrt, ausgeschaltet, netz, update, remote, rdp, nicht angemeldet, symbol fehlt, zugeordnet, ruhezustand]
siehe_auch: [nutzer-kurzanleitung, nutzer-update-hinweis]
---

# Wann bekomme ich keinen Alarm?

Ein Alarm erreicht Sie nur, wenn Ihr PC bereit ist. Diese Seite zeigt, woran Sie das merken und was Sie tun.

> **HälpMi ist kein Notrufsystem.** Es ist eine Ergänzung, damit Kollegen sich im Haus schnell Hilfe holen können. Verlassen Sie sich nie allein darauf. Im Notfall rufen Sie laut um Hilfe oder wählen 110 oder 112.

**Mein Admin** (die Person in Ihrem Haus, die HälpMi einrichtet; „IT“ und „Admin“ sind für Sie dieselbe Anlaufstelle): Name ______________  Telefon ______________  (Ihr Admin trägt das einmal ein; hängen Sie die Seite aus oder drucken Sie sie aus. Bleibt das Feld leer, fragen Sie ihn danach.)

## Die vier Dinge, die stimmen müssen

1. Der PC ist **an** und Sie sind **angemeldet**.
2. Neben der Uhr ist das **HälpMi-Symbol** zu sehen (gegebenenfalls hinter dem kleinen Pfeil für weitere Symbole).
3. Der PC ist **nicht gesperrt** (Sperrbildschirm, zum Beispiel nach Windows-Taste + L).
4. Der PC ist mit dem **Netzwerk des Hauses** verbunden (Kabel steckt oder WLAN ist verbunden).

HälpMi zeigt Ihnen **keine Warnung**, wenn einer dieser Punkte nicht stimmt, und meldet auch keine verpassten Alarme. Prüfen Sie deshalb ab und zu selbst. Prüfen Sie einmal pro Woche und nach jedem Neustart. Sicherheit gibt der **Probealarm**: Rechtsklick auf das HälpMi-Symbol, „HälpMi konfigurieren“, „Selbsttest“. Er geht nur an Ihren PC und zeigt, ob Fenster und Ton da sind (Einzelheiten in der [Kurzanleitung](nutzer-kurzanleitung.md)). Er prüft aber nicht, ob Ihr PC bei den Alarmen der Kollegen eingetragen ist (letzter Fall unten). Dafür brauchen Sie keine besonderen Rechte. Wenn der Probealarm nicht klappt, rufen Sie Ihren Admin an.

## Auf einen Blick

| Fall | Bekomme ich den Alarm? | Was ich tue |
|---|---|---|
| PC aus | nein | PC einschalten und anmelden |
| PC im Ruhezustand (PC „schläft“, Bildschirm dunkel) | rechnen Sie mit nein | PC wecken; Admin bitten, den Ruhezustand abzuschalten, wenn Sie erreichbar sein müssen |
| PC gesperrt | das rote Fenster springt nicht nach vorn; verlassen Sie sich nicht darauf | entsperren, wenn Sie erreichbar sein wollen |
| Symbol fehlt | nein | ab- und wieder anmelden, sonst Admin |
| Niemand angemeldet oder anderer Benutzer am PC | nein | an Ihrem PC anmelden bzw. zurückwechseln |
| Kein Netzwerk | nein | Kabel oder WLAN prüfen, sonst Admin |
| Update läuft (10 bis 40 Sekunden) | erst danach | abwarten |
| Fernzugriff auf den Büro-PC | nur bei aktiver Verbindung | siehe unten |
| Ihr PC ist nicht eingetragen | nein | Admin fragen |

## PC aus oder im Ruhezustand

Ist der PC aus, läuft HälpMi nicht. Schalten Sie ihn ein und melden Sie sich an; HälpMi startet dann von selbst.

Im Ruhezustand (Energiesparmodus) „schläft“ der PC. Darauf können Sie sich nicht verlassen: Rechnen Sie damit, dass Sie dann keinen Alarm bekommen. Müssen Sie erreichbar sein, bitten Sie Ihren Admin, den Ruhezustand für Ihren PC abzuschalten.

## PC gesperrt

Windows schützt den Sperrbildschirm, und HälpMi greift dort bewusst nicht ein. Das rote Fenster springt dort also nicht von selbst nach vorn. Ob Sie den Ton hören, ist nicht sicher. Darauf können Sie sich nicht verlassen.

Der Alarm wird etwa alle 5 Sekunden erneut gesendet, höchstens etwa 5 Minuten lang. Entsperren Sie in dieser Zeit, erscheint das Fenster bei der nächsten Wiederholung. Später wird nichts nachgereicht.

Ob Sie Ihren PC beim Verlassen des Platzes sperren, bestimmt die Regel Ihres Hauses (Datenschutz). Müssen Sie trotzdem erreichbar sein, fragen Sie Ihren Admin. Ein Bildschirmschoner ist kein Problem: HälpMi beendet ihn.

## HälpMi-Symbol fehlt

Fehlt das Symbol neben der Uhr, läuft HälpMi nicht. Es startet bei jeder Windows-Anmeldung von selbst. Melden Sie sich ab und wieder an. Erscheint das Symbol nicht, rufen Sie Ihren Admin an. Über das Symbol-Menü beenden können Sie HälpMi nicht.

## Niemand angemeldet oder ein anderer Benutzer am PC

Ist niemand angemeldet, kommt kein Fenster. Hat sich ein Kollege per „Benutzer wechseln“ angemeldet, erscheint bei Ihnen kein Fenster, denn niemand sieht es. Wechseln Sie zurück zu Ihrer Anmeldung. Verpasste Alarme werden nicht nachgereicht, außer durch die Wiederholungen (siehe „PC gesperrt“).

## Kein Netzwerk

HälpMi braucht **kein Internet**, aber das Netzwerk Ihres Hauses. „Kein Internet“ heißt also nicht „kein Alarm“. Ist der PC aber ganz vom Hausnetz getrennt (Kabel ab, WLAN weg), erreicht Sie kein Alarm. Das erkennen Sie nur am Netzwerk-Symbol von Windows neben der Uhr, nicht an HälpMi. Prüfen Sie Kabel oder WLAN. Kommt das Netz nicht zurück, rufen Sie Ihren Admin an. Ob ein Alarm, der in der Zwischenzeit gesendet wurde, nach der Wiederverbindung noch ankommt, ist nicht sicher. Darauf können Sie sich nicht verlassen.

## Update läuft gerade

Haben Sie im Update-Hinweis „Jetzt aktualisieren“ gewählt (oder ist die Stunde um, nachdem Sie beim dritten Hinweis „In 1 Stunde aktualisieren“ gesehen haben; dann startet das Update von selbst), ist Ihr PC für etwa 10 bis 40 Sekunden nicht alarmbereit. Ein Alarm in dieser Zeit wird wiederholt und erreicht Sie danach. Sie müssen nichts tun. Starten Sie ein Update nicht, wenn Sie gerade Hilfe brauchen könnten: Wählen Sie beim Hinweis „In 1 Stunde erinnern“ (das geht zweimal). Mehr: [Update-Hinweis am PC](nutzer-update-hinweis.md). Startet HälpMi nach einem Update nicht wieder, rufen Sie Ihren Admin an.

## Fernzugriff auf den Büro-PC

Das betrifft Sie nur, wenn Sie von zu Hause oder von einem anderen Gerät auf Ihren Büro-PC zugreifen (Remotedesktop). Solange die Verbindung **aktiv** ist, bekommen Sie das Fenster wie sonst. Der Ton kommt vom Büro-PC; ob Sie ihn über die Verbindung hören, ist nicht sicher. Haben Sie die Verbindung nur getrennt, statt sich abzumelden, sieht niemand das Fenster. Melden Sie sich im Büro-PC deshalb ab, wenn Sie fertig sind, und verlassen Sie sich im Fernzugriff nicht auf Alarme.

## Ihr PC ist nicht eingetragen

Ihr Admin legt je Alarm fest, welche PCs ihn bekommen. Steht Ihr PC dort nirgends, kommt bei Ihnen nie etwas an, auch wenn bei den anderen alles klappt. Das merken Sie an Ihrem PC nicht, auch nicht beim Probealarm. Fragen Sie Ihren Admin einmal, ob Ihr PC bei den Alarmen dabei ist, die Sie bekommen sollen. Kollegen, die einen Alarm auslösen, sehen Ihren PC dann in ihrer Übersicht auch nicht.

Bei einer Meldung wie „Gerät deaktiviert“ oder „Keine gültige Lizenz“ siehe die Tabelle „Was tun, wenn nichts passiert?“ in der [Kurzanleitung](nutzer-kurzanleitung.md), oder fragen Sie Ihren Admin.

## Für Entwickler: offene Punkte

Nicht Teil der Fassung für Mitarbeiter (Website, Datenblatt). Im Text oben sind diese Stellen als „nicht geprüft“ bzw. „nicht sicher“ formuliert:

- OFFEN: Signalton bei gesperrtem PC (nicht getestet).
- OFFEN: Ruhezustand und Energiesparmodus (Pflichtenheft verlangt, das Verhalten festzulegen; kein Test).
- OFFEN: kein Verbindungshinweis am Tray-Symbol bei fehlendem Netz.
- OFFEN: kein Hinweis auf verpasste Alarme.
- OFFEN: Nachlieferung eines Alarms nach Netz-Wiederkehr über die Wiederholungen (5 min) hinaus.
- OFFEN: Ton einer Remote-Sitzung auf dem Gerät des Benutzers.
- OFFEN: keine Anzeige am eigenen PC, ob er Empfänger ist.
- OFFEN: Platz für Name und Telefon des Admins ist ein ausfüllbarer Platzhalter; ob das Haus ihn pflegt, ist offen.

## Für Entwickler: Fundstellen im Code

Diese Angaben dienen der Prüfung der Seite. Sie gehören nicht in die Fassung für Mitarbeiter (Website, Datenblatt).

| Aussage | Quelle |
|---|---|
| Gesperrter PC: Fenster nicht erzwungen; Bildschirmschoner wird beendet | `docs/wissen/anforderungen/pflichtenheft-HälpMi.md` FR-29, FR-30; `HaelpMi.Core/Interop/ScreensaverGuard.cs`; keine Sperr-Erkennung im Code, nicht per Test belegt |
| Wiederholung alle 5 s, höchstens 5 min | `HaelpMi.Core/Models/AppConstants.cs` (`AlarmRepeatInterval`, `AlarmMaxDuration`); `docs/handbuch/nutzer-kurzanleitung.md` |
| Autostart bei jeder Anmeldung (und Benutzerwechsel), für jeden Benutzer | `HaelpMi.Core/Autostart/AutostartRegistrar.cs` (`LogonTrigger`, `SessionStateChangeTrigger`); `docs/architektur.md` |
| Kein „Beenden“ im Symbol-Menü | `HaelpMi.Agent/App.xaml.cs` (`InitializeTrayIcon`: „HälpMi konfigurieren“, „Dashboard öffnen“, „Über HälpMi“, „Info“) |
| Weggeschaltete Sitzung: kein Fenster; aktive Remote-Sitzung zählt als aktiv | `HaelpMi.Core/Interop/ActiveSessionDetector.cs`; `AlarmFlowCoordinator.HandleIncomingAlarmRequest` (`SuppressInactiveSession`); Test 9e in `docs/handbuch/entwickler-alpha-testplan.md` |
| „(Remote)“ hinter dem Absender | `HaelpMi.UI/Windows/AlarmPopupWindow.xaml.cs` (`senderIsRemoteSession`); Pflichtenheft FR-41 |
| Update 10 bis 40 s, Wiederholung erreicht danach | `docs/handbuch/nutzer-update-hinweis.md` |
| Nur lokales Netz, kein Internet; UDP-Broadcast im Subnetz | `docs/architektur.md` „Netzwerk“; `HaelpMi.Core/Networking/DiscoveryService.cs` |
| Kein Verbindungsstatus am Symbol | Im Code nicht vorhanden (Suche nach `NetworkChange`/`NetworkAvailability` in `src`: ohne Treffer) |
| Empfänger vom Admin je Alarm festgelegt; „Empfangen: x von y“ | Pflichtenheft FR-44; `HaelpMi.Core/Sending/SenderStatusTexts.cs`; `docs/handbuch/nutzer-kurzanleitung.md` |
