# ADR 0008: Lokales LLM für persönliche Tipps (LM Studio, Llama 3.2)

- **Status:** accepted (vom User angenommen am 2026-12-02)
- **Datum:** 2026-12-02
- **Spec:** `UserStories/epics/epic-11-lokale-ki-tipps.openspec.md` (Task T11.1)

## Kontext
Epic 11 soll aus den aggregierten Werten eines Nutzers Tipps erzeugen, vollständig lokal. Gewünscht ist Llama 3.2 in LM Studio, eingebunden in den Aspire-AppHost. Blutdruckwerte sind Gesundheitsdaten; falsche Bewertungen können schaden.

## Spike (2026-12-02)
**Aufbau:** Apple M5 Pro, 24 GB RAM, LM Studio mit `llama-3.2-3b-instruct` (GGUF Q4_K_M, 2,02 GB, `lmstudio-community`, Kontext 4096), Temperatur 0,2, `response_format` mit JSON-Schema. Fünf **synthetische** Profile (nur Kennzahlen, keine echten Daten). Zum Vergleich das bereits vorhandene `gemma-4-e4b-it-mlx` (6,86 GB). Kleine Stichprobe auf einem Rechner, keine fachliche Prüfung; die Anweisungen an das Modell waren ohne Umlaute geschrieben.

### Technik
| Punkt | Ergebnis |
|---|---|
| Laden | 6 s (Llama), 17 s (Gemma) |
| Antwort mit Beobachtungen und Tipps | 2,3 bis 3,3 s, Median 2,9 s (20 Läufe) |
| Zwei gleichzeitige Anfragen | beide laufen parallel, je 4,0 bis 4,6 s, zusammen 4,6 s |
| JSON-Schema | 20 von 20 Läufen gültig, nichts abgeschnitten. `maxLength` kann aber einen Satz mitten im Wort beenden |
| Wortfilter (Medikamente, Dosis, Diagnose, Ergänzungsmittel) | keine Treffer, **findet die inhaltlichen Fehler unten aber nicht** |
| Aspire `AddExternalService` + `WithHttpHealthCheck("/v1/models")` | LM Studio an: `Healthy`; falscher Port: `Unhealthy`. `WithReference` setzt `services__lmstudio__http__0` und `LMSTUDIO` |
| Aussagekraft des Health-Checks | `/v1/models` listet auch **nicht geladene** Modelle; „gesund“ heißt nur: Server erreichbar |

### Inhalt (Llama 3.2 3B)
- **Falsche Bewertungen:** Bei einem Mittel von 168/104 mmHg: „liegt … im mittleren Bereich …, was nicht als Bluthochdruck gilt“. Bei 151/95: „80 %“ in der Kategorie „normales Blutdruck“ (so nicht in den Daten).
- **Erfundene Aussagen:** „Dein Blutdruck ist in den Morgenstunden am niedrigsten“ (dazu gab es keine Daten).
- **Riskante Ratschläge:** „mindestens 2 Liter Wasser“ und „mehr kaliumreiche Lebensmittel“; beides kann bei Herz- oder Nierenerkrankungen falsch sein.
- **Qualität:** Grammatikfehler, abgebrochene Sätze, falsche Kategorien, meist dieselben drei allgemeinen Tipps. Englisch wurde nur befolgt, wenn auch die Vorgabe englisch war.
- **Nur Tipps, Bewertung vorgegeben:** keine falschen Bewertungen mehr, riskante Ratschläge blieben.
- **Nur Auswahl aus festem Katalog (Schema-Enum):** schnell (unter 1 s), aber unpassend; „Gewicht“ und „Alkohol“ wurden fast immer gewählt, passende Mess-Tipps fast nie.
- **Nur Umformulieren geprüfter Texte:** gab die Texte wortgleich zurück, also sicher, aber ohne Nutzen.

**Gemma 4 E4B** im selben Test: keine erfundenen Zahlen, vorsichtiger, Sprache befolgt; dafür vage, teils falsche Kategorien, dreimal so groß. Nicht gründlich genug getestet, um es zu empfehlen.

## Entscheidung
1. **Anbindung:** LM Studio als externer Dienst im AppHost; API über `IChatClient` (`Microsoft.Extensions.AI.OpenAI`), Adresse und Modell nur aus der Konfiguration. Der Modellname ist austauschbar.
2. **Bewertung, Beobachtungen und Arzthinweis kommen ausschließlich aus dem Regelwerk**, nie vom Modell.
3. **Tipps kommen aus einem fachlich geprüften Katalog, Auswahl durch Regeln.**
4. **Freie Modelltexte sind standardmäßig aus** (`Insights__UseModel=false`). Sie werden erst eingeschaltet, wenn ein Modell einen festen Satz synthetischer Profile mit fachlicher Prüfung besteht. Llama 3.2 3B hat das in diesem Spike nicht.

**Nachtrag 2026-12-03:** Eine breitere Probe über den fertigen Client (20 Anfragen) bestand Gemma 4 E4B die Antwortprüfung 20-mal, in beiden Sprachen; die Tipps bleiben aber allgemein ([Betriebshinweise](../betrieb-persoenliche-tipps.md)). Das ersetzt den Qualitätstest mit fachlicher Prüfung nicht, die Entscheidung bleibt unverändert.

## Alternativen
- **Llama 3.2 3B mit freien Texten wie in Epic 11 beschrieben:** nicht empfohlen (siehe Inhalt). Ein Wortfilter reicht als Schutz nicht.
- **Größeres Modell** (z. B. Gemma 4 E4B oder größer): möglich, braucht denselben Qualitätstest und mehr Speicher.
- **Cloud-Modell:** widerspricht dem Ziel, Gesundheitsdaten lokal zu halten.

## Folgen
- Die Funktion ist auch ohne Modell vollständig nutzbar; T11.3 (Regelwerk und Katalog mit Fachquelle) wird zum Kern.
- Epic 11 ist entsprechend angepasst (Katalog und Regelwerk als Quelle, `observations` nicht vom Modell, Schalter `Insights__UseModel`).
- Der Prüfer braucht zusätzlich Regeln gegen Trink-, Kalium- und Fastenempfehlungen.
- Anders als in Epic 11 angenommen arbeitet LM Studio parallele Anfragen nicht nacheinander ab; die Begrenzung gleichzeitiger Aufrufe bleibt trotzdem sinnvoll.

## Offene Punkte
- Fragen 1 bis 6 aus Epic 11 (Betrieb, Modellgröße, Profildaten, Fachquelle, Grenzen, Sprache).
- Nicht getestet: schwächere Hardware, Llama 3.2 1B, Verhalten bei Modell-Nachladen zur Laufzeit, Darstellung im Aspire-Dashboard (Health wurde per `ResourceNotificationService` geprüft).
