---
id: entwickler-kundendaten-vaultwarden
titel: Kundendaten in Vaultwarden
kapitel: Entwicklung
reihenfolge: 15
zielgruppe: entwickler
ab_version: 0.48.22
schlagworte: [install-creator, vaultwarden, bitwarden, kundendaten, import, schlüssel]
siehe_auch: [entwickler-bauen-und-installieren]
---

# Kundendaten in Vaultwarden

Der Install-Creator speichert Kunden, Lizenzen, Signaturschlüssel, Kundenwurzeln mit Beitrittsschlüsseln und die Liste der gebauten Installer
ausschließlich in deinem Vaultwarden. Vorhandene Schlüssel liest er von dort und verwendet sie weiter,
neue hinterlegt er sofort dort. Auf dem Rechner bleibt davon nichts, auch keine verschlüsselte Kopie.

## Alte Daten übernehmen (einmalig)

### 1. Vorbereiten
1. Prüfe, dass es von Vaultwarden eine aktuelle Sicherung gibt, und zwar von der Datenbank **und** vom Ordner
   `attachments`. Die Kundendaten sind ein Anhang; eine Sicherung nur der Datenbank enthält sie nicht. Künftig
   liegen die Schlüssel nur dort.
2. Schließe den alten Install-Creator und verwende ihn ab jetzt nicht mehr. Was du dort noch anlegst,
   fehlt im Tresor.

### 2. Alte Dateien finden
Sie liegen auf dem Rechner, auf dem du bisher Installer gebaut hast. Drücke `Windows + R` und gib ein:

```
%LOCALAPPDATA%\HaelpMi.InstallCreator\
```

Der Ordner heißt mit **Punkt**. `HaelpMi-InstallCreator` mit Bindestrich ist ein anderer Ordner.

| Datei | Inhalt |
|---|---|
| `kundenregister.json` | Kunden |
| `test-kundenregister.json` | Testkunden |
| `lizenzregister.json` | ausgestellte Lizenzen |
| `lizenzschluesselpaare.json` | private Signaturschlüssel, **im Klartext** |
| `next-customer-number.txt` | alter Zähler, oft nicht vorhanden |

Nicht jede Datei muss da sein.

### 3. Rechner für den Import wählen
- **Am besten der alte Rechner:** Starte dort einmal den neuen Install-Creator. Er liest die Dateien an
  ihrem Ort und schreibt direkt in Vaultwarden. Kopieren ist nicht nötig, und auf allen anderen Rechnern
  genügt danach die Anmeldung.
- **Geht das nicht:** Kopiere den Ordner auf einen verschlüsselten USB-Stick (z. B. BitLocker To Go) und
  wähle im Assistenten direkt den Stick. Nicht auf den neuen Rechner kopieren und nicht per E-Mail, Chat
  oder Cloud-Speicher schicken: Die Dateien enthalten die privaten Schlüssel.

### 4. Bitwarden-CLI installieren
Öffne eine Eingabeaufforderung und führe aus:

```
winget install Bitwarden.CLI
```

Die Variante über `npm` wird nicht unterstützt.

### 5. Anmelden
1. Starte den Install-Creator über `tools\InstallCreator\Start.cmd`.
2. Trage die Adresse deines Vaultwarden (mit `https://`), E-Mail und Master-Passwort ein.
3. Verlangt dein Konto einen zweiten Faktor, erscheint ein Feld für den Code. Bei „E-Mail“ zuerst ohne
   Code auf „Anmelden“ klicken, dann kommt die Nachricht mit dem Code.
   Möglich sind Authenticator-App, E-Mail und YubiKey (OTP), nicht Passkey/FIDO2 und Duo.
4. Beim allerersten Mal fragt das Programm, ob es mit einem leeren Bestand beginnen soll: „Ja“. Erstelle
   Installer für Bestandskunden erst nach dem Import, sonst bekommen sie neue Schlüssel. Kommt die
   Frage später noch einmal, wähle „Nein“ und prüfe Konto und Eintrag in Vaultwarden.

Gemerkt werden nur die Adresse und eine zufällige Gerätekennung, damit Vaultwarden den Rechner
wiedererkennt. Die Anmeldung dauert einige Sekunden und lässt sich abbrechen.

### 6. Importieren
1. Öffne den Reiter „Kundendaten“ und wähle „Alte Daten übernehmen …“.
2. Schritt 1: Der Standardordner ist eingetragen. Liegen die Dateien auf einem Stick, wähle
   „Anderen Ordner wählen …“. Dann „Weiter“.
3. Schritt 2: Vergleiche die Zahlen mit dem, was du erwartest, und lies die Hinweise. Bis hierher ist
   nichts gespeichert. Dann „Jetzt übernehmen“.
4. Schritt 3: Das Programm speichert direkt in Vaultwarden, lädt alles neu, vergleicht und prüft jeden Schlüssel mit einer Testsignatur.

Häufige Hinweise:

| Hinweis | Bedeutung |
|---|---|
| Kundennummer ist doppelt vergeben | Zu einer Nummer gibt es mehrere Kundenkreise. Alle bleiben erhalten. Beim Bauen wird der im Reiter „Lizenzen“ ausgewählte verwendet, sonst der älteste. Das Programm fragt vorher nach. |
| hat kein Schlüsselpaar | Der Installer stammt aus der Zeit vor den eigenen Schlüsseln je Kunde. Für neue Lizenzen zuerst einen neuen Installer mit derselben Nummer bauen und beim Kunden installieren. |
| Schlüsselpaar ist unbrauchbar | Der alte Schlüssel ist beschädigt. Die alten Dateien bleiben liegen. Suche eine ältere Sicherung der Datei `lizenzschluesselpaare.json`. |
| gehören zu keinem bekannten Kunden | Wird aufbewahrt, aber nirgends angezeigt. |
| Der Stand im Tresor bleibt | Der Kunde ist im Tresor schon mit anderen Angaben gespeichert. Der alte Wert wird nicht übernommen. |

### 7. Prüfen
Sieh **vor** dem Löschen im Reiter „Lizenzen“ nach, ob deine Kunden und ihre Lizenzen da sind. Dafür
den Assistenten mit „Schließen“ beenden; die alten Dateien bleiben dann liegen. Danach den Assistenten
noch einmal durchlaufen. Er legt nichts doppelt an und zeigt 0 neue Einträge.

### 8. Alte Dateien löschen
Wähle in Schritt 4 des Assistenten „Alte Dateien sicher löschen …“ und bestätige. Der Knopf erscheint nur, wenn die
Prüfung fehlerfrei war. Gelöscht werden nur die Dateien im ausgewählten Ordner. Denke deshalb auch an:

- die Originale auf dem alten Rechner, falls du von einem USB-Stick importiert hast
- den USB-Stick (am besten neu formatieren)
- ältere Sicherungen, die den Ordner enthalten

Auf SSDs und USB-Sticks können trotz Überschreiben Reste bleiben. Sicher ist nur ein verschlüsseltes
Laufwerk (BitLocker).

## Kundenwurzel und Beitrittsschlüssel
Beim nächsten Installer für einen Kunden erzeugt das Programm einmalig dessen Kundenwurzel, zwei Beitrittsschlüssel
(User und Admin) und die Vertrauensliste und speichert sie in Vaultwarden. Danach verwendet es sie immer wieder.
Kundengruppe und Lizenzschlüssel eines Bestandskunden bleiben gleich. Du musst dafür nichts tun.

Ab dann speichert das Programm im Format 2. Ein älterer Install-Creator kann den Bestand nicht mehr öffnen und
meldet „neuere Format“. Aktualisiere deshalb alle Rechner, auf denen du Installer baust.

Die geheime Kundenwurzel verlässt Vaultwarden nur in den Arbeitsspeicher. Die Beitrittsschlüssel und das Passwort
liegen während des Kompilierens kurz als Dateien im Temp-Ordner, nur für dich lesbar. Das Programm löscht sie danach,
auch nach einem Fehler. Nach einem Absturz oder Stromausfall holt es das beim nächsten Start nach. Auf dem
Datenträger können gelöschte Dateien trotzdem Reste hinterlassen. Baue deshalb nur auf einem Rechner mit
verschlüsseltem Laufwerk (BitLocker).

**Vorsicht beim Zurückspielen einer Sicherung:** Ist sie älter als der erste Installer mit Kundenwurzel, fehlt die
Kundenwurzel danach. Der nächste Build erzeugt eine neue, und die schon ausgelieferten Installer dieses Kunden passen
nicht mehr dazu. Verteile dann an alle Geräte des Kunden neue Installer.

Meldet das Programm „beschädigt“, lade die Kundendaten neu. Hilft das nicht, stelle Vaultwarden aus der Sicherung
wieder her.

## Im Alltag
- Jede Änderung wird sofort gespeichert. Einen Speichern-Knopf gibt es nicht.
- Arbeitest du an zwei Rechnern, holt „Neu laden“ im Reiter „Kundendaten“ den aktuellen Stand. Bei
  gleichzeitigen Änderungen führt das Programm beide zusammen.
- Speichern dauert etwa 10 bis 20 Sekunden.
- Den Eintrag „HälpMi InstallCreator – Kundendaten“ in Vaultwarden nicht umbenennen oder bearbeiten und seine
  Anhänge nicht löschen. Zwei Anhänge sind normal: der aktuelle Stand und sein Vorgänger. Im Browser lassen sie sich
  nicht lesen, weil sie zusätzlich verschlüsselt sind.

## Wenn Vaultwarden nicht erreichbar ist
Ohne Vaultwarden lassen sich keine Installer und keine Lizenzen erstellen. Das ist Absicht: Sonst gäbe
es Installer, deren Schlüssel nirgends gesichert sind.

1. Öffne die Adresse im Browser. Lädt sie nicht, prüfe Netzwerk, VPN und den Server.
2. Lädt sie, starte den Install-Creator neu und melde dich erneut an.
3. Brach gerade ein Build ab, starte ihn danach einfach noch einmal mit derselben Kundennummer. Kunde
   und Schlüssel werden weiterverwendet.

| Meldung | Was tun |
|---|---|
| Der Eintrag ist nicht mehr im Tresor | In Vaultwarden im Papierkorb nachsehen und wiederherstellen. |
| liegt im Papierkorb oder Archiv | In Vaultwarden wiederherstellen, dann erneut anmelden. |
| speichert ihre Daten dauerhaft neben dem Programm | Den genannten Ordner `bw-data` umbenennen oder die CLI mit `winget` installieren. |
| Im Tresor gibt es 2 Einträge | In Vaultwarden den Eintrag ohne Anhänge umbenennen. Haben beide Anhänge, nichts löschen und den mit den neueren Daten behalten. |
| unvollständig oder beschädigt | Vaultwarden aus der Sicherung wiederherstellen, Datenbank und Ordner `attachments` vom selben Zeitpunkt. Geht das nicht, siehe „Vorgänger verwenden“. |
| Der Anhang ließ sich nicht herunterladen | Den Anhang im Browser herunterladen. Geht das auch nicht, stimmt meist die Einstellung `DOMAIN` von Vaultwarden nicht mit der Adresse überein. |
| ließen sich nicht speichern (413, „too large“ oder „limit exceeded“) | Vaultwarden oder der Proxy davor begrenzt die Größe von Anhängen. Die Grenze erhöhen (nginx: `client_max_body_size`). |
| neuere Format | Den Install-Creator auf diesem Rechner aktualisieren. |

### Vorgänger verwenden
Nur, wenn der aktuelle Anhang fehlt oder beschädigt ist und keine Sicherung hilft. Die letzte Änderung (z. B. der
zuletzt angelegte Kunde mit seinem Schlüssel) geht dabei verloren.

1. Schließe den Install-Creator auf allen Rechnern und sichere Vaultwarden, wie es ist.
2. Öffne den Eintrag „HälpMi InstallCreator – Kundendaten“ in Vaultwarden zum Bearbeiten.
3. Kopiere den Wert von `vorgaenger-stand` nach `stand` und den Wert von `vorgaenger-schluessel` nach
   `schluessel`. Speichern.
4. Starte den Install-Creator und prüfe im Reiter „Lizenzen“, welche Kunden da sind.
