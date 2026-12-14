# Capability: Plattform und Abhängigkeiten

> Dauerhafte Capability-Spec. Quelle: archivierte Änderung `UserStories/archive/2026-12-14-dotnet-11-umstellung.openspec.md`.

## Requirements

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
