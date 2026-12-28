# 0003 – Update-Rollout: einmalige Freigabe, Wellen, Self-Bootstrap

- Datum: 2026-08-11 (einmalige Freigabe), 2026-08-16 (Wellen-Rollout, Self-Bootstrap), 2026-09-22 (inaktiv auf `release-1.0-MVP`)
- Status: angenommen, teilweise ersetzt durch 0012 (2026-12-07; die Swap-Pipeline ist kein vorgesehener Weg mehr); Self-Bootstrap nur im Legacy-Stand umgesetzt
- Entschieden von: Repo-Owner

## Änderung vom 2026-12-07
Regeländerung vom Repo-Owner am 07.12.2026 angenommen (Vorgang v-bf37c0348d0f, Wahl A).
Einzelheiten: `0012-auto-update-und-vertrauensmodell.md`.

- Pakete verteilen in 1.0 nur Admin-Geräte. Aktualisierte User-Geräte geben sie nicht weiter.
- Statt Testping vor der Übernahme: stiller Update-Installer, Selbsttest danach, automatischer Rückweg. Die
  Peer-Bestätigung bleibt als erste Welle mit genau einem Gerät erhalten.
- Der Admin gibt eine Version zuerst nur für den eigenen PC frei, nach dessen Selbsttest einmal für alle Geräte.
  Nach einer Sperre (neue Epoche) signiert er die laufende Freigabe neu (direkte Folge des Plans, Festlegung der Projektleitung, siehe 0012).
- Unverändert: keine manuellen Stufen bei der Verteilung, automatische Wellen, Jitter, Retry-Obergrenze, Fehlermeldung an
  den Admin, Not-Aus pro Kreis.

Der folgende Text ist der Stand vor dieser Änderung.

## Kontext
Der Umsetzungs-Prompt Teil 2 (Abschnitt 11) sah ein gestaffeltes Freigabekontingent vor, bei dem
der Admin Stufe für Stufe freigibt (1 → 2 → 4 → 8 Geräte). Das war in der Bedienung umständlich.
Ein Schlag auf die gesamte Kundengruppe birgt bei einer fehlerhaften Version aber ein großes
Risiko. Außerdem konnte die allererste Maschine einer Gruppe über die P2P-Kaskade nie
aktualisiert werden, weil das Wellen-Gate einen bereits aktualisierten Peer voraussetzt.

## Entscheidung
- Der Admin gibt jede Version genau einmal frei; danach verbreitet sich das Update automatisch P2P
  (jedes erfolgreich aktualisierte Gerät gibt es beim nächsten Boot-Call weiter). Keine Stufen-UI.
- Die Wellenbreite ergibt sich automatisch: Ein Gerät aktualisiert erst, wenn laut eigenem
  P2P-Wissen mindestens so viele Peers die Version haben, wie es selbst in der deterministischen
  Warteschlange vor sich hat (`UpdateOrchestrator.IsMyTurn`). Kein zentraler Zähler.
- Unverändert: lokaler Testping und mindestens eine Peer-Bestätigung vor jeder Übernahme, Jitter,
  Retry-Obergrenze, Fehlermeldung an den Admin, Not-Aus pro Kreis.
- Self-Bootstrap (Legacy): ein vom Install-Creator erzeugter `HaelpMi.UpdateBootstrapper`
  aktualisiert die erste Maschine direkt gegen den lokalen Update-Dienst. Ein automatischer
  Mailversand an Kunden war vorgemerkt, aber nicht umgesetzt.
- Auf `release-1.0-MVP` ist die gesamte Update-Pipeline inaktiv (Code als
  `DEPRECATED für release-1.0-MVP` markiert, Dienst wird nicht installiert); Updates erfolgen
  manuell per Installer. Reaktivierung in einem späteren Release über eigene Tickets.

## Folgen
- Abschnitt 11 des Umsetzungs-Prompts Teil 2 ist in diesem Punkt überholt.
- Sicherheits-Tickets zur Update-Pipeline (#122, #123) bleiben bis zur Reaktivierung offen.
