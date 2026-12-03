# Sicherheitsprüfung Epic 11 (Persönliche Tipps), Stand ohne Sprachmodell

Stand: 2026-12-03 · Task T11.9 (Teil) · Umfang: `/api/v1/insights`, Einwilligung, Regelwerk, Logging von Gesundheitsdaten.
Statische Codeprüfung und Tests; **kein Penetrationstest, kein dynamischer Scan**. Die Oberflächen (Blazor, MAUI) wurden nicht gesondert angegriffen.

## Befunde

| ID | Risiko | Befund | Stand |
|---|---|---|---|
| E11-01 | Mittel | Scheiterte die Verarbeitung, schrieb Wolverine die ganze Message ins Fehlerlog: Messwerte (`CreateBloodPressure`, `UpdateBloodPressure`) und Profildaten wie Gewicht (`SaveProfile`). Betraf die App insgesamt, nicht nur die Tipps. | **Behoben:** diese Messages überschreiben `ToString()`; Tests `HealthDataInErrorLogTests` |
| E11-02 | Mittel | Dass die Funktion vor der fachlichen Freigabe aus bleibt, sichert nur die Konfiguration (`Insights__Enabled`, Standard `false`). Technisch verhindert nichts, sie in Produktion einzuschalten. | Offen, dokumentiert (README) |
| E11-03 | Gering | Für die Tipps gibt es kein eigenes Limit, nur das allgemeine (100 Anfragen je Nutzer und Minute); jede Anfrage lädt alle Messungen aus bis zu zwei Zeiträumen von je höchstens 366 Tagen. | Offen; Wartezeit und Begrenzung kommen mit dem Modell (T11.5) |

Bereits vorhandene Einträge in alten Logs werden durch E11-01 nicht entfernt; wer Logs aufbewahrt, sollte sie prüfen.

## Geprüft ohne Befund

| Punkt | Beleg |
|---|---|
| Anmeldung erforderlich, Nutzer nur aus dem Token | `InsightsController` (`[Authorize]`), Test `WithoutSignIn_Returns401` |
| Nur eigene Daten | Test `OnlyOwnReadings_AreEvaluated` |
| Einwilligung serverseitig geprüft, Widerruf wirkt, Löschen des Profils widerruft | Tests `WithoutConsent_Returns403`, `Consent_IsStoredWithTime_AndCanBeWithdrawn`, `SavingTheProfile_KeepsConsent_DeletingItWithdraws` |
| Ergebnisse werden nicht gespeichert; bei erfolgreichen Anfragen stehen weder Werte noch Texte im Log | `InsightsHandler`, Test `Logs_ContainNeitherValuesNorTexts` |
| Zeitzone vom Client: Pfade ins Dateisystem werden abgelehnt | Tests `TimeZoneInputTests` (auch Erinnerungen) |
| Keine neuen Geheimnisse in der Konfiguration | `appsettings.json` des AppHost enthält nur Adresse und Modellname |

## Nachtrag: Modellschicht ohne Client
| Punkt | Beleg |
|---|---|
| Prompt enthält nur Kennzahlen, keine Kennung, E-Mail, Zeitstempel oder Nutzertext | Test `Prompt_ContainsOnlyAggregates` |
| Antworten werden geprüft; im Zweifel gelten die Regeln | `ModelAnswerValidatorTests` (Wortfilter, kein vollständiger Schutz) |
| Entfernte Adresse stoppt den Start in Produktion ohne `Llm__AllowRemote` | `LlmEndpointPolicyTests` |

| Client: keine Weiterleitungen, lokal ohne Proxy, SDK-Logging und versteckte Wiederholungen aus, Circuit Breaker | `OpenAiInsightGeneratorTests` |

## Nachtrag: Lastgrenzen
Wartezeit je Nutzer, Zwischenspeicher und Begrenzung gleichzeitiger Modellaufrufe sind umgesetzt (`InsightLimitTests`). Sie gelten je Instanz. Regel-Tipps unterliegen weiter nur dem allgemeinen Limit (E11-03).

## Noch offen
Fachliche Prüfung der Modellantworten; verteilter Zwischenspeicher bei mehreren Instanzen.
