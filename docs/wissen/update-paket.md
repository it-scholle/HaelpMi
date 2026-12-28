# Update-Paket und Manifest v2 (Arbeitspaket 5, #322)

Plan: `docs/plan/sicherheit-update-1.0.md`, Abschnitte A und C. Hier steht, was in Arbeitspaket 5 gebaut ist. Die Prüfung und
Installation auf dem PC (Update-Dienst, Freigabe durch einen Admin) folgt in den Arbeitspaketen 6 und 7.

## Was ein Paket ist

Pro Version zwei Dateien nebeneinander:

| Datei | Inhalt |
|---|---|
| `HaelpMi-Update-<Version>.exe` | Der stille Update-Installer (`installer/HaelpMi-Update.iss`), kundenneutral |
| `HaelpMi-Update-<Version>.manifest` | Das vom Anbieter signierte Manifest |

Bewusste Abweichung vom Plan („Ergebnis ist eine Datei“): Die Freigabe nennt Hash des Manifests **und** Hash des Pakets, der
Dienst prüft beide getrennt, und das Manifest (unter 4 KiB) wird oft verteilt und geprüft, ohne 60 MB zu bewegen. Das
Dashboard (Arbeitspaket 7) liest beide Dateien zusammen ein. Ein Container wäre später ohne Formatbruch möglich.

## Manifest v2

Eine Datei, Felder als Länge (4 Byte, Big Endian) und Inhalt in fester Reihenfolge:

| Nr. | Feld |
|---|---|
| 1 | Kennung `HaelpMi.UpdateManifest` |
| 2 | Formatversion (2 Byte, derzeit 2; Version 1 war nur der Hash des Pakets) |
| 3 | Produkt (`HaelpMi`) |
| 4 | Version (`HAUPT.NEBEN.FIX`) |
| 5 | Kleinste Ausgangsversion (Brückenversion) |
| 6 | Architektur (1 x64, 2 ARM64) |
| 7 | Kanal (1 produktiv, 2 Test) |
| 8 | Größe des Pakets (8 Byte) |
| 9 | SHA-256 des Pakets (32 Byte) |
| 10 | Anzahl der Signaturen (2 Byte, 1 bis 8), dann je Signatur die Schlüsselkennung (8 Byte) und die Ed25519-Signatur (64 Byte) |

Signiert sind die Bytes der Felder 1 bis 9 samt Längen. Wer Version, Architektur, Kanal oder Hash ändert, macht jede Signatur
ungültig; ein altes echtes Paket lässt sich nicht als neue Version ausgeben. Hinter der letzten Signatur darf nichts stehen.
Die Datei ist höchstens 4 KiB groß. Das Format bleibt dauerhaft lesbar (Plan Abschnitt A).

Die **Schlüsselkennung** sind die ersten 8 Byte von SHA-256 über den öffentlichen Schlüssel. Sie wählt nur den Kandidaten; geprüft
wird immer mit dem Schlüssel im Programm.

## Prüfregeln (`HaelpMi.Core.Updates.UpdateManifestPruefer`)

Reihenfolge schützt die teuren Schritte:

1. **Rahmen:** beschädigt, abgeschnitten, verlängert, zu groß, unbekannte Formatversion → `Beschaedigt`.
2. **Signatur:** Eine gültige Signatur eines bekannten, nicht gesperrten Schlüssels genügt. Unbekannte Schlüssel in der Liste
   werden übergangen (so trägt ein Manifest schon den Schlüssel der nächsten Version). Nur gesperrte → `SchluesselGesperrt`,
   sonst `SignaturUngueltig`.
3. **Eignung für dieses Gerät:** Produkt, Architektur, Kanal (ein Testpaket nie auf einem Produktivgerät), Version höher als die
   installierte, installierte Version mindestens die kleinste Ausgangsversion.
4. **Paket:** Größe und SHA-256, gestreamt.

Bekannt sind die im Programm eingebauten Schlüssel (Update und Reserve). Gesperrte Schlüssel liefert später die Vertrauensliste
bzw. ein Update des Anbieters (Arbeitspaket 12).

Nicht Teil dieser Prüfung, weil es das Gerät oder den Kunden betrifft: Freigabe durch einen Admin, laufende Nummer, „Version hier
nicht schon gescheitert“. Das ist Arbeitspaket 6 und 7.

Das alte Manifest v1 (`UpdatePackageVerifier`, nur der Hash war signiert) bleibt als stillgelegter Code bestehen, bis die alte
Pipeline in Arbeitspaket 6 und 7 ersetzt wird. Es wird nirgends aufgerufen und darf nicht mit den echten Schlüsseln benutzt werden.

## Der Update-Installer

`installer/HaelpMi-Update.iss`, gestartet später still als SYSTEM durch den Update-Dienst. Er

- aktualisiert nur eine vorhandene Installation auf eine **neuere** Version (sonst Abbruch mit Eintrag im Setup-Log),
- installiert immer nach `C:\Program Files\HaelpMi`, mit `RedirectionGuard=yes` und derselben Ordnerprüfung wie die anderen Installer,
- lässt `deployment.json`, `installed-by.json`, `ausweise.json`, `vertrauensliste.bin`, Geräte-ID, Einstellungen und alle Schlüssel
  unverändert, fasst `%ProgramData%\HaelpMi` nicht an und hat keine Beitrittsschlüssel und kein Passwort,
- hat weder `[Run]` noch `[Icons]`: Als SYSTEM laufen `[Run]`-Einträge in Sitzung 0 und persönliche Ordner zeigen auf das Profil von
  SYSTEM. Den Agent startet und die Autostart-Aufgabe richtet der Helfer des Dienstes ein,
- beendet Agent, Dashboard und Hinweisprogramm, kopiert die Dateien, erneuert die Firewall-Regel des Agents und setzt die
  Ordnerrechte wie die anderen Installer,
- bindet den **Deinstallations-Code** aus `HaelpMiDeinstallation.iss.inc` ein. Jede Installation über eine vorhandene ersetzt deren
  Deinstallations-Code; ohne ihn blieben nach einer späteren Deinstallation Datenordner, Schlüssel, Autostart-Aufgabe und
  Programmreste zurück (AP 0, U9–U13).

Gemeinsame Bausteine (Versionsvergleich, Ordnerprüfung, Firewall, Ordnerrechte) liegen in `installer/HaelpMiGemeinsam.iss.inc`,
die Namen und die Version in `installer/HaelpMiKonstanten.iss.inc`.

`/DTestVersion=<x.y.z>` überschreibt die Version beim Kompilieren; nur für die CI, die damit ein Update über eine installierte
Version prüft. Ein so gebautes Paket hat kein passendes Manifest und würde vom Dienst abgelehnt.

### Deinstallation als SYSTEM

Eine Softwareverteilung deinstalliert oft als SYSTEM. Normale Nutzer dürfen im Ordner `%ProgramData%\HaelpMi` Ordner anlegen, also
auch eine Umleitung (Junction) auf einen anderen Ordner. Festgelegt und in der CI geprüft: Der Deinstaller läuft mit
`RedirectionGuard=yes` und folgt einer solchen Umleitung nicht; Dateien außerhalb des Datenordners bleiben unberührt. Ob der
Datenordner dann vollständig entfernt wird, hängt von der Umleitung ab; der Deinstaller meldet es im Diagnoseprotokoll
`%ProgramData%\HaelpMi-uninstall-diagnostics.log`. Der Datenordner wird nur bei „Einstellungen entfernen“ (still immer) gelöscht.

## Signieren im Install-Creator

`HaelpMi.InstallCreator/Updates` (ohne Fenster, die Oberfläche ist als Mockup vorgeschlagen):

- `UpdatePaketAblauf` kompiliert den Update-Installer in einen Zwischenordner, holt **danach** den geheimen Schlüssel, signiert und
  gibt nur Installer und Manifest heraus. Passt der Dateiname nicht zur Version, wird nichts signiert.
- `BwTresor.HolenAsync` liest den Schlüssel aus der Vaultwarden-Notiz „HälpMi InstallCreator – Update-Schlüssel“ und prüft, dass
  das Feld `oeffentlich` zum geheimen Teil passt. Der Schlüssel liegt nur im Arbeitsspeicher und wird nach dem Signieren überschrieben.
- Der Install-Creator hat bewusst keinen Verweis auf Core; sein Schreiber für das Manifest ist ein Duplikat, das ein Test mit dem
  Prüfer im Programm abgleicht. `HaelpMi.UpdateSigner` bindet dagegen die Format-Datei als Quelle ein.
- Für Kunden-Installer baut der Install-Creator die Nutzlast mit `-p:HaelpMiRelease=true` (Release-Gate).

## Mockup-Vorschlag für den Install-Creator (Entscheidung beim Auftraggeber)

Im Hauptfenster neben „Admin-Installer erstellen“ eine zweite Schaltfläche „Update-Paket erstellen“. Eingaben: Test oder Produktiv
(wie beim Installer), „Kleinste Ausgangsversion“ (Vorgabe: erste Version mit Update-Dienst). Ablauf im Protokollfeld: Nutzlast
bauen, Update-Installer kompilieren, Schlüssel aus Vaultwarden holen, signieren, Ausgabeordner öffnen. Meldung am Ende: Dateinamen
und Schlüsselkennung (nie der Schlüssel). Es gibt keine Auswahl des Schlüssels; der Reserveschlüssel erscheint nicht.
