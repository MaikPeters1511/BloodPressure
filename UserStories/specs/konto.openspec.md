# Capability: Konto: Wiederherstellung und Einladung

> Dauerhafte Capability-Spec. Quelle: archivierte Änderung `UserStories/archive/2026-12-14-konto-wiederherstellung-einladung.openspec.md`.

## Requirements

#### Requirement: Passwort per E-Mail zurücksetzen
Das System SHALL über `POST /api/auth/forgotPassword` eine Mail mit einem Link auf die Blazor-Seite `/reset-password` (mit `email` und `code`) senden und über `POST /api/auth/resetPassword` ein neues Passwort setzen.

##### Scenario: Link für bekannte Adresse
- **GIVEN** ein bestätigtes Konto
- **WHEN** `forgotPassword` mit seiner Adresse aufgerufen wird
- **THEN** geht eine Mail mit einem Link auf `/reset-password?email=…&code=…` an diese Adresse

##### Scenario: Gleiche Antwort für unbekannte Adressen
- **WHEN** `forgotPassword` mit einer unbekannten Adresse aufgerufen wird
- **THEN** ist die Antwort dieselbe wie bei einer bekannten Adresse (200) und es wird keine Mail gesendet

##### Scenario: Neues Passwort setzen
- **GIVEN** ein gültiger Code aus der Mail
- **WHEN** `resetPassword` mit Adresse, Code und einem Passwort nach den Passwortregeln aufgerufen wird
- **THEN** meldet die Anmeldung mit dem neuen Passwort an, das alte Passwort nicht mehr

##### Scenario: Ungültiger Code oder schwaches Passwort
- **WHEN** der Code ungültig ist oder das Passwort die Regeln verletzt
- **THEN** ändert sich nichts und die Antwort ist ein 400 mit Fehlerbeschreibung (ohne interne Details)

##### Scenario: Alte Sitzungen enden
- **GIVEN** ein vor dem Zurücksetzen ausgestelltes Refresh-Token
- **WHEN** das Passwort zurückgesetzt wurde
- **THEN** wird das Refresh-Token abgelehnt

##### Scenario: Zwei-Faktor bleibt bestehen
- **GIVEN** ein Konto mit eingeschalteter Zwei-Faktor-Anmeldung
- **WHEN** das Passwort zurückgesetzt wurde
- **THEN** verlangt die Anmeldung weiterhin einen Code

#### Requirement: Einladungscode für die Registrierung
Das System SHALL die Registrierung ablehnen, wenn `Registration__InviteCode` gesetzt ist und der Header `X-Invite-Code` fehlt oder nicht passt.

##### Scenario: Ohne Konfiguration offen
- **GIVEN** kein Einladungscode konfiguriert
- **WHEN** sich jemand registriert
- **THEN** klappt die Registrierung wie bisher

##### Scenario: Richtiger Code
- **GIVEN** ein konfigurierter Einladungscode
- **WHEN** die Registrierung den passenden `X-Invite-Code` mitschickt
- **THEN** wird das Konto angelegt

##### Scenario: Falscher oder fehlender Code
- **WHEN** der Code fehlt oder falsch ist
- **THEN** wird kein Konto angelegt und die Antwort ist in beiden Fällen dieselbe (400, `detail` "InviteCodeInvalid"), der Code erscheint in keiner Antwort und in keinem Log
