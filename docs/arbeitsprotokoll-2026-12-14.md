# Arbeitsprotokoll Blutdruck-Projekt (Stand 2026-12-14)

Zusammenfassung der Arbeit und Recherchen dieser Claude-Code-Sitzung. Maßgeblich bleiben Code, Specs (`UserStories/`), ADRs (`docs/adr/`) und die Pull Requests; dieses Dokument fasst sie nur zusammen.

## 1. Offen zuerst
- **CD läuft wieder:** Von 2026-12-10 bis zum Fix in #130 schlug `CD` fehl (kein neues Container-Image seit 2026-12-03). Geprüft am 2026-12-14: Der CD-Lauf für Commit 112df67 ist erfolgreich (Image gebaut, gescannt und nach GHCR veröffentlicht).
- **Fachliche Freigabe der Tipp-Texte (T11.3):** wer prüft? Bis dahin bleiben die Tipps aus.
- **Passkeys:** Domain (Relying-Party-ID) fehlt. **Push:** Backend umgesetzt (ADR 0009: Geräte-Endpunkte, Outbox, Dispatcher), abgeschaltet; Web-Push-Sender und Web-Oberfläche vorhanden, es fehlen FCM- und APNs-Sender, MAUI-Oberfläche und Gerätetests. Sicherheits-Review des Backends am 2026-12-14 erledigt, Befunde behoben. Nötig sind Firebase-Projekt und Apple-Zugang. **Altdaten-Übernahme (R-06):** so lassen? **Epic 11, offene Fragen** (T11.1).
- **Epic 9 (KI-Zusammenfassung), Epic 10 (Geräteimport):** nur geplant.
- **Von Hand zu prüfen:** MAUI-Tipps-Ansichten (nie gesehen), Android-Emulator (nicht installiert), CSV in Excel.
- **Keine offenen PRs oder Issues** (Stand 2026-12-14): Dependabot #120 ohne Merge geschlossen (nichts braucht die zusätzlichen Polly-Verweise). Issues #9 (Blazor) und #10 (MAUI-App) als erledigt geschlossen, #7 (WPF-App) als nicht geplant.
- **Lokal aktuell:** .NET-SDK 11.0.101, globales `dotnet ef` 11.0.1. Damit Backend-Build ohne Fehler und Tests grün (390 API, 2 manuelle übersprungen; 213 UI; 201 MAUI-Core).

## 2. Was gemacht wurde

### Sicherheit und Konto
- OWASP-Prüfung Epic 1 und Härtung: Auth-Limit je IP, Security-Header/HSTS, Protokollierung von Sicherheitsereignissen, Actions per SHA gepinnt, Dependabot, strenge CSP dokumentiert.
- E-Mail-Bestätigung (Pflicht), freiwillige TOTP-Zwei-Faktor-Anmeldung mit Wiederherstellungscodes, Widerruf beim Abmelden, Passwort-Reset, optionaler Einladungscode (ADR 0006). Passkeys offen.

### Plattform und Pakete
- .NET 11 (ADR 0007), Refit 17/18 mit generierten Clients, Bootstrap 6 (jetzt alpha.2), Wolverine 7, Aspire 17.0.1, Playwright 1.66.0.
- Roslyn bleibt 5.9.0 (EF Core Design verlangt genau diese Version); `NU1608` ist im API-Projekt ein Fehler, Dependabot ignoriert höhere Versionen.

### Persönliche Tipps (Epic 11)
- Regelwerk und Katalog DE/EN, Arzthinweis (Einzelwert ab 180/110; Heimmittel ab 135/85), höchstens 5 Tipps.
- API mit Einwilligung, **standardmäßig aus** (`Insights__Enabled=false`); Oberflächen in Blazor und MAUI.
- Modellschicht: Prompt nur aus Kennzahlen, Antwortprüfung, Rückfall auf Regeln, LM-Studio-Client mit Zeitlimit und Circuit Breaker, Wartezeit, Zwischenspeicher, Begrenzung; **Modell aus** (`Insights__UseModel=false`).
- LM Studio im Aspire-AppHost als externer Dienst; Betriebshinweise in `docs/betrieb-persoenliche-tipps.md`.
- Qualitätssatz mit 12 synthetischen Profilen (`TipQualitySet`).

### Gefundene und behobene Fehler
| Fehler | PR |
|---|---|
| Messzeit mit Zeitzonen-Versatz führte zu HTTP 500; Zukunftsprüfung verglich die Uhrzeit statt des Zeitpunkts | #111 |
| Messwerte und Profildaten standen bei Fehlern im Log (Wolverine loggt die Message). Alte Logs sind nicht bereinigt | #114 |
| `dotnet ef` defekt durch gemischte Roslyn-Versionen | #108 |
| Link „Passwort vergessen?“ im hellen Design 3,56:1 Kontrast (jetzt 5,38:1) | #102 |
| PDF-Bericht zeigte Kategorien als englische Kennungen | #129 |
| glibc-Lücke CVE-2026-136270 im Basis-Image blockierte CD | #130 |

## 3. Recherche

### Medizinische Quellen (Textprüfung 2026-12-03 durch einen Recherche-Agenten, keine fachliche Freigabe)
- [ESC 2024, Eur Heart J 2024;45:3912](https://academic.oup.com/eurheartj/article/45/38/3912/7741010), lesbar nur bis etwa Abschnitt 8.3.4:
  - Praxis: < 120/70 nicht erhöht, 120–139/70–89 erhöht, ≥ 140/90 Bluthochdruck. **Zu Hause:** Bluthochdruck ab Mittel 135/85.
  - Messen: 5 Minuten Ruhe, Rücken angelehnt, Beine nicht übereinander, Arm abgestützt, 30 Minuten vorher kein Sport/Koffein/Tabak; zweimal im Abstand von 1–2 Minuten, morgens und abends, 3–7 Tage.
  - Salz etwa 5 g/Tag oder weniger; Bewegung mindestens 150 Minuten/Woche plus Kraft 2–3-mal; Alkohol höchstens 100 g/Woche, am besten keiner; 5 kg weniger etwa −4,4/−3,6 mmHg.
  - Rauchstopp senkt das Herz-Kreislauf-Risiko, nicht den Blutdruck. Ab 180/110 Notfall abklären.
  - Zu Schlaf und Stress keine Empfehlung gefunden (Tipps gesperrt). Kalium: Vorsicht bei Nierenerkrankung.
- [WHO Salzreduktion](https://www.who.int/news-room/fact-sheets/detail/salt-reduction): unter 5 g Salz am Tag.
- **Nicht belegt:** Notfallsymptome im Hinweistext, WHO-Bewegungsempfehlung (CAPTCHA), alle ESC-Abschnitte ab etwa 8.4; Schwellen für Trend, Streuung und Anzahl sind eigene Festlegungen.

### Lokale Sprachmodelle (Apple M5 Pro, 24 GB; synthetische Daten)
| Probe | Llama 3.2 3B | Gemma 4 E4B |
|---|---|---|
| Erste Proben (10 bzw. 20 Anfragen) | 4 von 10 angenommen | 20 von 20 |
| Fester Qualitätssatz (16 Anfragen) | 6 von 16 | 13 von 16 |
| Antwortzeit (Median) | etwa 2,9 s | etwa 3,5 s |

- Llama 3.2 3B bewertete Werte teils falsch (168/104 als „nicht Bluthochdruck“) und gab riskante Ratschläge (Trinkmenge, Kalium). Keines der Modelle besteht die Schwelle.
- Gemma: Tipps allgemein und bei sehr verschiedenen Werten fast gleich.
- Die .NET-Bibliothek reicht `minItems`/`maxItems` nur als Beschreibungstext weiter; die Anzahl muss im Prompt stehen.
- LM Studio: `/v1/models` listet auch nicht geladene Modelle; parallele Anfragen laufen gleichzeitig, je etwas langsamer.

### Technische Erkenntnisse
- `dotnet list package --outdated`/Dependabot: Roslyn 5.12 ist mit EF Core Design 11 nicht baubar.
- Aspire `AddExternalService` + Health-Check funktioniert; Parameter nur überschreibbar, wenn ohne festen Wert deklariert.
- A11y-Lauf stößt ans API-Limit (100/min); der CI-Job setzt `RateLimiting__PermitLimitPerMinute` höher.
- Im iOS-Simulator ließ sich kein Text einfügen; in der Mac-App darf Claude keine Passwortfelder ausfüllen. Der Sichttest der MAUI-App wurde ohne Ergebnis abgebrochen (der Anmelde-Knopf reagiert).

## 4. Entscheidungen
**Von dir:** LM Studio statt Ollama; ADR 0008 (Bewertung und Tipps aus Regeln, Modell aus); Arzthinweis bei Heimwerten ab 135/85; Zwei-Faktor freiwillig per TOTP; E-Mail per MailKit/SMTP; Bootstrap 6 Alpha.

**Von mir ohne Vorgabe (bitte widersprechen, falls falsch):** Mittelwerte werden vor dem Vergleich gerundet; das Modell wird bei stark erhöhten Werten nicht gefragt; während der Wartezeit gibt es Regel-Tipps mit Hinweis statt eines Fehlers; Bewegungsvorbehalt schon ab 180/110.

## 5. Gemergte Pull Requests seit #64

| PR | Datum | Titel |
|---|---|---|
| [#64](https://github.com/MaikPeters1511/BloodPressure/pull/64) | 2026-11-07 | feat(api): document problem+json error examples in OpenAPI |
| [#65](https://github.com/MaikPeters1511/BloodPressure/pull/65) | 2026-11-07 | test(api): verify paging docs and disclaimer in OpenAPI |
| [#66](https://github.com/MaikPeters1511/BloodPressure/pull/66) | 2026-11-07 | docs(spec): propose push registration for MAUI and web (T6.5) |
| [#67](https://github.com/MaikPeters1511/BloodPressure/pull/67) | 2026-11-07 | chore: restore file mode of epic specs |
| [#68](https://github.com/MaikPeters1511/BloodPressure/pull/68) | 2026-11-12 | test(api): prove no internals in errors and single source for limits |
| [#69](https://github.com/MaikPeters1511/BloodPressure/pull/69) | 2026-11-12 | docs(security): document OWASP review for epic 1 |
| [#70](https://github.com/MaikPeters1511/BloodPressure/pull/70) | 2026-11-12 | fix(security): harden auth policy, rate limits and headers (OWASP epic 1) |
| [#71](https://github.com/MaikPeters1511/BloodPressure/pull/71) | 2026-11-12 | chore(security): pin GitHub Actions by SHA and add Dependabot |
| [#72](https://github.com/MaikPeters1511/BloodPressure/pull/72) | 2026-12-02 | chore(deps): Bump actions/checkout from 4.4.0 to 7.0.1 |
| [#73](https://github.com/MaikPeters1511/BloodPressure/pull/73) | 2026-12-02 | chore(deps): Bump actions/upload-artifact from 4.6.2 to 7.0.2 |
| [#74](https://github.com/MaikPeters1511/BloodPressure/pull/74) | 2026-12-02 | chore(deps): Bump actions/setup-node from 4.4.0 to 7.1.0 |
| [#75](https://github.com/MaikPeters1511/BloodPressure/pull/75) | 2026-12-02 | chore(deps): Bump actions/setup-dotnet from 4.3.1 to 6.1.0 |
| [#76](https://github.com/MaikPeters1511/BloodPressure/pull/76) | 2026-11-12 | docs: record workflow-run and i18n evidence for epics 6 to 8 |
| [#77](https://github.com/MaikPeters1511/BloodPressure/pull/77) | 2026-11-12 | chore(deps): Bump bunit from 2.13.3 to 2.15.2 |
| [#78](https://github.com/MaikPeters1511/BloodPressure/pull/78) | 2026-11-12 | chore(deps): Bump CommunityToolkit.Mvvm from 8.4.0 to 8.4.2 |
| [#79](https://github.com/MaikPeters1511/BloodPressure/pull/79) | 2026-12-02 | chore(deps): Bump Microsoft.AspNetCore.Components.WebAssembly from 10.0.14 to 10.0.15 |
| [#81](https://github.com/MaikPeters1511/BloodPressure/pull/81) | 2026-11-12 | chore(deps): Bump Microsoft.AspNetCore.Identity.EntityFrameworkCore from 10.0.14 to 10.0.15 |
| [#82](https://github.com/MaikPeters1511/BloodPressure/pull/82) | 2026-11-12 | fix(ui): move inline scripts to files and document a strict CSP |
| [#83](https://github.com/MaikPeters1511/BloodPressure/pull/83) | 2026-11-12 | docs: describe security configuration in the README |
| [#84](https://github.com/MaikPeters1511/BloodPressure/pull/84) | 2026-11-12 | feat(ui): switch the Blazor UI to Bootstrap 6 (alpha) |
| [#85](https://github.com/MaikPeters1511/BloodPressure/pull/85) | 2026-11-12 | feat(auth): revoke refresh tokens on logout |
| [#86](https://github.com/MaikPeters1511/BloodPressure/pull/86) | 2026-11-12 | docs(adr): propose email confirmation, MFA and passkeys (ADR 0006) |
| [#87](https://github.com/MaikPeters1511/BloodPressure/pull/87) | 2026-11-12 | feat(auth): require a confirmed email address (ADR 0006, phase 1) |
| [#88](https://github.com/MaikPeters1511/BloodPressure/pull/88) | 2026-11-12 | feat(auth): optional TOTP two-factor sign-in with recovery codes (ADR 0006, phase 2) |
| [#89](https://github.com/MaikPeters1511/BloodPressure/pull/89) | 2026-11-12 | refactor(contracts): move ManageTwoFactorAsync into its own ITwoFactorApi |
| [#90](https://github.com/MaikPeters1511/BloodPressure/pull/90) | 2026-12-02 | chore(deps): Bump Aspire.Hosting.PostgreSQL from 13.6.5 to 17.0.0 |
| [#92](https://github.com/MaikPeters1511/BloodPressure/pull/92) | 2026-12-02 | chore(deps): Bump Microsoft.AspNetCore.Mvc.Testing from 10.0.0 to 10.0.15 |
| [#93](https://github.com/MaikPeters1511/BloodPressure/pull/93) | 2026-12-02 | chore(deps): update MailKit to 5.0.0 and test the real SMTP delivery |
| [#94](https://github.com/MaikPeters1511/BloodPressure/pull/94) | 2026-12-02 | chore(deps): update NuGet packages within their major versions |
| [#95](https://github.com/MaikPeters1511/BloodPressure/pull/95) | 2026-12-02 | chore: ignore .DS_Store and untrack the committed one |
| [#96](https://github.com/MaikPeters1511/BloodPressure/pull/96) | 2026-12-02 | feat: migrate to .NET 11 and update packages (ADR 0007) |
| [#97](https://github.com/MaikPeters1511/BloodPressure/pull/97) | 2026-12-02 | fix: update Playwright for .NET 11 WebAssembly and drop the unused MAUI compatibility package |
| [#98](https://github.com/MaikPeters1511/BloodPressure/pull/98) | 2026-12-02 | feat(contracts): update Refit to 17 with generated clients and a JSON context |
| [#99](https://github.com/MaikPeters1511/BloodPressure/pull/99) | 2026-12-02 | feat(auth): confirmation link points to the Blazor page, required in production |
| [#100](https://github.com/MaikPeters1511/BloodPressure/pull/100) | 2026-12-02 | feat(auth): password reset by email and optional invite code |
| [#101](https://github.com/MaikPeters1511/BloodPressure/pull/101) | 2026-12-02 | docs(epic): epic 11 local LLM tips with LM Studio (Llama 3.2) in Aspire |
| [#102](https://github.com/MaikPeters1511/BloodPressure/pull/102) | 2026-12-02 | test(a11y): check pages reachable without sign-in |
| [#103](https://github.com/MaikPeters1511/BloodPressure/pull/103) | 2026-12-02 | docs(adr): ADR 0008 local LLM spike (LM Studio, Llama 3.2) |
| [#104](https://github.com/MaikPeters1511/BloodPressure/pull/104) | 2026-12-02 | feat(apphost): add LM Studio as external service (epic 11, T11.2) |
| [#105](https://github.com/MaikPeters1511/BloodPressure/pull/105) | 2026-12-03 | docs(spec): draft tip rules and catalog (epic 11, T11.3) |
| [#106](https://github.com/MaikPeters1511/BloodPressure/pull/106) | 2026-12-03 | feat(tips): deterministic rule set and tip catalog (epic 11, T11.4/T11.6 part) |
| [#107](https://github.com/MaikPeters1511/BloodPressure/pull/107) | 2026-12-03 | feat(insights): rule-based tips endpoint with consent, off by default (epic 11, T11.6 part) |
| [#108](https://github.com/MaikPeters1511/BloodPressure/pull/108) | 2026-12-03 | fix(build): align Roslyn packages so dotnet ef works again |
| [#110](https://github.com/MaikPeters1511/BloodPressure/pull/110) | 2026-12-03 | feat(ui): personal tips page and consent switch in Blazor (epic 11, T11.7 part) |
| [#111](https://github.com/MaikPeters1511/BloodPressure/pull/111) | 2026-12-03 | fix(api): accept measurement times with a time zone offset |
| [#112](https://github.com/MaikPeters1511/BloodPressure/pull/112) | 2026-12-03 | feat(maui): personal tips page and consent switch (epic 11, T11.7 part) |
| [#113](https://github.com/MaikPeters1511/BloodPressure/pull/113) | 2026-12-03 | chore(deps): keep Roslyn at the version EF Core requires |
| [#114](https://github.com/MaikPeters1511/BloodPressure/pull/114) | 2026-12-03 | fix(logging): keep health data out of error logs |
| [#115](https://github.com/MaikPeters1511/BloodPressure/pull/115) | 2026-12-03 | docs: operating notes for personal tips (epic 11, T11.10 part) |
| [#116](https://github.com/MaikPeters1511/BloodPressure/pull/116) | 2026-12-03 | feat(insights): model layer with answer check and rule fallback, off by default (epic 11, T11.5 part) |
| [#117](https://github.com/MaikPeters1511/BloodPressure/pull/117) | 2026-12-03 | feat(insights): LM Studio client with circuit breaker (epic 11, T11.5) |
| [#118](https://github.com/MaikPeters1511/BloodPressure/pull/118) | 2026-12-03 | test(insights): use the real prompt in the manual LM Studio test, record Gemma results |
| [#119](https://github.com/MaikPeters1511/BloodPressure/pull/119) | 2026-12-03 | feat(insights): cooldown, cache and concurrency limit for model calls (epic 11, T11.6) |
| [#126](https://github.com/MaikPeters1511/BloodPressure/pull/126) | 2026-12-10 | chore(deps): update all NuGet packages and Bootstrap 6.0.0-alpha.2 |
| [#127](https://github.com/MaikPeters1511/BloodPressure/pull/127) | 2026-12-14 | chore(deps): update Wolverine to 7, Refit, TUnit, Playwright and setup-node |
| [#128](https://github.com/MaikPeters1511/BloodPressure/pull/128) | 2026-12-14 | test(insights): fixed quality set for tips; docs: archive finished specs |
| [#129](https://github.com/MaikPeters1511/BloodPressure/pull/129) | 2026-12-14 | fix(export): show the category in German in the PDF report |
| [#130](https://github.com/MaikPeters1511/BloodPressure/pull/130) | 2026-12-14 | fix(docker): upgrade glibc in the API image (CVE-2026-136270) |
| [#131](https://github.com/MaikPeters1511/BloodPressure/pull/131) | 2026-12-14 | docs: add work log as of 2026-12-14 |
