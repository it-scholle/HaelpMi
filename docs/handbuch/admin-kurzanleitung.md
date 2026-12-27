---
id: admin-kurzanleitung
titel: Kurzanleitung für Administratoren
kapitel: Alltag
reihenfolge: 5
zielgruppe: admin
ab_version: 1.0.0
schlagworte: [dashboard, gruppen, räume, alarm-profile, empfänger, lizenz, neuer pc, aktualisieren, verifizieren, kreis, änderungen]
siehe_auch: [nutzer-kurzanleitung, admin-pcs-zulassen, admin-updates, admin-installer-passwort, admin-schluesselverlust]
---

# Kurzanleitung für Administratoren

Diese Seite ist für Sie, wenn Sie HälpMi in Ihrem Haus verwalten. Alles Technische steht in den verlinkten Seiten. Für Ihre Kollegen gibt es die [Kurzanleitung für Mitarbeiter](nutzer-kurzanleitung.md).

> **HälpMi ist kein Notrufsystem.** Es ersetzt weder den Notruf 110 oder 112 noch vorgeschriebene Melde- und Alarmwege.

**Wichtig vorab:** Alle PCs im Haus sprechen direkt miteinander; es gibt keinen Server und kein Internet. Wenn Sie im Dashboard etwas ändern, speichert HälpMi es sofort und schickt es an die anderen PCs. Ein PC, der gerade ausgeschaltet ist, holt Änderungen an Gruppen und Alarm-Profilen nach, sobald er wieder läuft und einen PC mit dem neuen Stand erreicht. Einen Speichern-Knopf gibt es nicht.

## Die wichtigsten Wörter

- **Admin-PC:** ein PC, auf dem der Admin-Installer ausgeführt wurde. Nur dort gibt es „Dashboard öffnen“. Alle anderen PCs sind **User-PCs**. „PC“, „Gerät“ und „Arbeitsplatz“ meinen dasselbe.
- **Sender:** wer einen Alarm auslösen darf. Das kann ein einzelner PC sein, ein Raum oder eine Gruppe.
- **Empfänger:** wer den Alarm bekommt (PC, Raum oder Gruppe).
- **Platz (Lizenz):** Die Lizenz hat eine Zahl von Plätzen, zum Beispiel 25. Jeder bekannte User-PC belegt einen, auch ein ausgeschalteter, gesperrter oder als deinstalliert markierter. **Auch jeder Admin-PC belegt einen**, selbst wenn er nur zum Verwalten dient. Keinen Platz belegen deaktivierte und endgültig gelöschte PCs (siehe „Geräte und Updates“).
- **Installationspartner:** die Firma, von der Sie HälpMi und die Installer haben. Ihr Kontakt steht in Ihren Installationsunterlagen.

## Ersteinrichtung in der richtigen Reihenfolge

1. Lizenz einspielen (siehe „Geräte und Updates“). Ohne gültige Lizenz senden und empfangen User-PCs keine Alarme.
2. Bei jedem PC den Raum prüfen. Er wird schon bei der Installation abgefragt (siehe „Räume“).
3. Gruppen anlegen, falls Sie welche brauchen.
4. Alarm-Profile anlegen und Sender und Empfänger wählen.
5. Jeden PC verifizieren (nicht zwingend, der Alarm geht auch ohne).
6. Probealarm: Lösen Sie jeden Alarm einmal mit seinem Tastenkürzel an einem Sender-PC aus und fragen Sie bei den Empfängern nach, ob er angekommen ist. Sagen Sie ihnen vorher Bescheid. Der Selbsttest (siehe [Kurzanleitung für Mitarbeiter](nutzer-kurzanleitung.md)) reicht dafür nicht: Er geht nur an den eigenen PC, nimmt das erste Alarm-Profil und prüft weder Sender noch Empfänger.

## Das Dashboard öffnen

1. Klicken Sie mit der **rechten Maustaste** auf das HälpMi-Symbol unten rechts neben der Uhr. Ist es nicht zu sehen, klicken Sie dort zuerst auf den kleinen Pfeil.
2. Wählen Sie **„Dashboard öffnen“**.

Den Punkt „Dashboard öffnen“ sehen nur Admins. Er geht nur an einem Admin-PC und nur im Windows-Konto, das bei der Installation als Zugang zum Dashboard festgelegt wurde (siehe [Admin-Installer mit Passwort](admin-installer-passwort.md)).

## Die vier Reiter im Überblick

| Reiter | Wofür |
|---|---|
| **Alarm-Profile** | Wer kann welchen Alarm auslösen, mit welchem Tastenkürzel, und wer bekommt ihn? |
| **Gruppen** | PCs zu Gruppen zusammenfassen, zum Beispiel „Erdgeschoss“. |
| **Geräte / Updates** | Alle PCs mit Raum und Version, Lizenz, Updates, Verifizieren, Deaktivieren, Löschen. |
| **Änderungen** | Änderungen nachsehen: was, wann, an welchem Admin-PC. |

Über den Reitern steht immer der Knopf **„User-Installer exportieren“** (siehe „Einen neuen PC hinzufügen“). Fehlt die Lizenz, ist sie ungültig, abgelaufen oder läuft sie bald ab, steht darüber ein farbiger Hinweis mit dem Knopf **„Lizenz einspielen“**. Der rote Hinweis mit den PCs, die wegen der Lizenz gesperrt sind („Lizenzkontingent überschritten“ oder „Keine gültige Lizenz“), nennt die Folge (diese PCs können weder alarmieren noch Alarme empfangen) und den Ausweg. Er hat ebenfalls den Knopf **„Lizenz einspielen“**, dazu je PC **„Gelesen“**.

## Gruppen einrichten und verwenden

Eine **Gruppe** ist eine Sammlung von PCs. Sie sparen sich damit Arbeit: Statt jeden PC einzeln als Empfänger zu wählen, wählen Sie die Gruppe.

**Neue Gruppe anlegen:**

1. Öffnen Sie den Reiter **„Gruppen“**.
2. Klicken Sie unten links auf **„Neue Gruppe“**. Die Gruppe heißt zuerst „Neue Gruppe“.
3. Tippen Sie bei **„Name“** einen Namen ein, zum Beispiel „Erdgeschoss“. Verlassen Sie das Feld; dann ist der Name gespeichert.
4. Unter **„Enthaltene Geräte“** klicken Sie auf jeden PC, der dazugehören soll. Ein grüner PC ist Mitglied. Noch einmal klicken nimmt ihn wieder heraus.
5. Darunter zeigt HälpMi als Hilfe, welche **Räume** und welche **Nutzer** in der Gruppe stecken. Dort ändern Sie nichts.

**Löschen:** Mit **„Löschen“** entfernen Sie die ausgewählte Gruppe. HälpMi fragt vorher nach (Standard ist **„Abbrechen“**). Eine gelöschte Gruppe lässt sich nicht zurückholen, auch nicht mit „Rückgängig“. Prüfen Sie danach die Alarm-Profile, in denen die Gruppe Sender oder Empfänger war.

**Rückgängig:** Wie bei den Alarm-Profilen (Abschnitt „Rückgängig“): Nur die ausgewählte Gruppe wird zurückgesetzt.

**Die Gruppe „Alle“:** Sie ist immer da. Sie enthält automatisch alle bekannten PCs. Sie lässt sich nicht umbenennen, ändern oder löschen.

**Wenn ein anderer Admin dieselbe Gruppe bearbeitet:** Dann steht dort „Wird gerade von … bearbeitet – nur Ansicht.“ Warten Sie kurz. HälpMi verhindert, dass zwei Admin-PCs, die sich erreichen, dieselbe Gruppe oder dasselbe Alarm-Profil gleichzeitig zum Bearbeiten öffnen. Ihre Anzeige ändert sich nicht von allein, wenn der andere fertig ist: Wählen Sie dann erst eine andere Gruppe (oder ein anderes Profil) und wieder diese, oder öffnen Sie das Dashboard neu. Die Sperre verfällt nach 10 Minuten ohne gespeicherte Änderung, auch wenn das Fenster noch offen ist, und HälpMi zeigt das nicht an. Wählen Sie deshalb auch nach einer längeren Pause zuerst neu aus, bevor Sie etwas ändern.

## Räume

Ein **Raum** ist eine Eigenschaft eines PCs: ein Name (zum Beispiel „Empfang“) und eine Raumnummer (zum Beispiel „214“). Bei einem Alarm erscheinen Raum und Raumnummer in großer Schrift auf den Bildschirmen der Empfänger.

**Raum einem PC zuordnen:** Das geschieht **am PC selbst**, nicht im Dashboard. Bei der Installation werden Raumbezeichnung und Raumnummer als Pflichtfelder abgefragt. So ändern Sie sie später:

1. Am PC: rechte Maustaste auf das HälpMi-Symbol, dann **„HälpMi konfigurieren“**.
2. Unter **„Allgemein – dieser Arbeitsplatz“** tragen Sie bei **„Raum“** den Namen und die Raumnummer ein. HälpMi speichert erst, wenn **beide** Felder ausgefüllt sind, und zwar beim Verlassen eines Feldes.
3. Beim ersten Bearbeiten erscheint der Hinweis „Bitte nur durch den Administrator bearbeiten lassen – eine falsche Raumzuordnung kann Alarme falsch weiterleiten.“ Bestätigen Sie ihn mit „Verstanden“.

Im Dashboard sehen Sie den Raum jedes PCs im Reiter „Geräte / Updates“.

**Räume im Dashboard verwenden:** Im Reiter „Alarm-Profile“ gibt es eine Spalte **„Räume“**. HälpMi fasst dort alle PCs mit derselben Raumnummer zu einem Raum zusammen, zum Beispiel „Empfang (214) – 2 Geräte“. PCs ohne Raumnummer tauchen in dieser Spalte nicht auf. Einen Raum können Sie, wie eine Gruppe, als Sender oder als Empfänger wählen.

## Alarm-Profile: wer löst aus, wer bekommt den Alarm?

Ein **Alarm-Profil** ist ein Alarm mit eigenem Namen, Tastenkürzel und Text. Ihre Kollegen sehen die Profile, in denen ihr PC Sender ist, in „HälpMi konfigurieren“ unter „Meine Alarme“, mit dem Tastenkürzel. Sagen Sie ihnen das Kürzel am besten selbst.

**Neues Alarm-Profil anlegen:**

1. Öffnen Sie den Reiter **„Alarm-Profile“**.
2. Klicken Sie oben auf das **Plus-Symbol**. Das neue Profil heißt „Neues Profil“ und hat den Text „Bitte sofort kommen!“.
3. Füllen Sie die Felder aus. Jede Änderung wird beim Verlassen des Feldes gespeichert (das Tastenkürzel schon beim Drücken):
   - **Name:** Ihn sieht auch der Sender: in „Meine Alarme“ und im Fenster, das beim Auslösen erscheint. Im Alarmtext steht er nicht.
   - **Tastenkürzel:** Klicken Sie ins Feld und drücken Sie die Tasten. „Entf“ oder die Rücktaste löscht es wieder. Solange das Feld aktiv ist, löst auf diesem PC kein Tastenkürzel einen Alarm aus. Es gibt kein Standard-Tastenkürzel.
   - **Schwellwert:** Wie viele Kollegen „Bin unterwegs“ melden müssen, damit sich das rote Fenster bei den Empfängern schließen lässt. Es lässt sich auch schließen, sobald der Alarm beim Sender beendet ist. Von selbst schließt es sich eine Minute nach dem letzten Alarmsignal (der Alarm wird höchstens 5 Minuten lang wiederholt). Setzen Sie die Zahl nicht höher als die Zahl der Empfänger.
   - **Anzeigetext:** Der Text, den die Empfänger beim Alarm sehen.
4. Legen Sie fest, **wer** den Alarm bekommt (nächster Abschnitt).

Mit dem **Minus-Symbol** löschen Sie das ausgewählte Profil. HälpMi fragt vorher nach (Standard ist **„Abbrechen“**). Ein gelöschtes Profil lässt sich nicht zurückholen, auch nicht mit „Rückgängig“.

### Rückgängig

„Rückgängig“ nimmt die letzte Änderung an der ausgewählten Gruppe oder dem ausgewählten Profil zurück. Alle anderen Gruppen und Profile bleiben, wie sie sind. Noch einmal klicken geht einen Schritt weiter zurück. Ist dabei der Schritt erreicht, mit dem die Gruppe oder das Profil angelegt wurde, wird sie bzw. es ohne Rückfrage entfernt und lässt sich nicht zurückholen. Die ausgewählte Gruppe bzw. das Profil wird dabei als Ganzes auf den früheren Stand gesetzt, auch wenn inzwischen ein anderer Admin daran gearbeitet hat. „Rückgängig“ kennt nur Änderungen, die an diesem Admin-PC gemacht wurden.

### Sender und Empfänger ändern

Die Zuordnung hat zwei Teile: oben der **Sender** (wer löst aus), darunter die **Empfänger** (wer bekommt den Alarm).

1. Wählen Sie das Profil aus.
2. Klicken Sie bei **„Sender“** auf den Eintrag, den Sie ändern wollen. Es gibt drei Spalten: **Nutzer** (einzelne PCs), **Räume** und **Gruppen**. Mit den kleinen Knöpfen „Nutzer“, „Gerät“ und „Beides“ über der ersten Spalte stellen Sie ein, ob dort der Name der Person, des PCs oder beides steht. Einträge, die schon Empfänger haben, stehen oben, fett und mit einer Zahl.
3. Darunter steht **„Empfänger für den gewählten Sender (grün = zugeordnet)“**. Klicken Sie auf einen PC, einen Raum oder eine Gruppe. Grün heißt: Sie bekommen den Alarm. Noch einmal klicken nimmt sie wieder heraus.
4. Gleiche Empfänger für mehrere Sender: Wählen Sie einen Sender, der schon Empfänger hat, und klicken Sie auf **„Empfängerliste übertragen“**. Klicken Sie dann die Sender an, die dieselbe Liste bekommen sollen, und danach auf **„Auswahl übernehmen“**. **Achtung:** Die Liste dieser Sender wird ersetzt, nicht ergänzt. „Abbrechen“ bricht ab.

**Beispiel „alle Kollegen im Haus“:** Wählen Sie bei den Empfängern in der Spalte **Gruppen** die Gruppe **„Alle“**.

**Beispiel „nur eine Etage“:** Legen Sie vorher eine Gruppe für die Etage an und wählen Sie diese als Empfänger.

**Wichtig:** Hat ein PC in einem Profil weder selbst noch über seinen Raum oder eine Gruppe Empfänger zugeordnet, ist er dort kein Sender: Das Tastenkürzel tut nichts, und es erscheint **keine Meldung**. Sind Empfänger gewählt, aber keiner davon kommt in Frage (zum Beispiel alle deaktiviert, gesperrt, gelöscht oder deinstalliert, eine leere Gruppe oder nur der Sender selbst), zeigt HälpMi beim Auslösen „Kein Empfänger eingestellt!“. Ausgeschaltete PCs lösen diese Meldung nicht aus. Beides findet der Selbsttest nicht. Prüfen Sie neue Profile deshalb mit einem Probealarm per Tastenkürzel.

## Was der Sender beim Alarm sieht

Nach dem Tastenkürzel erscheint beim Sender unten rechts ein Fenster mit **„Alarm wird gesendet...“**, **„Empfangen: x von y“** und unter **„Auf dem Weg:“** den Kollegen, die kommen.

- **„Abbrechen“** beendet den Alarm; das Fenster verschwindet sofort.
- Das kleine **X** schließt nur die Anzeige. **Der Alarm läuft weiter.**
- Ohne Abbrechen endet der Alarm, sobald so viele unterwegs sind, wie der Schwellwert verlangt, spätestens nach 5 Minuten. Dann steht dort **„Alarm beendet“**.
- Steht dort **„Kein Empfänger eingestellt!“**, richten Sie Empfänger ein (siehe „Sender und Empfänger ändern“).

## Geräte und Updates

Im Reiter **„Geräte / Updates“** steht oben eine Zeile mit der Lizenz: Paket, wie viele Plätze noch frei sind, und das Ablaufdatum. Darunter folgt der Kasten für Updates und darunter die Liste aller PCs mit den Spalten **„Aktiv“**, **„Gerät“**, **„Raum / Nutzer“**, **„Version“**, **„Verifiziert“**, **„Notiz“** (die Notiz sehen nur Sie an diesem Admin-PC) und **„Aktionen“**.

**Lizenz einspielen:**

1. Klicken Sie auf **„Lizenz einspielen“**. Der Knopf steht in der Lizenzzeile und im Hinweis oben zu einer fehlenden, ungültigen, abgelaufenen oder bald ablaufenden Lizenz.
2. Fügen Sie den Lizenzschlüssel ein, zum Beispiel aus einer E-Mail kopiert.
3. Klicken Sie auf **„Einspielen“**.

**Ohne gültige Lizenz:** Liegt gar keine Lizenz vor oder passt sie nicht zu Ihrer Installation, senden und empfangen User-PCs **keine Alarme**. Admin-PCs bleiben alarmbereit. Eine abgelaufene Lizenz ist etwas anderes: Damit laufen Alarme weiter (siehe „Wenn die Lizenz abläuft“).

Die neue Lizenz gilt in der Regel sofort. Ist sie kleiner als die laufende, merkt HälpMi sie vor: Ihre Werte stehen dann in Klammern daneben, mit dem Datum, ab dem sie gilt.

**Geräte verifizieren:** Bei jedem PC steht in der Spalte **„Verifiziert“**, ob Sie ihn schon geprüft haben. Der Alarm funktioniert auch auf PCs, die noch nicht verifiziert sind. Bei einem offenen PC klicken Sie auf **„Verifizieren …“** und vergleichen die Prüfwörter mit der Anzeige am PC (dort: HälpMi-Symbol, **„Gerät verifizieren“**). Stimmen sie genau überein, wählen Sie **„Bestätigen“**. Bis zu 5 PCs gehen mit **„Alle angezeigten verifizieren“** auf einmal. Alle Einzelheiten, auch zu „Gerät hat sich verändert“ und „Sperren“, stehen unter [PCs verifizieren und sperren](admin-pcs-zulassen.md).

**Weitere Knöpfe in der Liste:**

- **Ein/Aus-Schalter** (Spalte „Aktiv“): Deaktivierte PCs belegen keinen Platz, und sie senden und empfangen keine Alarme. Schalten können Sie User-PCs und Ihren eigenen Admin-PC; einen anderen Admin-PC kann nur jemand an diesem PC selbst schalten. **Nutzen Sie einen Admin-PC nur zum Verwalten**, schalten Sie ihn dort in seiner eigenen Zeile aus: Dann belegt er keinen Platz, und das Dashboard bleibt nutzbar.
- **X-Symbol („Gerät löschen“):** entfernt einen PC dauerhaft („Endgültig löschen“). **HälpMi fragt vorher nach (Standard ist „Abbrechen“). Nach der Bestätigung können Sie das nicht zurücknehmen.** Der PC ist dann deaktiviert. Eine Neuinstallation darüber reicht nicht: Soll er wieder mitmachen, deinstallieren Sie HälpMi an diesem PC, antworten auf die Frage, ob auch die gespeicherten Einstellungen und die Geräteliste entfernt werden sollen, mit **„Ja“** und installieren HälpMi neu. Beim eigenen PC ist der Knopf ausgegraut.
- **Power-Symbol:** markiert einen PC als deinstalliert (oder hebt die Markierung auf); beim eigenen PC ist es ebenfalls ausgegraut. Nötig nur, wenn sich ein deinstallierter PC nicht selbst abgemeldet hat. **Ein so markierter PC belegt weiter einen Platz**, außer er war vorher schon deaktiviert. Nutzen Sie ihn nicht mehr, machen Sie den Platz mit „Gerät löschen“ (X-Symbol, siehe oben) frei.
- **Kleine Schilder** unter dem Namen: „NEU“ (neu gefunden und noch nicht verifiziert), „ADMIN“, „LIZENZ ÜBERSCHRITTEN“, „DEINSTALLIERT“.

### Wenn die Lizenz abläuft

Das Ablaufdatum ist der **letzte Tag, an dem die Lizenz noch gilt**. Abgelaufen ist sie ab dem Tag danach.

**Vorwarnung:** Ab 30 Tagen vor dem Ablauf steht oben im Dashboard ein orangefarbener Hinweis. Am Admin-PC erscheint außerdem unten rechts ein Fenster (mit „Später erinnern“). Bis zum Ablauf können Sie alles wie gewohnt ändern.

**Nach dem Ablauf läuft HälpMi weiter. Alarme werden wie bisher gesendet und empfangen.** Nur Gruppen und Alarm-Profile lassen sich nicht mehr ändern:

| Im Dashboard | Nach dem Ablauf |
|---|---|
| Reiter „Gruppen“ und „Alarm-Profile“ | Gesperrt. Sie sehen den Inhalt ausgegraut, können aber nichts anklicken oder ändern. |
| Reiter „Geräte / Updates“ | Weiter bedienbar. |
| Knopf „Lizenz einspielen“ | Weiter bedienbar. |

Oben im Dashboard steht dann ein roter Hinweis, dass die Lizenz abgelaufen ist. Darunter steht unter „Kontakt“, an wen Sie sich wenden können. Auch die User-PCs zeigen einen Hinweis und bitten, einen Admin zu informieren.

**Das tun Sie:** Fordern Sie bei Ihrem Installationspartner eine neue Lizenz an. Er erstellt sie mit dem Install-Creator (seinem Programm für Installer und Lizenzen). Spielen Sie den Lizenzschlüssel dann wie oben beschrieben ein. Danach sind „Gruppen“ und „Alarm-Profile“ wieder frei.

## Updates ausrollen

Alles dazu steht im Reiter **„Geräte / Updates“**. Neue HälpMi-Fassungen lesen Sie im Kasten über der Liste mit **„Update-Dateien einlesen“** ein (die Dateien bekommen Sie von Ihrem Installationspartner). Danach gibt es zwei Knöpfe; die genauen Schritte stehen unter [Updates verteilen](admin-updates.md).

- **„Aktualisieren“** (in der Spalte „Version“, nur in der Zeile Ihres eigenen PCs): aktualisiert zuerst nur Ihren Admin-PC. Das Einspielen dauert etwa eine halbe Minute; in dieser Zeit ist der PC nicht alarmbereit. Sagen Sie den Kollegen vorher Bescheid. Das Dashboard schließt sich dabei und öffnet sich danach von selbst wieder im Reiter „Geräte / Updates“.
- **„Alle aktualisieren“** (blau, im Kasten): gibt das Update für alle PCs frei, sobald Ihr eigener PC es erfolgreich hinter sich hat. Ist Ihr PC noch nicht aktuell, aktualisiert derselbe Knopf zuerst nur ihn; **drücken Sie ihn danach noch einmal.** Die anderen PCs holen sich das Update dann selbst, nach und nach.

Hinter der Version jedes PCs zeigt ein Symbol den Stand: **Sanduhr** (wartet), **drehende Pfeile** (der PC wird gerade aktualisiert), **rotes Warnzeichen** (hat nicht geklappt, oder seit über 5 Minuten keine Rückmeldung). Ein PC ohne Symbol braucht gerade nichts; ob ein neues Update auf Ihren Klick wartet, steht im Kasten über der Liste. Warum ein PC wartet, sehen Sie, wenn Sie mit der Maus auf das Symbol zeigen oder es mit der Tabulator-Taste erreichen. Ist ein PC noch nicht verifiziert, verifizieren Sie ihn; sonst bekommt er das Update erst zuletzt. Sind alle PCs aktuell, fehlen beide Knöpfe. Ist das Update auf PCs fehlgeschlagen, nennt der Kasten die Zahl, zum Beispiel **„1 PC fehlgeschlagen“**.

**Update hat nicht geklappt:** Der alte Zustand ist dann in der Regel wieder da (Ausnahme: Die Meldung sagt, dass er sich nicht sicher wiederherstellen ließ; dann siehe [Updates verteilen](admin-updates.md), „Wenn etwas nicht klappt“). Unten rechts am PC bleibt eine Meldung mit Version, Uhrzeit und Grund stehen, und das Dashboard öffnet sich wieder, wenn es beim Start offen war. Klicken Sie auf das rote Warnzeichen und folgen Sie dem Hinweis im Fenster, oder wenden Sie sich an Ihre IT. Der PC bekommt erst das **nächste** Update; ein Neustart ändert daran nichts.

**Keine Rückmeldung:** Prüfen Sie, ob der PC eingeschaltet und im Netz ist. Vielleicht ist er schon fertig.

**Zweiter Admin-PC:** Ist der Admin-PC aus, der das Update freigegeben hat, springt ein anderer verifizierter Admin-PC ein, der eingeschaltet und angemeldet ist. Dafür müssen beide vor der Freigabe einmal gleichzeitig eingeschaltet gewesen sein.

**Nur ein Admin-PC an:** Auch wenn kurz „Stand wird abgeglichen …“ erscheint und kein anderer Admin-PC antwortet, können Sie einlesen, freigeben und verteilen.

Updates gehen nur am Admin-PC im Windows-Konto, das als Zugang zum Dashboard festgelegt ist.

## Einen neuen PC hinzufügen

**Neuer Arbeitsplatz für Kollegen (User-PC):**

1. Klicken Sie im Dashboard oben auf **„User-Installer exportieren“**. Es kann einen Moment dauern.
2. Die Datei liegt danach im **Downloads-Ordner**. Eine Meldung zeigt es an.
3. Starten Sie die Datei auf dem neuen PC. Windows fragt nach Administratorrechten und zeigt eventuell eine Warnung (siehe [Admin-Installer mit Passwort](admin-installer-passwort.md), Abschnitt „Windows-Warnung“).
4. Der neue PC erscheint nach kurzer Zeit im Reiter „Geräte / Updates“. Er ist zuerst „noch nicht verifiziert“. Verifizieren Sie ihn wie oben beschrieben.
5. Prüfen Sie den Raum, der bei der Installation eingegeben wurde (siehe „Räume“), nehmen Sie ihn in eine Gruppe auf und legen Sie ihn bei den Alarm-Profilen als Sender oder Empfänger fest.

Geben Sie die Datei nur an Personen im Haus weiter. Wer sie hat, kann einen PC anmelden.

**Neuer Admin-PC:** Dafür brauchen Sie den Admin-Installer und sein Passwort. Siehe [Admin-Installer mit Passwort](admin-installer-passwort.md).

Reicht die Lizenz nicht für einen weiteren PC, meldet das Dashboard „Lizenzkontingent überschritten“. Ein User-PC ohne Platz kann keine Alarme senden oder empfangen, bis Sie eine größere Lizenz einspielen oder einen Platz frei machen: einen anderen PC deaktivieren oder einen nicht mehr genutzten löschen. Admin-PCs werden nicht wegen fehlender Plätze gesperrt.

## Änderungen nachsehen

Im Reiter **„Änderungen“** stehen vor allem zwei Arten von Einträgen, jeweils mit Zeitpunkt und dem Namen des Admin-PCs:

- **Änderungen an Gruppen und Alarm-Profilen:** nur die, die **an diesem Admin-PC** gemacht wurden. Hier steht zusätzlich das Windows-Konto, unter dem die Änderung gemacht wurde. Was andere Admins an ihren PCs geändert haben, sehen Sie hier nicht. Nehmen Sie eine Änderung mit „Rückgängig“ zurück, bleibt ihr Eintrag stehen, und das Rückgängig erscheint als eigener Eintrag.
- **Verifizieren, Sperren und endgültiges Löschen von PCs:** von allen Admin-PCs. Ein Windows-Konto oder ein Personenname steht hier nicht.

Das Deaktivieren eines PCs und das Einspielen einer Lizenz stehen dort nicht. Die Liste enthält Windows-Kontonamen, die Klarnamen sein können: Zeigen Sie sie nur Personen, die sie wirklich brauchen.

## Wenn etwas nicht klappt

| Sie sehen | Das tun Sie |
|---|---|
| „Dashboard öffnen“ fehlt im Menü | Sie sind nicht an einem Admin-PC oder nicht im festgelegten Windows-Konto angemeldet. |
| „Wird gerade von … bearbeitet – nur Ansicht.“ | Ein anderer Admin bearbeitet dieses Profil oder diese Gruppe. Warten Sie kurz. |
| Ein Tastenkürzel tut nichts, ohne Meldung | Prüfen Sie, ob dem PC (selbst, über seinen Raum oder eine Gruppe) in diesem Alarm-Profil als Sender Empfänger zugeordnet sind und ob das Kürzel eingetragen ist. Siehe „Sender und Empfänger ändern“. |
| Ein Kollege meldet „Kein Empfänger eingestellt!“ | Empfänger sind gewählt, aber alle sind deaktiviert, gesperrt, gelöscht oder deinstalliert, die Gruppe ist leer oder enthält nur den Sender. Siehe „Sender und Empfänger ändern“. |
| Ein PC steht als „noch nicht verifiziert“ | Der Alarm geht trotzdem. Verifizieren Sie ihn, wenn Sie ihn geprüft haben. |
| Roter Hinweis „Lizenz … abgelaufen“, „Gruppen“ und „Alarm-Profile“ sind ausgegraut | Alarme gehen weiter. Neue Lizenz einspielen, siehe „Wenn die Lizenz abläuft“. |
| Ein PC zeigt „Keine gültige Lizenz“ oder „Lizenz ausgeschöpft“ | Siehe „Lizenz einspielen“. |
| Sie haben Fragen, die hier nicht stehen | Wenden Sie sich an Ihren Installationspartner. |

## Gut zu wissen: Was ist ein „Kreis“?

Das Wort „Kreis“ steht noch in älteren Unterlagen. Im Dashboard gibt es dafür **keinen Reiter und keinen Knopf**. Heute gilt:

- **Ihr Haus, Ihre Installation.** Beim Erstellen der Installer wird eine feste interne Kennung eingebaut. Ihre PCs verarbeiten nur Nachrichten von PCs mit derselben Kennung. Zwei Installationen mit verschiedenen Kennungen im selben Netz stören sich also nicht. Die Kennung selbst sehen Sie nicht. In „Über HälpMi“ im Menü des HälpMi-Symbols steht Ihre **Kundennummer**; unter ihr führt Ihr Installationspartner Sie. Die Kennung lässt sich im Dashboard weder einrichten noch ändern. Wenn Sie eine zweite, getrennte Installation brauchen, sagen Sie das Ihrem Installationspartner ausdrücklich: Er muss dafür Installer mit einer neuen Kennung erstellen.
- **Gruppen.** Das ist die einzige Ordnung, die Sie im Dashboard selbst anlegen: zum Beispiel eine Etage oder eine Abteilung. Wie das geht, steht oben unter „Gruppen einrichten und verwenden“.

Wenn Sie also „einen neuen Kreis“ meinen, brauchen Sie meistens eine **neue Gruppe**.
