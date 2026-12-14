# CleanArchitecture App – Blutdruck-Tagebuch

![clean.png](Images%2Fclean.png)

Web API mit .NET 11 (Clean Architecture, DDD, Wolverine, EF Core 11, PostgreSQL), eine Blazor-WebAssembly-Oberfläche und eine .NET-MAUI-App (iOS, Android, Mac Catalyst). Nutzer erfassen Blutdruckwerte, sehen die Einordnung nach den **ESC-Leitlinien 2024** (nicht erhöht / erhöht / Bluthochdruck, ausdrücklich keine Diagnose), werten Verläufe aus, exportieren CSV/PDF, richten Erinnerungen ein und erhalten Hinweise bei stark erhöhten Werten. Darstellung (Hell/Dunkel) und Sprache (Deutsch/Englisch) wählt jedes Gerät selbst.

<p>
  <img src="docs/screenshots/web-messwerte.png" alt="Web: Messwerte mit Kategorien" width="49%">
  <img src="docs/screenshots/web-auswertung.png" alt="Web: Auswertung mit Verlaufsdiagramm" width="49%">
</p>

## Aufbau

| Projekt | Aufgabe |
|---|---|
| `CleanArchitecture.Domain` | Aggregate, Entitäten, Einordnung (ESC 2024), Repository-Schnittstellen – ohne Infrastruktur |
| `CleanArchitecture.Application` | Anwendungsfälle (Wolverine-Handler, CQRS) |
| `CleanArchitecture.Infrastructure` | EF Core, PostgreSQL, Migrationen, Identity |
| `CleanArchitecture.Presentation.API` | REST-API (`/api/v1`), Authentifizierung, Validierung, Export |
| `CleanArchitecture.Contracts` | DTOs und typisierte Refit-Clients, von Web und App genutzt |
| `CleanArchitecture.Presentation.UI` | Blazor WebAssembly (DE/EN, Hell/Dunkel, barrierearm) |
| `CleanArchitecture.Presentation.Maui(.Core)` | MAUI-App; Logik (ViewModels, Texte) im Core ohne MAUI-Abhängigkeit |
| `CleanArchitecture.AppHost`, `.ServiceDefaults` | .NET Aspire zur lokalen Orchestrierung |
| `Tests/` | TUnit (Backend, UI mit bUnit, MAUI-Core) und die Browser-Prüfung `Tests/a11y` |
| `UserStories/`, `docs/adr/` | Specs im OpenSpec-Format (`specs/` dauerhaft, `archive/` abgeschlossen), Architekturentscheidungen |

## Lokal starten

Voraussetzungen: .NET 11 SDK (`global.json`), Docker.

```bash
docker run -d --name bp-pg -e POSTGRES_HOST_AUTH_METHOD=trust -e POSTGRES_DB=bloodpressure -p 5432:5432 postgres:17
```

```bash
ConnectionStrings__bloodpressuredb="Host=localhost;Port=5432;Database=bloodpressure;Username=postgres" \
Cors__AllowedOrigins__0=http://localhost:5296 ASPNETCORE_ENVIRONMENT=Development \
ASPNETCORE_URLS=http://localhost:5000 dotnet run --project CleanArchitecture.Presentation.API --no-launch-profile
```

```bash
dotnet run --project CleanArchitecture.Presentation.UI --no-launch-profile --urls http://localhost:5296
```

Die Anmeldung verlangt eine **bestätigte E-Mail-Adresse**. Ohne SMTP-Server (wie oben) schreibt die API in `Development` den Bestätigungslink ins Log (`Bestätigungslink für <Adresse>: <Link>`); den Link im Browser öffnen oder in `GET /api/auth/confirmEmail` aufrufen. Über den Aspire-AppHost startet ein MailPit-Container, der die Mails abfängt (Weboberfläche `http://localhost:8025`).

In `Development` werden die Migrationen automatisch angewendet. Die API-Adresse der Oberfläche steht in `CleanArchitecture.Presentation.UI/wwwroot/appsettings.json` (`Api:BaseUrl`, hier `http://127.0.0.1:5000`; ein Release-Build braucht HTTPS). Unter macOS belegt AirPlay den Port 5000 auf allen Adressen; die API an `localhost` zu binden (wie oben) setzt sich dagegen durch, ein Aufruf mit `curl localhost` kann trotzdem beim AirPlay-Dienst landen (Antwort 403) – dann `127.0.0.1` verwenden. Alternativ startet `CleanArchitecture.AppHost` (.NET Aspire) PostgreSQL (mit pgAdmin) und die API gemeinsam; die Oberfläche läuft weiterhin separat.

### LM Studio (optional, Epic 11)

Der AppHost bindet [LM Studio](https://lmstudio.ai) als externen Dienst ein und prüft dessen Server (`/v1/models`). Aspire startet LM Studio nicht selbst: das Modell laden (`lms load llama-3.2-3b-instruct`) und den lokalen Server einschalten (`lms server start`, Standard `http://localhost:1234`). Ohne laufenden Server zeigt die Ressource `lmstudio` „Unhealthy“, die API startet trotzdem. „Healthy“ heißt nur, dass der Server antwortet, nicht dass ein Modell geladen ist.

Adresse und Modellname stehen als Parameter in `CleanArchitecture.AppHost/appsettings.json` (`lmstudio-url` ohne Pfad, `lmstudio-model`) und lassen sich mit `Parameters__lmstudio-url` / `Parameters__lmstudio-model` überschreiben. Die API erhält sie als `Llm__Endpoint` (mit `/v1`) und `Llm__Model`; genutzt werden sie nur, wenn `Insights__UseModel=true` gesetzt ist (Standard aus, siehe [ADR 0008](docs/adr/0008-lokales-llm-lm-studio.md)).

## Tests und CI

```bash
dotnet test --project Tests/CleanArchitecture.Tests        # Backend und Integration (PostgreSQL per Testcontainers, braucht Docker)
dotnet test --project Tests/CleanArchitecture.UI.Tests     # Blazor-Komponenten (bUnit)
dotnet test --project Tests/CleanArchitecture.Maui.Tests   # MAUI-Core und statischer XAML-Zugänglichkeitstest
```

Der GitHub-Workflow `CI` (Pflicht-Check für `main`) baut, führt alle Tests aus, lädt Testergebnisse als Artefakt hoch und bricht bei Paketen mit hoher oder kritischer Schwachstelle ab; neue Pushes brechen laufende Läufe derselben Branch ab. Der Job `A11y` (ebenfalls Pflicht-Check) startet API und Oberfläche und prüft jede Seite, auch die ohne Anmeldung, mit axe-core und Playwright in Hell/Dunkel, Deutsch/Englisch und bei 1280, 375 und 320 px (`Tests/a11y/check.mjs`). Nach erfolgreicher CI veröffentlicht `CD` das Container-Image (siehe unten). Details: `UserStories/specs/ci.openspec.md`.

## Oberfläche (Blazor WebAssembly)

Die Oberfläche nutzt Bootstrap 6 (derzeit `6.0.0-alpha.2`, lokal unter `CleanArchitecture.Presentation.UI/wwwroot/lib/bootstrap/`, ohne CDN). Das ist eine Vorabversion: Beim Aktualisieren ändern sich Klassen (Schaltflächen z. B. `btn btn-solid theme-primary`), danach die Seiten und den A11y-Lauf prüfen.

Nach der Anmeldung stehen fünf Bereiche bereit: **Messwerte** (Liste mit Kategorie, Anlegen, Löschen), **Auswertung** (Kennzahlen und Verlaufsdiagramm je Tag/Woche/Monat), **Export** (CSV oder PDF für einen Zeitraum), **Erinnerungen** (bis zu 5 tägliche Uhrzeiten) und **Hinweise** (Warnungen mit Zähler in der Navigation). Bietet der Server die persönlichen Tipps an (`Insights__Enabled`), kommt der Bereich **Tipps** dazu; die Einwilligung dafür steht im Profil. Texte sind DE/EN; die API-Adresse steht in `CleanArchitecture.Presentation.UI/wwwroot/appsettings.json` (`Api:BaseUrl`), die Browser-Herkunft der UI muss in der API unter `Cors:AllowedOrigins` freigegeben sein.

<p>
  <img src="docs/screenshots/web-hinweise.png" alt="Web: Hinweis bei stark erhöhtem Wert" width="49%">
  <img src="docs/screenshots/web-mobil-messwerte.png" alt="Web: Messwerte in Smartphone-Breite" width="24%">
</p>

## Profil & Einstellungen

Web (`/profile`) und MAUI-App (Schaltfläche „Profil“ auf den Messwerten) haben eine Seite mit drei Teilen:

- **Darstellung** (System / Hell / Dunkel): gilt je Gerät und wird lokal gespeichert (Browser: `localStorage`, App: `Preferences`), nicht am Server. Im Web setzt `data-theme` am `<html>`-Element das Schema; ohne Wahl gilt das Systemschema.
- **Sprache** (System / Deutsch / English): gilt ebenfalls je Gerät und wird lokal gespeichert (Browser: `localStorage` `bp.lang`, App: `Preferences` `bp.language`), nicht am Server. „System“ folgt der Browser- bzw. Gerätesprache (Englisch, sonst Deutsch). Der Wechsel wirkt sofort auf Texte, Zahlen- und Datumsformate; im Web bleiben ungespeicherte Eingaben erhalten, die App baut die Oberfläche neu auf (Anmeldung bleibt). Technisch: Das Web nutzt einen eigenen Lokalisierer (`LanguageLocalizer`), weil Blazor WebAssembly die Kultur des Threads beim Start festlegt, und lädt dafür beide Sprachpakete (`loadAllSatelliteResources` in `wwwroot/index.html`).
<p>
  <img src="docs/screenshots/web-profil-dunkel-en.png" alt="Web: Profil im dunklen Modus, Sprache English" width="60%">
</p>

- **Persönliche Angaben** (Alter, Größe in cm, Gewicht in kg, alle optional): am Server je Nutzer unter `GET/PUT/DELETE /api/v1/profile`. Gespeichert wird das Geburtsjahr, angezeigt das Alter. Dazu eine BMI-Zahl **ohne** Bewertung und mit dem Hinweis „keine Diagnose“. Die Angaben stehen nicht in Exporten.

## MAUI-App (iOS, Android, Mac Catalyst)

Stand: Anmeldung (Registrieren, Abmelden, gespeicherte Anmeldung im sicheren Speicher), Messwerte (Liste mit Nachladen, Anlegen, Löschen), Auswertung (Kennzahlen und Verlaufsdiagramm je Tag/Woche/Monat) Export (CSV/PDF über den Teilen-Dialog), Erinnerungen (Zeitzone, bis zu 5 Uhrzeiten) und Hinweise (Warnungen, als gelesen markieren, Zähler im Tab-Titel). Barrierefreiheit: statischer XAML-Test in der CI, Geräte-Anleitung in `docs/a11y/maui-screenreader-pruefung.md` (Screenreader-Durchlauf noch offen) (siehe `UserStories/archive/2026-11-05-maui-app-api-anbindung.openspec.md`).

<p>
  <img src="docs/screenshots/app-messwerte.png" alt="App: Messwerte" width="24%">
  <img src="docs/screenshots/app-auswertung.png" alt="App: Auswertung" width="24%">
  <img src="docs/screenshots/app-profil.png" alt="App: Profil und Einstellungen" width="24%">
</p>

- Logik (ViewModels, Sitzung, Texte DE/EN) liegt in `CleanArchitecture.Presentation.Maui.Core` und ist über `dotnet test --project Tests/CleanArchitecture.Maui.Tests` testbar; Entscheidung in `docs/adr/0004-maui-core-und-mvvm-toolkit.md`.
- **API-Adresse:** `CleanArchitecture.Presentation.Maui/appsettings.json` (`Api:BaseUrl`, vor einem Release-Build setzen, nur HTTPS); Debug-Builds nutzen `appsettings.Debug.json` (`http://localhost:5000`, im Android-Emulator automatisch `10.0.2.2`).
- Bauen z. B. für den iOS-Simulator: `dotnet build CleanArchitecture.Presentation.Maui -f net11.0-ios -p:RuntimeIdentifier=iossimulator-arm64` (bei abweichender Xcode-Version zusätzlich `-p:ValidateXcodeVersion=false`).
- iOS/macOS 26+ verlangen die Scene-Lifecycle-Anbindung (`SceneDelegate` plus `UIApplicationSceneManifest` in der Info.plist unter `Platforms/iOS` und `Platforms/MacCatalyst`); ohne sie bricht die App beim Start ab. Geprüft: iOS-26.5-Simulator, iOS-27-Simulator, Mac Catalyst unter macOS 27. Nach Änderungen an der Info.plist `bin`/`obj` des Zielframeworks löschen, sonst bleibt die alte Plist im App-Paket.
- **Android** (geprüft am 2026-11-05: Emulator API 35, Build mit .NET 10 / Android-Workload 36.1; mit .NET 11 geprüft: Mac Catalyst und iOS-Simulator bauen, die iOS-App startet; Android nicht, siehe ADR 0007): `dotnet build CleanArchitecture.Presentation.Maui -f net11.0-android -p:AndroidSdkDirectory=$HOME/Library/Android/sdk -p:EmbedAssembliesIntoApk=true`. Der Schalter `EmbedAssembliesIntoApk=true` ist für einen per `adb install` installierten Debug-APK nötig; ohne ihn bricht die App beim Start mit „No assemblies found … Fast Deployment“ ab. Die API muss auf `127.0.0.1:5000` lauschen (der Emulator erreicht sie als `10.0.2.2:5000`).
- Windows-Build ist ungeprüft (nur unter Windows baubar).
- Hinweistexte: Der Server liefert sie auf Deutsch; Web-UI und App bilden die Texte bekannter Typen (kritischer Wert, Erinnerung) selbst in der Oberflächensprache, nur unbekannte Typen zeigen den Servertext.

## Container-Image

Nach jedem erfolgreichen CI-Lauf auf `main` veröffentlicht der Workflow `CD` das Image der API in der GitHub Container Registry:

```bash
docker pull ghcr.io/<owner>/bloodpressure-api:latest   # <owner> in Kleinbuchstaben
```

Tags: `latest` und `sha-<Commit>`. Das Image läuft als Nicht-Root-Benutzer und lauscht auf Port 8080.

Konfiguration nur über Umgebungsvariablen:

| Variable | Bedeutung |
|---|---|
| `ConnectionStrings__bloodpressuredb` | PostgreSQL-Connection-String (erforderlich) |
| `Cors__AllowedOrigins__0` | Erlaubte Browser-Herkunft für das Frontend (weitere mit `__1`, ...) |
| `ASPNETCORE_ENVIRONMENT` | `Production` (Standard). Die Migrationen werden nur in `Development` automatisch angewendet. |
| `Email__Smtp__Host` | SMTP-Server für Bestätigungsmails (**in Produktion erforderlich**, sonst startet die API nicht) |
| `Email__Smtp__Port` | SMTP-Port (Standard 587) |
| `Email__Smtp__User`, `Email__Smtp__Password` | Zugangsdaten des SMTP-Servers (nur über Secrets/Umgebung, nie im Repository) |
| `Email__Smtp__Tls` | `Auto` (Standard), `StartTls`, `SslOnConnect` oder `None` (nur lokal) |
| `Email__From`, `Email__FromName` | Absenderadresse (erforderlich) und Anzeigename |
| `Email__ConfirmationBaseUrl` | Adresse der Seite `/confirm-email` des Blazor-UI (z. B. `https://app.example.org/confirm-email`). **In Produktion erforderlich** und muss eine absolute `https`-Adresse sein, sonst startet die API nicht. In Entwicklung ohne Angabe zeigt der Link auf den API-Endpunkt. |
| `Email__ResetPasswordBaseUrl` | Adresse der Seite `/reset-password` (Passwort vergessen). Ohne Angabe wird sie aus `Email__ConfirmationBaseUrl` abgeleitet (gleiche Herkunft, Pfad `/reset-password`). |
| `Registration__InviteCode` | Einladungscode für die Registrierung. Ohne Wert bleibt die Registrierung offen. Mit Wert muss der Client ihn im Header `X-Invite-Code` senden (Feld „Einladungscode“ in der App); fehlend und falsch ergeben dieselbe Antwort. Zufälligen Wert mit mindestens 16 Zeichen wählen und wie ein Passwort behandeln. |
| `Insights__Enabled` | Schaltet die persönlichen Tipps ein (`/api/v1/insights`, Standard `false`, dann 404). **Nicht für echte Nutzer einschalten, solange das [Regelwerk](UserStories/tipp-regelwerk.openspec.md) nicht fachlich freigegeben ist.** Nutzer müssen zusätzlich einwilligen; es wird kein Sprachmodell aufgerufen und nichts gespeichert außer dem Zeitpunkt der Einwilligung. [Betriebshinweise](docs/betrieb-persoenliche-tipps.md). |
| `Insights__UseModel` | Standard `false`. Erst für ein Modell einschalten, das den Qualitätstest mit fachlicher Prüfung bestanden hat (ADR 0008). Angesprochen wird das Modell über `Llm__Endpoint` (z. B. `http://localhost:1234/v1`) und `Llm__Model`, optional `Llm__ApiKey`; fehlt Adresse oder Modell, gelten die Regel-Tipps mit dem Hinweis „nicht verfügbar“. `Insights__TimeoutSeconds` (Standard 60). |
| `Insights__CooldownMinutes`, `Insights__MaxConcurrent` | Lastgrenzen für Modellaufrufe: Wartezeit je Nutzer nach einem Ergebnis (Standard 10 Minuten) und gleichzeitige Aufrufe (Standard 2, darüber 429). Unveränderte Daten kommen aus dem Zwischenspeicher im Arbeitsspeicher (24 Stunden). |
| `Llm__AllowRemote` | Nur nötig, wenn `Llm__Endpoint` nicht auf den eigenen Rechner zeigt; ohne `true` startet die API in Produktion dann nicht. |
| `Push__Enabled` | Push-Hinweise (`/api/v1/devices`, Standard `false`, dann 404). **Nicht für echte Nutzer einschalten, solange Datenschutztext und Einwilligung nicht geprüft sind.** Gesendet wird bisher nur an Browser (Web-Push); ohne `Push__WebPush__PrivateKey` startet die API mit `true` in Produktion nicht ([ADR 0009](docs/adr/0009-push-notifications.md)). Feineinstellung: `Push__MaxAttempts` (8), `Push__MaxAgeHours` (24), `Push__RegistrationLifetimeDays` (60). |
| `Push__WebPush__PublicKey`, `Push__WebPush__PrivateKey`, `Push__WebPush__Subject` | VAPID-Schlüsselpaar (base64url, z. B. mit `npx web-push generate-vapid-keys` erzeugt) und Kontakt für den Push-Dienst (`mailto:` oder `https:`). Den privaten Schlüssel nur als Secret setzen. Passen die Schlüssel nicht zusammen, startet die API nicht. |
| `Push__WebPush__AllowedHosts__0`, `__1`, … | Ersetzt die erlaubten Push-Dienste (Standard: `fcm.googleapis.com`, `*.push.services.mozilla.com`, `*.notify.windows.com`, `*.push.apple.com`). |
| `AllowedHosts` | Erlaubte Hostnamen, durch Semikolon getrennt (z. B. `api.example.org`). Im Image steht `*`; im Betrieb auf die echten Hostnamen setzen. |
| `Auth__PasswordMinLength` | Mindestlänge neuer Passwörter (Standard 12) |
| `Auth__AccessTokenMinutes` | Lebensdauer des Access-Tokens in Minuten (Standard 30) |
| `Auth__RefreshTokenDays` | Lebensdauer des Refresh-Tokens in Tagen (Standard 7) |
| `RateLimiting__PermitLimitPerMinute` | Anfragen je Minute und Nutzer bzw. IP (Standard 100) |
| `RateLimiting__AuthPermitLimitPerMinute` | Anfragen je Minute und IP für `/api/auth/*` (Standard 10) |
| `ForwardedHeaders__Enabled` | `true`, wenn die API hinter einem Reverse Proxy läuft; dann die Proxy-IPs in `ForwardedHeaders__KnownProxies__0` (weitere mit `__1`, ...) angeben, sonst zählt das Rate Limiting die IP des Proxys. Standard `false`. |

Sicherheit im Betrieb: Die API setzt Sicherheits-Header und HSTS. Für das Blazor-UI muss der Betreiber die CSP als Header setzen (siehe [docs/security/ui-csp.md](docs/security/ui-csp.md)). Der Prüfbericht mit offenen Risiken steht in [docs/security/owasp-epic-01.md](docs/security/owasp-epic-01.md).

Konto-Wiederherstellung: „Passwort vergessen?“ schickt einen Link auf `/reset-password`; das Zurücksetzen schaltet die Zwei-Faktor-Anmeldung **nicht** ab. Wer Authenticator und Wiederherstellungscodes verloren hat, braucht den Betreiber: [docs/betrieb-zwei-faktor-zuruecksetzen.md](docs/betrieb-zwei-faktor-zuruecksetzen.md).

Liveness: `GET /alive` (nur "self"-Check, in allen Umgebungen). Der vollständige Health-Check `/health` ist nur in `Development` erreichbar.

## Screenshots

Die Bilder in `docs/screenshots/` zeigen erfundene Beispieldaten. Die Web-Bilder erzeugt `Tests/a11y/screenshots.mjs` (laufende API und Oberfläche wie für `check.mjs`; `cd Tests/a11y && npm ci && node screenshots.mjs`, ggf. mit `A11Y_CHROMIUM`). Die App-Bilder sind Aufnahmen aus dem iOS-26.5-Simulator (iPhone 17) mit denselben Beispieldaten.
