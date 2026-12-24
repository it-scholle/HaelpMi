---
id: admin-kurzanleitung-bilder
titel: Kurzanleitung für Administratoren mit Bildern
kapitel: Alltag
reihenfolge: 6
zielgruppe: admin
ab_version: 1.0.0
schlagworte: [dashboard, gruppen, alarm-profile, lizenz, update, verifizieren]
siehe_auch: [admin-kurzanleitung]
---

# HälpMi einrichten und verwalten

## 1 Was ist HälpMi?

Mit HälpMi löst ein PC per Tastenkürzel einen Alarm aus, und die zugeordneten PCs zeigen ein rotes Fenster mit Ton. Die PCs sprechen direkt miteinander, ohne Server und ohne Internet.

**HälpMi ist kein Notrufsystem.** Es ersetzt weder den Notruf 110 oder 112 noch vorgeschriebene Melde- und Alarmwege.

![Alarmfenster beim Empfänger](bilder/admin/pdf/09a-alarmfenster-empfaenger.png)

## 2 Admin-PC einrichten

Admin-PC heißt ein PC, auf dem der Admin-Installer ausgeführt wurde; alle anderen sind User-PCs. Den Admin-Installer und sein Passwort haben Sie von Ihrem Installationspartner, also der Firma, von der Sie HälpMi haben.

1. Führen Sie den Admin-Installer aus und geben Sie Raum und Raumnummer ein.
2. Klicken Sie mit der **rechten Maustaste** auf das HälpMi-Symbol neben der Uhr (eventuell erst auf den kleinen Pfeil).
3. Wählen Sie **„Dashboard öffnen“**. Das geht nur im Windows-Konto, das bei der Installation dafür festgelegt wurde.
4. Spielen Sie die Lizenz ein (Abschnitt 6.4). Ohne gültige Lizenz senden und empfangen User-PCs keine Alarme.

![Menü des HälpMi-Symbols](bilder/admin/pdf/09d-tray-menue.png)

## 3 Das Dashboard im Überblick

Im Dashboard gibt es vier Reiter: **Alarm-Profile**, **Gruppen**, **Geräte / Updates** und **Änderungen**. Jede Änderung wird sofort gespeichert und an die anderen PCs geschickt; einen Speichern-Knopf gibt es nicht. Einen neuen User-PC richten Sie so ein:

1. Klicken Sie oben auf **„User-Installer exportieren“**. Die Datei liegt danach im Downloads-Ordner.
2. Führen Sie die Datei auf dem neuen PC aus (Windows fragt nach Administratorrechten). Geben Sie sie nur an Personen im Haus weiter.

![Dashboard mit dem Reiter Alarm-Profile](bilder/admin/pdf/01-dashboard-gesamt.png)

## 4 Alarm-Profile

Ein Alarm-Profil ist ein Alarm mit Name, Tastenkürzel und Text. Der **Sender** löst aus, die **Empfänger** bekommen den Alarm.

1. Klicken Sie auf das **Plus-Symbol** und füllen Sie **Name**, **Tastenkürzel** und **Anzeigetext** aus.
2. **Schwellwert:** So viele müssen „Bin unterwegs“ melden, damit sich das Alarmfenster schließen lässt. Nicht höher als die Zahl der Empfänger.
3. Klicken Sie unter **Sender** einen PC, Raum oder eine Gruppe an.
4. Klicken Sie darunter die **Empfänger** an. Grün heißt zugeordnet.
5. Lösen Sie den Alarm am Sender-PC mit dem Tastenkürzel zur Probe aus. Sagen Sie den Empfängern vorher Bescheid.

**Achtung:** „Rückgängig“ setzt **alle** Gruppen und Profile auf den Stand vor Ihrer letzten Änderung am gewählten Eintrag zurück, auch Änderungen anderer Admins danach.

![Alarm-Profil mit Sender und Empfängern](bilder/admin/pdf/02a-alarmprofil-hilfe-am-empfang.png)

## 5 Gruppen

Eine Gruppe fasst PCs zusammen, damit Sie nicht jeden einzeln wählen müssen. Die Gruppe **„Alle“** ist immer da und enthält alle bekannten PCs.

1. Öffnen Sie **Gruppen** und klicken Sie auf **„Neue Gruppe“**.
2. Geben Sie bei **Name** einen Namen ein und verlassen Sie das Feld.
3. Klicken Sie die PCs an, die dazugehören. Grün heißt Mitglied.

**„Löschen“** fragt nicht nach und lässt sich nicht gezielt zurückholen.

![Gruppe mit zwei Mitgliedern](bilder/admin/pdf/03b-gruppe-empfang.png)

## 6 Geräte, Updates und Lizenz

### 6.1 Geräteliste

Unter **Geräte / Updates** stehen alle PCs mit Raum, Nutzer und Version.

1. Mit dem Schalter **„Aktiv“** nehmen Sie einen PC aus dem Betrieb: Er sendet und empfängt dann keine Alarme. Einen anderen Admin-PC schaltet man nur an diesem PC selbst.
2. **Power-Symbol:** markiert einen PC als deinstalliert. Er belegt weiter einen Lizenzplatz.
3. **X-Symbol:** löscht einen PC endgültig. Das lässt sich nicht zurücknehmen; soll er wieder mitmachen, HälpMi dort deinstallieren (gespeicherte Einstellungen mit entfernen) und neu installieren.

![Geräteliste](bilder/admin/pdf/04-geraete-updates-normal.png)

### 6.2 Stand des Updates je PC

Während einer Verteilung steht hinter der Version ein Symbol. Ein PC ohne Symbol braucht gerade nichts.

1. **Sanduhr:** wartet. Mit der Maus darauf zeigen, um den Grund zu sehen.
2. **Drehende Pfeile:** Ihr PC wird gerade aktualisiert.
3. **Warnzeichen:** hat nicht geklappt. Anklicken (Abschnitt 6.3).

![Liste während der Verteilung](bilder/admin/pdf/05a-verteilung-laeuft.png)

### 6.3 Update hat nicht geklappt

Das Fenster nennt die Ursache und was Sie tun können.

1. Klicken Sie auf das Warnzeichen.
2. Folgen Sie dem Hinweis im Fenster.

![Fenster „Update hat nicht geklappt“](bilder/admin/pdf/05c-verteilung-fehler-loesung.png)

### 6.4 Lizenz und Plätze

Jeder bekannte PC belegt einen Lizenzplatz, **auch der Admin-PC** und auch ein ausgeschalteter. Deaktivierte und gelöschte PCs belegen keinen. **Nutzen Sie den Admin-PC nur zum Verwalten**, schalten Sie „Aktiv“ in seiner eigenen Zeile aus: Dann belegt er keinen Platz, und das Dashboard bleibt nutzbar. Fehlt ein Platz, sendet und empfängt der betroffene User-PC keine Alarme.

1. Klicken Sie auf **„Lizenz einspielen“**.
2. Fügen Sie den Lizenzschlüssel ein und klicken Sie auf **„Einspielen“**.

![Lizenzkontingent überschritten](bilder/admin/pdf/10c-lizenzkontingent-geraeteliste.png)

### 6.5 Lizenz läuft ab

Ab 30 Tagen vorher erscheint ein orangefarbener Hinweis. Nach dem Ablauf laufen Alarme weiter, aber **Gruppen** und **Alarm-Profile** sind gesperrt.

1. Fordern Sie beim Installationspartner eine neue Lizenz an.
2. Spielen Sie sie wie in Abschnitt 6.4 ein.

![Hinweis zum Lizenzablauf](bilder/admin/pdf/10a-lizenz-laeuft-ab.png)

## 7 Update einlesen und verteilen

### 7.1 Update einlesen

Die Update-Dateien bekommen Sie von Ihrem Installationspartner.

1. Klicken Sie unter **Geräte / Updates** auf **„Update-Dateien einlesen“**.
2. Wählen Sie die Datei mit **„Auswählen“**.
3. Bestätigen Sie mit **„Update-Dateien einlesen“**.

![Fenster „Update einlesen“](bilder/admin/pdf/07b-update-einlesen-geprueft.png)

### 7.2 Update verteilen

Zuerst wird Ihr Admin-PC aktualisiert; er ist dabei etwa eine halbe Minute nicht alarmbereit. Sagen Sie den Kollegen vorher Bescheid.

1. Klicken Sie auf **„Alle aktualisieren“**.
2. Ist Ihr PC fertig, klicken Sie **noch einmal** auf „Alle aktualisieren“.
3. Die anderen PCs holen sich das Update dann selbst, nach und nach.

![Der eigene PC wird aktualisiert](bilder/admin/pdf/05d-eigener-pc-wird-aktualisiert.png)

### 7.3 PCs verifizieren

Verifizieren heißt: Sie prüfen, ob es wirklich Ihr PC ist. Der Alarm geht auch ohne, ein nicht verifizierter PC bekommt Updates aber erst zuletzt.

1. Klicken Sie beim PC auf **„Verifizieren …“**.
2. Öffnen Sie an diesem PC das HälpMi-Symbol, dann **„Gerät verifizieren“**.
3. Vergleichen Sie die Wörter. Stimmen sie genau, klicken Sie auf **„Bestätigen“**.

![Verifizieren am Admin-PC](bilder/admin/pdf/08b-verifizieren-beim-admin.png)

### 7.4 Änderungen nachsehen

Der Reiter **Änderungen** zeigt, was wann geändert wurde. Änderungen an Gruppen und Profilen sehen Sie nur, wenn sie an diesem Admin-PC gemacht wurden; die Liste kann Klarnamen enthalten.

1. Öffnen Sie den Reiter **„Änderungen“**.

![Liste der Änderungen](bilder/admin/pdf/06-aenderungen.png)

## 8 Alarm erhalten

Der Empfänger sieht Raum und Raumnummer groß, darunter den Text des Alarms. Von selbst schließt sich das Fenster eine Minute nach dem letzten Alarmsignal.

1. Klicken Sie auf **„Bin unterwegs“**.
2. **„Schließen“** geht, sobald genug Kollegen unterwegs sind oder der Sender den Alarm beendet hat.

![Alarmfenster, eine Person ist unterwegs](bilder/admin/pdf/09b-alarmfenster-eine-person-unterwegs.png)

## 9 Einstellungen am PC

### 9.1 Raum ändern

Den Raum ändern Sie am PC selbst, nicht im Dashboard. Unter **„Meine Alarme“** sehen Ihre Kollegen ihre Tastenkürzel.

1. Rechte Maustaste auf das HälpMi-Symbol, dann **„HälpMi konfigurieren“**.
2. Füllen Sie bei **Raum** Name und Nummer aus und verlassen Sie das Feld.
3. Bestätigen Sie den Hinweis mit **„Verstanden“**.

![Einstellungen am PC](bilder/admin/pdf/12-konfiguration-am-pc.png)

### 9.2 Kundennummer finden

Unter Ihrer Kundennummer führt Sie Ihr Installationspartner. Halten Sie sie bei Fragen bereit.

1. Rechte Maustaste auf das HälpMi-Symbol, dann **„Über HälpMi“**.

![Fenster „Über HälpMi“](bilder/admin/pdf/11-ueber-haelpmi.png)
