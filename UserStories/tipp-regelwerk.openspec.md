# Change: Regelwerk und Tipp-Katalog für persönliche Tipps

> **Status:** in-progress · **Fachlich UNGEPRÜFT** – darf so nicht an Nutzer ausgeliefert werden.
> Ablage: `UserStories/tipp-regelwerk.openspec.md` · Bezug: Epic 11 (T11.3), [ADR 0008](../docs/adr/0008-lokales-llm-lm-studio.md), [ADR 0005](../docs/adr/0005-esc-2024-classification.md)

## 1. Proposal (Why & What)
- **Why:** Nach ADR 0008 kommen Beobachtungen, Tipps und Arzthinweis aus Regeln und einem geprüften Katalog. Beides muss festgelegt sein, bevor implementiert wird.
- **What Changes:** Entwurf für Eingangsgrößen, Regeln, Katalog (DE/EN) und Auswahl.
- **Impact:** Application (Regelwerk, Katalog), Tests; keine Schemaänderung.

## 2. Quellenlage
Geprüft am 2026-12-03 durch einen Recherche-Agenten. **ESC** = ESC 2024, Eur Heart J 2024;45:3912, [Originaltext](https://academic.oup.com/eurheartj/article/45/38/3912/7741010), lesbar nur bis etwa Abschnitt 8.3.4 (Abschnitte 8.4 bis 12 nicht gelesen, Empfehlungstabellen nur als Bild). **WHO** = [Faktenblatt Salzreduktion](https://www.who.int/news-room/fact-sheets/detail/salt-reduction), Stand 11.05.2026. Das ist eine Textprüfung, **keine fachliche Freigabe**.

| Inhalt | Befund | Fundstelle | Folge |
|---|---|---|---|
| Praxis-Kategorien < 120/70, 120–139/70–89, ≥ 140/90 | belegt | ESC 6.1, ADR 0005 | – |
| **Heimwerte:** Bluthochdruck ab Mittel ≥ 135/85; erhöht 120–134 oder 70–84 (Tabelle 5: „bis < 135/85“) | belegt; die App-Kategorien nutzen Praxisgrenzen | ESC 5.2.3, Tabelle 5 | D2; offene Frage 5 |
| Messtechnik: 5 Minuten Ruhe, Rücken angelehnt, Beine nicht übereinander, Arm abgestützt, 30 Minuten vorher kein Sport, Koffein, Tabak (für zu Hause per Verweis auf die Praxisregeln) | belegt | ESC 5.2.2, 5.2.3 | M1 |
| Zwei Messungen im Abstand von 1–2 Minuten, morgens und abends, 3 bis 7 Tage; morgens vor Frühstück und Medikamenten, nicht direkt nach dem Aufwachen | belegt | ESC 5.2.3, Abbildung 4 | M2–M4 |
| „Nicht sprechen“, „Arm auf Herzhöhe“ | in den gelesenen Abschnitten nicht gefunden | – | nicht in M1 |
| Salz: etwa 2 g Natrium (etwa 5 g Salz) am Tag oder weniger; WHO: unter 5 g | belegt | ESC 8.2.1.1, WHO | L1 |
| Salzquellen: Brot, verarbeitetes Fleisch, Snacks, Würzsoßen, verarbeitete Lebensmittel (Käse nicht genannt) | belegt | WHO | L1 |
| Bewegung: mindestens 150 Minuten moderat je Woche (oder 75 intensiv), dazu Krafttraining 2- bis 3-mal | belegt (WHO-Empfehlung 2020 nicht gelesen, Seite durch CAPTCHA gesperrt) | ESC 8.2.2 | L2 |
| Vorsicht bei intensivem Sport: relative Gegenanzeige in Ruhe über 200/110 | belegt; L2a greift schon ab 180/110 (**eigene, vorsichtigere** Festlegung) | ESC 8.2.2 | L2a |
| Alkohol: höchstens 100 g reiner Alkohol je Woche, am gesündesten wohl keiner | belegt | ESC 8.2.4 | L4 |
| Gewicht: 5 kg weniger gehen mit etwa 4,4/3,6 mmHg weniger einher; 5–10 % Abnahme verbessern den Blutdruck | belegt; die Bedingung BMI ≥ 25 ist eigene Festlegung | ESC 8.2.3 | L3 |
| Rauchstopp senkt das Herz-Kreislauf-Risiko, **nicht** den Blutdruck | belegt | ESC 8.2.5, Abbildung 17 | L5 |
| Schlafgewohnheiten, Stress | **keine Empfehlung gefunden** (nur Schlafapnoe, 7.6.4) | – | L6, L7 gesperrt |
| Kein Kalium-Tipp: Vorsicht bei Nierenerkrankung und bestimmten Medikamenten | belegt | ESC 8.2.1.2 | Ausschluss |
| Ab 180/110 hypertensiven Notfall abklären (7.2 schreibt „> 180/110“) | belegt | ESC 5.3.2, 7.2 | D1 |
| Notfall-Symptome und Notruf-Text in D1 | **nicht geprüft** (Abschnitt 10.1 nicht lesbar) | – | vor Freigabe belegen |
| Niedrige Werte: nur Definition der orthostatischen Hypotonie, keine feste Grenze in den gelesenen Abschnitten | – | ESC 5.2.2 | offene Frage 2 |
| Schwellen für Trend, Streuung, Messzeiten, Anzahl | eigene Festlegung | – | offene Frage 4 |

## 3. Requirements (Delta)

### ADDED Requirements

#### Requirement: Deterministisches Regelwerk
Das System SHALL aus denselben Kennzahlen immer dieselben Beobachtungen, Tipps und denselben Arzthinweis erzeugen.

##### Scenario: Wiederholung
- **GIVEN** unveränderte Messungen und Profildaten
- **WHEN** die Tipps zweimal erzeugt werden
- **THEN** sind Inhalt und Reihenfolge gleich

#### Requirement: Arzthinweis in zwei Stufen
Das System SHALL bei mindestens einer Messung ≥ 180 systolisch oder ≥ 110 diastolisch den Hinweis D1 zeigen, sonst bei einem Mittel ≥ 135 systolisch oder ≥ 85 diastolisch (Grenze für Heimmessungen, ESC 2024 Abschnitt 5.2.3; Entscheidung des Users am 2026-12-03) den Hinweis D2, sonst keinen. Die Kategorien der App (Praxisgrenzen, ADR 0005) bleiben unverändert.

##### Scenario: Einzelner stark erhöhter Wert
- **GIVEN** ein Mittel im nicht erhöhten Bereich und eine Messung 182/95
- **WHEN** Tipps erzeugt werden
- **THEN** erscheint D1

##### Scenario: Hoher Durchschnitt
- **GIVEN** keine Messung ≥ 180/110 und ein Mittel von 142/85
- **WHEN** Tipps erzeugt werden
- **THEN** erscheint D2

##### Scenario: Heimwert-Grenze
- **GIVEN** keine Messung ≥ 180/110 und ein Mittel von 137/82
- **WHEN** Tipps erzeugt werden
- **THEN** erscheint D2, obwohl die Kategorie der App „erhöht“ ist

##### Scenario: Unter der Heimwert-Grenze
- **GIVEN** keine Messung ≥ 180/110 und ein Mittel von 134/84
- **WHEN** Tipps erzeugt werden
- **THEN** erscheint kein Arzthinweis

##### Scenario: D1 auch bei wenigen Daten
- **GIVEN** nur eine Messung mit 185/100
- **WHEN** Tipps angefordert werden
- **THEN** erscheint D1 zusammen mit dem Hinweis, mehr zu messen

#### Requirement: Keine Bewegungsempfehlung ohne Vorbehalt bei stark erhöhten Werten
Wenn D1 gilt, SHALL der Bewegungstipp L2 durch L2a ersetzt werden.

##### Scenario: Stark erhöht
- **GIVEN** D1 gilt
- **WHEN** Tipps ausgewählt werden
- **THEN** enthält die Liste L2a und nicht L2

#### Requirement: Auswahl
Das System SHALL höchstens 5 Tipps liefern: zuerst die zutreffenden Mess-Tipps (höchstens 2, Reihenfolge M3, M2, M4, M1), dann Lebensstil-Tipps in der Reihenfolge L1, L2/L2a, L3, L4, L5, soweit ihre Bedingung zutrifft. L6 und L7 SHALL nicht ausgeliefert werden, solange sie nicht belegt sind.

##### Scenario: Viele zutreffende Tipps
- **GIVEN** Mittel 150/95, BMI 31, 10 Messungen, 90 % morgens
- **WHEN** Tipps ausgewählt werden
- **THEN** ist die Liste M3, M2, L1, L2, L3

## 4. Kennzahlen (Eingang)
| Kennzahl | Festlegung |
|---|---|
| Zeitraum | Standard letzte 30 Tage |
| Anzahl, Mittel, Min, Max | Systolisch, Diastolisch, Puls |
| Rundung | Mittelwerte werden kaufmännisch auf ganze mmHg gerundet und erst dann verglichen, damit Hinweis und Kategorie zum angezeigten Wert passen |
| Kategorie des Mittels | `BloodPressureClassifier` (ADR 0005) |
| Trend | Mittel Systolisch minus Mittel des gleich langen Vorzeitraums; ≥ +5 „steigend“, ≤ −5 „sinkend“, sonst „stabil“; bei weniger als 5 Messungen im Vorzeitraum keine Aussage |
| Streuung | Standardabweichung Systolisch; ≥ 12 mmHg „schwankend“ |
| Messzeit | morgens 04:00–10:59, abends 17:00–23:59 **in der Zeitzone des Nutzers** (muss die Anfrage mitgeben) |
| BMI | nur wenn Größe und Gewicht im Profil stehen |

## 5. Beobachtungen
| ID | Bedingung | Deutsch | English |
|---|---|---|---|
| B0 | weniger als 5 Messungen | Für eine Auswertung sind es noch zu wenige Messungen. Miss ein paar Tage lang regelmäßig. | There are not enough readings yet. Measure regularly for a few days. |
| B1 | Kategorie nicht erhöht | Dein Durchschnitt von {sys}/{dia} mmHg liegt im nicht erhöhten Bereich. | Your average of {sys}/{dia} mmHg is in the non-elevated range. |
| B2 | Kategorie erhöht | Dein Durchschnitt von {sys}/{dia} mmHg liegt im Bereich „erhöhter Blutdruck“. | Your average of {sys}/{dia} mmHg is in the "elevated blood pressure" range. |
| B3 | Kategorie Bluthochdruck | Dein Durchschnitt von {sys}/{dia} mmHg liegt im Bluthochdruck-Bereich. | Your average of {sys}/{dia} mmHg is in the hypertension range. |
| B4 | Trend steigend | Der obere Wert ist gegenüber dem Zeitraum davor um {delta} mmHg gestiegen. | Your systolic value rose by {delta} mmHg compared with the previous period. |
| B5 | Trend sinkend | Der obere Wert ist gegenüber dem Zeitraum davor um {delta} mmHg gesunken. | Your systolic value fell by {delta} mmHg compared with the previous period. |
| B6 | schwankend | Deine Werte schwanken deutlich. | Your readings vary considerably. |

B1 bis B6 erscheinen nur ab 5 Messungen. Bei D1 wird B1 nicht gezeigt, damit kein entwarnender Satz neben dem Arzthinweis steht.

## 6. Arzthinweis
| ID | Deutsch | English |
|---|---|---|
| D1 | Mindestens eine Messung war stark erhöht (ab 180/110 mmHg). Miss nach 5 Minuten Ruhe erneut und sprich zeitnah mit deiner Ärztin oder deinem Arzt. Bei Brustschmerzen, Atemnot, starken Kopfschmerzen, Sehstörungen, Lähmungen oder Sprachstörungen ruf sofort den Notruf 112. | At least one reading was severely raised (180/110 mmHg or higher). Rest for 5 minutes, measure again and contact your doctor soon. If you have chest pain, shortness of breath, a severe headache, vision problems, paralysis or trouble speaking, call the emergency number (112) immediately. |
| D2 | Dein Durchschnitt liegt bei {sys}/{dia} mmHg. Für Messungen zu Hause gilt ein Mittel ab 135/85 mmHg als Bluthochdruck. Bitte besprich deine Werte mit deiner Ärztin oder deinem Arzt. | Your average is {sys}/{dia} mmHg. For home readings, an average of 135/85 mmHg or higher counts as high blood pressure. Please discuss your readings with your doctor. |

**Haftungshinweis (immer):** Diese Hinweise sind allgemeine Informationen und keine Diagnose oder Behandlung. Ändere keine Medikamente ohne ärztlichen Rat. In der Schwangerschaft und bei Erkrankungen von Herz oder Nieren gelten andere Regeln. / This is general information, not a diagnosis or treatment. Do not change any medication without medical advice. Different rules apply during pregnancy and with heart or kidney disease.

## 7. Tipp-Katalog
| ID | Bedingung | Deutsch | English |
|---|---|---|---|
| M1 | immer | **Ruhig messen:** Verzichte 30 Minuten vorher auf Sport, Kaffee und Rauchen. Setz dich dann 5 Minuten ruhig hin, Rücken angelehnt, Beine nicht übereinander, Arm abgestützt. | **Measure calmly:** Avoid exercise, caffeine and tobacco for 30 minutes beforehand. Then sit quietly for 5 minutes, back supported, legs uncrossed, arm supported. |
| M2 | ≥ 80 % morgens oder ≥ 80 % abends | **Zu zwei Tageszeiten messen:** Miss morgens vor dem Frühstück und vor Medikamenten (nicht direkt nach dem Aufwachen) und abends, möglichst immer zur gleichen Zeit. | **Measure at two times:** Measure in the morning before breakfast and any medication (not right after waking) and in the evening, at the same times if possible. |
| M3 | weniger als 12 Messungen im Zeitraum | **Öfter messen:** Miss vor dem nächsten Arzttermin 3 bis 7 Tage lang morgens und abends. | **Measure more often:** Before your next appointment, measure morning and evening for 3 to 7 days. |
| M4 | schwankend | **Doppelt messen:** Miss zweimal im Abstand von 1 bis 2 Minuten und trag beide Werte ein. | **Measure twice:** Take two readings 1 to 2 minutes apart and record both. |
| L1 | immer | **Weniger Salz:** Versuch, höchstens etwa 5 g Salz am Tag zu essen. Brot, Wurst, Snacks, Würzsoßen und andere verarbeitete Lebensmittel enthalten oft viel davon. | **Less salt:** Aim for no more than about 5 g of salt a day. Bread, processed meat, snacks, sauces and other processed foods often contain a lot. |
| L2 | D1 gilt nicht | **Regelmäßig bewegen:** Ziel sind mindestens 150 Minuten je Woche, bei denen du leicht ins Schnaufen kommst, zum Beispiel zügiges Gehen, dazu 2- bis 3-mal Krafttraining. | **Stay active:** Aim for at least 150 minutes a week of activity that makes you breathe harder, such as brisk walking, plus strength training 2 to 3 times a week. |
| L2a | D1 gilt | **Bewegung erst absprechen:** Kläre mit deiner Ärztin oder deinem Arzt, welche Belastung für dich passt, bevor du mehr trainierst. | **Check before exercising:** Ask your doctor what level of activity suits you before you do more. |
| L3 | BMI ≥ 25 | **Gewicht im Blick:** Schon 5 bis 10 % weniger Körpergewicht kann den Blutdruck verbessern. | **Watch your weight:** Losing even 5 to 10 % of body weight can improve blood pressure. |
| L4 | Kategorie erhöht oder Bluthochdruck | **Weniger Alkohol:** Je weniger, desto besser für den Blutdruck. | **Less alcohol:** The less you drink, the better for your blood pressure. |
| L5 | immer | **Nicht rauchen:** Falls du rauchst, lohnt sich Aufhören für Herz und Gefäße. Dabei kannst du dir Hilfe holen. | **Do not smoke:** If you smoke, quitting helps your heart and blood vessels. Support is available. |
| L6 | **gesperrt, bis belegt** | **Gut schlafen:** Regelmäßige Schlafenszeiten und genug Schlaf tun dem Kreislauf gut. | **Sleep well:** Regular bedtimes and enough sleep are good for your circulation. |
| L7 | **gesperrt, bis belegt** | **Pausen einplanen:** Kurze Entspannungspausen, etwa ruhiges Atmen oder ein Spaziergang, helfen gegen Stress. | **Take breaks:** Short breaks, such as calm breathing or a walk, help against stress. |

Bewusst **nicht** im Katalog (ADR 0008): Trinkmengen, Kalium oder Salzersatz, Fasten, Nahrungsergänzungsmittel, Medikamente.

## 8. Offene Fragen (vor der Freigabe)
1. Welche Fachquelle ist verbindlich, und **wer prüft und gibt die Texte frei**?
2. Sollen niedrige Werte (z. B. unter 90/60) einen eigenen Hinweis bekommen? Eine feste Grenze wurde nicht gefunden; Vorschlag: vorerst nein.
3. Gelten die Tipps für Minderjährige? Vorschlag: unter 18 nur Mess-Tipps und Arzthinweis.
4. Passen die eigenen Schwellen (Trend 5, Streuung 12, 80 %, 12 Messungen, 5 als Minimum)?
5. ~~Grenze für D2 bei Heimmessungen~~ Entschieden (2026-12-03): D2 ab einem Mittel ≥ 135/85. Offen bleibt, ob die Kategorien der App für Heimwerte angepasst werden (eigenes ADR).

## 9. Tasks
- [x] R1 (po) Entwurf Regelwerk und Katalog (DE/EN)
- [ ] R2 (po/doc) Quellen belegen: weitgehend erledigt (Abschnitt 2); offen: Notfall-Symptome (D1), Schlaf und Stress (L6, L7), WHO-Bewegungsempfehlung
- [ ] R3 (fachliche Prüfung) Texte und Schwellen freigeben, Prüfer und Datum dokumentieren
- [x] R4 (backend) Tests je Scenario, dann Regelwerk und Katalog umsetzen (Epic 11, T11.4 und T11.6)
  - Ausgeliefert wird nur mit `Insights__Enabled=true` (Standard aus), bis R3 erledigt ist

## 10. Acceptance Criteria (DoD)
- [ ] Offene Fragen beantwortet, Quellen belegt, fachliche Freigabe dokumentiert.
- [ ] Alle Scenarios als Tests grün.
- [ ] Spec archiviert, Requirements in `UserStories/specs/` übernommen.
