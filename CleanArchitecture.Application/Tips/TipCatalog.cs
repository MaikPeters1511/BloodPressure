using CleanArchitecture.Domain.Tips;

namespace CleanArchitecture.Application.Tips;

public sealed record TipText(string Title, string Text);

/// <summary>
/// Texte zu den Ergebnissen von <see cref="TipRules"/> (DE/EN), wortgleich zu <c>UserStories/tipp-regelwerk.openspec.md</c>.
/// <b>Fachlich noch nicht freigegeben</b> (Task R3). Schlaf- und Stress-Tipps fehlen bewusst, solange sie nicht belegt sind.
/// Sprache: <c>en</c> für Englisch, sonst Deutsch.
/// </summary>
public static class TipCatalog
{
    public static TipText Tip(TipId id, string language) => id switch
    {
        TipId.MeasureCalmly => Pick(language,
            new("Ruhig messen", "Verzichte 30 Minuten vorher auf Sport, Kaffee und Rauchen. Setz dich dann 5 Minuten ruhig hin, Rücken angelehnt, Beine nicht übereinander, Arm abgestützt."),
            new TipText("Measure calmly", "Avoid exercise, caffeine and tobacco for 30 minutes beforehand. Then sit quietly for 5 minutes, back supported, legs uncrossed, arm supported.")),
        TipId.MeasureAtTwoTimes => Pick(language,
            new("Zu zwei Tageszeiten messen", "Miss morgens vor dem Frühstück und vor Medikamenten (nicht direkt nach dem Aufwachen) und abends, möglichst immer zur gleichen Zeit."),
            new TipText("Measure at two times", "Measure in the morning before breakfast and any medication (not right after waking) and in the evening, at the same times if possible.")),
        TipId.MeasureMoreOften => Pick(language,
            new("Öfter messen", "Miss vor dem nächsten Arzttermin 3 bis 7 Tage lang morgens und abends."),
            new TipText("Measure more often", "Before your next appointment, measure morning and evening for 3 to 7 days.")),
        TipId.MeasureTwice => Pick(language,
            new("Doppelt messen", "Miss zweimal im Abstand von 1 bis 2 Minuten und trag beide Werte ein."),
            new TipText("Measure twice", "Take two readings 1 to 2 minutes apart and record both.")),
        TipId.LessSalt => Pick(language,
            new("Weniger Salz", "Versuch, höchstens etwa 5 g Salz am Tag zu essen. Brot, Wurst, Snacks, Würzsoßen und andere verarbeitete Lebensmittel enthalten oft viel davon."),
            new TipText("Less salt", "Aim for no more than about 5 g of salt a day. Bread, processed meat, snacks, sauces and other processed foods often contain a lot.")),
        TipId.StayActive => Pick(language,
            new("Regelmäßig bewegen", "Ziel sind mindestens 150 Minuten je Woche, bei denen du leicht ins Schnaufen kommst, zum Beispiel zügiges Gehen, dazu 2- bis 3-mal Krafttraining."),
            new TipText("Stay active", "Aim for at least 150 minutes a week of activity that makes you breathe harder, such as brisk walking, plus strength training 2 to 3 times a week.")),
        TipId.CheckBeforeExercising => Pick(language,
            new("Bewegung erst absprechen", "Kläre mit deiner Ärztin oder deinem Arzt, welche Belastung für dich passt, bevor du mehr trainierst."),
            new TipText("Check before exercising", "Ask your doctor what level of activity suits you before you do more.")),
        TipId.WatchWeight => Pick(language,
            new("Gewicht im Blick", "Schon 5 bis 10 % weniger Körpergewicht kann den Blutdruck verbessern."),
            new TipText("Watch your weight", "Losing even 5 to 10 % of body weight can improve blood pressure.")),
        TipId.LessAlcohol => Pick(language,
            new("Weniger Alkohol", "Je weniger, desto besser für den Blutdruck."),
            new TipText("Less alcohol", "The less you drink, the better for your blood pressure.")),
        TipId.DoNotSmoke => Pick(language,
            new("Nicht rauchen", "Falls du rauchst, lohnt sich Aufhören für Herz und Gefäße. Dabei kannst du dir Hilfe holen."),
            new TipText("Do not smoke", "If you smoke, quitting helps your heart and blood vessels. Support is available.")),
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, null)
    };

    public static string Observation(ObservationId id, TipEvaluation evaluation, string language)
    {
        var e = evaluation;
        return id switch
        {
            ObservationId.TooFewReadings => Pick(language,
                "Für eine Auswertung sind es noch zu wenige Messungen. Miss ein paar Tage lang regelmäßig.",
                "There are not enough readings yet. Measure regularly for a few days."),
            ObservationId.NonElevated => Pick(language,
                $"Dein Durchschnitt von {e.AverageSystolic}/{e.AverageDiastolic} mmHg liegt im nicht erhöhten Bereich.",
                $"Your average of {e.AverageSystolic}/{e.AverageDiastolic} mmHg is in the non-elevated range."),
            ObservationId.Elevated => Pick(language,
                $"Dein Durchschnitt von {e.AverageSystolic}/{e.AverageDiastolic} mmHg liegt im Bereich „erhöhter Blutdruck“.",
                $"Your average of {e.AverageSystolic}/{e.AverageDiastolic} mmHg is in the \"elevated blood pressure\" range."),
            ObservationId.Hypertension => Pick(language,
                $"Dein Durchschnitt von {e.AverageSystolic}/{e.AverageDiastolic} mmHg liegt im Bluthochdruck-Bereich.",
                $"Your average of {e.AverageSystolic}/{e.AverageDiastolic} mmHg is in the hypertension range."),
            ObservationId.TrendRising => Pick(language,
                $"Der obere Wert ist gegenüber dem Zeitraum davor um {e.SystolicDelta} mmHg gestiegen.",
                $"Your systolic value rose by {e.SystolicDelta} mmHg compared with the previous period."),
            ObservationId.TrendFalling => Pick(language,
                $"Der obere Wert ist gegenüber dem Zeitraum davor um {e.SystolicDelta} mmHg gesunken.",
                $"Your systolic value fell by {e.SystolicDelta} mmHg compared with the previous period."),
            ObservationId.Fluctuating => Pick(language,
                "Deine Werte schwanken deutlich.",
                "Your readings vary considerably."),
            _ => throw new ArgumentOutOfRangeException(nameof(id), id, null)
        };
    }

    public static string? Hint(DoctorHint hint, TipEvaluation evaluation, string language)
    {
        var e = evaluation;
        return hint switch
        {
            DoctorHint.SevereReading => Pick(language,
                "Mindestens eine Messung war stark erhöht (ab 180/110 mmHg). Miss nach 5 Minuten Ruhe erneut und sprich zeitnah mit deiner Ärztin oder deinem Arzt. Bei Brustschmerzen, Atemnot, starken Kopfschmerzen, Sehstörungen, Lähmungen oder Sprachstörungen ruf sofort den Notruf 112.",
                "At least one reading was severely raised (180/110 mmHg or higher). Rest for 5 minutes, measure again and contact your doctor soon. If you have chest pain, shortness of breath, a severe headache, vision problems, paralysis or trouble speaking, call the emergency number (112) immediately."),
            DoctorHint.HighHomeAverage => Pick(language,
                $"Dein Durchschnitt liegt bei {e.AverageSystolic}/{e.AverageDiastolic} mmHg. Für Messungen zu Hause gilt ein Mittel ab 135/85 mmHg als Bluthochdruck. Bitte besprich deine Werte mit deiner Ärztin oder deinem Arzt.",
                $"Your average is {e.AverageSystolic}/{e.AverageDiastolic} mmHg. For home readings, an average of 135/85 mmHg or higher counts as high blood pressure. Please discuss your readings with your doctor."),
            _ => null
        };
    }

    public static string ModelCooldown(TimeSpan wait, string language)
    {
        var minutes = Math.Max(1, (int)Math.Ceiling(wait.TotalMinutes));
        return Pick(language,
            $"Neue KI-Tipps sind in {minutes} {(minutes == 1 ? "Minute" : "Minuten")} wieder möglich. Die Tipps stammen aus festen Regeln.",
            $"New AI tips are possible again in {minutes} {(minutes == 1 ? "minute" : "minutes")}. These tips come from fixed rules.");
    }

    public static string ModelUnavailable(string language) => Pick(language,
        "Die KI-Auswertung ist gerade nicht verfügbar. Die Tipps stammen aus festen Regeln.",
        "The AI evaluation is not available right now. These tips come from fixed rules.");

    public static string Disclaimer(string language) => Pick(language,
        "Diese Hinweise sind allgemeine Informationen und keine Diagnose oder Behandlung. Ändere keine Medikamente ohne ärztlichen Rat. In der Schwangerschaft und bei Erkrankungen von Herz oder Nieren gelten andere Regeln.",
        "This is general information, not a diagnosis or treatment. Do not change any medication without medical advice. Different rules apply during pregnancy and with heart or kidney disease.");

    private static T Pick<T>(string language, T german, T english) =>
        string.Equals(language, "en", StringComparison.OrdinalIgnoreCase) ? english : german;
}
