---
id: entwickler-seiten-sofort
titel: Fenster sofort anzeigen, Daten nachladen (Muster und Test)
kapitel: Entwicklung
reihenfolge: 65
zielgruppe: entwickler
ab_version: 0.48.0
schlagworte: [geschwindigkeit, gerüst, platzhalter, nachladen, test, fenster]
siehe_auch: []
---

# Fenster sofort anzeigen, Daten nachladen

**Kurz:** Jedes Fenster zeigt zuerst sein Gerüst (Layout, Beschriftungen, Schaltflächen, Platzhalter). Daten, Agent-Antwort und Netz kommen danach. Der Test `GeruestSofortTests` (Core.Tests, läuft in der CI) prüft das am Quelltext.

Grundlage: AGENTS.md Teil A „Geschwindigkeit“ und Teil B „Ladevorgänge“. Zielwerte: `docs/wissen/wartezeit-konzept.md`. Die Regel gilt für alle Projekte mit Oberfläche (Entscheidung vom 18.12.2026); das Muster stammt aus Calypso (`seiten-sofort`).

## Was der Test prüft

1. **Kein Blockieren im Fenster-Code.** In `src/HaelpMi.UI` (Fenster und Controls), `src/HaelpMi.Config` und `src/HaelpMi.InstallCreator` steht kein `.GetAwaiter().GetResult()`, `.Result` oder `.Wait(` im UI-Thread-Code. Ausnahmen stehen mit Grund in der Liste `BlockierenErlaubt`.
2. **Fenster vor Wartepunkt.** In `OnStartup` der Config-App steht vor dem ersten Fenster-Aufruf kein `await`. Heute noch offen und deshalb in der Ausnahmeliste `WartenVorFensterErlaubt` (mit Grund): Agent-Ping vor Dashboard und Konfigurationsfenster.

Die Ausnahmelisten können nur schrumpfen: Folgt ein Eintrag der Regel schon, schlägt der Test fehl, bis er von der Liste genommen ist.

## Grenzen des Tests

Der Test erkennt nur blockierendes Warten und ein `await` vor dem ersten Fenster. IPC- oder Netzaufrufe im Konstruktor eines Fensters findet er nicht; das prüft der UI-Review (Prüfpunkt in AGENTS.md).

## Neues Fenster

- Konstruktor und `OnStartup` lesen keine Daten über IPC oder Netz und warten nicht auf den Agent.
- Daten nach `Show()` nachladen (`async`, mit Platzhalter), Fehler mit Hinweis anzeigen.
- Der Install-Creator zeigt zuerst das Anmeldefenster; das Hauptfenster erst nach der Anmeldung, weil ohne Tresor nichts anzuzeigen ist. Das ist gewollt und keine Ausnahme.
