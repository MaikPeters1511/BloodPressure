# Change: Passwort vergessen und Einladungscode für die Registrierung

> **Status:** in-progress
> Ablage: `UserStories/konto-wiederherstellung-einladung.openspec.md` (nach Abschluss: `UserStories/archive/YYYY-MM-DD-konto-wiederherstellung-einladung.openspec.md`)
> Bezug: ADR 0006, Fragen 6 (Wiederherstellung) und 7 (Einladungscode); OWASP-Bericht R-07.

## 1. Proposal (Why & What)
- **Why:** Wer sein Passwort vergisst, kommt heute nicht mehr ins Konto. Die Registrierung ist offen, jeder mit der Adresse der API kann Konten anlegen (R-07).
- **What Changes:** (1) „Passwort vergessen“ per E-Mail: Link auf eine Blazor-Seite, die ein neues Passwort setzt; in Blazor und MAUI erreichbar. (2) Optionaler **Einladungscode** (`Registration__InviteCode`): Ist er gesetzt, verlangt die Registrierung ihn.
- **Entscheidungen (Standardwerte, vom User delegiert):**
  - Das Zurücksetzen des Passworts **schaltet die Zwei-Faktor-Anmeldung nicht ab**. Sonst wäre die Mail-Adresse der einzige Faktor. Wer Authenticator **und** Wiederherstellungscodes verloren hat, hat keinen Selbstbedienungsweg; der Betreiber setzt `TwoFactorEnabled` nach Identitätsprüfung zurück (Anleitung in `docs/`).
  - Der Einladungscode ist **ohne Konfiguration aus** (Registrierung bleibt offen wie bisher). Er wird im Header `X-Invite-Code` gesendet und mit konstanter Zeit verglichen; falsch und fehlend liefern dieselbe Antwort.
  - Die Altdaten-Übernahme (R-06) ist **nicht Teil** dieser Änderung.
- **Impact:** API (`/api/auth/forgotPassword`, `resetPassword`, `register`), Mail-Versand (Reset-Link), Contracts (`IAuthApi`, JSON-Kontext), Blazor (zwei neue Seiten, Registrierung), MAUI (Login), README, ADR 0006.

## 2. User Stories
- Als Nutzer möchte ich mein Passwort per E-Mail zurücksetzen können, damit ich wieder in mein Konto komme.
- Als Betreiber möchte ich die Registrierung per Einladungscode begrenzen, damit sich nicht jeder registrieren kann.

## 3. Requirements (Delta)

### ADDED Requirements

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

## 4. UI/UX Requirements
- **Blazor:** Seiten `/forgot-password` (Adresse eingeben, neutrale Bestätigung) und `/reset-password` (Adresse und Code aus dem Link, neues Passwort); Link „Passwort vergessen?“ auf der Anmeldeseite; Feld „Einladungscode (falls erforderlich)“ bei der Registrierung.
- **MAUI:** „Passwort vergessen?“ fragt die Adresse ab, ruft `forgotPassword` auf und weist darauf hin, den Link in der Mail zu öffnen; Feld „Einladungscode“ bei der Registrierung.
- **i18n / a11y:** DE/EN, Labels, `role="status"`/`alert`, Fokus, Passwortfelder mit `autocomplete="new-password"`.

## 5. API & Backend Requirements
- Reset-Link: `Email__ResetPasswordBaseUrl` (optional); ohne Angabe die Adresse von `Email__ConfirmationBaseUrl` mit Pfad `/reset-password`. In Produktion `https`.
- `forgotPassword`/`resetPassword` sind anonym (schon in der Freigabeliste), unterliegen dem strengen Rate-Limit je IP.
- Der Einladungscode steht nur in der Konfiguration, wird mit `CryptographicOperations.FixedTimeEquals` verglichen.

## 6. Tasks
- [x] T1 (architect/po) Spec und Entscheidungen in ADR 0006
- [x] T2 (backend) Tests zuerst: Reset-Ablauf, Gleichheit der Antworten, Refresh-Token, Zwei-Faktor, Einladungscode
- [x] T3 (backend) Reset-Link im Mail-Versand, Filter für den Einladungscode
- [x] T4 (frontend) Blazor-Seiten, Login-Link, Einladungsfeld; MAUI „Passwort vergessen“, Einladungsfeld
- [x] T5 (doc) README, Betreiber-Anleitung zum Zurücksetzen der Zwei-Faktor-Anmeldung
- [x] T6 (qa) Alle Tests, Browser-Ablauf

## 7. Acceptance Criteria (DoD)
- [x] Alle Scenarios als Tests grün (246 API-, 196 UI-, 185 MAUI-Core-Tests).
- [x] Browser: Passwort vergessen → Mail-Link → neues Passwort → Anmeldung (lokal mit API und PostgreSQL geprüft).
- [x] Einladungscode im Browser geprüft (ohne Code abgelehnt, mit Code registriert).
- [x] Keine Codes, Tokens oder Passwörter in Fehlermeldungen. Hinweis: Der Log-Sender schreibt den Reset-Link in Development/Test ins Log (nur ohne SMTP-Server, in Produktion nicht möglich).
