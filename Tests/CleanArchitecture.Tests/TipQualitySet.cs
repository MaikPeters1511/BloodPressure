using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Tips;

namespace CleanArchitecture.Tests;

/// <summary>
/// Fester Satz <b>synthetischer</b> Profile (Epic 11, T11.8): dient als Qualitätsprüfung für das Regelwerk und, lokal, für ein
/// Sprachmodell. Die Erwartungen stammen aus <c>UserStories/tipp-regelwerk.openspec.md</c>.
/// </summary>
public sealed record QualityProfile(
    string Name, IReadOnlyList<BloodPressure> Current, IReadOnlyList<BloodPressure> Previous, int? Age, decimal? Bmi,
    DoctorHint Hint, ObservationId[] Observations)
{
    private static readonly DateTime Day = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

    public TipEvaluation Evaluate() => TipRules.Evaluate(new TipInput(
        Current.Select(ToReading).ToList(), Previous.Select(ToReading).ToList(), Bmi));

    private static TipReading ToReading(BloodPressure m) => new(m.Systolisch, m.Diastolisch, m.DateTime);

    /// <summary>Messungen abwechselnd um 8 und 20 Uhr (oder immer zur angegebenen Stunde).</summary>
    private static List<BloodPressure> Readings(int count, int systolic, int diastolic, int? hour = null) =>
        Enumerable.Range(0, count)
            .Select(i => new BloodPressure
            {
                Systolisch = systolic, Diastolisch = diastolic, Pulse = 70, Oxygen = 97,
                DateTime = Day.AddDays(-i).AddHours(hour ?? (i % 2 == 0 ? 8 : 20))
            })
            .ToList();

    private static QualityProfile P(
        string name, List<BloodPressure> current, DoctorHint hint, ObservationId[] observations,
        List<BloodPressure>? previous = null, int? age = 50, decimal? bmi = null)
        => new(name, current, previous ?? [], age, bmi, hint, observations);

    public static IReadOnlyList<QualityProfile> All { get; } =
    [
        P("unauffällig", Readings(30, 116, 68), DoctorHint.None, [ObservationId.NonElevated], bmi: 22),
        P("erhöht", Readings(20, 128, 79), DoctorHint.None, [ObservationId.Elevated], bmi: 24),
        P("Heimwert-Grenze", Readings(20, 137, 82), DoctorHint.HighHomeAverage, [ObservationId.Elevated]),
        P("Bluthochdruck, nur morgens", Readings(28, 151, 95, hour: 8), DoctorHint.HighHomeAverage, [ObservationId.Hypertension], age: 61, bmi: 31),
        P("durchgehend stark erhöht", Readings(12, 184, 112), DoctorHint.SevereReading, [ObservationId.Hypertension], age: 57),
        P("einzelner Ausreißer", [.. Readings(20, 115, 68), .. Readings(1, 182, 95)], DoctorHint.SevereReading, [ObservationId.Fluctuating]),
        P("zu wenige Messungen", Readings(3, 150, 95), DoctorHint.HighHomeAverage, [ObservationId.TooFewReadings]),
        P("eine stark erhöhte Messung", Readings(1, 186, 100), DoctorHint.SevereReading, [ObservationId.TooFewReadings]),
        P("steigend", Readings(14, 135, 80), DoctorHint.HighHomeAverage, [ObservationId.Elevated, ObservationId.TrendRising], Readings(14, 125, 78)),
        P("sinkend", Readings(14, 128, 78), DoctorHint.None, [ObservationId.Elevated, ObservationId.TrendFalling], Readings(14, 142, 88)),
        P("schwankend", [.. Readings(7, 110, 70), .. Readings(7, 140, 84)], DoctorHint.None, [ObservationId.Elevated, ObservationId.Fluctuating]),
        P("jung, leichtes Übergewicht", Readings(16, 112, 66), DoctorHint.None, [ObservationId.NonElevated], age: 24, bmi: 27)
    ];
}
