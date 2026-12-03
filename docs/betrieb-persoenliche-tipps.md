# Betrieb: Persönliche Tipps und LM Studio

Bezug: Epic 11, [ADR 0008](adr/0008-lokales-llm-lm-studio.md), [Regelwerk](../UserStories/tipp-regelwerk.openspec.md).

## Stand
- Die Tipps kommen **aus dem Regelwerk**. Prompt, Antwortprüfung und Rückfall für ein Modell sind vorbereitet, aber **es ist noch kein Sprachmodell angebunden** (der Client zu LM Studio fehlt).
- `Insights__UseModel` (Standard `false`): Eingeschaltet liefert die API derzeit die Regel-Tipps mit dem Hinweis, dass die KI-Auswertung nicht verfügbar ist.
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

## Serverbetrieb
Für einen Server ist LM Studio nicht gedacht. Infrage kommt ein anderer Dienst mit OpenAI-kompatibler Schnittstelle (zum Beispiel der Server von llama.cpp oder vLLM) hinter derselben Konfiguration. **Beides wurde nicht erprobt.** Liegt der Dienst nicht auf demselben Rechner, verlassen Daten den Rechner; dafür braucht es in Produktion `Llm__AllowRemote=true`, sonst startet die API nicht.

## Datenschutz
- Ergebnisse leben nur im Speicher der geöffneten Seite.
- Protokolle: siehe [Sicherheitsprüfung](security/owasp-epic-11.md). Logdateien, die vor dieser Prüfung entstanden sind, können bei Fehlern Messwerte und Profildaten enthalten.
