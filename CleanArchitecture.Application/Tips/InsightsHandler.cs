using CleanArchitecture.Application.BloodPressures;
using CleanArchitecture.Contracts;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.IRepository;
using CleanArchitecture.Domain.Tips;

namespace CleanArchitecture.Application.Tips;

public sealed record GetInsightConsent(string UserId);
public sealed record SetInsightConsent(string UserId, bool Granted);
public sealed record GenerateInsights(string UserId, InsightRequest Request);

/// <summary>
/// Persönliche Tipps aus dem Regelwerk (ADR 0008, ohne Sprachmodell). Nur mit Einwilligung; nichts davon wird gespeichert
/// oder protokolliert.
/// </summary>
public static class InsightsHandler
{
    public const string DefaultTimeZone = "Europe/Berlin";
    public const int DefaultDays = 30;

    public static async Task<InsightConsentDto> Handle(GetInsightConsent query, IUserProfileRepository profiles, CancellationToken ct)
        => ToConsent(await profiles.GetAsync(query.UserId, ct));

    public static async Task<InsightConsentDto> Handle(
        SetInsightConsent command, IUserProfileRepository profiles, TimeProvider time, CancellationToken ct)
    {
        var profile = await profiles.GetAsync(command.UserId, ct);
        if (profile is null && !command.Granted)
        {
            return ToConsent(null);
        }

        profile ??= new UserProfile { UserId = command.UserId };
        profile.SetInsightsConsent(command.Granted, time.GetUtcNow().UtcDateTime);
        await profiles.SaveAsync(profile, ct);
        return ToConsent(profile);
    }

    /// <summary><c>null</c>, wenn die Einwilligung fehlt.</summary>
    public static async Task<InsightDto?> Handle(
        GenerateInsights query, IUserProfileRepository profiles, IBloodPressureRepository measurements, TimeProvider time,
        CancellationToken ct)
    {
        var profile = await profiles.GetAsync(query.UserId, ct);
        if (profile?.InsightsConsentAt is null)
        {
            return null;
        }

        var request = query.Request;
        var now = time.GetUtcNow().UtcDateTime;
        var to = BloodPressureHandler.ToUtc(request.To) ?? now;
        var from = BloodPressureHandler.ToUtc(request.From) ?? to.AddDays(-DefaultDays);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(request.TimeZoneId ?? DefaultTimeZone);
        var language = request.Language ?? "de";

        // Ein Abruf für beide Zeiträume: der Vorzeitraum ist gleich lang und endet vor dem Beginn.
        var all = await measurements.GetBetweenAsync(query.UserId, from - (to - from), to, ct);
        TipReading ToReading(BloodPressure m) => new(
            m.Systolisch, m.Diastolisch, TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(m.DateTime, DateTimeKind.Utc), zone));

        var evaluation = TipRules.Evaluate(new TipInput(
            all.Where(m => m.DateTime >= from).Select(ToReading).ToList(),
            all.Where(m => m.DateTime < from).Select(ToReading).ToList(),
            ProfileCalculator.Bmi(profile.HeightCm, profile.WeightKg)));

        return new InsightDto(
            now, from, to, "rules",
            evaluation.Observations.Select(o => TipCatalog.Observation(o, evaluation, language)).ToList(),
            evaluation.Tips.Select(id => ToDto(id, language)).ToList(),
            TipCatalog.Hint(evaluation.DoctorHint, evaluation, language),
            TipCatalog.Disclaimer(language));
    }

    private static InsightTipDto ToDto(TipId id, string language)
    {
        var text = TipCatalog.Tip(id, language);
        var measuring = id is TipId.MeasureCalmly or TipId.MeasureAtTwoTimes or TipId.MeasureMoreOften or TipId.MeasureTwice;
        return new InsightTipDto(text.Title, text.Text, measuring ? "measuring" : "lifestyle");
    }

    private static InsightConsentDto ToConsent(UserProfile? profile)
        => new(profile?.InsightsConsentAt is not null, profile?.InsightsConsentAt);
}
