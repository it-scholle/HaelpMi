# Handtest 1.0 <Datum> (Stand <Commit>)

Kopie dieser Vorlage nach `docs/generalprobe/handtest-<Datum>.md`, ausfüllen, im PR verlinken. Ablauf: `docs/handbuch/entwickler-generalprobe-1.0.md`, Checkliste: `docs/handbuch/handtest-1.0-hannes.md`.

Durchgeführt von: …    Ergebnis: ✅ / ❌    Handgriffe an B und C ab Schritt 8: 0 / <Anzahl, wo>

VM-Zustand vor dem Lauf (nur Windows aktuell; .NET SDK, Inno Setup und Bitwarden-CLI kommen im Lauf auf A dazu): 9110 (A) · 9111 (B) · 9112 (C) auf Snapshot clean-base zurückgesetzt: ☐  Uhrzeit synchron: ☐  Kundengruppe: <nur Kürzel, kein Klartext>

| Datei | SHA-256 | Quelle |
|---|---|---|
| Creator-Paket 0.46.1 (ZIP) | | Übergabe Projektleitung |
| Creator-Paket 1.0 (ZIP) | | Übergabe Projektleitung |
| Admin-Installer 0.46.1 (selbst gebaut) | | Creator 0.46.1 |
| Admin-Installer 1.0.0 (selbst gebaut) | | Creator 1.0 |
| Quellstand 1.0.1 (ZIP, nur auf A) | | Übergabe Projektleitung |
| Update-Paket 1.0.1 (Datei, Manifest; selbst gebaut) | | `tools\UpdatePaket\update-paket-bauen.ps1` |

| # | Uhrzeit | Gerät | Ergebnis ✅/❌ | Beobachtung (Meldungen im Wortlaut, Fundstelle im Log) |
|---|---|---|---|---|
| 1 | | | | |
| 2 | | | | |
| 3 | | | | |
| 4 | | | | |
| 5 | | | | |
| 6 | | | | |
| 7 | | | | |
| 8 | | | | |
| 9 | | | | |
| 10 | | | | |
| 11 | | | | |
| 12 | | | | |
| 13 | | | | |

Zusatzläufe: C aus ☐ · Zwei Sitzungen ☐ · Rückweg ☐ · Stromausfall ☐ · Gesperrter Admin ☐ · Update-Dateien einlesen ☐ · Win+L ☐ · Neustart im Update ☐ · Hinweis ignorieren ☐ · Admin-Update im Alarm ☐ · Deinstallation ☐

Funde (Issue-Nummer oder „Vorschlag“): …
Anhänge: agent.log, audit.log, Betriebs-Log des Update-Dienstes je Gerät.
