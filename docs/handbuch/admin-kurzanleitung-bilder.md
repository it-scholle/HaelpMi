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

**Inhalt:** 1 Was ist HälpMi · 2 Admin-PC einrichten · 3 Dashboard und neue PCs · 4 Alarm-Profile · 5 Gruppen · 6 Geräte und Lizenz · 7 Updates · 8 Alarm auslösen und erhalten · 9 Einstellungen am PC

## 1 Was ist HälpMi?

![Alarmfenster beim Empfänger](bilder/admin/pdf/09a-alarm.png)

Mit HälpMi löst ein PC per Tastenkürzel einen Alarm aus, und die zugeordneten PCs zeigen ein rotes Fenster mit Ton. Die PCs sprechen direkt miteinander, ohne Server und ohne Internet.

**HälpMi ist kein Notrufsystem.** Es ersetzt weder den Notruf 110 oder 112 noch vorgeschriebene Melde- und Alarmwege.

Ein **Admin-PC** ist ein PC, auf dem der Admin-Installer ausgeführt wurde; alle anderen sind **User-PCs**. Ihr **Installationspartner** ist die Firma, von der Sie HälpMi haben.

## 2 Admin-PC einrichten

### 2.1 Admin-Installer ausführen

Legen Sie bereit: Admin-Installer, sein Passwort, den Lizenzschlüssel und Administratorrechte für Windows. Datei und Passwort bekommen Sie getrennt voneinander.

1. Starten Sie den Admin-Installer.
2. **Windows-Warnung:** „Der Computer wurde durch Windows geschützt“ ist zu erwarten, weil HälpMi noch keine Windows-Codesignatur trägt. Klicken Sie nur dann auf **„Weitere Informationen“ → „Trotzdem ausführen“**, wenn die Datei auf dem vereinbarten Weg von Ihrem Installationspartner kommt. Sonst rufen Sie dort an.
3. Bestätigen Sie die Abfrage nach Administratorrechten (Herausgeber „Unbekannt“) mit **„Ja“** und geben Sie das **Passwort** ein.
4. Prüfen Sie auf der Seite **„Zugang zum Dashboard“** das Windows-Konto (Domäne\\Name). **Nur dieses Konto** kann auf dem PC das Dashboard öffnen.
5. Geben Sie Raum und Raumnummer ein.

Wer Datei und Passwort hat, kann einen PC zum Admin-PC machen. Bewahren Sie beides getrennt auf.

### 2.2 Dashboard öffnen und Lizenz einspielen

![Menü des HälpMi-Symbols](bilder/admin/pdf/09d-menue.png)

1. Klicken Sie mit der **rechten Maustaste** auf das HälpMi-Symbol neben der Uhr (eventuell erst auf den kleinen Pfeil).
2. Wählen Sie **„Dashboard öffnen“**.
3. Öffnen Sie **„Geräte / Updates“** und klicken Sie auf **„Lizenz einspielen“**.
4. Fügen Sie den Lizenzschlüssel ein (zum Beispiel aus der E-Mail kopiert) und klicken Sie auf **„Einspielen“**.

Ohne gültige Lizenz senden und empfangen User-PCs keine Alarme.

## 3 Dashboard und neue PCs

### 3.1 Neuen PC hinzufügen

![Knopf User-Installer exportieren und die vier Reiter](bilder/admin/pdf/01-kopf.png)

Oben stehen der Knopf **„User-Installer exportieren“** und vier Reiter. Jede Änderung wird sofort gespeichert und verteilt; einen Speichern-Knopf gibt es nicht.

1. Klicken Sie auf **„User-Installer exportieren“**. Die Datei liegt danach im Downloads-Ordner.
2. Starten Sie die Datei auf dem neuen PC. Windows warnt wie beim Admin-Installer (2.1) und fragt nach Administratorrechten.
3. Geben Sie bei der Installation Raum und Raumnummer ein.
4. Der PC erscheint nach kurzer Zeit unter **„Geräte / Updates“**. Verifizieren Sie ihn (6.4).

Geben Sie die Datei nur an Personen im Haus weiter: Wer sie hat, kann einen PC anmelden.

### 3.2 Der neue PC erscheint nicht

1. Ist der PC an, jemand angemeldet und das HälpMi-Symbol neben der Uhr zu sehen?
2. Ist er mit dem **Netzwerk des Hauses** verbunden? Die PCs finden sich nur im selben Netzabschnitt (Subnetz bzw. VLAN). Fragen Sie dazu Ihre IT.
3. **Firewall:** Stand am Ende der Installation ein Hinweis zur Windows-Firewall, lässt die IT die Dienste „Windows-Firewall“ und „Basisfiltermodul“ prüfen und führt den Installer erneut aus.
4. Verwaltet Ihre IT die Firewall zentral, muss sie dort `HaelpMi.Agent.exe` freigeben (auf Admin-PCs auch `HaelpMi.Config.exe`).

## 4 Alarm-Profile

### 4.1 Alarm anlegen

![Felder eines Alarm-Profils](bilder/admin/pdf/02a-felder.png)

Ein Alarm-Profil ist ein Alarm mit Name, Tastenkürzel und Text. Es gibt kein voreingestelltes Tastenkürzel.

1. Öffnen Sie **„Alarm-Profile“** und klicken Sie auf das **Plus-Symbol**.
2. Füllen Sie **Name** und **Anzeigetext** aus. Klicken Sie ins Feld **Tastenkürzel** und drücken Sie die Tasten.
3. **Schwellwert:** So viele müssen „Bin unterwegs“ melden, damit sich das Alarmfenster schließen lässt. Nicht höher als die Zahl der Empfänger.

Mit dem **Minus-Symbol** löschen Sie das ausgewählte Profil. HälpMi fragt vorher nach; Standard ist **„Abbrechen“**. Gelöscht lässt es sich nicht zurückholen.

### 4.2 Sender und Empfänger wählen

![Sender und Empfänger eines Alarms](bilder/admin/pdf/02a-zuordnung.png)

Der **Sender** löst aus, die **Empfänger** bekommen den Alarm. Die Spalte **Nutzer** zeigt einzelne PCs; eine blaue Zahl heißt, dass dieser Sender schon Empfänger hat.

1. Klicken Sie unter **Sender** einen PC, Raum oder eine Gruppe an.
2. Klicken Sie darunter die **Empfänger** an. Grün heißt zugeordnet.
3. Wiederholen Sie das für jeden Sender, oder kopieren Sie mit **„Empfängerliste übertragen“** (ersetzt die Liste der gewählten Sender).
4. Lösen Sie den Alarm am Sender-PC zur Probe aus, nach Ansage an die Empfänger.

### 4.3 Rückgängig

**„Rückgängig“** nimmt die letzte Änderung an der **ausgewählten** Gruppe oder dem ausgewählten Profil zurück. Alle anderen bleiben, wie sie sind.

- Noch einmal klicken geht einen Schritt weiter zurück. Beim Schritt, mit dem die Gruppe oder das Profil angelegt wurde, wird sie bzw. es **ohne Rückfrage entfernt**.
- Der Eintrag wird als Ganzes auf den früheren Stand gesetzt, auch wenn inzwischen ein anderer Admin daran gearbeitet hat.
- Zurücknehmen lässt sich nur, was an diesem Admin-PC geändert wurde.

## 5 Gruppen

![Gruppe mit zwei Mitgliedern](bilder/admin/pdf/03b-gruppe.png)

Eine Gruppe fasst PCs zusammen, damit Sie nicht jeden einzeln wählen müssen. Die Gruppe **„Alle“** ist immer da und enthält alle bekannten PCs.

1. Öffnen Sie **„Gruppen“** und klicken Sie unten links auf **„Neue Gruppe“**.
2. Geben Sie bei **Name** einen Namen ein und verlassen Sie das Feld.
3. Klicken Sie die PCs an, die dazugehören. Grün heißt Mitglied.

**„Löschen“** fragt nach; Standard ist **„Abbrechen“**. Eine gelöschte Gruppe lässt sich nicht zurückholen. Prüfen Sie danach die Alarm-Profile, in denen sie Sender oder Empfänger war.

## 6 Geräte und Lizenz

### 6.1 Geräteliste

![Geräteliste](bilder/admin/pdf/04-liste.png)

Unter **„Geräte / Updates“** stehen alle PCs mit Raum, Nutzer und Version. Die **Notiz** sehen nur Sie an diesem Admin-PC.

1. Schalter **„Aktiv“** aus: Der PC sendet und empfängt keine Alarme. Einen anderen Admin-PC schaltet man nur an diesem PC selbst.
2. **Power-Symbol:** markiert einen PC als deinstalliert oder hebt das auf.
3. **X-Symbol:** löscht einen PC. HälpMi fragt nach (**„Endgültig löschen“**, Standard ist „Abbrechen“). Danach gibt es kein Zurück: Soll er wieder mitmachen, HälpMi dort deinstallieren (gespeicherte Einstellungen mit entfernen) und neu installieren.

Das Schild **„NEU“** steht an neu gefundenen, noch nicht verifizierten PCs.

### 6.2 Lizenzplätze

![Geräteliste mit einem PC ohne Lizenzplatz](bilder/admin/pdf/10c-plaetze.png)

Jeder bekannte PC belegt einen Platz, **auch der Admin-PC**, auch ausgeschaltet oder als deinstalliert markiert. PCs mit „Aktiv“ auf Aus und gelöschte PCs belegen keinen.

Hat ein User-PC keinen Platz, erscheint oben ein roter Hinweis: Dieser PC kann weder alarmieren noch Alarme empfangen. Der Hinweis hat den Knopf **„Lizenz einspielen“**.

1. Nutzen Sie den Admin-PC nur zum Verwalten? Schalten Sie in seiner Zeile **„Aktiv“** aus: Er belegt dann keinen Platz, das Dashboard bleibt nutzbar.
2. Sonst: einen Platz frei machen oder eine größere Lizenz einspielen.

### 6.3 Lizenz läuft ab

![Hinweis zum Lizenzablauf](bilder/admin/pdf/10a-ablauf.png)

Ab 30 Tagen vorher erscheint ein orangefarbener Hinweis. Nach dem Ablauf laufen Alarme weiter, aber **Gruppen** und **Alarm-Profile** sind gesperrt. Fordern Sie beim Installationspartner eine neue Lizenz an und spielen Sie sie ein (2.2).

### 6.4 PCs verifizieren

![Verifizieren am Admin-PC](bilder/admin/pdf/08b-verifizieren.png)

Beim Verifizieren prüfen Sie, ob es wirklich Ihr PC ist. Der Alarm geht auch ohne, ein nicht verifizierter PC bekommt Updates aber erst zuletzt.

1. Klicken Sie beim PC auf **„Verifizieren …“**.
2. Wählen Sie an diesem PC beim HälpMi-Symbol **„Gerät verifizieren“**.
3. Vergleichen Sie die Wörter. Nur wenn sie genau übereinstimmen, klicken Sie auf **„Bestätigen“**.

### 6.5 Änderungen nachsehen

![Liste der Änderungen](bilder/admin/pdf/06-aenderungen.png)

Der Reiter **„Änderungen“** zeigt, was wann geändert wurde. Änderungen an Gruppen und Profilen sehen Sie nur, wenn sie an diesem Admin-PC gemacht wurden. Die Liste kann Klarnamen enthalten.

## 7 Updates

### 7.1 Update einlesen

![Fenster Update einlesen](bilder/admin/pdf/07b-einlesen.png)

Die Update-Dateien bekommen Sie von Ihrem Installationspartner.

1. Klicken Sie unter **„Geräte / Updates“** auf **„Update-Dateien einlesen“**.
2. Wählen Sie mit **„Auswählen“** die Update-Datei.
3. Bestätigen Sie mit **„Update-Dateien einlesen“**.

### 7.2 Update verteilen

![Der eigene PC wird aktualisiert](bilder/admin/pdf/05d-eigener-pc.png)

Zuerst wird Ihr Admin-PC aktualisiert; er ist dabei etwa eine halbe Minute nicht alarmbereit. Sagen Sie den Kollegen vorher Bescheid.

1. Klicken Sie auf **„Alle aktualisieren“**.
2. Ist Ihr PC fertig, klicken Sie **noch einmal** darauf.
3. Die anderen PCs holen sich das Update dann selbst, nach und nach.

### 7.3 Stand je PC

![Liste während der Verteilung](bilder/admin/pdf/05a-verteilung.png)

Hinter der Version steht während einer Verteilung ein Symbol. Ein PC ohne Symbol braucht gerade nichts.

- **Sanduhr:** wartet. Der Grund erscheint, wenn Sie mit der Maus darauf zeigen.
- **Drehende Pfeile:** Der PC wird gerade aktualisiert. PCs mit älterer Version zeigen bis zum Ende die Sanduhr.
- **Rotes Warnzeichen:** hat nicht geklappt, oder seit über 5 Minuten keine Rückmeldung.

Bei Fehlschlägen nennt der Kasten über der Liste die Zahl, zum Beispiel **„1 PC fehlgeschlagen“**.

### 7.4 Update hat nicht geklappt

![Fenster Update hat nicht geklappt](bilder/admin/pdf/05c-fehler.png)

Der alte Zustand ist dann wieder da.

1. Klicken Sie auf das rote Warnzeichen.
2. Folgen Sie dem Hinweis im Fenster oder wenden Sie sich an Ihre IT.

Der PC bekommt erst das **nächste** Update. Ein Neustart ändert daran nichts.

Bei **„keine Rückmeldung“** prüfen Sie, ob der PC eingeschaltet und im Netz ist. Vielleicht ist er schon fertig.

*Das Bild zeigt eine ältere Fassung des Fensters. Der Text ist jetzt kürzer und verlangt keinen Neustart.*

## 8 Alarm auslösen und erhalten

### 8.1 Beim Sender

Drücken Sie das Tastenkürzel. Unten rechts erscheint ein Fenster mit **„Alarm wird gesendet...“**, **„Empfangen: x von y“** und unter **„Auf dem Weg:“** den Kollegen, die kommen.

- **„Abbrechen“** beendet den Alarm; das Fenster verschwindet sofort.
- Das kleine **X** schließt nur die Anzeige. **Der Alarm läuft weiter.**
- Ohne Abbrechen endet der Alarm, sobald so viele unterwegs sind wie der Schwellwert verlangt, spätestens nach 5 Minuten. Dann steht dort **„Alarm beendet“**.
- Steht dort **„Kein Empfänger eingestellt!“**, richten Sie Empfänger ein (4.2).

### 8.2 Beim Empfänger

![Alarmfenster, eine Person ist unterwegs](bilder/admin/pdf/09b-alarm.png)

Der Empfänger sieht Raum und Raumnummer groß, darunter den Text des Alarms. Das Signal wird höchstens 5 Minuten wiederholt; eine Minute nach dem letzten Signal schließt sich das Fenster von selbst.

1. Der Empfänger klickt auf **„Bin unterwegs“**.
2. **„Schließen“** geht, sobald genug Kollegen unterwegs sind oder der Alarm beim Sender beendet ist.

## 9 Einstellungen am PC

### 9.1 Raum ändern

![Einstellungen am PC](bilder/admin/pdf/12-einstellungen.png)

Den Raum ändern Sie am PC selbst, nicht im Dashboard. Unter **„Meine Alarme“** stehen die Tastenkürzel dieses PCs.

1. Rechte Maustaste auf das HälpMi-Symbol, dann **„HälpMi konfigurieren“**.
2. Füllen Sie bei **Raum** Name und Nummer aus und verlassen Sie das Feld.
3. Bestätigen Sie den Hinweis mit **„Verstanden“**.

### 9.2 Kundennummer und Ansprechpartner

![Fenster Über HälpMi](bilder/admin/pdf/11-ueber.png)

Unter Ihrer Kundennummer führt Sie Ihr Installationspartner. Halten Sie sie bei Fragen bereit: rechte Maustaste auf das HälpMi-Symbol, dann **„Über HälpMi“**.

Installationspartner: ______________________

Telefon: ______________________
