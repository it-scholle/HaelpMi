---
id: admin-schluesselverlust
titel: Schlüsselverlust und Sperren
kapitel: Verwaltung
reihenfolge: 50
zielgruppe: admin
ab_version: 1.0.0
schlagworte: [schlüsselverlust, admin-pc defekt, gestohlen, sperren, sicherheitsliste, passwort verloren]
siehe_auch: [admin-installer-passwort, admin-updates, admin-pcs-zulassen]
---

# Schlüsselverlust und Sperren

Jeder PC hat einen eigenen Schlüssel, den Windows nicht herausgibt. Admin-PCs haben zusätzlich einen Admin-Schlüssel, der nur für das bestätigte Windows-Konto nutzbar ist. Was Sie tun, wenn etwas davon verloren geht:

| Fall | Vorgehen |
|---|---|
| Admin-PC defekt | Neuen PC mit dem Admin-Installer und seinem Passwort einrichten. Die Einstellungen kommen von den anderen Geräten zurück. Der Altgerät-Ausweis bleibt gültig, bis er gesperrt wird (siehe unten). |
| Letzter Admin-PC weg | Wie oben. Die Einstellungen holt der neue Admin-PC von einem beliebigen Gerät. |
| User-PC neu aufgesetzt | User-Installer ausführen. Der PC bekommt eine neue Geräte-ID und erscheint als neues Gerät, das Sie verifizieren. |
| User-PC wurde nur neu installiert (gleiche Geräte-ID, anderer Schlüssel) | Das Dashboard zeigt „Gerät hat sich verändert“. Prüfen Sie, dass der PC wirklich neu aufgesetzt wurde, und lassen Sie ihn als „Neues Gerät“ zu. |
| Passwort des Admin-Installers verloren | Ihr Installationspartner erstellt einen neuen Admin-Installer mit neuem Passwort. Bereits eingerichtete Admin-PCs laufen weiter. |
| Admin-PC gestohlen oder verloren | Melden Sie das sofort Ihrem Installationspartner (siehe „Sperren“). |
| Admin-Installer und Passwort gelangten an Unbefugte | Wie oben. Wer beides hat, kann einen eigenen Admin-PC einrichten, bis der Anbieter die Schlüssel sperrt. |

## Sperren

Ein verlorener oder fremder Admin-PC lässt sich sperren, indem der Anbieter eine **Sicherheitsliste** erstellt und Sie sie im Bereich „Updates“ einlesen. Danach gelten die gesperrten Ausweise nicht mehr; eine vorher gültige Einstellung des gesperrten PCs bleibt in Betrieb, bis ein anderer Admin-PC neu signiert, und das Dashboard fordert dazu auf.

**Das ist in 1.0 noch nicht möglich.** Die PCs verstehen und verteilen Sicherheitslisten schon, aber der Anbieter kann sie erst mit Version 1.1 erstellen. Bis dahin gilt:

- Ein verlorener oder gestohlener Admin-PC bleibt gültig. Er ist durch sein Windows-Konto geschützt, aber nicht gesperrt.
- Ein gestohlener Admin-Installer samt Passwort lässt sich nicht widerrufen.
- Sicherheitsrelevante Vorfälle melden Sie Ihrem Installationspartner; er nennt Ihnen den Stand und mögliche Zwischenlösungen (zum Beispiel neue Installer für alle PCs).

Ein einzelner User-PC lässt sich dagegen schon heute im Dashboard sperren (siehe „PCs verifizieren und sperren“).
