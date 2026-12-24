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

**Inhalt:** 1 Was ist HälpMi · 2 Admin-PC einrichten · 3 Dashboard und neue PCs · 4 Alarm-Profile · 5 Gruppen · 6 Geräte und Lizenz · 7 Updates · 8 Alarm erhalten · 9 Einstellungen am PC

## 1 Was ist HälpMi?

Mit HälpMi löst ein PC per Tastenkürzel einen Alarm aus, und die zugeordneten PCs zeigen ein rotes Fenster mit Ton. Die PCs sprechen direkt miteinander, ohne Server und ohne Internet.

**HälpMi ist kein Notrufsystem.** Es ersetzt weder den Notruf 110 oder 112 noch vorgeschriebene Melde- und Alarmwege.

![Alarmfenster beim Empfänger](bilder/admin/pdf/09a-alarm.png)

## 2 Admin-PC einrichten

Legen Sie bereit: Admin-Installer, sein Passwort, den Lizenzschlüssel und Administratorrechte für Windows. Installer und Lizenz bekommen Sie von Ihrem Installationspartner, also der Firma, von der Sie HälpMi haben. Ein **Admin-PC** ist ein PC, auf dem der Admin-Installer ausgeführt wurde; alle anderen sind User-PCs.

1. Führen Sie den Admin-Installer aus und geben Sie Raum und Raumnummer ein.
2. Klicken Sie mit der **rechten Maustaste** auf das HälpMi-Symbol neben der Uhr (eventuell erst auf den kleinen Pfeil).
3. Wählen Sie **„Dashboard öffnen“**. Das geht nur im Windows-Konto, das bei der Installation als Zugang festgelegt wurde.
4. Öffnen Sie **„Geräte / Updates“** und klicken Sie auf **„Lizenz einspielen“**.
5. Fügen Sie den Lizenzschlüssel ein (zum Beispiel aus der E-Mail kopiert) und klicken Sie auf **„Einspielen“**. Ohne gültige Lizenz senden und empfangen User-PCs keine Alarme.

![Menü des HälpMi-Symbols](bilder/admin/pdf/09d-menue.png)

## 3 Dashboard und neue PCs

Oben stehen der Knopf **„User-Installer exportieren“** und vier Reiter. Jede Änderung im Dashboard wird sofort gespeichert und verteilt; einen Speichern-Knopf gibt es nicht. So kommt ein neuer User-PC dazu:

1. Klicken Sie auf **„User-Installer exportieren“**. Die Datei liegt danach im Downloads-Ordner.
2. Starten Sie die Datei auf dem neuen PC. Windows fragt nach Administratorrechten und zeigt eventuell eine Warnung.
3. Geben Sie bei der Installation Raum und Raumnummer ein.
4. Der PC erscheint nach kurzer Zeit unter **„Geräte / Updates“**. Verifizieren Sie ihn (6.4).

Geben Sie die Datei nur an Personen im Haus weiter: Wer sie hat, kann einen PC anmelden.

![Knopf User-Installer exportieren und die vier Reiter](bilder/admin/pdf/01-kopf.png)

## 4 Alarm-Profile

### 4.1 Alarm anlegen

Ein Alarm-Profil ist ein Alarm mit Name, Tastenkürzel und Text. Es gibt kein voreingestelltes Tastenkürzel.

1. Öffnen Sie **„Alarm-Profile“** und klicken Sie auf das **Plus-Symbol**.
2. Füllen Sie **Name** und **Anzeigetext** aus. Klicken Sie ins Feld **Tastenkürzel** und drücken Sie die Tasten.
3. **Schwellwert:** So viele müssen „Bin unterwegs“ melden, damit sich das Alarmfenster schließen lässt. Nicht höher als die Zahl der Empfänger.

![Felder eines Alarm-Profils](bilder/admin/pdf/02a-felder.png)

### 4.2 Sender und Empfänger wählen

Der **Sender** löst aus, die **Empfänger** bekommen den Alarm. Die Spalte **Nutzer** zeigt einzelne PCs; eine blaue Zahl heißt, dass dieser Sender schon Empfänger hat.

1. Klicken Sie unter **Sender** einen PC, Raum oder eine Gruppe an.
2. Klicken Sie darunter die **Empfänger** an. Grün heißt zugeordnet. Wiederholen Sie das für jeden Sender, oder kopieren Sie mit **„Empfängerliste übertragen“** (ersetzt die Liste der gewählten Sender).
3. Lösen Sie den Alarm am Sender-PC mit dem Tastenkürzel zur Probe aus, nach Ansage an die Empfänger.
4. Passiert nichts, prüfen Sie Sender, Empfänger und Kürzel.

**Achtung bei „Rückgängig“:** Alle Gruppen und Profile werden wieder so wie vor Ihrer letzten Änderung am gewählten Eintrag. Spätere Änderungen, auch von anderen Admins, gehen verloren.

![Sender und Empfänger eines Alarms](bilder/admin/pdf/02a-zuordnung.png)

## 5 Gruppen

Eine Gruppe fasst PCs zusammen, damit Sie nicht jeden einzeln wählen müssen. Die Gruppe **„Alle“** ist immer da und enthält alle bekannten PCs.

1. Öffnen Sie **„Gruppen“** und klicken Sie unten links auf **„Neue Gruppe“**.
2. Geben Sie bei **Name** einen Namen ein und verlassen Sie das Feld.
3. Klicken Sie die PCs an, die dazugehören. Grün heißt Mitglied.

**„Löschen“** fragt nicht nach, und eine gelöschte Gruppe lässt sich mit „Rückgängig“ nicht zuverlässig zurückholen (Warnung in 4.2).

![Gruppe mit zwei Mitgliedern](bilder/admin/pdf/03b-gruppe.png)

## 6 Geräte und Lizenz

### 6.1 Geräteliste

Unter **„Geräte / Updates“** stehen alle PCs mit Raum, Nutzer und Version. Die **Notiz** sehen nur Sie an diesem Admin-PC.

1. Schalter **„Aktiv“** aus: Der PC sendet und empfängt keine Alarme. Einen anderen Admin-PC schaltet man nur an diesem PC selbst.
2. **Power-Symbol:** markiert einen PC als deinstalliert oder hebt das auf. Nötig nur, wenn er sich nicht selbst abgemeldet hat.
3. **X-Symbol:** löscht einen PC endgültig. Soll er wieder mitmachen, HälpMi dort deinstallieren (gespeicherte Einstellungen mit entfernen) und neu installieren.

![Geräteliste](bilder/admin/pdf/04-liste.png)

### 6.2 Lizenzplätze

Jeder bekannte PC belegt einen Platz, **auch der Admin-PC**, auch wenn er gerade ausgeschaltet oder als deinstalliert markiert ist. PCs mit Schalter „Aktiv“ auf Aus und gelöschte PCs belegen keinen. Ein User-PC ohne Platz trägt in der Liste **„LIZENZ ÜBERSCHRITTEN“** und sendet und empfängt keine Alarme.

1. Nutzen Sie den Admin-PC nur zum Verwalten? Schalten Sie **„Aktiv“** in seiner eigenen Zeile aus: Er belegt dann keinen Platz, das Dashboard bleibt nutzbar.
2. Sonst: einen Platz frei machen oder eine größere Lizenz einspielen (Abschnitt 2, Schritte 4 und 5).

![Geräteliste mit einem PC ohne Lizenzplatz](bilder/admin/pdf/10c-plaetze.png)

### 6.3 Lizenz läuft ab

Ab 30 Tagen vorher erscheint ein orangefarbener Hinweis. Nach dem Ablauf laufen Alarme weiter, aber **Gruppen** und **Alarm-Profile** sind gesperrt.

1. Fordern Sie beim Installationspartner eine neue Lizenz an.
2. Spielen Sie sie ein (Abschnitt 2, Schritte 4 und 5).

![Hinweis zum Lizenzablauf](bilder/admin/pdf/10a-ablauf.png)

### 6.4 PCs verifizieren

Beim Verifizieren prüfen Sie, ob es wirklich Ihr PC ist. Der Alarm geht auch ohne, ein nicht verifizierter PC bekommt Updates aber erst zuletzt.

1. Klicken Sie beim PC auf **„Verifizieren …“**.
2. Wählen Sie an diesem PC beim HälpMi-Symbol **„Gerät verifizieren“**.
3. Vergleichen Sie die Wörter. Nur wenn sie genau übereinstimmen, klicken Sie auf **„Bestätigen“**.

![Verifizieren am Admin-PC](bilder/admin/pdf/08b-verifizieren.png)

### 6.5 Änderungen nachsehen

Der Reiter **„Änderungen“** zeigt, was wann geändert wurde. Änderungen an Gruppen und Profilen sehen Sie nur, wenn sie an diesem Admin-PC gemacht wurden. Die Liste kann Klarnamen enthalten.

1. Öffnen Sie den Reiter **„Änderungen“**.

![Liste der Änderungen](bilder/admin/pdf/06-aenderungen.png)

## 7 Updates

### 7.1 Update einlesen

Die Update-Dateien bekommen Sie von Ihrem Installationspartner.

1. Klicken Sie unter **„Geräte / Updates“** auf **„Update-Dateien einlesen“**.
2. Wählen Sie mit **„Auswählen“** die Update-Datei (.exe oder .manifest).
3. Bestätigen Sie mit **„Update-Dateien einlesen“**.

![Fenster Update einlesen](bilder/admin/pdf/07b-einlesen.png)

### 7.2 Update verteilen

Zuerst wird Ihr Admin-PC aktualisiert; er ist dabei etwa eine halbe Minute nicht alarmbereit. Sagen Sie den Kollegen vorher Bescheid.

1. Klicken Sie auf **„Alle aktualisieren“**. Während Ihr PC aktualisiert wird, ist der Knopf blass.
2. Ist Ihr PC fertig, klicken Sie **noch einmal** darauf.
3. Die anderen PCs holen sich das Update dann selbst, nach und nach.

![Der eigene PC wird aktualisiert](bilder/admin/pdf/05d-eigener-pc.png)

### 7.3 Stand je PC

Während einer Verteilung steht hinter der Version ein Symbol: **Sanduhr** (wartet), **drehende Pfeile** (Ihr Admin-PC wird gerade aktualisiert) oder **Warnzeichen** (hat nicht geklappt). Ein PC ohne Symbol braucht gerade nichts.

1. Zeigen Sie mit der Maus auf eine Sanduhr, um den Grund zu sehen.
2. Klicken Sie auf ein Warnzeichen (7.4).

![Liste während der Verteilung](bilder/admin/pdf/05a-verteilung.png)

### 7.4 Update hat nicht geklappt

Das Fenster nennt die Ursache und was Sie tun können.

1. Klicken Sie auf das Warnzeichen.
2. Folgen Sie dem Hinweis im Fenster.

![Fenster Update hat nicht geklappt](bilder/admin/pdf/05c-fehler.png)

## 8 Alarm erhalten

Der Empfänger sieht Raum und Raumnummer groß, darunter den Text des Alarms. Das Signal wird höchstens 5 Minuten wiederholt; eine Minute nach dem letzten Signal schließt sich das Fenster von selbst.

1. Der Empfänger klickt auf **„Bin unterwegs“**.
2. **„Schließen“** geht, sobald genug Kollegen unterwegs sind oder der Alarm beim Sender beendet ist.

![Alarmfenster, eine Person ist unterwegs](bilder/admin/pdf/09b-alarm.png)

## 9 Einstellungen am PC

### 9.1 Raum ändern

Den Raum ändern Sie am PC selbst, nicht im Dashboard. Im selben Fenster stehen unter **„Meine Alarme“** die Tastenkürzel dieses PCs.

1. Rechte Maustaste auf das HälpMi-Symbol, dann **„HälpMi konfigurieren“**.
2. Füllen Sie bei **Raum** Name und Nummer aus und verlassen Sie das Feld.
3. Bestätigen Sie den Hinweis mit **„Verstanden“**.

![Einstellungen am PC](bilder/admin/pdf/12-einstellungen.png)

### 9.2 Kundennummer und Ansprechpartner

Unter Ihrer Kundennummer führt Sie Ihr Installationspartner. Halten Sie sie bei Fragen bereit.

1. Rechte Maustaste auf das HälpMi-Symbol, dann **„Über HälpMi“**.

Installationspartner: ______________________  Telefon: ______________________

![Fenster Über HälpMi](bilder/admin/pdf/11-ueber.png)
