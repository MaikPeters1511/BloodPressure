# Zwei-Faktor-Anmeldung eines Kontos zurücksetzen (Betrieb)

Gilt, wenn jemand **Authenticator und alle Wiederherstellungscodes** verloren hat. „Passwort vergessen“ hilft hier nicht: Das Zurücksetzen des Passworts schaltet die Zwei-Faktor-Anmeldung bewusst nicht ab (ADR 0006), sonst wäre die E-Mail-Adresse der einzige Faktor.

## Vorher
1. **Identität prüfen**, nicht nur die E-Mail-Adresse: Es muss jemand sein, der das Konto nachweisbar besitzt (z. B. Rückruf über einen vorher bekannten Kanal). Wer das ohne Prüfung tut, öffnet den Social-Engineering-Weg, den die Zwei-Faktor-Anmeldung verhindern soll.
2. Datenbank sichern oder die Änderung in einer Transaktion ausführen und das Ergebnis prüfen.

## Ablauf
Verbindung zur PostgreSQL-Datenbank der API (Name laut `ConnectionStrings__bloodpressuredb`). Adresse in Großbuchstaben einsetzen, so wie sie in `NormalizedEmail` steht.

```sql
BEGIN;

-- Nutzer finden und prüfen, dass es genau einer ist
SELECT "Id", "Email", "TwoFactorEnabled" FROM "AspNetUsers" WHERE "NormalizedEmail" = 'NUTZER@EXAMPLE.ORG';

-- Zwei-Faktor ausschalten, alte Sitzungen beenden (neuer SecurityStamp macht alle Refresh-Tokens ungültig)
UPDATE "AspNetUsers"
SET "TwoFactorEnabled" = FALSE,
    "SecurityStamp" = gen_random_uuid()::text
WHERE "NormalizedEmail" = 'NUTZER@EXAMPLE.ORG';

-- Alten Authenticator-Schlüssel und Wiederherstellungscodes entfernen
DELETE FROM "AspNetUserTokens"
WHERE "UserId" = (SELECT "Id" FROM "AspNetUsers" WHERE "NormalizedEmail" = 'NUTZER@EXAMPLE.ORG')
  AND "Name" IN ('AuthenticatorKey', 'RecoveryCodes');

COMMIT;
```

## Danach
- Die Person meldet sich mit ihrem Passwort an (falls nötig vorher „Passwort vergessen“) und richtet die Zwei-Faktor-Anmeldung im Profil neu ein. Die neuen Wiederherstellungscodes sofort sicher ablegen.
- Den Vorgang (Datum, wer, wie die Identität geprüft wurde) festhalten. Keine Codes, Passwörter oder Tokens in Tickets oder Chats weitergeben.
