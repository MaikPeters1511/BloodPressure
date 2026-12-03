using CleanArchitecture.Domain.Tips;
using TUnit.Assertions.Enums;

namespace CleanArchitecture.Tests;

/// <summary>Scenarios aus <c>UserStories/tipp-regelwerk.openspec.md</c>.</summary>
[Category("Unit")]
public class TipRulesTests
{
    private static readonly DateTime Day = new(2026, 12, 1);

    /// <summary>Messungen abwechselnd morgens (08 Uhr) und abends (20 Uhr), damit kein Messzeit-Tipp entsteht.</summary>
    private static List<TipReading> Readings(int count, int systolic, int diastolic) =>
        Enumerable.Range(0, count)
            .Select(i => new TipReading(systolic, diastolic, Day.AddDays(-i).AddHours(i % 2 == 0 ? 8 : 20)))
            .ToList();

    private static List<TipReading> AtHours(int systolic, int diastolic, params int[] hours) =>
        hours.Select((h, i) => new TipReading(systolic, diastolic, Day.AddDays(-i).AddHours(h))).ToList();

    private static TipEvaluation Evaluate(IReadOnlyList<TipReading> current, IReadOnlyList<TipReading>? previous = null, decimal? bmi = null) =>
        TipRules.Evaluate(new TipInput(current, previous ?? [], bmi));

    [Test]
    public async Task SameInput_GivesSameResultInSameOrder()
    {
        var readings = Readings(20, 145, 92);

        var first = Evaluate(readings, bmi: 28);
        var second = Evaluate(readings.AsEnumerable().Reverse().ToList(), bmi: 28);

        await Assert.That(second.Observations).IsEquivalentTo(first.Observations, CollectionOrdering.Matching);
        await Assert.That(second.Tips).IsEquivalentTo(first.Tips, CollectionOrdering.Matching);
        await Assert.That(second.DoctorHint).IsEqualTo(first.DoctorHint);
    }

    [Test]
    public async Task SingleSevereReading_ShowsSevereHint_AndNoReassuringObservation()
    {
        var readings = Readings(30, 108, 62);
        readings.Add(new TipReading(182, 95, Day.AddHours(8)));

        var result = Evaluate(readings);

        await Assert.That(result.DoctorHint).IsEqualTo(DoctorHint.SevereReading);
        await Assert.That(result.Observations).DoesNotContain(ObservationId.NonElevated);
    }

    [Test]
    [Arguments(142, 85, DoctorHint.HighHomeAverage)]
    [Arguments(137, 82, DoctorHint.HighHomeAverage)]
    [Arguments(135, 70, DoctorHint.HighHomeAverage)]
    [Arguments(120, 85, DoctorHint.HighHomeAverage)]
    [Arguments(134, 84, DoctorHint.None)]
    [Arguments(180, 80, DoctorHint.SevereReading)]
    [Arguments(150, 110, DoctorHint.SevereReading)]
    public async Task DoctorHint_FollowsHomeAverageAndSevereLimits(int systolic, int diastolic, DoctorHint expected)
    {
        await Assert.That(Evaluate(Readings(12, systolic, diastolic)).DoctorHint).IsEqualTo(expected);
    }

    [Test]
    public async Task Average_IsRoundedBeforeComparing_SoItMatchesTheShownValue()
    {
        var readings = Readings(2, 134, 70).Concat(Readings(3, 135, 70)).ToList(); // Mittel 134,6

        var result = Evaluate(readings);

        await Assert.That(result.AverageSystolic).IsEqualTo(135);
        await Assert.That(result.DoctorHint).IsEqualTo(DoctorHint.HighHomeAverage);
    }

    [Test]
    public async Task FewReadings_AskForMore_WithoutTips_ButKeepTheSevereHint()
    {
        var result = Evaluate(Readings(1, 185, 100));

        await Assert.That(result.DoctorHint).IsEqualTo(DoctorHint.SevereReading);
        await Assert.That(result.Observations).IsEquivalentTo(new[] { ObservationId.TooFewReadings });
        await Assert.That(result.Tips).IsEmpty();
    }

    [Test]
    public async Task NoReadings_AskForMore_WithoutHint()
    {
        var result = Evaluate([]);

        await Assert.That(result.DoctorHint).IsEqualTo(DoctorHint.None);
        await Assert.That(result.Observations).IsEquivalentTo(new[] { ObservationId.TooFewReadings });
        await Assert.That(result.Tips).IsEmpty();
    }

    [Test]
    [Arguments(115, 65, ObservationId.NonElevated)]
    [Arguments(128, 78, ObservationId.Elevated)]
    [Arguments(146, 92, ObservationId.Hypertension)]
    public async Task Category_OfTheAverage_IsTheFirstObservation(int systolic, int diastolic, ObservationId expected)
    {
        await Assert.That(Evaluate(Readings(12, systolic, diastolic)).Observations[0]).IsEqualTo(expected);
    }

    [Test]
    [Arguments(125, 130, ObservationId.TrendRising, 5)]
    [Arguments(130, 123, ObservationId.TrendFalling, 7)]
    public async Task Trend_FromFiveMmHg_IsReportedWithItsSize(int before, int now, ObservationId expected, int delta)
    {
        var result = Evaluate(Readings(12, now, 75), Readings(5, before, 75));

        await Assert.That(result.Observations).Contains(expected);
        await Assert.That(result.SystolicDelta).IsEqualTo(delta);
    }

    [Test]
    [Arguments(126, 130, 5)]
    [Arguments(110, 130, 4)]
    public async Task Trend_IsSilent_WhenSmallOrPreviousPeriodTooThin(int before, int now, int previousCount)
    {
        var result = Evaluate(Readings(12, now, 75), Readings(previousCount, before, 75));

        await Assert.That(result.Observations).DoesNotContain(ObservationId.TrendRising);
        await Assert.That(result.Observations).DoesNotContain(ObservationId.TrendFalling);
    }

    [Test]
    public async Task StronglyVaryingSystolicValues_AreReported_AndSuggestMeasuringTwice()
    {
        var readings = Readings(7, 110, 70).Concat(Readings(7, 136, 70)).ToList();

        var result = Evaluate(readings);

        await Assert.That(result.Observations).Contains(ObservationId.Fluctuating);
        await Assert.That(result.Tips[0]).IsEqualTo(TipId.MeasureTwice);
    }

    [Test]
    public async Task ManyApplicableTips_AreLimitedToFive_MeasuringFirst()
    {
        var readings = AtHours(150, 95, 8, 8, 8, 8, 8, 8, 8, 8, 8, 20);

        var result = Evaluate(readings, bmi: 31);

        await Assert.That(result.Tips).IsEquivalentTo(
            new[] { TipId.MeasureMoreOften, TipId.MeasureAtTwoTimes, TipId.LessSalt, TipId.StayActive, TipId.WatchWeight },
            CollectionOrdering.Matching);
    }

    [Test]
    public async Task UnremarkableData_GivesTheGeneralTips()
    {
        var result = Evaluate(Readings(20, 112, 66), bmi: 22);

        await Assert.That(result.Tips).IsEquivalentTo(
            new[] { TipId.MeasureCalmly, TipId.LessSalt, TipId.StayActive, TipId.DoNotSmoke },
            CollectionOrdering.Matching);
    }

    [Test]
    public async Task SevereReading_ReplacesTheExerciseTip()
    {
        var result = Evaluate(Readings(20, 184, 100));

        await Assert.That(result.Tips).Contains(TipId.CheckBeforeExercising);
        await Assert.That(result.Tips).DoesNotContain(TipId.StayActive);
    }

    [Test]
    [Arguments(new[] { 8, 8, 8, 8, 20 }, true)]
    [Arguments(new[] { 20, 20, 20, 23, 8 }, true)]
    [Arguments(new[] { 8, 8, 8, 20, 20 }, false)]
    [Arguments(new[] { 13, 13, 13, 13, 8 }, false)]
    [Arguments(new[] { 4, 10, 4, 10, 11 }, true)]
    [Arguments(new[] { 3, 11, 16, 3, 11 }, false)]
    public async Task MeasuringTimeTip_NeedsEightyPercentMorningOrEvening(int[] hours, bool expected)
    {
        var result = Evaluate(AtHours(112, 66, hours));

        await Assert.That(result.Tips.Contains(TipId.MeasureAtTwoTimes)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(24.9, false)]
    [Arguments(25.0, true)]
    public async Task WeightTip_NeedsBmiOfAtLeast25(double bmi, bool expected)
    {
        var result = Evaluate(Readings(20, 112, 66), bmi: (decimal)Math.Round(bmi, 1));

        await Assert.That(result.Tips.Contains(TipId.WatchWeight)).IsEqualTo(expected);
    }
}
