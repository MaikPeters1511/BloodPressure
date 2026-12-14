# Change: Umstellung auf .NET 11 und aktuelle Abhängigkeiten

> **Status:** archived (2026-12-14)
> Ablage: `UserStories/archive/2026-12-14-dotnet-11-umstellung.openspec.md` · Requirements in `UserStories/specs/plattform.openspec.md`

## 1. Proposal (Why & What)
- **Why:** .NET 11 ist veröffentlicht (SDK 11.0.100 liegt vor). Die Lösung läuft auf .NET 10; Microsoft-Pakete in 11.x lassen sich dort nicht verwenden, Dependabot meldet sie ständig. Ein einheitlicher Stand vermeidet Mischzustände und hält die Plattform im Support.
- **What Changes:** Alle Projekte von `net10.0` auf `net11.0` (MAUI: `net11.0-android/ios/maccatalyst`), SDK in `global.json` festlegen, Docker-Basisimages und CI auf .NET 11, Microsoft-Pakete auf 11.x, übrige Pakete auf die neueste stabile Version. **BREAKING:** Das Build- und Laufzeit-Ziel ändert sich; ältere SDKs (10.x) bauen die Lösung nicht mehr.
- **Impact:** Alle Layer (Domain, Application, Infrastructure, Presentation, Tests), `global.json`, `Dockerfile`, `.github/workflows`, `CLAUDE.md`, README, ADR 0007.

## 2. User Stories
- Als Entwickler möchte ich, dass die Lösung auf .NET 11 baut und läuft, damit ich aktuelle Plattform- und Paketstände nutze.
- Als Betreiber möchte ich ein Container-Image auf .NET 11, damit Sicherheitsupdates der Laufzeit eingespielt werden.

## 3. Requirements (Delta)

### MODIFIED Requirements

#### Requirement: Zielplattform .NET 11
Das System SHALL alle Projekte für `net11.0` (MAUI-App: `net11.0-android`, `net11.0-ios`, `net11.0-maccatalyst`) bauen und das SDK über `global.json` auf 11.0.x festlegen.

##### Scenario: Build auf .NET 11
- **GIVEN** das .NET-11-SDK
- **WHEN** die Lösung gebaut wird (ohne MAUI-App, die einen Workload braucht)
- **THEN** baut sie ohne Fehler und ohne Warnungen zu inkompatiblen Zielversionen

##### Scenario: Alle Tests bleiben grün
- **GIVEN** die umgestellte Lösung
- **WHEN** die Testprojekte laufen (API inkl. PostgreSQL und MailPit, UI, MAUI-Core)
- **THEN** bestehen alle Tests unverändert

#### Requirement: Container und CI auf .NET 11
Das System SHALL das Container-Image auf den .NET-11-Basisimages bauen und die CI mit .NET 11 ausführen.

##### Scenario: CI grün
- **GIVEN** die umgestellten Workflows
- **WHEN** ein Pull Request läuft
- **THEN** bestehen Build, Tests, Schwachstellenprüfung und die A11y-Prüfung

#### Requirement: Aktuelle Pakete
Das System SHALL jedes Paket auf die neueste **stabile** Version bringen, die zu .NET 11 passt; Vorabversionen werden nicht verwendet. Ausnahmen mit Begründung stehen im ADR.

##### Scenario: Keine bekannten Schwachstellen
- **WHEN** `dotnet list package --vulnerable --include-transitive` läuft
- **THEN** meldet es keine Treffer

## 4. UI/UX Requirements
Keine Änderung am Verhalten der Oberfläche. Die A11y-Prüfung (axe/Playwright) bleibt Abnahmekriterium.

## 5. API & Backend Requirements
Keine neuen Endpunkte. Verhalten von Identity, Rate Limiting, OpenAPI und Export bleibt gleich (abgesichert durch die bestehenden Tests).

## 6. Design
- Bekannte Risiken: Npgsql-/EF-Core-Treiber und die Aspire-Client-Integration (`Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` gibt es in Version 17 nur als Vorabversion), Swashbuckle/OpenApi-Major-Sprünge, Refit 17, MAUI-Workload (hier nicht installiert, daher nicht verifizierbar), Syncfusion 25 → 35.
- Entscheidungen und Ausnahmen: siehe `docs/adr/0007-dotnet-11.md`.

## 7. Tasks
- [x] T1 (architect) ADR 0007 mit Ausnahmen und Risiken
- [x] T2 (devops) `global.json`, Dockerfile, CI/CD auf .NET 11
- [x] T3 (backend/frontend) `TargetFramework` und Microsoft-Pakete auf 11.x, Build grün
- [x] T4 (backend/frontend) übrige Pakete auf neueste stabile Versionen, Tests grün
- [x] T5 (qa) alle Tests, Schwachstellenprüfung, lokaler Start (API, UI, AppHost)
- [x] T6 (doc) `CLAUDE.md`, README aktualisieren

## 8. Acceptance Criteria (DoD)
- [x] Alle Projekte außer der MAUI-App bauen auf `net11.0`; Tests lokal grün (CI läuft im Pull Request).
- [x] Keine bekannten Schwachstellen im Paketgraph.
- [x] MAUI-App: Zielplattformen und Pakete umgestellt, **Build nicht verifiziert** (Workload fehlt) und im ADR so vermerkt.
- [x] ADR 0007 beschreibt Ausnahmen und Restrisiken (Refit 16.4.0, Aspire-Client 13.6.5).
