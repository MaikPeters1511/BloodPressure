# Epic 11: Persönliche Tipps mit lokalem LLM (LM Studio, Llama 3.2) in .NET Aspire

> **Status:** proposed · **Priorität:** 6 · **Abhängigkeiten:** Epic 1 (Auth), Epic 4 (Statistik/Klassifikation), Epic 9 (Schnittstelle `IInsightGenerator`, Anbieter LM Studio) · **Agenten:** architect, sec, ai, backend, frontend, devops, qa, doc
> Ablage: `UserStories/epics/epic-11-lokale-ki-tipps.openspec.md`

## 1. Proposal (Why & What)
- **Why:** Zahlen allein sagen vielen Nutzern wenig. Wer seine Werte versteht und konkrete, alltagstaugliche Hinweise bekommt (Salz, Bewegung, Schlaf, Messzeitpunkt, Messtechnik), hat bessere Chancen, seine Werte zu verbessern. Blutdruckwerte sind Gesundheitsdaten (DSGVO Art. 9): Die Auswertung soll **lokal** laufen, ohne dass Daten an einen Cloud-Dienst gehen.
- **What Changes:** Die API erzeugt auf Anfrage **persönliche Tipps** aus den **aggregierten** Kennzahlen des Nutzers (Epic 4). Das Sprachmodell **Llama 3.2** läuft in **LM Studio** (Desktop-Anwendung mit OpenAI-kompatiblem lokalem Server, auf dem Mac mit GPU-Beschleunigung). LM Studio wird im **Aspire-AppHost** als **externer Dienst** eingebunden (Adresse, Modellname, Health-Check); Aspire startet LM Studio nicht selbst. **Beobachtungen, Tipps und Arzthinweis kommen aus einem Regelwerk mit fachlich geprüftem Tipp-Katalog** ([ADR 0008](../../docs/adr/0008-lokales-llm-lm-studio.md)); freie Modelltexte sind standardmäßig ausgeschaltet. Blazor und MAUI zeigen die Tipps an.
- **Entscheidung (2026-12-02):** LM Studio statt Ollama. Grund: Auf macOS reicht Docker keine GPU durch, ein Ollama-Container liefe nur auf der CPU und wäre langsam; LM Studio läuft direkt auf dem Host mit GPU. Das deckt sich mit Epic 9, wo LM Studio der Standardanbieter ist.
- **Beziehung zu Epic 9:** Epic 9 definiert `IInsightGenerator`, Einwilligung, Resilienz und den Anbieter (LM Studio, OpenAI optional). Dieses Epic baut darauf den Use Case „Tipps“ mit Regelwerk, Prüfer und Oberfläche. Die gemeinsamen Teile (Schnittstelle, Einwilligung, Polly) entstehen **einmal** hier; T9.2 bis T9.4 gelten damit als abgedeckt.
- **Impact:** AppHost (externer Dienst), Application (Use Case, Regelwerk), Infrastructure (`IChatClient` über OpenAI-kompatiblen Endpunkt, Polly), API (Endpunkte, Migration für die Einwilligung), Contracts (Refit, JSON-Kontext), Blazor und MAUI (Seite „Tipps“, Einwilligung im Profil), README, ADR 0008.
- **Wichtig:** Keine Diagnose, keine Medikamenten- oder Dosierungsempfehlung. Jede Antwort enthält einen festen Haftungshinweis, der **nicht** vom Modell kommt.

## 2. User Stories
- Als Nutzer möchte ich nach meinen Messungen konkrete Tipps bekommen, damit ich meine Werte gezielt verbessern kann.
- Als Nutzer möchte ich, dass meine Daten dafür meinen Rechner/Server nicht verlassen, damit meine Gesundheitsdaten privat bleiben.
- Als Nutzer möchte ich die Funktion ausdrücklich einschalten und jederzeit wieder ausschalten können.
- Als Nutzer möchte ich bei auffälligen Werten klar gesagt bekommen, dass ich ärztlichen Rat einholen soll, unabhängig davon, was das Modell schreibt.
- Als Entwickler möchte ich das Modell lokal in LM Studio laufen lassen, den AppHost auf diesen Dienst zeigen lassen und in Tests das Modell durch einen Fake ersetzen.

## 3. Requirements (Delta)

### ADDED Requirements

#### Requirement: LM Studio als externer Dienst im AppHost
Das System SHALL im AppHost LM Studio als externen Dienst (`AddExternalService`) mit konfigurierbarer Adresse (Standard `http://localhost:1234`) einbinden und der API Adresse und Modellname nur über Umgebungsvariablen/Aspire-Referenzen geben. Der Health-Check SHALL den Endpunkt `/v1/models` prüfen und im Aspire-Dashboard sichtbar machen.

##### Scenario: LM Studio läuft
- **GIVEN** LM Studio läuft mit gestartetem lokalen Server und geladenem Modell
- **WHEN** der AppHost startet
- **THEN** meldet die Ressource „gesund“ und die API erhält Adresse und Modellname

##### Scenario: LM Studio läuft nicht
- **GIVEN** LM Studio ist nicht gestartet
- **WHEN** der AppHost startet
- **THEN** startet die API trotzdem, die Ressource zeigt „nicht gesund“, und Tipps kommen regelbasiert (siehe Ausfallsicherheit)

#### Requirement: Nur aggregierte Daten im Prompt
Das System SHALL dem Modell ausschließlich Kennzahlen übergeben (Zeitraum, Anzahl, Mittel/Min/Max von Systolisch, Diastolisch, Puls, Anteil je ESC-2024-Kategorie, Trend gegenüber dem Vorzeitraum, Streuung, Anteil Morgens/Abends) und optional Alter und BMI, wenn der Nutzer sie im Profil hinterlegt hat und zustimmt. Es SHALL keine `UserId`, keine E-Mail, keine Einzelmessung mit Zeitstempel und keinen freien Text enthalten.

##### Scenario: Prompt-Inhalt
- **GIVEN** ein Nutzer mit Messungen und Profil
- **WHEN** Tipps angefordert werden
- **THEN** enthält der an das Modell gesendete Prompt weder UserId noch E-Mail noch Rohdatensätze noch Zeitstempel einzelner Messungen (im Test nachgewiesen)

#### Requirement: Einwilligung
Das System SHALL Tipps nur erzeugen, wenn der Nutzer ausdrücklich zugestimmt hat (Zeitpunkt gespeichert, Widerruf jederzeit, Widerruf löscht gespeicherte Tipps).

##### Scenario: Ohne Einwilligung
- **GIVEN** keine Einwilligung
- **WHEN** `POST /api/v1/insights` aufgerufen wird
- **THEN** antwortet die API mit 403 und ruft das Modell nicht auf

##### Scenario: Widerruf
- **GIVEN** eine erteilte Einwilligung und zwischengespeicherte Tipps
- **WHEN** der Nutzer widerruft
- **THEN** sind die zwischengespeicherten Tipps gelöscht und weitere Anfragen liefern 403

#### Requirement: Tipps aus geprüftem Katalog, Modell standardmäßig aus
Das System SHALL Beobachtungen und Tipps aus dem Regelwerk und einem fachlich geprüften Katalog (DE/EN) bestimmen. Das Modell SHALL nur aufgerufen werden, wenn `Insights__UseModel=true` gesetzt ist (Standard `false`). Die Einstellung SHALL erst für ein Modell aktiviert werden, das den Qualitätstest aus T11.8 mit fachlicher Prüfung bestanden hat.

##### Scenario: Standardkonfiguration
- **GIVEN** `Insights__UseModel` ist nicht gesetzt
- **WHEN** Tipps angefordert werden
- **THEN** stammen Beobachtungen und Tipps aus Regelwerk und Katalog (Quelle `rules`) und das Modell wird nicht aufgerufen

#### Requirement: Strukturierte, geprüfte Modellantwort
Bei `Insights__UseModel=true` SHALL das System das Modell eine strukturierte Antwort (JSON mit `tips`, per JSON-Schema im Aufruf vorgegeben) erzeugen lassen und sie vor der Auslieferung prüfen: gültiges Schema, begrenzte Länge, vollständige Sätze, Sprache wie angefordert (DE/EN), keine Verbote (Diagnosen, Medikamente, Dosierungen, Nahrungsergänzungsmittel, Trink-, Kalium- und Fastenempfehlungen, Heilversprechen). Beobachtungen und Bewertungen der Werte SHALL nie vom Modell kommen.

##### Scenario: Gültige Antwort
- **GIVEN** das Modell antwortet mit gültigem JSON ohne Verbote
- **WHEN** die Tipps ausgeliefert werden
- **THEN** enthalten sie 1 bis 5 Tipps mit Titel und Text und die Quelle `model`; die Beobachtungen stammen aus dem Regelwerk

##### Scenario: Verbotener Inhalt
- **GIVEN** das Modell nennt ein Medikament oder stellt eine Diagnose
- **WHEN** die Antwort geprüft wird
- **THEN** wird sie verworfen und stattdessen die regelbasierte Antwort geliefert (Quelle `rules`)

##### Scenario: Ungültige Struktur
- **GIVEN** das Modell antwortet nicht mit gültigem JSON
- **WHEN** die Antwort geprüft wird
- **THEN** wird (nach höchstens einem erneuten Versuch) die regelbasierte Antwort geliefert

#### Requirement: Regelbasierte Grundlage und Arzthinweis
Das System SHALL aus Kategorie, Trend und Messgewohnheiten ohne Modell die Beobachtungen, eine Liste von Tipps aus dem Katalog und den **Arzthinweis** bestimmen. Der Arzthinweis SHALL erscheinen, wenn im Zeitraum eine Messung im stark erhöhten Bereich lag oder der Durchschnitt bei ≥ 135/85 mmHg liegt (Grenze für Heimmessungen, siehe [Regelwerk](../tipp-regelwerk.openspec.md)), und SHALL **nicht** vom Modell abhängen.

##### Scenario: Auffällige Werte
- **GIVEN** eine Messung ≥ 180/110 im Zeitraum
- **WHEN** Tipps erzeugt werden
- **THEN** enthält die Antwort den festen Arzthinweis, auch wenn das Modell ihn nicht erwähnt oder nicht erreichbar ist

##### Scenario: Zu wenige Daten
- **GIVEN** weniger als 5 Messungen im Zeitraum
- **WHEN** Tipps angefordert werden
- **THEN** antwortet die API mit einem Hinweis, mehr Messungen zu erfassen, und ruft das Modell nicht auf

#### Requirement: Ausfallsicherheit
Bei aktiviertem Modell SHALL das System Modellaufrufe mit Timeout, höchstens einem Retry und Circuit Breaker absichern und bei Ausfall (LM Studio nicht gestartet, kein Modell geladen, Zeitüberschreitung) die regelbasierte Antwort (Quelle `rules`) mit 200 liefern, nie einen Stacktrace oder interne Fehler.

##### Scenario: Modell nicht erreichbar
- **GIVEN** `Insights__UseModel=true` und LM Studio antwortet nicht
- **WHEN** Tipps angefordert werden
- **THEN** kommt nach höchstens der konfigurierten Zeit die regelbasierte Antwort mit dem Hinweis, dass die KI-Auswertung gerade nicht verfügbar ist

#### Requirement: Last begrenzen
Das System SHALL die Erzeugung je Nutzer begrenzen (Wartezeit zwischen zwei Anfragen, Standard 10 Minuten, bei unveränderten Daten dasselbe Ergebnis aus dem Zwischenspeicher) und die gleichzeitigen Modellaufrufe insgesamt begrenzen (Standard 2).

##### Scenario: Schnelle Wiederholung
- **GIVEN** ein Nutzer hat gerade Tipps erzeugt
- **WHEN** er mit unveränderten Daten erneut anfragt
- **THEN** erhält er das zwischengespeicherte Ergebnis ohne neuen Modellaufruf

##### Scenario: Zu viele gleichzeitige Anfragen
- **GIVEN** die Grenze für gleichzeitige Modellaufrufe ist erreicht
- **WHEN** eine weitere Anfrage kommt
- **THEN** antwortet die API mit 429 und `Retry-After`

#### Requirement: Datenschutz im Betrieb
Das System SHALL weder Prompts noch Modellantworten noch Kennzahlen mit Personenbezug protokollieren (nur Dauer, Ergebnisquelle und Fehlerart) und SHALL keine Daten an Dienste außerhalb der konfigurierten Adresse (`Llm:Endpoint`) senden. Eine Cloud-Adresse SHALL nur mit ausdrücklicher Konfiguration möglich sein; Standard ist ausschließlich `localhost`.

##### Scenario: Log-Inhalt
- **WHEN** Tipps erzeugt wurden
- **THEN** enthalten die Logs weder Prompt noch Antworttext noch Messwerte

##### Scenario: Fremde Adresse
- **GIVEN** `Llm:Endpoint` zeigt auf einen Host, der nicht `localhost`/Loopback ist
- **WHEN** die Anwendung in Produktion startet
- **THEN** verlangt sie dafür eine ausdrückliche Freigabe in der Konfiguration (`Llm:AllowRemote=true`), sonst bricht der Start mit klarer Meldung ab

#### Requirement: Anzeige und Einwilligung in der Oberfläche
Das System SHALL in Blazor und MAUI eine Seite „Tipps“ und im Profil einen Schalter „Persönliche Tipps“ anbieten. Die Oberfläche SHALL während der Erzeugung eine Statusmeldung (`aria-live`) zeigen, Abbruch erlauben, den Haftungshinweis und den Arzthinweis immer anzeigen und die Quelle (`model`/`rules`) kenntlich machen.

##### Scenario: Tipps anzeigen
- **GIVEN** eine erteilte Einwilligung
- **WHEN** der Nutzer „Tipps erzeugen“ wählt
- **THEN** sieht er den Fortschritt, danach Beobachtungen und Tipps, den Haftungshinweis und bei Bedarf den Arzthinweis

### MODIFIED Requirements
_Entfällt._ (Epic 9 bleibt unverändert: Standardanbieter ist dort LM Studio, OpenAI per Konfiguration.)

### REMOVED Requirements
_Entfällt._

## 4. UI/UX Requirements
- **Komponenten:** Blazor `Pages/Insights.razor` (neuer Navigationspunkt „Tipps“), Abschnitt „Persönliche Tipps“ in `Profile.razor`; MAUI `InsightsPage` und `InsightsViewModel`, Schalter in `ProfilePage`.
- **State:** Einwilligung (Server), letztes Ergebnis (nur im Speicher der Seite), Lade- und Fehlerzustand.
- **i18n / a11y:** DE/EN (Prompt-Sprache folgt der Oberflächensprache); Statusmeldung `role="status"`/`aria-live`, Abbrechen per Tastatur, Fokus auf das Ergebnis, Tipps als Liste, Zielgrößen ≥ 24 px (Handy 44 px), Kontrast nach WCAG; A11y-Prüfung (axe) um die Seite erweitern.

## 5. API & Backend Requirements
- **Endpunkte:** `POST /api/v1/insights` (Body: optional `from`, `to`, `language` = `de`|`en`, `timeZoneId`; Standard letzte 30 Tage, `Europe/Berlin`), `GET /api/v1/insights/consent`, `PUT /api/v1/insights/consent` (Body `{ "granted": true|false }`). Alle `[Authorize]`; Fehler als RFC 9457; OpenAPI mit Beispielen und Haftungshinweis.
- **Antwort (`InsightDto`):** `generatedAt`, `periodFrom`, `periodTo`, `source` (`model`|`rules`), `observations[]`, `tips[]` (`title`, `text`, `category`), `doctorHint` (Text oder `null`), `disclaimer`.
- **Persistenz:** Neue Migration: `UserProfile.InsightsConsentAt` (nullable). Keine Speicherung der Tipps in der Datenbank; Zwischenspeicher im Speicher (bei mehreren Instanzen später verteilter Cache).
- **Konfiguration (nur Umgebungsvariablen/Aspire, keine Geheimnisse im Repository):** `Llm__Endpoint` (Standard `http://localhost:1234/v1`), `Llm__Model` (Modellname laut LM Studio, z. B. `llama-3.2-3b-instruct`), `Llm__ApiKey` (optional, LM Studio ignoriert ihn), `Llm__AllowRemote`, `Insights__Enabled` (Standard `false`, bis zur fachlichen Freigabe), `Insights__UseModel` (Standard `false`), `Insights__CooldownMinutes`, `Insights__MaxConcurrent`, `Insights__TimeoutSeconds`.

## 6. Design
- **Aspire:** `builder.AddExternalService("lmstudio", "http://localhost:1234")` (belegt: `AddExternalService` in `Aspire.Hosting` 13.6.5) mit `WithHttpHealthCheck("/v1/models")`; die API bekommt `WithReference` und die Adresse als Umgebungsvariable. Die Adresse ist über einen Aspire-Parameter änderbar (z. B. LM Studio auf einem anderen Rechner im selben Netz; dann `Llm__AllowRemote`). Läuft die API später als Container, wäre `host.docker.internal` statt `localhost` nötig.
- **Client:** LM Studio spricht das OpenAI-Protokoll. `Microsoft.Extensions.AI.OpenAI` (11.0.x) liefert über einen `OpenAIClient` mit eigener Adresse einen `IChatClient`; kein zusätzlicher Anbieter-Code nötig, und ein Wechsel auf OpenAI bleibt Konfiguration (Epic 9).
- **Modell:** Llama 3.2 Instruct (3B; 1B als Option für schwache Rechner) als GGUF in LM Studio geladen. Modell und Quantisierung wählt der Nutzer in LM Studio; Name steht in `Llm__Model`. **Annahmen, die der Spike T11.1 belegen muss:** Modellname und Größe (ca. 2 GB), Speicherbedarf (ca. 3 bis 4 GB RAM), Antwortzeit auf dem Mac (GPU), Qualität auf Deutsch, Unterstützung der strukturierten Ausgabe (`response_format` mit JSON-Schema) im verwendeten LM-Studio-Stand.
- **Zusammenspiel:** Application-Use-Case `GenerateInsights` (Wolverine): Statistik (Epic 4) → Regelwerk (Beobachtungen, Katalog-Tipps, Arzthinweis) → Antwort. Nur bei `Insights__UseModel=true` zusätzlich: Prompt-Bauer → `IInsightGenerator` (LM Studio) → Prüfer; Bewertungen und Sicherheitsaussagen kommen immer aus dem Regelwerk.
- **Prompt:** versioniert im Code, enthält nur Zahlen und Kategorien (kein Freitext des Nutzers, damit keine Prompt-Injection über Eingaben möglich ist), verlangt JSON nach festem Schema, niedrige Temperatur, begrenzte Länge.
- **Rückfall statt 503:** Anders als in Epic 9 (503) liefert dieses Epic bei Ausfall die regelbasierte Antwort, weil sie für den Nutzer nützlich bleibt.
- **Tests:** Modell durch Fake-`IChatClient` ersetzen; ein Test gegen echtes LM Studio läuft nur lokal (`[Category("Manual")]`), ein fester Satz synthetischer Profile prüft Ausgabe auf Verbote, Sprache, Länge und Arzthinweis.
- **Risiken:** (1) LM Studio ist eine Desktop-Anwendung, kein Server-Dienst: Sie muss laufen, das Modell geladen und der lokale Server gestartet sein; **für einen Produktivbetrieb auf einem Server ist LM Studio nicht gedacht** (dann ein OpenAI-kompatibler Server wie llama.cpp-Server oder vLLM hinter derselben Konfiguration), (2) Halluzination eines kleinen Modells, (3) Speicherbedarf, (4) medizinische Aussagen brauchen eine fachliche Quelle (siehe Epics-README), (5) parallele Anfragen laufen gleichzeitig, werden dabei aber je Anfrage langsamer (ADR 0008; daher die Begrenzung der gleichzeitigen Aufrufe).

## 7. Offene Fragen
1. **Betrieb:** Soll die Funktion nur lokal für die Entwicklung und den eigenen Rechner gelten, oder braucht sie später einen Server mit einem anderen OpenAI-kompatiblen Dienst?
2. **Modellgröße:** Llama 3.2 3B wie gewünscht oder zusätzlich 1B für schwache Rechner?
3. **Profildaten:** Sollen Alter und BMI in den Prompt, wenn hinterlegt (mit Zustimmung), oder nur Messwerte?
4. **Fachquelle:** Welche Quelle bestätigt Regelwerk und Tipps (ESC-2024-Patienteninformation, DHL/DGK)? Wer prüft die Texte?
5. **Wartezeit und Grenzen:** Passen 10 Minuten Wartezeit, 2 gleichzeitige Aufrufe und 60 Sekunden Timeout?
6. **Sprache:** Nur Deutsch zuerst oder von Anfang an DE und EN?

## 8. Tasks
- [ ] T11.1 (architect/sec/ai) **Spike und ADR 0008:** LM Studio mit Llama 3.2 (3B/1B) auf dem Mac: Antwortzeit und Qualität auf Deutsch an 5 Beispielprofilen, strukturierte Ausgabe (JSON-Schema) prüfen, Verhalten bei parallelen Anfragen, `AddExternalService` mit Health-Check `/v1/models` im Aspire-Dashboard; Datenschutz (lokale Verarbeitung, Einwilligung, Freigabe für Remote-Adressen), Rückfallstrategie; Offene Fragen 1 bis 6 klären
  - Spike durchgeführt (2026-12-02), Ergebnis und Vorschlag in [ADR 0008](../../docs/adr/0008-lokales-llm-lm-studio.md): Technik passt, Llama 3.2 3B macht inhaltlich falsche Aussagen. ADR angenommen. Offen: Offene Fragen 1 bis 6; Test mit 1B nicht durchgeführt
- [x] T11.2 (devops) AppHost: `AddExternalService("lmstudio", …)` mit Health-Check, Adresse über Aspire-Parameter, API-Referenz; Konfiguration über Umgebungsvariablen; README (LM Studio starten, Modell laden, lokalen Server einschalten)
  - Umgesetzt in #104; Health-Check und Variablen in einem separaten Test-AppHost geprüft, der vollständige AppHost wurde dabei nicht gestartet
- [ ] T11.3 (po/ai) **Regelwerk und Tipp-Katalog** festlegen (Kern der Funktion, ADR 0008): Beobachtungen und Tipps je Kategorie, Trend und Messgewohnheit, Regel für den Arzthinweis, Texte DE/EN; fachliche Quelle benennen und Prüfung dokumentieren
  - Entwurf: [tipp-regelwerk.openspec.md](../tipp-regelwerk.openspec.md) (**fachlich ungeprüft**, offene Fragen dort)
- [x] T11.4 (ai) Tests (Red): Prompt-Bauer (keine Personendaten, keine Zeitstempel), Antwort-Parser und Prüfer (Schema, Länge, Sprache, Verbote), Regelwerk, Rückfall, Start-Prüfung für fremde Adressen
  - Erledigt: Regelwerk und Katalog (#106), Prompt, Antwortprüfung, Rückfall, Prüfung fremder Adressen (#116)
- [x] T11.5 (ai) `IInsightGenerator` mit `IChatClient` (`Microsoft.Extensions.AI.OpenAI`, Adresse aus `Llm__Endpoint`): strukturierte Ausgabe, niedrige Temperatur, Polly (Timeout, ein Retry, Circuit Breaker), kein Logging von Prompt oder Antwort
  - Erledigt: `IInsightGenerator`, LM-Studio-Client (`IChatClient`), Prompt aus Kennzahlen, strukturierte Ausgabe, Temperatur 0,2, Zeitlimit, ein Wiederholversuch, Circuit Breaker, Antwortprüfung, Rückfall, Prüfung fremder Adressen; Modell aus (`Insights__UseModel`). Abweichung: bei stark erhöhten Werten wird das Modell nicht gefragt. Proben: Llama 3.2 3B 4 von 10, Gemma 4 E4B 20 von 20 Antworten bestanden die Prüfung (Inhalte allgemein, fachlich ungeprüft) ([Betriebshinweise](../../docs/betrieb-persoenliche-tipps.md))
- [x] T11.6 (backend) Use Case `GenerateInsights` (Wolverine), Endpunkte `insights` und `insights/consent`, Migration `InsightsConsentAt`, Wartezeit je Nutzer, Zwischenspeicher, Begrenzung gleichzeitiger Aufrufe (429), OpenAPI mit Beispielen; Contracts, Refit-Methoden und **JSON-Kontext** (neue Typen eintragen)
  - Erledigt: Endpunkte, Einwilligung, Contracts; Wartezeit je Nutzer, Zwischenspeicher (24 h, je Instanz) und Begrenzung gleichzeitiger Aufrufe für Modellaufrufe. Entscheidung: Während der Wartezeit gibt es Regel-Tipps mit Hinweis statt eines Fehlers; standardmäßig aus (`Insights__Enabled`)
- [x] T11.7 (frontend/ux) Blazor `Insights.razor` und Profilabschnitt, MAUI `InsightsPage` und Schalter; i18n DE/EN, `aria-live`, Abbrechen, Haftungs- und Arzthinweis; A11y-Skript um die Seite erweitern
  - Erledigt: Blazor (#110) und MAUI (#112); Navigation bzw. Profilabschnitt nur bei eingeschalteter Funktion. Die MAUI-Ansichten sind nur per Tests und Build geprüft, **noch nicht auf einem Simulator oder Gerät angesehen**
- [x] T11.8 (qa) CI-Tests mit Fake-Modell (alle Scenarios), optionaler Test gegen echtes LM Studio (`Manual`), fester Satz synthetischer Profile als Qualitätsprüfung, Messung der Antwortzeit auf der Zielhardware
  - Erledigt: Tests mit Fake-Modell, manueller Test, 12 feste synthetische Profile (`TipQualitySet`) als Qualitätsprüfung, Antwortzeiten in den Betriebshinweisen. Kein geprobtes Modell besteht die Schwelle
- [x] T11.9 (sec) Review: Prompt-Injection (nur Zahlen im Prompt), keine Personendaten in Logs und Prompts, Einwilligung und Widerruf, Rate-Limit, Freigabe für Remote-Adressen, Konfiguration ohne Geheimnisse; OWASP-Bericht ergänzen
  - Erledigt für den jetzigen Stand, siehe [Bericht](../../docs/security/owasp-epic-11.md); offen bleiben die dort genannten Restrisiken
- [x] T11.10 (doc) README, ADR 0008, Betriebshinweise (LM Studio ist eine Desktop-Anwendung; Hardware, Modellwechsel, Alternativen für den Serverbetrieb)
  - Erledigt: README, ADR 0008, Betriebshinweise inklusive Modellstand

## 9. Acceptance Criteria (DoD)
- [ ] Alle Scenarios als Tests grün (mit Fake-Modell in der CI).
- [ ] In der Standardkonfiguration zeigt die Oberfläche die geprüften Katalog-Tipps, auch ohne LM Studio.
- [ ] Mit `Insights__UseModel=true` und laufendem LM Studio kommen geprüfte Modelltipps (manuell geprüft, Antwortzeit dokumentiert); für den Betrieb nur mit bestandenem Qualitätstest.
- [ ] Prompt-Inhalt automatisch geprüft: keine UserId, E-Mail, Rohdaten, Zeitstempel.
- [ ] Arzthinweis und Haftungshinweis erscheinen in jeder relevanten Antwort, unabhängig vom Modell.
- [ ] Keine Prompts, Antworten oder Messwerte in Logs; keine Geheimnisse im Repository.
- [ ] A11y-Lauf (axe) grün, auch für die neue Seite.
- [ ] Spec archiviert, Requirements in `UserStories/specs/` übernommen.
