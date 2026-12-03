using CleanArchitecture.Application.Tips;
using CleanArchitecture.Domain.Tips;

namespace CleanArchitecture.Tests;

[Category("Unit")]
public class TipCatalogTests
{
    private static readonly TipEvaluation Evaluation = new(
        [ObservationId.Hypertension], DoctorHint.HighHomeAverage, [], AverageSystolic: 142, AverageDiastolic: 87, SystolicDelta: 6);

    [Test]
    [Arguments("de")]
    [Arguments("en")]
    public async Task EveryEntry_HasTextWithoutOpenPlaceholders(string language)
    {
        var texts = Enum.GetValues<TipId>()
            .SelectMany(id => new[] { TipCatalog.Tip(id, language).Title, TipCatalog.Tip(id, language).Text })
            .Concat(Enum.GetValues<ObservationId>().Select(id => TipCatalog.Observation(id, Evaluation, language)))
            .Concat([TipCatalog.Hint(DoctorHint.SevereReading, Evaluation, language)!, TipCatalog.Hint(DoctorHint.HighHomeAverage, Evaluation, language)!])
            .Append(TipCatalog.Disclaimer(language))
            .ToList();

        await Assert.That(texts.Where(t => string.IsNullOrWhiteSpace(t) || t.Contains('{'))).IsEmpty();
    }

    [Test]
    public async Task Languages_Differ_AndUnknownLanguageFallsBackToGerman()
    {
        await Assert.That(TipCatalog.Tip(TipId.LessSalt, "en").Title).IsEqualTo("Less salt");
        await Assert.That(TipCatalog.Tip(TipId.LessSalt, "de").Title).IsEqualTo("Weniger Salz");
        await Assert.That(TipCatalog.Tip(TipId.LessSalt, "fr").Title).IsEqualTo("Weniger Salz");
    }

    [Test]
    public async Task Texts_ContainTheMeasuredNumbers()
    {
        await Assert.That(TipCatalog.Observation(ObservationId.Hypertension, Evaluation, "de")).Contains("142/87");
        await Assert.That(TipCatalog.Observation(ObservationId.TrendRising, Evaluation, "en")).Contains("6 mmHg");
        await Assert.That(TipCatalog.Hint(DoctorHint.HighHomeAverage, Evaluation, "de")!).Contains("142/87");
    }

    [Test]
    [Arguments("de")]
    [Arguments("en")]
    public async Task SevereHint_NamesTheEmergencyNumber_AndNoHintMeansNoText(string language)
    {
        await Assert.That(TipCatalog.Hint(DoctorHint.SevereReading, Evaluation, language)!).Contains("112");
        await Assert.That(TipCatalog.Hint(DoctorHint.None, Evaluation, language)).IsNull();
    }

    [Test]
    [Arguments("de")]
    [Arguments("en")]
    public async Task Tips_NeverRecommendExcludedTopics(string language)
    {
        string[] excluded = ["kalium", "potassium", "trinke", "wasser", "water", "fasten", "fasting", "ergänzung", "supplement"];
        var all = string.Join(' ', Enum.GetValues<TipId>().Select(id => TipCatalog.Tip(id, language)).Select(t => $"{t.Title} {t.Text}")).ToLowerInvariant();

        await Assert.That(excluded.Where(all.Contains)).IsEmpty();
    }
}
