# ADR 0009: Push-Zustellung der Hinweise

- **Status:** angenommen (2026-12-14)
- **Kontext:** [Push-Spec](../../UserStories/frontend-push-registrierung.openspec.md), ADR 0003 (Erinnerungen und Hinweise).

## Entscheidung

1. **Anbieter:** FCM für Android, APNs direkt für iOS, Web-Push (VAPID) für den Browser. Die Anwendungsschicht kennt nur den
   Port `IPushSender`; je Anbieter eine Implementierung in Infrastructure. Zugangsdaten nur über Environment Variables oder
   Secret Manager.
2. **Inhalt:** für jeden Hinweis derselbe Text („Neuer Hinweis in der App“ / „New notice in the app“), ohne Kategorie und Werte.
3. **Freigabe:** `Push:Enabled` ist standardmäßig `false`, bis Datenschutztext und Einwilligung geprüft sind. Ausgeschaltet
   antworten die Geräte-Endpunkte mit 404, es entstehen keine Zustellaufträge und nichts wird versendet.
4. **Kritische Hinweise (Outbox):** Je Gerät wird ein `PushDelivery` in derselben Transaktion wie Messung und Hinweis
   gespeichert. Ein Dispatcher holt fällige Aufträge einzeln mit einer Reservierung (`UPDATE … FOR UPDATE SKIP LOCKED` verschiebt
   den nächsten Versuch um 2 Minuten), sendet ohne offene Transaktion und speichert das Ergebnis. Damit sendet auch bei mehreren
   Instanzen nur eine; nach einem Absturz wird der Auftrag nach Ablauf der Reservierung erneut versucht (mindestens einmal,
   in seltenen Fällen doppelt).
5. **Wiederholung:** 8 Versuche innerhalb von 24 Stunden (Abstände 1, 5, 15 Minuten, 1, 2, 6, 12 Stunden), konfigurierbar
   (`Push:MaxAttempts`, `Push:MaxAgeHours`). Die Annahme durch den Anbieter gilt als zugestellt.
6. **Erinnerungen:** Best Effort mit 3 Versuchen direkt nach dem Speichern, ohne Persistenz.
7. **Registrierungen:** höchstens 5 je Nutzer, eine sechste ersetzt die am längsten nicht erneuerte; ein Token gehört höchstens
   einem Nutzer; ohne Erneuerung nach 60 Tagen gelöscht (`Push:RegistrationLifetimeDays`). Wechselt eine Registrierung den
   Nutzer, werden ihre offenen Zustellaufträge gelöscht.
8. **Ende aller Sitzungen:** Abmelden (`/api/auth/logout`), Passwortwechsel und Passwort-Reset löschen alle Registrierungen des
   Nutzers. Sonst bliebe ein Gerät aktiv, das mit einem fremden Token registriert wurde. Die Apps registrieren sich beim
   nächsten Start mit aktivem Push erneut.

## Folgen

- **Web-Push** ist umgesetzt (RFC 8291 und 8292 mit den Bausteinen von .NET, ohne Zusatzpaket, geprüft am Beispiel aus
  RFC 8291). Für **FCM und APNs** gibt es noch keinen Sender: Aufträge an diese Geräte schlagen mit `NotConfigured` fehl.
  Ist `Push:Enabled=true` in Produktion ohne jeden Sender konfiguriert, startet die API nicht.
- Der Subscription-Endpunkt kommt vom Client (SSRF). Die API lehnt bei der Registrierung alles außer `https` auf dem
  Standardport mit öffentlichem DNS-Namen ab (keine IP-Adressen, `.localhost`, `.local`, `.internal`, `.home.arpa`). Der Sender
  spricht darüber hinaus nur die Hosts aus `Push:WebPush:AllowedHosts` an (Standard: die Push-Dienste von Chrome, Firefox,
  Edge und Safari) und folgt keinen Weiterleitungen. Das verhindert auch, dass ein hängender fremder Endpunkt die Zustellung
  für alle aufhält.
- **Web-Oberfläche:** Die Wahl „aktiv“ speichert der Browser zusammen mit einem Hash der E-Mail-Adresse. Meldet sich eine
  andere Person an, endet die Subscription, und sie wird nicht ungefragt angemeldet. Abmelden beendet Push in diesem Browser.
  Endet die Sitzung ohne Abmelden (Tab geschlossen, Token abgelaufen), bleibt Push aktiv, wie bei Web-Push üblich.
- APNs und Web-Push tragen das Geheimnis in der URL. Der Web-Push-Sender nutzt deshalb einen eigenen `HttpClient` ohne
  Logging, Traces und Wiederholungen; das gilt auch für den künftigen APNs-Sender.
- Token und Subscription-Daten liegen im Klartext in PostgreSQL und erscheinen weder in Logs noch in Antworten.
