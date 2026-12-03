# Change: Regelwerk und Tipp-Katalog für persönliche Tipps

> **Status:** proposed · **Fachlich UNGEPRÜFT** – darf so nicht an Nutzer ausgeliefert werden.
> Ablage: `UserStories/tipp-regelwerk.openspec.md` · Bezug: Epic 11 (T11.3), [ADR 0008](../docs/adr/0008-lokales-llm-lm-studio.md), [ADR 0005](../docs/adr/0005-esc-2024-classification.md)

## 1. Proposal (Why & What)
- **Why:** Nach ADR 0008 kommen Beobachtungen, Tipps und Arzthinweis aus Regeln und einem geprüften Katalog. Beides muss festgelegt sein, bevor implementiert wird.
- **What Changes:** Entwurf für Eingangsgrößen, Regeln, Katalog (DE/EN) und Auswahl.
- **Impact:** Application (Regelwerk, Katalog), Tests; keine Schemaänderung.

## 2. Quellenlage
| Inhalt | Quelle | Stand der Prüfung |
|---|---|---|
| Kategorien (< 120/70, 120–139/70–89, ≥ 140/90), Grenze 180/110 | ESC 2024, Eur Heart J 2024;45:3912 | in ADR 0005 gegen den Leitlinientext geprüft |
| Messtechnik (Ruhe, Haltung, Wiederholung, morgens und abends) | ESC 2024 bzw. ESH-Empfehlungen zur Heimmessung | **nicht** gegen das Original geprüft |
| Salz unter 5 g am Tag | WHO-Leitlinie zur Natriumzufuhr | **nicht** gegen das Original geprüft |
| Mindestens 150 Minuten moderate Bewegung je Woche | WHO-Bewegungsempfehlungen 2020 | **nicht** gegen das Original geprüft |
| Alkohol, Gewicht, Schlaf, Stress, Rauchen | ESC 2024, Lebensstil | **nicht** gegen das Original geprüft |
| Schwellen für Trend, Streuung, Messzeiten, Anzahl | eigene Festlegung | keine Quelle, zu bestätigen |

Die nicht geprüften Zuordnungen stammen aus allgemeinem Fachwissen und sind vor der Freigabe zu belegen.

## 3. Requirements (Delta)

### ADDED Requirements

#### Requirement: Deterministisches Regelwerk
Das System SHALL aus denselben Kennzahlen immer dieselben Beobachtungen, Tipps und denselben Arzthinweis erzeugen.

##### Scenario: Wiederholung
- **GIVEN** unveränderte Messungen und Profildaten
- **WHEN** die Tipps zweimal erzeugt werden
- **THEN** sind Inhalt und Reihenfolge gleich

#### Requirement: Arzthinweis in zwei Stufen
Das System SHALL bei mindestens einer Messung ≥ 180 systolisch oder ≥ 110 diastolisch den Hinweis D1 zeigen, sonst bei einem Mittel ≥ 140 systolisch oder ≥ 90 diastolisch den Hinweis D2, sonst keinen.

##### Scenario: Einzelner stark erhöhter Wert
- **GIVEN** ein Mittel im nicht erhöhten Bereich und eine Messung 182/95
- **WHEN** Tipps erzeugt werden
- **THEN** erscheint D1

##### Scenario: Hoher Durchschnitt
- **GIVEN** keine Messung ≥ 180/110 und ein Mittel von 142/85
- **WHEN** Tipps erzeugt werden
- **THEN** erscheint D2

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
Das System SHALL höchstens 5 Tipps liefern: zuerst die zutreffenden Mess-Tipps (höchstens 2, Reihenfolge M3, M2, M4, M1), dann Lebensstil-Tipps in der Reihenfolge L1, L2/L2a, L3, L4, L5, L6, L7, soweit ihre Bedingung zutrifft.

##### Scenario: Viele zutreffende Tipps
- **GIVEN** Mittel 150/95, BMI 31, 10 Messungen, 90 % morgens
- **WHEN** Tipps ausgewählt werden
- **THEN** ist die Liste M3, M2, L1, L2, L3

## 4. Kennzahlen (Eingang)
| Kennzahl | Festlegung |
|---|---|
| Zeitraum | Standard letzte 30 Tage |
| Anzahl, Mittel, Min, Max | Systolisch, Diastolisch, Puls |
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
| D2 | Dein Durchschnitt liegt im Bluthochdruck-Bereich. Bitte besprich deine Werte mit deiner Ärztin oder deinem Arzt. | Your average is in the hypertension range. Please discuss your readings with your doctor. |

**Haftungshinweis (immer):** Diese Hinweise sind allgemeine Informationen und keine Diagnose oder Behandlung. Ändere keine Medikamente ohne ärztlichen Rat. In der Schwangerschaft und bei Erkrankungen von Herz oder Nieren gelten andere Regeln. / This is general information, not a diagnosis or treatment. Do not change any medication without medical advice. Different rules apply during pregnancy and with heart or kidney disease.

## 7. Tipp-Katalog
| ID | Bedingung | Deutsch | English |
|---|---|---|---|
| M1 | immer | **Ruhig messen:** Setz dich vor dem Messen 5 Minuten ruhig hin, Rücken angelehnt, Füße am Boden, Arm auf Herzhöhe, und sprich dabei nicht. | **Measure calmly:** Sit quietly for 5 minutes first, back supported, feet flat, arm at heart level, and do not talk. |
| M2 | ≥ 80 % morgens oder ≥ 80 % abends | **Zu zwei Tageszeiten messen:** Miss morgens und abends, damit das Bild vollständiger wird. | **Measure at two times:** Measure morning and evening for a fuller picture. |
| M3 | weniger als 12 Messungen im Zeitraum | **Öfter messen:** Miss vor dem nächsten Arzttermin eine Woche lang täglich. | **Measure more often:** Measure daily for a week before your next appointment. |
| M4 | schwankend | **Doppelt messen:** Miss zweimal im Abstand von 1 bis 2 Minuten und trag beide Werte ein. | **Measure twice:** Take two readings 1 to 2 minutes apart and record both. |
| L1 | immer | **Weniger Salz:** Versuch, unter 5 g Salz am Tag zu bleiben. Brot, Wurst, Käse und Fertiggerichte enthalten oft viel davon. | **Less salt:** Aim for less than 5 g of salt a day. Bread, processed meat, cheese and ready meals often contain a lot. |
| L2 | D1 gilt nicht | **Regelmäßig bewegen:** Ziel sind etwa 150 Minuten je Woche, bei denen du leicht ins Schnaufen kommst, zum Beispiel zügiges Gehen. Fang klein an. | **Stay active:** Aim for about 150 minutes a week of activity that makes you breathe harder, such as brisk walking. Start small. |
| L2a | D1 gilt | **Bewegung erst absprechen:** Kläre mit deiner Ärztin oder deinem Arzt, welche Belastung für dich passt, bevor du mehr trainierst. | **Check before exercising:** Ask your doctor what level of activity suits you before you do more. |
| L3 | BMI ≥ 25 | **Gewicht im Blick:** Schon eine kleine, langsame Gewichtsabnahme kann den Blutdruck senken. | **Watch your weight:** Even a small, gradual weight loss can lower blood pressure. |
| L4 | Kategorie erhöht oder Bluthochdruck | **Weniger Alkohol:** Je weniger, desto besser für den Blutdruck. | **Less alcohol:** The less you drink, the better for your blood pressure. |
| L5 | immer | **Nicht rauchen:** Falls du rauchst, lohnt sich Aufhören für Herz und Gefäße. Dabei kannst du dir Hilfe holen. | **Do not smoke:** If you smoke, quitting helps your heart and blood vessels. Support is available. |
| L6 | immer | **Gut schlafen:** Regelmäßige Schlafenszeiten und genug Schlaf tun dem Kreislauf gut. | **Sleep well:** Regular bedtimes and enough sleep are good for your circulation. |
| L7 | immer | **Pausen einplanen:** Kurze Entspannungspausen, etwa ruhiges Atmen oder ein Spaziergang, helfen gegen Stress. | **Take breaks:** Short breaks, such as calm breathing or a walk, help against stress. |

Bewusst **nicht** im Katalog (ADR 0008): Trinkmengen, Kalium oder Salzersatz, Fasten, Nahrungsergänzungsmittel, Medikamente.

## 8. Offene Fragen (vor der Freigabe)
1. Welche Fachquelle ist verbindlich, und **wer prüft und gibt die Texte frei**?
2. Sollen niedrige Werte (z. B. unter 90/60) einen eigenen Hinweis bekommen? Bisher nicht vorgesehen.
3. Gelten die Tipps für Minderjährige? Vorschlag: unter 18 nur Mess-Tipps und Arzthinweis.
4. Passen die eigenen Schwellen (Trend 5, Streuung 12, 80 %, 12 Messungen, 5 als Minimum)?
5. Heimmessungen werden mit den ESC-Praxisgrenzen eingeordnet (ADR 0005, Einschränkungen). Sollen für Hinweis D2 niedrigere Heimwert-Grenzen gelten?

## 9. Tasks
- [x] R1 (po) Entwurf Regelwerk und Katalog (DE/EN)
- [ ] R2 (po/doc) Quellen gegen die Originale prüfen und mit Fundstelle eintragen
- [ ] R3 (fachliche Prüfung) Texte und Schwellen freigeben, Prüfer und Datum dokumentieren
- [ ] R4 (backend) Tests je Scenario, dann Regelwerk und Katalog umsetzen (Epic 11, T11.4 und T11.6)

## 10. Acceptance Criteria (DoD)
- [ ] Offene Fragen beantwortet, Quellen belegt, fachliche Freigabe dokumentiert.
- [ ] Alle Scenarios als Tests grün.
- [ ] Spec archiviert, Requirements in `UserStories/specs/` übernommen.
