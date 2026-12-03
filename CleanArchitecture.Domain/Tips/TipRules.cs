using CleanArchitecture.Domain.Entities;

namespace CleanArchitecture.Domain.Tips;

/// <summary>Eine Messung für die Auswertung; <c>LocalTime</c> in der Zeitzone des Nutzers.</summary>
public sealed record TipReading(int Systolic, int Diastolic, DateTime LocalTime);

/// <summary>Messungen des Zeitraums, des gleich langen Vorzeitraums und der BMI, falls bekannt.</summary>
public sealed record TipInput(IReadOnlyList<TipReading> Current, IReadOnlyList<TipReading> Previous, decimal? Bmi);

public enum ObservationId { TooFewReadings, NonElevated, Elevated, Hypertension, TrendRising, TrendFalling, Fluctuating }

public enum DoctorHint { None, SevereReading, HighHomeAverage }

public enum TipId
{
    MeasureCalmly, MeasureAtTwoTimes, MeasureMoreOften, MeasureTwice,
    LessSalt, StayActive, CheckBeforeExercising, WatchWeight, LessAlcohol, DoNotSmoke
}

/// <summary>Ergebnis des Regelwerks. <c>SystolicDelta</c> ist der Betrag der Änderung bei gemeldetem Trend, sonst 0.</summary>
public sealed record TipEvaluation(
    IReadOnlyList<ObservationId> Observations, DoctorHint DoctorHint, IReadOnlyList<TipId> Tips,
    int AverageSystolic, int AverageDiastolic, int SystolicDelta);

/// <summary>
/// Deterministisches Regelwerk für persönliche Tipps (<c>UserStories/tipp-regelwerk.openspec.md</c>, ADR 0008).
/// <b>Fachlich noch nicht freigegeben:</b> Die Ergebnisse dürfen erst nach der Freigabe (Task R3) an Nutzer ausgeliefert werden.
/// </summary>
public static class TipRules
{
    public const int MinReadings = 5;

    /// <summary>Heimwert-Grenze für den Arzthinweis (ESC 2024, Abschnitt 5.2.3); die Kategorien nutzen Praxisgrenzen.</summary>
    public const int HomeSystolic = 135;

    public const int HomeDiastolic = 85;

    private const int TrendThreshold = 5;
    private const double FluctuationThreshold = 12;
    private const int EnoughReadings = 12;
    private const decimal OverweightBmi = 25;
    private const int MaxMeasuringTips = 2;
    private const int MaxTips = 5;

    public static TipEvaluation Evaluate(TipInput input)
    {
        var readings = input.Current;
        if (readings.Count == 0)
        {
            return new([ObservationId.TooFewReadings], DoctorHint.None, [], 0, 0, 0);
        }

        // Erst runden, dann vergleichen: Hinweis und Kategorie passen so immer zum angezeigten Mittel.
        var systolic = Average(readings, r => r.Systolic);
        var diastolic = Average(readings, r => r.Diastolic);
        var severe = readings.Any(r => BloodPressureClassifier.IsSevere(r.Systolic, r.Diastolic));
        var hint = severe ? DoctorHint.SevereReading
            : systolic >= HomeSystolic || diastolic >= HomeDiastolic ? DoctorHint.HighHomeAverage
            : DoctorHint.None;

        if (readings.Count < MinReadings)
        {
            return new([ObservationId.TooFewReadings], hint, [], systolic, diastolic, 0);
        }

        var category = BloodPressureClassifier.Classify(systolic, diastolic).Category;
        var change = input.Previous.Count >= MinReadings ? systolic - Average(input.Previous, r => r.Systolic) : 0;
        var trending = Math.Abs(change) >= TrendThreshold;
        var fluctuating = StandardDeviation(readings) >= FluctuationThreshold;

        var observations = new List<ObservationId>();
        // Neben dem dringenden Arzthinweis steht kein entwarnender Satz.
        if (!(severe && category == BloodPressureCategory.NonElevated))
        {
            observations.Add(category switch
            {
                BloodPressureCategory.NonElevated => ObservationId.NonElevated,
                BloodPressureCategory.Elevated => ObservationId.Elevated,
                _ => ObservationId.Hypertension
            });
        }

        if (trending)
        {
            observations.Add(change > 0 ? ObservationId.TrendRising : ObservationId.TrendFalling);
        }

        if (fluctuating)
        {
            observations.Add(ObservationId.Fluctuating);
        }

        return new(observations, hint, SelectTips(readings, category, severe, fluctuating, input.Bmi),
            systolic, diastolic, trending ? Math.Abs(change) : 0);
    }

    private static IReadOnlyList<TipId> SelectTips(
        IReadOnlyList<TipReading> readings, BloodPressureCategory category, bool severe, bool fluctuating, decimal? bmi)
    {
        var measuring = new List<TipId>();
        if (readings.Count < EnoughReadings)
        {
            measuring.Add(TipId.MeasureMoreOften);
        }

        if (MostlyAt(readings, 4, 11) || MostlyAt(readings, 17, 24))
        {
            measuring.Add(TipId.MeasureAtTwoTimes);
        }

        if (fluctuating)
        {
            measuring.Add(TipId.MeasureTwice);
        }

        measuring.Add(TipId.MeasureCalmly);

        var lifestyle = new List<TipId> { TipId.LessSalt, severe ? TipId.CheckBeforeExercising : TipId.StayActive };
        if (bmi >= OverweightBmi)
        {
            lifestyle.Add(TipId.WatchWeight);
        }

        if (category != BloodPressureCategory.NonElevated)
        {
            lifestyle.Add(TipId.LessAlcohol);
        }

        lifestyle.Add(TipId.DoNotSmoke);

        return [.. measuring.Take(MaxMeasuringTips).Concat(lifestyle).Take(MaxTips)];
    }

    /// <summary>Mindestens 80 % der Messungen im Stundenfenster [<paramref name="fromHour"/>, <paramref name="toHour"/>).</summary>
    private static bool MostlyAt(IReadOnlyList<TipReading> readings, int fromHour, int toHour) =>
        readings.Count(r => r.LocalTime.Hour >= fromHour && r.LocalTime.Hour < toHour) * 5 >= readings.Count * 4;

    private static int Average(IReadOnlyList<TipReading> readings, Func<TipReading, int> value) =>
        (int)Math.Round(readings.Average(value), MidpointRounding.AwayFromZero);

    private static double StandardDeviation(IReadOnlyList<TipReading> readings)
    {
        var mean = readings.Average(r => r.Systolic);
        return Math.Sqrt(readings.Sum(r => (r.Systolic - mean) * (r.Systolic - mean)) / (readings.Count - 1));
    }
}
