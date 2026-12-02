# Epic 11: Persönliche Tipps mit lokalem Ollama (Llama 3.2) in .NET Aspire

> **Status:** proposed · **Priorität:** 6 · **Abhängigkeiten:** Epic 1 (Auth), Epic 4 (Statistik/Klassifikation), Epic 9 (Schnittstelle `IInsightGenerator`; dieses Epic legt den Anbieter fest) · **Agenten:** architect, sec, ai, backend, frontend, devops, qa, doc
> Ablage: `UserStories/epics/epic-11-ollama-tipps.openspec.md`

## 1. Proposal (Why & What)
- **Why:** Zahlen allein sagen vielen Nutzern wenig. Wer seine Werte versteht und konkrete, alltagstaugliche Hinweise bekommt (Salz, Bewegung, Schlaf, Messzeitpunkt, Messtechnik), hat bessere Chancen, seine Werte zu verbessern. Blutdruckwerte sind Gesundheitsdaten (DSGVO Art. 9): Die Auswertung soll **lokal** laufen, ohne dass Daten an einen Cloud-Dienst gehen.
- **What Changes:** Ein lokaler **Ollama**-Container mit dem Modell **`llama3.2`** wird als Ressource in den **.NET-Aspire-AppHost** aufgenommen. Die API erzeugt daraus auf Anfrage **persönliche Tipps** aus den **aggregierten** Kennzahlen des Nutzers (Epic 4). Eine regelbasierte Grundlage liefert Tipps und den Arzthinweis auch ohne Modell; das Modell formuliert und personalisiert. Blazor und MAUI zeigen die Tipps an.
- **Beziehung zu Epic 9:** Epic 9 beschreibt eine KI-Zusammenfassung mit austauschbarem Anbieter (Standard LMStudio, optional OpenAI). Dieses Epic **ersetzt den Standardanbieter durch Ollama** und erweitert die Ausgabe von der Zusammenfassung um Tipps. Die Schnittstelle `IInsightGenerator`, die Einwilligung und die Resilienz werden **einmal** gebaut (hier); die Tasks T9.2 bis T9.4 gelten damit als abgedeckt. OpenAI als zweiter Anbieter bleibt eine spätere Option.
- **Impact:** AppHost (Ollama-Ressource), Application (Use Case, Regelwerk), Infrastructure (`IChatClient`/OllamaSharp, Polly), API (Endpunkte, Migration für die Einwilligung), Contracts (Refit, JSON-Kontext), Blazor und MAUI (Seite „Tipps“, Einwilligung im Profil), README, ADR 0008.
- **Wichtig:** Keine Diagnose, keine Medikamenten- oder Dosierungsempfehlung. Jede Antwort enthält einen festen Haftungshinweis, der **nicht** vom Modell kommt.

## 2. User Stories
- Als Nutzer möchte ich nach meinen Messungen konkrete Tipps bekommen, damit ich meine Werte gezielt verbessern kann.
- Als Nutzer möchte ich, dass meine Daten dafür meinen Rechner/Server nicht verlassen, damit meine Gesundheitsdaten privat bleiben.
- Als Nutzer möchte ich die Funktion ausdrücklich einschalten und jederzeit wieder ausschalten können.
- Als Nutzer möchte ich bei auffälligen Werten klar gesagt bekommen, dass ich ärztlichen Rat einholen soll, unabhängig davon, was das Modell schreibt.
- Als Entwickler möchte ich das Modell lokal mit einem Befehl (Aspire) starten und in Tests durch einen Fake ersetzen.

## 3. Requirements (Delta)

### ADDED Requirements

#### Requirement: Ollama als Aspire-Ressource
Das System SHALL im AppHost einen Ollama-Container (`CommunityToolkit.Aspire.Hosting.Ollama`) mit Datenvolume und dem Modell `llama3.2` bereitstellen und der API den Endpunkt und den Modellnamen nur über Umgebungsvariablen/Aspire-Referenzen geben.

##### Scenario: Lokaler Start
- **GIVEN** Docker läuft
- **WHEN** der AppHost startet
- **THEN** startet Ollama, das Modell `llama3.2` wird geladen (einmalig, bleibt im Volume) und die API startet erst, wenn die Ressource bereit ist

##### Scenario: Modell im Volume
- **GIVEN** das Modell wurde schon geladen
- **WHEN** der AppHost erneut startet
- **THEN** wird es nicht erneut heruntergeladen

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

#### Requirement: Strukturierte, geprüfte Antwort
Das System SHALL das Modell eine strukturierte Antwort (JSON mit `observations` und `tips`) erzeugen lassen und sie vor der Auslieferung prüfen: gültiges Schema, begrenzte Länge, Sprache wie angefordert (DE/EN), keine Verbote (Diagnosen, Medikamente, Dosierungen, Nahrungsergänzungsmittel, Heilversprechen).

##### Scenario: Gültige Antwort
- **GIVEN** das Modell antwortet mit gültigem JSON ohne Verbote
- **WHEN** die Tipps ausgeliefert werden
- **THEN** enthalten sie 1 bis 5 Tipps mit Titel und Text und die Quelle `model`

##### Scenario: Verbotener Inhalt
- **GIVEN** das Modell nennt ein Medikament oder stellt eine Diagnose
- **WHEN** die Antwort geprüft wird
- **THEN** wird sie verworfen und stattdessen die regelbasierte Antwort geliefert (Quelle `rules`)

##### Scenario: Ungültige Struktur
- **GIVEN** das Modell antwortet nicht mit gültigem JSON
- **WHEN** die Antwort geprüft wird
- **THEN** wird (nach höchstens einem erneuten Versuch) die regelbasierte Antwort geliefert

#### Requirement: Regelbasierte Grundlage und Arzthinweis
Das System SHALL aus Kategorie, Trend und Messgewohnheiten ohne Modell eine Basisliste von Tipps und den **Arzthinweis** bestimmen. Der Arzthinweis SHALL erscheinen, wenn im Zeitraum eine Messung im stark erhöhten Bereich lag oder der Durchschnitt in der Kategorie Bluthochdruck liegt, und SHALL **nicht** vom Modell abhängen.

##### Scenario: Auffällige Werte
- **GIVEN** eine Messung ≥ 180/110 im Zeitraum
- **WHEN** Tipps erzeugt werden
- **THEN** enthält die Antwort den festen Arzthinweis, auch wenn das Modell ihn nicht erwähnt oder nicht erreichbar ist

##### Scenario: Zu wenige Daten
- **GIVEN** weniger als 5 Messungen im Zeitraum
- **WHEN** Tipps angefordert werden
- **THEN** antwortet die API mit einem Hinweis, mehr Messungen zu erfassen, und ruft das Modell nicht auf

#### Requirement: Ausfallsicherheit
Das System SHALL Modellaufrufe mit Timeout, höchstens einem Retry und Circuit Breaker absichern und bei Ausfall die regelbasierte Antwort (Quelle `rules`) mit 200 liefern, nie einen Stacktrace oder interne Fehler.

##### Scenario: Modell nicht erreichbar
- **GIVEN** Ollama antwortet nicht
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
Das System SHALL weder Prompts noch Modellantworten noch Kennzahlen mit Personenbezug protokollieren (nur Dauer, Ergebnisquelle und Fehlerart) und SHALL keine Daten an Dienste außerhalb der konfigurierten Ollama-Adresse senden.

##### Scenario: Log-Inhalt
- **WHEN** Tipps erzeugt wurden
- **THEN** enthalten die Logs weder Prompt noch Antworttext noch Messwerte

#### Requirement: Anzeige und Einwilligung in der Oberfläche
Das System SHALL in Blazor und MAUI eine Seite „Tipps“ und im Profil einen Schalter „KI-Tipps (lokal)“ anbieten. Die Oberfläche SHALL während der Erzeugung eine Statusmeldung (`aria-live`) zeigen, Abbruch erlauben, den Haftungshinweis und den Arzthinweis immer anzeigen und die Quelle (`model`/`rules`) kenntlich machen.

##### Scenario: Tipps anzeigen
- **GIVEN** eine erteilte Einwilligung
- **WHEN** der Nutzer „Tipps erzeugen“ wählt
- **THEN** sieht er den Fortschritt, danach Beobachtungen und Tipps, den Haftungshinweis und bei Bedarf den Arzthinweis

### MODIFIED Requirements
**Epic 9, Requirement „Austauschbarer Anbieter“:** Standardanbieter ist **Ollama** (statt LMStudio); `IInsightGenerator` bleibt die Schnittstelle, OpenAI bleibt eine spätere Option per Konfiguration.

### REMOVED Requirements
_Entfällt._

## 4. UI/UX Requirements
- **Komponenten:** Blazor `Pages/Insights.razor` (neuer Navigationspunkt „Tipps“), Abschnitt „KI-Tipps (lokal)“ in `Profile.razor`; MAUI `InsightsPage` und `InsightsViewModel`, Schalter in `ProfilePage`.
- **State:** Einwilligung (Server), letztes Ergebnis (nur im Speicher der Seite), Lade- und Fehlerzustand.
- **i18n / a11y:** DE/EN (Prompt-Sprache folgt der Oberflächensprache); Statusmeldung `role="status"`/`aria-live`, Abbrechen per Tastatur, Fokus auf das Ergebnis, Tipps als Liste, Zielgrößen ≥ 24 px (Handy 44 px), Kontrast nach WCAG; A11y-Prüfung (axe) um die Seite erweitern.

## 5. API & Backend Requirements
- **Endpunkte:** `POST /api/v1/insights` (Body: optional `from`, `to`, `language` = `de`|`en`; Standard letzte 30 Tage), `GET /api/v1/insights/consent`, `PUT /api/v1/insights/consent` (Body `{ "granted": true|false }`). Alle `[Authorize]`; Fehler als RFC 9457; OpenAPI mit Beispielen und Haftungshinweis.
- **Antwort (`InsightDto`):** `generatedAt`, `periodFrom`, `periodTo`, `source` (`model`|`rules`), `observations[]`, `tips[]` (`title`, `text`, `category`), `doctorHint` (Text oder `null`), `disclaimer`.
- **Persistenz:** Neue Migration: `UserProfile.InsightsConsentAt` (nullable). Keine Speicherung der Tipps in der Datenbank; Zwischenspeicher im Speicher (bei mehreren Instanzen später verteilter Cache).
- **Konfiguration:** `Ollama:Endpoint` (Aspire-Referenz), `Ollama:Model` (`llama3.2`), `Insights:CooldownMinutes`, `Insights:MaxConcurrent`, `Insights:TimeoutSeconds`.

## 6. Design
- **Aspire:** `AddOllama("ollama").WithDataVolume()` und `.AddModel("llama3.2")` (Community Toolkit, Version passend zu Aspire 13.6.x); API mit `WithReference`/`WaitFor`. Client: `CommunityToolkit.Aspire.OllamaSharp` liefert einen `IChatClient` (`Microsoft.Extensions.AI`). Modell-Download beim ersten Start ca. 2 GB.
- **Modell:** `llama3.2` in Ollama ist die 3B-Variante (1B optional). Deutsch gehört nach meinem Kenntnisstand zu den offiziell unterstützten Sprachen von Llama 3.2; die Qualität eines kleinen Modells ist begrenzt. **Annahmen, die der Spike T11.1 belegen muss:** Modellvariante und Größe (ca. 2 GB), Speicherbedarf (ca. 3 bis 4 GB RAM), Antwortzeit ohne GPU, Qualität auf Deutsch; sie sind an festen Testfällen in T11.8 zu messen.
- **Zusammenspiel:** Application-Use-Case `GenerateInsights` (Wolverine): Statistik (Epic 4) → Regelwerk (Basis-Tipps, Arzthinweis) → Prompt-Bauer → `IInsightGenerator` (Ollama) → Prüfer → Antwort. Das Modell personalisiert und formuliert; Sicherheitsaussagen kommen aus dem Regelwerk.
- **Prompt:** versioniert im Code, enthält nur Zahlen und Kategorien (kein Freitext des Nutzers, damit keine Prompt-Injection über Eingaben möglich ist), verlangt JSON nach festem Schema (Ollama „structured output“), niedrige Temperatur, begrenzte Länge.
- **Rückfall statt 503:** Anders als in Epic 9 (503) liefert dieses Epic bei Ausfall die regelbasierte Antwort, weil sie für den Nutzer nützlich bleibt.
- **Tests:** Modell durch Fake-`IChatClient` ersetzen; ein Test gegen echtes `llama3.2` läuft nur lokal (`[Category("Manual")]`), ein fester Satz synthetischer Profile prüft Ausgabe auf Verbote, Sprache, Länge und Arzthinweis.
- **Risiken:** (1) Hardware: ohne GPU ist die Antwort in Docker langsam (macOS reicht keine GPU an Docker durch; Alternative: Ollama auf dem Host und Aspire verbindet sich per Endpunkt), (2) Halluzination eines kleinen Modells, (3) Speicherbedarf (Modell ca. 2 GB Platte, ca. 3 bis 4 GB RAM), (4) Betrieb in Produktion (Ollama-Container oder externer Ollama-Server), (5) medizinische Aussagen brauchen eine fachliche Quelle (siehe Epics-README).

## 7. Offene Fragen
1. **Hardware/Zielumgebung:** Läuft Ollama im Container (CPU, langsam), mit NVIDIA-GPU oder auf dem Host (`ollama serve`)? Was ist die Zielumgebung in Produktion?
2. **Modellgröße:** `llama3.2` (3B) wie gewünscht oder zusätzlich `llama3.2:1b` für schwache Rechner?
3. **Profildaten:** Sollen Alter und BMI in den Prompt, wenn hinterlegt (mit Zustimmung), oder nur Messwerte?
4. **Fachquelle:** Welche Quelle bestätigt Regelwerk und Tipps (ESC-2024-Patienteninformation, DHL/DGK)? Wer prüft die Texte?
5. **Wartezeit und Grenzen:** Passen 10 Minuten Wartezeit, 2 gleichzeitige Aufrufe und 60 Sekunden Timeout?
6. **Sprache:** Nur Deutsch zuerst oder von Anfang an DE und EN?

## 8. Tasks
- [ ] T11.1 (architect/sec/ai) **Spike und ADR 0008:** `CommunityToolkit.Aspire.Hosting.Ollama` mit Aspire 13.6.5 und .NET 11 prüfen (Modell-Download, Volume, Health), macOS/Docker (CPU) gegen Ollama auf dem Host, Antwortzeit und Qualität von `llama3.2` (3B/1B) auf Deutsch an 5 Beispielprofilen, Datenschutz (lokale Verarbeitung, Einwilligung), Rückfallstrategie; Offene Fragen 1 bis 6 klären
- [ ] T11.2 (devops) AppHost: Ollama-Ressource mit Datenvolume, `AddModel("llama3.2")`, API-Referenz und `WaitFor`; Konfiguration über Umgebungsvariablen; README (Start, Speicherbedarf, Host-Ollama-Variante)
- [ ] T11.3 (po/ai) **Regelwerk** festlegen: Basis-Tipps je Kategorie, Trend und Messgewohnheit, Regel für den Arzthinweis, Texte DE/EN; fachliche Quelle benennen und Prüfung dokumentieren
- [ ] T11.4 (ai) Tests (Red): Prompt-Bauer (keine Personendaten, keine Zeitstempel), Antwort-Parser und Prüfer (Schema, Länge, Sprache, Verbote), Regelwerk, Rückfall
- [ ] T11.5 (ai) `IInsightGenerator` mit `IChatClient`/OllamaSharp: strukturierte Ausgabe, niedrige Temperatur, Polly (Timeout, ein Retry, Circuit Breaker), kein Logging von Prompt oder Antwort
- [ ] T11.6 (backend) Use Case `GenerateInsights` (Wolverine), Endpunkte `insights` und `insights/consent`, Migration `InsightsConsentAt`, Wartezeit je Nutzer, Zwischenspeicher, Begrenzung gleichzeitiger Aufrufe (429), OpenAPI mit Beispielen; Contracts, Refit-Methoden und **JSON-Kontext** (neue Typen eintragen)
- [ ] T11.7 (frontend/ux) Blazor `Insights.razor` und Profilabschnitt, MAUI `InsightsPage` und Schalter; i18n DE/EN, `aria-live`, Abbrechen, Haftungs- und Arzthinweis; A11y-Skript um die Seite erweitern
- [ ] T11.8 (qa) CI-Tests mit Fake-Modell (alle Scenarios), optionaler Test gegen echtes `llama3.2` (`Manual`), fester Satz synthetischer Profile als Qualitätsprüfung, Messung der Antwortzeit auf der Zielhardware
- [ ] T11.9 (sec) Review: Prompt-Injection (nur Zahlen im Prompt), keine Personendaten in Logs und Prompts, Einwilligung und Widerruf, Rate-Limit, Konfiguration ohne Geheimnisse; OWASP-Bericht ergänzen
- [ ] T11.10 (doc) README, ADR 0008, Betriebshinweise (Hardware, Volume, Offline-Betrieb, Modellwechsel)

## 9. Acceptance Criteria (DoD)
- [ ] Alle Scenarios als Tests grün (mit Fake-Modell in der CI).
- [ ] `dotnet run` des AppHosts startet Ollama mit `llama3.2` lokal und die Oberfläche zeigt echte Tipps (manuell geprüft, Antwortzeit dokumentiert).
- [ ] Prompt-Inhalt automatisch geprüft: keine UserId, E-Mail, Rohdaten, Zeitstempel.
- [ ] Arzthinweis und Haftungshinweis erscheinen in jeder relevanten Antwort, unabhängig vom Modell.
- [ ] Bei Ausfall des Modells liefert die Oberfläche die regelbasierten Tipps statt eines Fehlers.
- [ ] Keine Prompts, Antworten oder Messwerte in Logs; keine Geheimnisse im Repository.
- [ ] A11y-Lauf (axe) grün, auch für die neue Seite.
- [ ] Spec archiviert, Requirements in `UserStories/specs/` übernommen; Epic 9 entsprechend aktualisiert.
