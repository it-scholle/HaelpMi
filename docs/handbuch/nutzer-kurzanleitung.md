---
id: nutzer-kurzanleitung
titel: Kurzanleitung für Mitarbeiter
kapitel: Alltag
reihenfolge: 10
zielgruppe: nutzer
ab_version: 1.0.0
schlagworte: [alarm, auslösen, empfangen, hotkey, tastenkürzel, bin unterwegs, symbol, selbsttest, lizenz]
siehe_auch: [nutzer-update-hinweis]
---

# Kurzanleitung für Mitarbeiter

HälpMi schickt bei Bedarf einen Alarm an andere Arbeitsplätze in Ihrem Haus. Sie brauchen dafür kein IT-Wissen. Diese Seite zeigt, was Sie tun und was Sie sehen.

> **HälpMi ist kein Notrufsystem.** Es setzt keinen Notruf ab und ersetzt weder den Notruf 110 oder 112 noch vorgeschriebene Melde- und Alarmwege. HälpMi ist nur eine Ergänzung.

## Einen Alarm auslösen

1. Drücken Sie das **Tastenkürzel** für Ihren Alarm. Ein Tastenkürzel ist eine feste Tastenfolge, zum Beispiel „Strg + Alt + F5“.
2. Unten rechts auf dem Bildschirm erscheint ein kleines Fenster. Dort steht **„Alarm wird gesendet…“**.
3. Im Fenster sehen Sie, wie viele Arbeitsplätze den Alarm schon haben: **„Empfangen: x von y“**. Antworten Kollegen mit „Bin unterwegs“, erscheinen ihre Namen unter **„Auf dem Weg:“**.
4. Wollen Sie den Alarm stoppen, klicken Sie im Fenster auf **„Abbrechen“**.
5. Ist der Alarm zu Ende, steht dort **„Alarm beendet“**. Das Fenster geht nach etwa 3 Minuten von selbst zu. Sie können es auch selbst schließen.

Welches Tastenkürzel Sie haben, legt Ihr **Admin** fest. Das ist die Person, die HälpMi bei Ihnen einrichtet. Es gibt kein Standard-Tastenkürzel. Ihres sehen Sie so: HälpMi-Symbol unten rechts anklicken (rechte Maustaste) → **„HälpMi konfigurieren“** → Bereich **„Meine Alarme“**, Spalte **„Tastenkürzel“**. Dort steht auch, an wen Ihr Alarm geht.

## Einen Alarm empfangen

Bei einem Alarm erscheint auf Ihrem Bildschirm sofort ein **rotes Fenster**, auch wenn Sie gerade ein anderes Programm benutzen. Dazu gibt es einen **Signalton**. Er kommt aus allen Lautsprechern und Kopfhörern des PCs, auch wenn der PC stummgeschaltet ist.

Im Fenster steht:

- **Raum und Raumnummer** des Arbeitsplatzes, der den Alarm ausgelöst hat (große Schrift),
- der Alarmtext,
- klein: wer ausgelöst hat, von welchem PC und um wie viel Uhr,
- wie viele Personen schon unterwegs sind.

Sie haben zwei Knöpfe:

- **„Bin unterwegs“:** Sie melden zurück, dass Sie helfen. Die Person, die den Alarm ausgelöst hat, sieht dann Ihren Namen unter „Auf dem Weg:“. Die anderen Empfänger sehen nur die Zahl der Personen, die unterwegs sind.
- **„Schließen“:** Dieser Knopf ist zuerst grau. Er geht erst an, wenn genug Kollegen „Bin unterwegs“ gemeldet haben. Wie viele das sind, steht im Fenster („… noch x bis das Fenster schließbar wird“). Das stellt Ihr Admin ein.

Löst die Person den Alarm noch einmal aus, erscheint das Fenster erneut. Eine Minute nach dem letzten Signal schließt sich das Fenster von selbst.

## Testen, ob alles funktioniert („Selbsttest“)

Mit dem **Selbsttest** schicken Sie einen Probealarm nur an Ihren eigenen PC. So prüfen Sie, ob Fenster und Ton bei Ihnen funktionieren.

1. HälpMi-Symbol unten rechts anklicken (rechte Maustaste) → **„HälpMi konfigurieren“**.
2. Auf **„Selbsttest“** klicken.
3. Es erscheinen das rote Alarmfenster und der Ton. Klicken Sie auf **„Bin unterwegs“**, dann können Sie das Fenster schließen.

Kommt nichts an, zeigt HälpMi eine Meldung mit dem Grund, zum Beispiel: „Es gibt noch kein Alarm-Profil“. Dann wenden Sie sich an Ihren Admin.

## Das HälpMi-Symbol unten rechts

HälpMi läuft im Hintergrund. Sie erkennen es am Symbol unten rechts neben der Uhr. Mit der **rechten Maustaste** öffnet sich ein Menü:

- **„HälpMi konfigurieren“:** Hier sehen Sie Ihren Raum, Ihr Tastenkürzel und den Selbsttest. Ein Doppelklick auf das Symbol öffnet dasselbe. Sie können hier auch den **Signalton** für eingehende Alarme auswählen.
- **„Dashboard öffnen“:** Das sehen nur Admins.
- **„Über HälpMi“:** Zeigt die Version.
- **„Info“:** Zeigt Prüfwörter für Ihren PC. Ihr Admin fragt danach, wenn er Ihren PC neu zulässt. Sonst brauchen Sie diese Seite nicht.

Eine Stummschaltung nur für HälpMi gibt es nicht. Der Signalton kommt immer.

## Update-Hinweis

Von Zeit zu Zeit erscheint ein Hinweis, dass HälpMi aktualisiert werden soll. Was Sie dann tun können, steht auf der Seite [Update-Hinweis am PC](nutzer-update-hinweis.md).

## Was tun, wenn nichts passiert?

| Sie sehen | Das bedeutet | Das tun Sie |
|---|---|---|
| **„Kein Empfänger eingestellt!“** mit dem Zusatz „Ein Admin muss im Dashboard Empfänger für dieses Profil einrichten.“ | Ihr Alarm geht an niemanden. Das Fenster schließt sich nach einigen Sekunden. | Admin ansprechen. Er richtet die Empfänger ein. |
| **„Wartung erforderlich“** mit „… (Code H-00). Bitte die IT informieren.“ | Der Alarm konnte niemanden erreichen. Der Hinweis nennt absichtlich nicht „HälpMi“, damit Umstehende nichts merken. | Die IT informieren und den Code H-00 nennen. |
| **„Keine gültige Lizenz“** | Ihr PC hat keine gültige Lizenz. Er kann keine Alarme senden oder empfangen. | Admin ansprechen. Er spielt eine Lizenz ein. |
| **„Lizenz ausgeschöpft“** | Es sind mehr PCs angemeldet, als die Lizenz erlaubt. Ihr PC ist gesperrt. | Admin ansprechen. Er schaltet den PC frei oder spielt eine größere Lizenz ein. |
| **„Gerät deaktiviert“** | Ein Admin hat Ihren PC abgeschaltet. | Admin ansprechen. Er kann den PC wieder einschalten. |
| Das Tastenkürzel tut nichts | Eventuell nutzt ein anderes Programm dieselbe Tastenfolge, oder Ihr Alarm hat noch kein Tastenkürzel. | Unter „Meine Alarme“ nachsehen (siehe oben), sonst Admin ansprechen. |

## Für Entwickler: Fundstellen im Code

Diese Angaben dienen der Prüfung der Seite. Sie gehören nicht in die Fassung für Mitarbeiter (Website, Datenblatt).

| Abschnitt | Quelle |
|---|---|
| Hinweis „Kein Notrufsystem“ | Wortlaut wie `docs/wissen/datenblatt-1-0-vorlage.md` (Abschnitt 1.6 / 2.6); ähnlich `docs/release-notes/1.0.0.md` und `LICENSE` § 10 Abs. 4. Kein Hinweistext in der Oberfläche. |
| Tastenkürzel, kein Standard, vom Admin je Alarm-Profil | `HaelpMi.Core/Models/AlarmProfile.cs` (`Hotkey`, nullable); Festlegung `HaelpMi.UI/Windows/AdminDashboardWindow.xaml.cs` (`ProfileHotkeyBox`, „Kein Tastenkürzel“); Registrierung `HaelpMi.Core/Interop/GlobalHotkey.cs`, `HaelpMi.Agent/App.xaml.cs` (`RegisterHotkeysFromConfig`, `OnProfileHotkeyPressed`); Anzeige `HaelpMi.UI/Windows/ConfigWindow.xaml` („Meine Alarme“, „Tastenkürzel“); Schreibweise „Strg“ in `HotkeyDefinition.Format()` |
| Absender-Fenster, Texte, „Empfangen: x von y“, „Auf dem Weg:“, „Abbrechen“, „Alarm beendet“ | `HaelpMi.UI/Windows/SenderStatusWindow.xaml(.cs)`, `HaelpMi.Core/Sending/SenderStatusTexts.cs` |
| Fenster bleibt 3 Minuten (nach Ende), 6 Sekunden (ohne Empfänger), bei „Abbrechen“ sofort weg | `AppConstants.SenderStatusBannerAutoCloseAfterFinish`, `SenderStatusNoRecipientsAutoClose`; `SenderStatusWindow.Session_Finished` |
| Alarm empfangen: rotes Fenster, Inhalt, Knöpfe, Schließen erst ab Schwellwert, Wiederöffnen, 1 Minute Auto-Close | `HaelpMi.UI/Windows/AlarmPopupWindow.xaml(.cs)`, `AppConstants.AlarmAutoCloseAfterLastSignal`; Schwelle `AlarmCloseGate`; Vordergrund `HaelpMi.Core/Interop/ForegroundHelper` |
| Signalton auf allen Lautsprechern, auch bei Stummschaltung | Text in `AlarmPopupWindow.xaml`; `HaelpMi.Core/Audio/MultiDeviceAlarmPlayer.cs`, `AlarmFlowCoordinator.PlaySoundAsync` |
| Signalton wählbar | `HaelpMi.UI/Windows/ConfigWindow.xaml` („Signalton (eingehend)“) |
| Namen der „Bin unterwegs“-Antworten nur beim Auslöser, Zahl bei Empfängern | `SenderStatusWindow.ApplyStatus` (`OnTheWayNames`); `AlarmPopupWindow.UpdateThresholdStatus` |
| Selbsttest (Testalarm an sich selbst), Schwelle 1 | `HaelpMi.Agent/AlarmFlowCoordinator.SendSelfTestAsync`, `HaelpMi.Agent/App.xaml.cs` (`HandleSelfTestRequestAsync`), `ConfigWindow.xaml(.cs)` (`SelfTestButton`); Meldungen `HaelpMi.Core/Ipc/SelfTestFeedback.cs` |
| Keine Stummschaltung nur für HälpMi | Im Code nicht vorhanden (Suche nach Stumm/Ruhe/Snooze: nur Lizenz-Erinnerung und Windows-Stummschaltung) |
| Symbol, Rechtsklick-Menü, Doppelklick, „Dashboard öffnen“ nur Admin | `HaelpMi.Agent/App.xaml.cs` (`InitializeTrayIcon`, `DashboardAccessGuard`) |
| „Über HälpMi“, „Info“ (Prüfwörter) | `HaelpMi.UI/Windows/AboutWindow.xaml`, `InfoWindow.xaml(.cs)`; Zulassen: `docs/handbuch/admin-pcs-zulassen.md` |
| „Kein Empfänger eingestellt!“ + Hinweis | `SenderStatusTexts.NoRecipientsHeadline`, `NoRecipientsHint` |
| „Wartung erforderlich“, Code H-00 | `SenderStatusTexts.MaintenanceHintTitle`, `MaintenanceHintText` |
| „Keine gültige Lizenz“, „Lizenz ausgeschöpft“, „Gerät deaktiviert“ | `HaelpMi.Core/Licensing/LicenseBlockTexts.cs` |
| Update-Hinweis | `docs/handbuch/nutzer-update-hinweis.md` |
