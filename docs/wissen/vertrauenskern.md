# Vertrauenskern (`HaelpMi.Core/Vertrauen`)

Prüft Signaturen, Ausweise und Rollen für signierte Konfiguration, Update-Freigabe und Vertrauensliste. Grundlage ist
der Plan „Auto-Update und Absicherung für 1.0“ (Abschnitt A). Die Installation nutzt ihn für die Ausweise
(`installer-schluessel.md`), Konfiguration, Gerätestatus und Abmeldung seit AP 4 (`signierte-konfiguration.md`); die Anbieter-Signatur der Update-Pakete prüft der Update-Dienst (`update-dienst.md`).

## Umschlag

Acht Felder in fester Reihenfolge, jedes als Länge (4 Byte, Big Endian) und Inhalt:

| Nr. | Feld | Inhalt |
|---|---|---|
| 1 | Kennung | `HaelpMi.Umschlag` (ASCII) |
| 2 | Art | 2 Byte: 1 Konfiguration, 2 Freigabe, 3 Aktualitätsantwort, 4 Update-Meldung, 5 Vertrauensliste, 6 Abmeldung |
| 3 | Formatversion | 2 Byte, derzeit 1 |
| 4 | Kundengruppe | 16 Byte, GUID in Textreihenfolge (Big Endian) |
| 5 | Inhalt | Original-Bytes |
| 6 | Ausweis | Gerätezertifikat (DER), höchstens 4 KiB; leer bei der Vertrauensliste |
| 7 | Zwischenstelle | ausstellendes Zertifikat (DER), höchstens 4 KiB; leer bei der Vertrauensliste |
| 8 | Signatur | ECDSA P-256 mit SHA-256, 64 Byte (r und s hintereinander) |

Signiert sind die Bytes der Felder 1 bis 7 samt Längen, also alles vor der Signatur. Ausweis und Zwischenstelle gehören
dazu, weil der Inhaber eines Beitrittsschlüssels für jeden öffentlichen Schlüssel einen Ausweis mit beliebiger Geräte-ID
ausstellen kann. Wären sie nicht mitsigniert, könnte er einer echten Nachricht einen anderen Absender anhängen.

Höchster Inhalt: Konfiguration 1 MiB, Vertrauensliste 256 KiB,
Freigabe 64 KiB, sonst (Aktualitätsantwort, Update-Meldung, Abmeldung) 8 KiB. Weil ECDSA-Signaturen umformbar sind, wird ein Umschlag nie über seinen Gesamt-Hash
wiedererkannt, sondern über den Inhalt (Feld 5). Das gilt auch für den „Hash der Freigabe“ in der Aktualitätsantwort.

| Art | Unterschreibt |
|---|---|
| Konfiguration, Freigabe | Admin-Ausweis |
| Aktualitätsantwort, Update-Meldung, Abmeldung | Geräteausweis (Rolle User), auch auf einem Admin-PC |
| Vertrauensliste | nur die Kundenwurzel |

## Ausweise

Kette aus genau drei Zertifikaten, alle ECDSA P-256 mit SHA-256:

| Glied | Vorgaben |
|---|---|
| Kundenwurzel | selbst signiert, `CA=true`, keine Pfadlänge 0, `KeyCertSign` |
| Zwischenstelle (Beitrittsschlüssel) | `CA=true`, `pathLen=0`, `KeyCertSign`, genau eine nicht kritische Rollen-Erweiterung (`AusweisFormat.RollenOid`) mit dem DER-UTF8String `Admin` oder `User` |
| Geräteausweis | `CA=false`, `DigitalSignature`, Name genau `CN=<Geräte-ID>` (Kleinbuchstaben, mit Bindestrichen, als PrintableString) |

`BasicConstraints` und `KeyUsage` sind kritisch, andere kritische Erweiterungen führen zur Ablehnung. Zeiten im
Zertifikat zählen nicht. Die Rollen-Erweiterung darf nicht kritisch sein, sonst lehnt `X509Chain` die Kette ab.

**Fingerabdruck** ist überall SHA-256 über den öffentlichen Schlüssel (SPKI), 64 kleine Hex-Zeichen, nicht der
Zertifikats-Hash. Sonst ließe sich eine Sperre durch Umformen der Zertifikatssignatur umgehen.

## Vertrauensliste

Inhalt als JSON:

```json
{
  "nummer": 2,
  "epoche": 2,
  "gesperrteAusweise": ["<Fingerabdruck>"],
  "gesperrteBeitrittsschluessel": ["<Fingerabdruck>"],
  "gueltigeAdminAusweise": ["<Fingerabdruck>"],
  "pflicht": []
}
```

- `nummer` steigt mit jeder Liste, `epoche` sinkt nie. **Jede neue Sperre eines Admins braucht eine höhere Epoche**,
  sonst lässt sich ein von ihm hochgezählter Konfigurationsstand nicht überholen.
- `gueltigeAdminAusweise` zählt nur für Ausweise eines gesperrten Beitrittsschlüssels. Eine Einzelsperre geht immer vor.
- `pflicht` nennt spätere Angaben, ohne die die Liste falsch verstanden würde. Geräte, die eine davon nicht kennen,
  lehnen die Liste ab. Andere unbekannte Angaben ignorieren sie.

## Geräteverzeichnis

Wird der Admin gesperrt, der das Verzeichnis signiert hat, bestätigt es keine Geräte mehr. Nennt es für eine Geräte-ID
einen anderen Schlüssel, wird dieser Ausweis trotzdem weiter abgelehnt, bis ein gültiger Admin neu signiert. Sonst
würde ausgerechnet eine Sperre nachgemachte Ausweise gültig machen.

## Pflichten der Aufrufer

- Die Kundenwurzel nur aus einer für normale Nutzer nicht beschreibbaren Datei laden.
- Die höchste Vertrauensliste und den höchsten Freigabestand dauerhaft und geschützt speichern und bei jeder Prüfung
  übergeben. Ohne sie gibt es keinen Schutz vor Replay.
- `PruefeGespeicherteKonfiguration` nur für die eigene Datei verwenden, nie für empfangene Daten. Der Kern kann nicht
  erkennen, ob diese Datei vor der Sperre angenommen oder später von einem lokalen Nutzer hingelegt wurde.
- Vor der Übernahme `KonfigurationsStand` bzw. `FreigabeStand` prüfen. Die Geräte-ID stammt dabei aus dem Ausweis.
- Nennt der Inhalt selbst eine Geräte-ID, muss sie mit der im Ausweis übereinstimmen.
- Zwei Freigaben mit gleicher Epoche und Nummer, aber anderem Inhalt erkennt `FreigabeStand` nicht (z. B. wenn zwei
  Admins gleichzeitig freigeben). Wie damit umzugehen ist, legt der Einbau der Freigabe (AP 7) fest.

`VertrauenFormatTests` prüft fest eingecheckte Daten, damit die Formate nicht versehentlich brechen.
