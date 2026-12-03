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
/// Persönliche Tipps aus dem Regelwerk (ADR 0008); ein Sprachmodell nur, wenn ausdrücklich eingeschaltet. Nur mit Einwilligung; nichts davon wird gespeichert
/// oder protokolliert.
/// </summary>
public static class InsightsHandler
{
    public const string DefaultTimeZone = "Europe/Berlin";
    public const int DefaultDays = 30;

    public static async Task<InsightConsentDto> Handle(GetInsightConsent query, IUserProfileRepository profiles, CancellationToken ct)
        => ToConsent(await profiles.GetAsync(query.UserId, ct));

    public static async Task<InsightConsentDto> Handle(
        SetInsightConsent command, IUserProfileRepository profiles, ModelTips model, TimeProvider time, CancellationToken ct)
    {
        if (!command.Granted)
        {
            model.Forget(command.UserId);
        }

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
        GenerateInsights query, IUserProfileRepository profiles, IBloodPressureRepository measurements, ModelTips model,
        TimeProvider time, CancellationToken ct)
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

        var current = all.Where(m => m.DateTime >= from).ToList();
        var bmi = ProfileCalculator.Bmi(profile.HeightCm, profile.WeightKg);
        var evaluation = TipRules.Evaluate(new TipInput(
            current.Select(ToReading).ToList(),
            all.Where(m => m.DateTime < from).Select(ToReading).ToList(),
            bmi));

        var source = "rules";
        var observations = evaluation.Observations.Select(o => TipCatalog.Observation(o, evaluation, language)).ToList();
        IReadOnlyList<InsightTipDto> tips = evaluation.Tips.Select(id => ToDto(id, language)).ToList();

        // Das Modell formuliert höchstens Tipps. Bei zu wenigen Messungen oder stark erhöhten Werten wird es nicht gefragt.
        if (model.Enabled && current.Count >= TipRules.MinReadings && evaluation.DoctorHint != DoctorHint.SevereReading)
        {
            var prompt = InsightPromptBuilder.Build(
                evaluation, current, (int)Math.Round((to - from).TotalDays), profile.AgeAt(now), bmi, language);
            var answer = await model.RequestAsync(query.UserId, prompt, ct);
            if (answer.Tips is { } generated)
            {
                (source, tips) = ("model", generated);
            }
            else
            {
                observations.Add(answer.WaitFor is { } wait
                    ? TipCatalog.ModelCooldown(wait, language)
                    : TipCatalog.ModelUnavailable(language));
            }
        }

        return new InsightDto(
            now, from, to, source, observations, tips,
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
