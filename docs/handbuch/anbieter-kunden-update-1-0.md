---
id: anbieter-kunden-update-1-0
titel: Kunden von 0.46.1 auf 1.0 bringen (Checkliste für den Anbieter)
kapitel: Installation
reihenfolge: 12
zielgruppe: entwickler
ab_version: 1.0.0
schlagworte: [anbieter, kunde, checkliste, umstellen, 0.46.1, install-creator, rückweg]
siehe_auch: [admin-migration-1-0, admin-installer-passwort, admin-updates, entwickler-kundendaten-vaultwarden]
---

# Kunden von 0.46.1 auf 1.0 bringen

Für Sie als Anbieter. Sie arbeiten die Punkte der Reihe nach ab. Die Umstellung ist kein Update aus dem Dashboard: An jedem PC wird einmal von Hand das neue Setup gestartet.

HälpMi ist kein Notrufsystem. Es ersetzt weder 110 oder 112 noch vorgeschriebene Melde- und Alarmwege.

## Stopp: erst prüfen, ob es schon losgehen darf

Stand beim Schreiben (27.12.2026): 1.0.0 gibt es noch nicht. Der Entwicklungsstand ist 0.48.78. Die wichtige Korrektur 0.48.80 ist noch nicht übernommen.

1. Nicht mit 0.48.78 zum Kunden gehen. Damit kann ein einzelner Admin-PC bei „Stand wird abgeglichen“ hängen und keine späteren Updates einspielen. Außerdem springt kein zweiter Admin-PC ein.
2. Erst bauen, wenn die Projektleitung bestätigt: Die Korrektur ist übernommen, die Version ist 1.0.0 (mindestens 0.48.80), der Testlauf auf genau diesem Stand ist grün.
3. Das Ausliefern an den Kunden geben Sie selbst frei.

## 0) Vorher, noch ohne etwas zu ändern

Reihenfolge: zuerst ein Vorbesuch oder eine Fernabfrage beim Kunden, dann der Bau-PC, dann der Umstellungstermin.

### 0 A) Beim Kunden aufschreiben oder fotografieren

Wer: Sie mit der Person, die beim Kunden das Dashboard öffnet.

1. Jeder PC: Name, Raum, Raumnummer, Admin-PC oder User-PC. Admin-PC ist, wo in der Datei C:\Program Files\HaelpMi\deployment.json `"Role": 1` steht. Nicht allein nach dem Menü des HälpMi-Symbols gehen: „Dashboard öffnen“ sieht nur das Windows-Konto, das HälpMi installiert hat.
2. Version je PC: C:\Program Files\HaelpMi\HaelpMi.Agent.exe, Rechtsklick, Eigenschaften, Details. Erwartet: 0.46.1. Liegt HälpMi in einem anderen Ordner, bricht das neue Setup mit einer Anleitung ab.
3. Auf einem PC die Datei C:\Program Files\HaelpMi\deployment.json mit dem Editor öffnen und CustomerGroupId und CustomerNumber notieren. Damit prüfen Sie in Schritt 1, dass Sie für den richtigen Kunden bauen.
4. Im Dashboard: alle Gruppen und alle Alarm-Profile mit Name, Tastenkürzel, Sender, Empfängern, Schwellwert und Text.
5. Im Dashboard: Lizenz (Paket, freie Plätze, Ablaufdatum) nur notieren. Jeder Admin-PC belegt auch einen Platz. Ist sie abgelaufen oder knapp, erstellen Sie die neue erst in Schritt 0 B Punkt 7.
6. Im Dashboard „User-Installer exportieren“. Die Datei im Downloads-Ordner sofort in HaelpMi-User-Setup-0.46.1.exe umbenennen und auf den USB-Stick legen. Das neue User-Setup aus Schritt 3 heißt sonst genauso. Das ist Ihr User-Setup für den Rückweg.
7. Auf jedem Admin-PC die Daten sichern (PowerShell, eine Zeile, Ziel ist der USB-Stick E:): `Copy-Item -Recurse C:\ProgramData\HaelpMi E:\HaelpMi-Sicherung-$env:COMPUTERNAME`
   Erfolg: Im neuen Ordner auf dem Stick liegt shared-config.json. Bei einer Wiederholung vorher den alten Ordner umbenennen.
8. Mit dem Kunden Abschnitt 9 (Einschränkungen) besprechen.

### 0 B) Am Bau-PC

1. Vorhanden sein müssen: das HälpMi-Repo, .NET SDK 10, Bitwarden-CLI, Internet, Zugang zu Ihrem Vaultwarden, verschlüsseltes Laufwerk (BitLocker). Inno Setup lädt der Creator bei Bedarf selbst.
2. In Vaultwarden muss eine aktuelle Sicherung da sein, Datenbank und Ordner attachments.
3. Für den Rückweg: das alte Admin-Setup 0.46.1 dieses Kunden und sein Passwort heraussuchen. Das Passwort haben Sie damals beim Bauen vergeben. Fehlt eines davon, gibt es für Admin-PCs keinen Rückweg. Dann nur umstellen, wenn der Kunde das weiß und zustimmt.
4. Den Stand holen. PowerShell im Repo-Ordner. Jede Zeile einzeln eingeben, bei einer Fehlermeldung von git stoppen:
   `git checkout develop`
   `git pull`
   `git rev-parse --short HEAD`
   Die letzte Ausgabe muss zu dem Stand passen, den die Projektleitung mit der Freigabe nennt. Nennt sie einen anderen Zweig oder eine Marke, nehmen Sie diese.
5. Den Creator starten: tools\InstallCreator\Start.cmd doppelklicken, bei Vaultwarden anmelden.
6. Reiter „Lizenzen“: Steht der Kunde mit seiner Kundennummer in der Liste? Notieren Sie den Kundennamen genau so. Wenn er fehlt: nicht bauen. Zuerst Reiter „Kundendaten“, „Alte Daten übernehmen …“ (Anleitung: docs\handbuch\entwickler-kundendaten-vaultwarden.md). Sonst entsteht unbemerkt ein neuer Kunde, und die neuen Setups passen nicht zu den PCs.
7. Nur falls nötig und erst jetzt: Reiter „Lizenzen“, für diesen Kunden die neue Lizenz erstellen und den Schlüssel kopieren. Beim Termin im Dashboard über „Lizenz einspielen“ einfügen.

### 0 C) Termin

1. Eine ruhige Zeit ohne Publikumsdruck wählen. Während ein PC installiert wird, ist er nicht alarmbereit.
2. Die Person, deren Windows-Konto das Dashboard öffnet, muss dabei sein.
3. Den Mitarbeitern sagen: Es läuft eine Umstellung, bitte im Ernstfall laut rufen oder telefonieren. Vor jedem PC prüfen, dass gerade kein Alarm läuft.
4. Klären, wer beim Kunden an jedem PC Administratorrechte hat.
5. Zeit: Das Bauen dauert laut Handtest-Checkliste etwa 30 bis 60 Minuten. Für die Arbeit je PC beim Kunden gibt es keine gemessene Zahl.

## 1) Setups für den Kunden bauen

Wer: Sie. Wo: Bau-PC, Install-Creator.

1. Reiter „Update-Paket“ öffnen und nur nachsehen: Im Feld „Version“ steht die Version, die gebaut wird. Es muss die freigegebene sein. Wenn nicht, stoppen.
2. Reiter „Installer erstellen“: das Häkchen „Test-Installer“ entfernen (es ist voreingestellt gesetzt).
3. Kundenname genau wie im Reiter „Lizenzen“ eintragen. Die vorgeschlagene Kundennummer durch die Nummer des Kunden ersetzen.
4. „Admin-Installer erstellen“ klicken. Kommt eine Rückfrage zu alten Kundendaten, die noch nicht in Vaultwarden sind, oder zu mehreren Kundenkreisen: „Nein“, Schritt 0 B Punkt 6 prüfen und im Zweifel die Projektleitung fragen.
5. Im Protokoll rechts prüfen: „Kunden-Gruppen-ID“ ist genau die notierte CustomerGroupId. Dort steht auch „Bestehendes Lizenz-Schlüsselpaar wird wiederverwendet“. „Neue Kundenwurzel“ ist beim ersten Bau normal. Steht dort „Neues Lizenz-Schlüsselpaar erzeugt“ oder eine andere ID: diese Datei nicht verwenden, Projektleitung fragen.
6. Sofort das Passwort unten links kopieren und im Passwort-Manager ablegen. Es wird nirgends gespeichert. Verloren heißt: neu bauen.

Erfolg: Meldung „Admin-Installer erstellt“. Die Datei heißt HaelpMi-Setup-Admin-1.0.0.exe (mit Ihrer Version) und liegt im Repo unter installer\Output.

Gut zu wissen:

1. Es gibt nur diese eine Datei. Das User-Setup steckt darin und wird in Schritt 3 im Dashboard exportiert.
2. Eine Passwortdatei erzeugt der Creator nicht. Sie brauchen sie nur für eine stille Installation per Softwareverteilung (Seite „Admin-Installer mit Passwort“).
3. Die Lizenz steckt nicht im Setup. Die vorhandene Lizenz bleibt auf den PCs.
4. Prüfsumme merken (PowerShell im Repo-Ordner, eine Zeile): `Get-FileHash -Algorithm SHA256 .\installer\Output\HaelpMi-Setup-Admin-1.0.0.exe`
5. Zum Kunden per USB-Stick oder Netzlaufwerk. Passwort immer getrennt davon.
6. Auf dem Kunden-PC vergleichen (Stick ist hier E:): `Get-FileHash -Algorithm SHA256 E:\HaelpMi-Setup-Admin-1.0.0.exe`

Wenn es nicht klappt: Die Ursache steht im Protokoll. Vaultwarden nicht erreichbar: Netz und VPN prüfen, Creator neu starten.

## 2) Admin-PCs zuerst

Wer: Sie, mit Administratorrechten am PC. Wo: jeder Admin-PC, einer nach dem anderen.

Warum zuerst: PCs mit 1.0 nehmen keine Einstellungen von 0.46.1 mehr an. Alarme gehen während der Umstellung in alle Richtungen, auch zwischen 0.46.1 und 1.0. Sie dürfen also zwischendurch abbrechen.

1. Dashboard schließen. HälpMi nicht vorher deinstallieren.
2. HaelpMi-Setup-Admin starten. Windows warnt, weil die Datei nicht signiert ist: „Weitere Informationen“, „Trotzdem ausführen“, „Ja“.
3. Passwort eingeben.
4. Seite „Zugang zum Dashboard“: Hier muss das Windows-Konto der Person stehen, die HälpMi verwaltet (Domäne\Name). Nur dieses Konto öffnet danach das Dashboard. Nicht Ihr eigenes Konto stehen lassen.
5. Nach Raum wird nicht gefragt. Zu Ende installieren. Einen Hinweis zur Firewall auf der letzten Seite notieren.

Erfolg:

1. Die Version ist jetzt die neue (wie in Schritt 0 prüfen).
2. Das HälpMi-Symbol ist unten rechts da. Sonst ab- und wieder anmelden.
3. Im Konto aus der Seite „Zugang zum Dashboard“: Rechtsklick auf das Symbol, „Dashboard öffnen“. Gruppen, Alarm-Profile, Räume, Geräte und Lizenz stimmen mit Ihren Notizen.

Übernommen werden Geräte-ID, Raum, Einstellungen, Geräteliste, Gruppen, Profile und Lizenz. Eine Rückfrage zu den vorhandenen Einstellungen gibt es nicht: Beim ersten Speichern im Dashboard unterschreibt der Admin-PC sie still und vermerkt das im Reiter „Änderungen“.

Wenn es nicht klappt:

1. „Dashboard öffnen“ fehlt: falsches Konto. Admin-Setup erneut starten und das Konto ändern.
2. „Eine neuere Version ist bereits installiert“: Sie haben eine ältere Datei erwischt. Version prüfen.
3. Passwort wird nicht angenommen: falsche Datei zu diesem Passwort. Neu bauen.
4. Sonst: Setup noch einmal starten (Reparatur). Das Protokoll liegt im Temp-Ordner (%TEMP%) des Kontos, mit dem installiert wurde; der Dateiname beginnt mit „Setup Log“.
5. Meldung zum Update-Dienst: Alarme gehen, spätere Updates nicht. PC neu starten, Setup noch einmal starten.

Achtung: Das User-Setup auf einem Admin-PC macht ihn zum User-PC.

## 3) User-PCs

Wer: Sie oder die IT des Kunden. Wo: jeder User-PC, von Hand. Über die Update-Verteilung geht das beim ersten Mal nicht.

1. Am Admin-PC im Dashboard oben „User-Installer exportieren“ klicken. Die Datei HaelpMi-User-Setup.exe liegt im Downloads-Ordner.
2. Auf den PC bringen (USB-Stick oder Netzlaufwerk) und starten. Gleiche Windows-Warnung wie oben. Kein Passwort.
3. Die Datei nicht liegen lassen: Wer sie hat, kann einen PC anmelden.

Erfolg: neue Version (wie in Schritt 0 prüfen), HälpMi-Symbol ist da, keine Frage nach dem Raum.

Wenn es nicht klappt: PC neu starten, Setup noch einmal. Ein PC, der heute nicht dran kommt, bleibt auf 0.46.1 und bekommt weiter Alarme. Aufschreiben und nachholen.

## 4) PCs verifizieren

Wer: zu zweit, eine Person am Admin-PC, eine am anderen PC (Telefon reicht). Wo: Admin-PC, Reiter „Geräte / Updates“, und am jeweiligen PC.

1. Bei jedem PC in der Spalte „Verifiziert“ auf „verifizieren …“ klicken, auch beim zweiten Admin-PC.
2. Am anderen PC: HälpMi-Symbol, „Gerät verifizieren“. Die Wörter dort mit denen im Dashboard vergleichen. Genau gleich: im Dashboard „Bestätigen“. Sonst „Schließen“.
3. „Alle angezeigten verifizieren“ geht mit bis zu 5 offenen PCs in einem Fenster. Auch dabei vergleichen Sie die Wörter jedes PCs.
4. Danach einmal alle Admin-PCs gleichzeitig eingeschaltet lassen und an jedem das Dashboard öffnen. Erst dann kann einer für den anderen beim Update einspringen.

Erfolg: Jeder PC ist verifiziert.

Wenn es nicht klappt: PC an? Jemand angemeldet? Selbes Netz? Die Alarme gehen auch ohne Verifizieren, der PC bekommt aber spätere Updates zuletzt. Bleibt ein zweiter Admin-PC „noch nicht verifiziert“: melden, und bei Updates den freigebenden Admin-PC anlassen.

## 5) Testalarm und Selbsttest

Wer: Sie, mit den Mitarbeitern. Vorher Bescheid sagen.

1. Jedes Alarm-Profil einmal an einem Sender-PC mit seinem Tastenkürzel auslösen. Das Kürzel steht im Dashboard im Profil, am PC unter „HälpMi konfigurieren“, „Meine Alarme“.
2. Erfolg: Bei jedem Empfänger rotes Fenster und Ton. Nach „Bin unterwegs“ sieht der Sender die Rückmeldung.
3. Auf jedem PC zusätzlich den Selbsttest: HälpMi-Symbol, „HälpMi konfigurieren“, „Selbsttest“. Er prüft nur Fenster und Ton dieses PCs, nicht die Empfänger.
4. Zum Schluss Gruppen, Profile, Räume und Lizenz noch einmal mit den Notizen vergleichen.

Wenn es nicht klappt:

1. Nichts passiert beim Kürzel: Ist der PC in diesem Profil Sender mit Empfängern?
2. „Kein Empfänger eingestellt!“: Empfänger im Profil prüfen.
3. Ein Empfänger bekommt nichts: an, angemeldet, entsperrt, selbes Netz? Firewall-Hinweis beim Setup gehabt? Setup als Reparatur erneut starten.
4. „Keine gültige Lizenz“ oder „Lizenz ausgeschöpft“: Lizenz im Dashboard über „Lizenz einspielen“.

## 6) Ein PC aktualisiert nicht

Bei dieser Umstellung: Schritt 2 oder 3 am PC wiederholen. Die folgenden Punkte brauchen Sie heute nicht, sie gelten für spätere Updates aus dem Dashboard.

1. Mit der Maus auf das Symbol hinter der Version zeigen. Der Text sagt, worauf der PC wartet.
2. Sanduhr: PC einschalten und anmelden. Ein verifizierter Admin-PC muss an und angemeldet sein. Läuft ein Alarm, beginnt es danach.
3. Passiert nichts: am PC ab- und wieder anmelden oder neu starten.
4. Ist der freigebende Admin-PC aus und kein anderer springt ein: ihn einschalten. Geht das nicht, am anderen Admin-PC „Verteilung anhalten“, dann „Alle aktualisieren“. Diese Umgehung ist nur aus dem Programm abgeleitet, nicht erprobt. Der Neustart der Verteilung kann etwa 15 Minuten plus eine halbe Minute je PC dauern.
5. Rotes Warnzeichen: anklicken und dem Lösungsweg folgen. In der Regel ist der alte Stand wieder da (Ausnahme: Punkt 6). Dasselbe Update versucht der PC nicht noch einmal, er braucht ein Update mit höherer Version.
6. Steht unter „Technische Details“ ein Fehlercode mit RueckwegGescheitert, oder meldet der PC „Der alte Stand ließ sich nicht sicher wiederherstellen“: an dem PC das Setup erneut ausführen (Reparatur). Das gilt auch, wenn das Dashboard „Der alte Stand ist wieder da“ anzeigt.

## 7) Rückweg auf 0.46.1

Nur wenn 1.0 beim Kunden nicht brauchbar ist. Das alte Setup läuft nicht über 1.0. Der Rückweg wurde in den vorliegenden Tests nicht erprobt.

Wie viele PCs müssen zurück:

1. Nur ein User-PC macht Probleme: Er darf allein zurück. Die Alarme gehen auch gemischt.
2. Ein Admin-PC muss zurück: dann alle PCs zurück, Admin-PCs zuerst. Sonst nehmen die übrigen 1.0-PCs keine Änderungen mehr von ihm an.

So geht es je PC:

1. HälpMi deinstallieren (Windows-Einstellungen, Apps). Die Frage, ob auch Einstellungen und Geräteliste entfernt werden sollen, mit „Nein“ beantworten. Niemals still deinstallieren, dann ist alles weg.
2. Das alte Setup 0.46.1 ausführen: auf Admin-PCs das Admin-Setup mit dem alten Passwort, auf User-PCs HaelpMi-User-Setup-0.46.1.exe.
3. Am Admin-PC Gruppen, Profile und Lizenz mit den Notizen vergleichen. Stimmen Gruppen oder Profile nicht, im Dashboard von Hand richtigstellen; die Sicherung dient dabei nur zum Nachschlagen. Die alte shared-config.json nicht zurückkopieren: Sie trägt eine ältere Versionsnummer, die anderen PCs würden sie und spätere Änderungen ohne Meldung ignorieren. Fehlt die Lizenz, den Schlüssel erneut einspielen.
4. Testalarm wie in Schritt 5.

Was verloren geht: alles, was nur 1.0 kann (Verifizierungen, Updates aus dem Dashboard). Steht ein PC bei anderen als „DEINSTALLIERT“: im Dashboard das Power-Symbol in seiner Zeile drücken.

## 8) Spätere Updates

Wer: Sie bauen, der Admin des Kunden verteilt.

Am Bau-PC, Creator, Reiter „Update-Paket“:

1. Das Paket trägt immer die Version aus dem Repo (Feld „Version“). Sie muss höher sein als die beim Kunden; sonst zuerst den freigegebenen neueren Stand holen und den Creator neu starten.
2. Häkchen „Testkanal“ entfernen (es ist voreingestellt gesetzt).
3. „Kleinste Ausgangsversion“: die älteste Version, die beim Kunden läuft, zum Beispiel 1.0.0.
4. „Update-Paket erstellen“, dann „Ordner anzeigen“. Zwei Dateien: HaelpMi-Update-Version.exe und die dazugehörige .manifest. Beide zum Kunden.

Beim Kunden am Admin-PC, angemeldet mit dem Dashboard-Konto:

1. Reiter „Geräte / Updates“, „Update-Dateien einlesen“, eine der beiden Dateien wählen (beide im selben Ordner).
2. In der Zeile des eigenen PCs „Aktualisieren“. Nie während eines Alarms. Das Dashboard schließt sich und öffnet sich danach wieder.
3. Nach Erfolg am besten etwa 30 Minuten warten, dann „Alle aktualisieren“. Die PCs holen sich das Update nacheinander selbst.
4. Admin-PC angemeldet lassen, bis alle PCs die neue Version zeigen.

## 9) Bekannte Einschränkungen, für das Gespräch mit dem Kunden

1. Kein Alarm kommt an, wenn ein PC gesperrt, abgemeldet, aus oder ohne Netz ist. Er wird nur etwa 5 Minuten wiederholt, danach nicht nachgereicht.
2. Alarme und Rückmeldungen sind nicht fälschungssicher. „Empfangen: 1 von 1“ ist kein Beweis.
3. Der Netzverkehr ist nicht verschlüsselt.
4. Ein verlorener Admin-PC oder ein bekannt gewordenes Admin-Setup samt Passwort lässt sich noch nicht sperren.
5. Es gibt keine Anzeige, ob ein PC gerade Verbindung hat.
6. Die Installer sind nicht Windows-signiert, daher die Warnung.
7. Im Programm steht beim Kontakt des Installationspartners noch ein Platzhalter. Geben Sie dem Kunden Ihren Kontakt auf Papier.

Die vollständige Liste steht in docs\release-notes\1.0.0.md.
