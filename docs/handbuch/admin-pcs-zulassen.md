---
id: admin-pcs-zulassen
titel: PCs verifizieren und sperren
kapitel: Verwaltung
reihenfolge: 20
zielgruppe: admin
ab_version: 1.0.0
schlagworte: [verifizieren, zulassen, sperren, prüfwörter, erstbestätigung, gerät verändert, admin-pc]
siehe_auch: [admin-updates, admin-installer-passwort, entwickler-alpha-testplan]
---

# PCs verifizieren und sperren

Im Dashboard unter „Geräte / Updates“ steht bei jedem PC in der Spalte „Verifiziert“, ob er verifiziert ist. Das „?“ neben der Spaltenüberschrift erklärt, was das heißt (auch per Tastatur erreichbar). Der Alarm funktioniert auch auf
PCs, die noch nicht verifiziert sind. Die Verifizierung entscheidet nur, ob ein PC bei Updates mitzählt und sich bei der Deinstallation selbst
abmelden kann. Verifizieren und Sperren geht nur an einem PC mit Admin-Rechten.

## Welche PCs es betrifft

- **User-PCs** verifizieren Sie, nachdem Sie die Prüfwörter verglichen haben (unten).
- **Admin-PCs:** Als Admin-PC gilt in der Liste nur der PC, an dem Sie gerade arbeiten. Ein anderer PC, der sich als Admin meldet, steht als „noch nicht verifiziert“,
  weil sich die Rolle eines fremden PCs im Dashboard noch nicht prüfen lässt. Das ist gewollt vorsichtig. Auf dem Alarm und auf die Einstellungen hat es keine Wirkung; ein richtiger Admin-PC bleibt in dieser Spalte unbestätigt, bis die Prüfung der Admin-Rolle fertig ist.
- Ein PC kann sich nicht selbst verifizieren oder sperren.

## Einstellungen zum ersten Mal bestätigen

Beim ersten Speichern nach dem Update auf 1.0 fragt HälpMi einmalig, ob die vorhandenen Einstellungen in Ordnung sind. Klappen Sie jede der
fünf Listen einmal auf und prüfen Sie die Namen. „Diese Einstellungen übernehmen“ wird erst danach bedienbar. Wenn Ihnen etwas nicht bekannt
vorkommt, wählen Sie „Nichts ändern“ und fragen Ihre IT.

## Einen PC verifizieren

1. Klicken Sie bei dem PC auf „<Name> verifizieren …“.
2. Die Person am PC öffnet das HälpMi-Symbol unten rechts neben der Uhr und wählt „Gerät verifizieren“. Dort stehen die Codes und die vollständige Prüfsumme.
3. Vergleichen Sie die Codes im Fenster mit denen am PC. Stimmen sie genau überein, wählen Sie „Bestätigen“. Sonst wählen Sie „Schließen“; dann ändert sich nichts. „Bestätigen“ geht erst, wenn die Codes im Fenster angezeigt werden.

Mit dem Umschalter „Wörter | Emojis | Zeichen“ ändern Sie die Darstellung. Wörter sind der Standard. Die Liste der Prüfwörter ist noch ein Entwurf und kann sich vor der Freigabe von 1.0 noch ändern; bis dahin gilt: Vergleichen Sie, was Dashboard und PC anzeigen. Bis zu 5 offene PCs lassen sich mit
„Alle angezeigten verifizieren“ gemeinsam verifizieren; dabei sehen Sie jeden PC mit seinen Prüfwörtern.

## „Gerät hat sich verändert“

Das passiert, wenn ein verifizierter PC einen anderen Ausweis zeigt, zum Beispiel nach einer Neuinstallation. Der Alarm läuft dort weiter,
bis Sie handeln. Im Zweifel wählen Sie „Gerät sperren“: Der PC bekommt dann keine Alarme und keine Einstellungen mehr. Haben Sie geprüft, dass
der PC neu aufgesetzt wurde, geht „Neues Gerät verifizieren …“ mit einem zusätzlichen Haken.

## Gesperrte PCs wieder verifizieren

Bei einem gesperrten PC steht „<Name> wieder verifizieren …“. Es gelten dieselben Prüfungen wie beim Verifizieren.

## Liste aller Änderungen

Der Reiter „Änderungen“ zeigt, was wann an welchem Admin-PC geändert wurde, auch jedes Verifizieren und Sperren mit Prüfwörtern und Prüfsumme des PCs. Auch „Endgültig löschen“ steht dort („PC endgültig gelöscht“, mit dem zuletzt bekannten Schlüssel, falls einer bekannt war). Ein endgültig gelöschter PC lässt sich nicht mehr verifizieren oder sperren. Aus Datenschutzgründen steht beim Verifizieren, Sperren und Löschen nur der Rechnername des Admin-PCs, nicht das Windows-Konto der Person. Bei Änderungen an Gruppen und Alarm-Profilen steht das Windows-Konto dabei. Fehlgeschlagene Versuche stehen nicht in dieser Liste, sondern nur im lokalen Protokoll des PCs.
