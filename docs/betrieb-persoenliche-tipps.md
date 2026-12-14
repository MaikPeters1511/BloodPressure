# Betrieb: Persönliche Tipps und LM Studio

Bezug: Epic 11, [ADR 0008](adr/0008-lokales-llm-lm-studio.md), [Regelwerk](../UserStories/tipp-regelwerk.openspec.md).

## Stand
- Die Tipps kommen **aus dem Regelwerk**. Ein Modell wird nur mit `Insights__UseModel=true` gefragt (Standard `false`).
- Der Client spricht eine OpenAI-kompatible Schnittstelle (`Llm__Endpoint`, `Llm__Model`, optional `Llm__ApiKey`). Zeitlimit `Insights__TimeoutSeconds` (60), ein Wiederholversuch; nach 4 Fehlern in Folge wird das Modell 30 Sekunden nicht angesprochen. Weiterleitungen werden nicht befolgt.
- Lastgrenzen (nur Modellaufrufe): unveränderte Daten 24 Stunden aus dem Zwischenspeicher, `Insights__CooldownMinutes` (10) je Nutzer, `Insights__MaxConcurrent` (2), darüber 429. Alles liegt im Arbeitsspeicher **einer** Instanz; Widerruf und Löschen des Profils verwerfen die Tipps.
- **Nicht in Produktion einschalten:** Qualitätstest mit fachlicher Prüfung steht aus.
- Das Modell wird auch später nicht gefragt, wenn eine Messung stark erhöht ist oder zu wenige Messungen vorliegen.
- Die Funktion ist **standardmäßig aus** (`Insights__Enabled=false`, alle Aufrufe unter `/api/v1/insights` liefern 404).
- Die Inhalte sind **fachlich nicht freigegeben**. Nicht für echte Nutzer einschalten, bevor die Freigabe im Regelwerk dokumentiert ist.

## Einschalten (nur Entwicklung und fachliche Prüfung)
1. API mit `Insights__Enabled=true` starten. Die Migration `AddInsightsConsent` muss angewendet sein (in `Development` automatisch).
2. Der Nutzer willigt im Profil ein („Persönliche Tipps“); ohne Einwilligung antwortet die API mit 403.
3. Navigationspunkt (Web) und Profilabschnitt (Web und App) erscheinen nur, wenn der Server die Funktion anbietet.

## Ausschalten
`Insights__Enabled` entfernen und die API neu starten. Gespeichert ist je Nutzer nur der Zeitpunkt der Einwilligung; Tipps werden nicht gespeichert.

## LM Studio (Vorbereitung für das Modell)
LM Studio ist eine **Desktop-Anwendung**. Der Aspire-AppHost startet sie nicht, er prüft nur, ob der lokale Server antwortet.

```bash
lms load llama-3.2-3b-instruct
```

```bash
lms server start
```

- Adresse und Modellname: Parameter `lmstudio-url` und `lmstudio-model` im AppHost (`Parameters__lmstudio-url`, `Parameters__lmstudio-model`).
- „Healthy“ im Dashboard heißt: Der Server antwortet. Es heißt **nicht**, dass ein Modell geladen ist; `/v1/models` listet auch nicht geladene Modelle.
- Modell wechseln: in LM Studio laden und `lmstudio-model` anpassen. Ein anderes Modell darf Texte für Nutzer erst liefern, wenn es den Qualitätstest mit fachlicher Prüfung bestanden hat (ADR 0008, `Insights__UseModel`).

## Hardware (gemessen am 2026-12-02)
Apple M5 Pro, 24 GB RAM: `llama-3.2-3b-instruct` (Q4_K_M, 2,02 GB) lädt in etwa 6 s, eine Antwort dauert etwa 3 s, zwei gleichzeitige Anfragen je 4 bis 4,6 s. Andere Hardware wurde nicht gemessen.

## Probe gegen LM Studio (2026-12-03)
10 synthetische Anfragen an `llama-3.2-3b-instruct` über den Client: Technik funktioniert (31 s gesamt), **4 von 10 Antworten bestanden die Prüfung**. Alle 5 englischen Anfragen wurden auf Deutsch beantwortet und deshalb verworfen. Auch angenommene Antworten siezten teils trotz Du-Vorgabe und waren sprachlich schwach.

```bash
LMSTUDIO_URL=http://localhost:1234/v1 LMSTUDIO_MODEL=llama-3.2-3b-instruct dotnet test --project Tests/CleanArchitecture.Tests -- --treenode-filter "/*/*/LmStudioManualTests/*"
```

## Probe mit Gemma 4 E4B (2026-12-03)
`gemma-4-e4b-it-mlx` (6,86 GB, Kontext 8192), gleicher Client und Prompt, 20 synthetische Anfragen:

| | Gemma 4 E4B (20) | Llama 3.2 3B (10) |
|---|---|---|
| Prüfung bestanden, Deutsch | 10 von 10 | 4 von 5 |
| Prüfung bestanden, Englisch | 10 von 10 | 0 von 5 |
| Antwortzeit | Median 3,5 s, höchstens 7,7 s | etwa 3 s |

Inhaltlich bleiben die Tipps sehr allgemein, unterscheiden sich zwischen 116/68 und 150/94 kaum, sind weniger konkret als der Regelkatalog und enthalten vereinzelt Grammatikfehler. Keine fachliche Prüfung, kleine Stichprobe: **das Modell bleibt ausgeschaltet.**

Beobachtet: Die .NET-Bibliothek reicht `minItems`/`maxItems` nur als Beschreibungstext weiter. Ohne Anzahl im Prompt lieferte Gemma eine leere Liste; die Anzahl steht deshalb im Prompt, und die Antwortprüfung verwirft leere oder zu lange Listen.

## Qualitätsschwelle mit festen Profilen (2026-12-14)
`TipQualitySet` enthält 12 synthetische Profile; 8 davon gehen ans Modell (nicht bei zu wenigen Messungen oder stark erhöhten Werten), je auf Deutsch und Englisch. Bestanden heißt: **jede** Antwort besteht die automatische Prüfung.

| Modell | angenommen | Antwortzeit (M5 Pro, 24 GB) | Schwelle |
|---|---|---|---|
| `llama-3.2-3b-instruct` | 6 von 16 | Median 2,9 s, höchstens 3,7 s | nicht bestanden |
| `gemma-4-e4b-it-mlx` | 13 von 16 | Median 3,6 s, höchstens 6,2 s | nicht bestanden |

Die drei verworfenen Antworten von Gemma (Deutsch) enthielten Tipps wie „Alkohol in Maßen genießen … Wenn du Alkohol trinkst“. Vermutlich greift der Wortfilter gegen Trinkempfehlungen bei „trinkst“; der Rat widerspricht allerdings auch dem Regelkatalog („je weniger, desto besser“).

```bash
LMSTUDIO_URL=http://localhost:1234/v1 LMSTUDIO_MODEL=gemma-4-e4b-it-mlx LMSTUDIO_REPORT=qualitaet.txt dotnet test --project Tests/CleanArchitecture.Tests -- --treenode-filter "/*/*/LmStudioQualityGateTests/*"
```

## Serverbetrieb
Für einen Server ist LM Studio nicht gedacht. Infrage kommt ein anderer Dienst mit OpenAI-kompatibler Schnittstelle (zum Beispiel der Server von llama.cpp oder vLLM) hinter derselben Konfiguration. **Beides wurde nicht erprobt.** Liegt der Dienst nicht auf demselben Rechner, verlassen Daten den Rechner; dafür braucht es in Produktion `Llm__AllowRemote=true`, sonst startet die API nicht.

## Datenschutz
- Ergebnisse leben nur im Speicher der geöffneten Seite.
- Protokolle: siehe [Sicherheitsprüfung](security/owasp-epic-11.md). Logdateien, die vor dieser Prüfung entstanden sind, können bei Fehlern Messwerte und Profildaten enthalten.
