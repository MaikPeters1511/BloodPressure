using CleanArchitecture.Application.BloodPressures;
using CleanArchitecture.Contracts;
using FluentValidation;

namespace CleanArchitecture.Application.Tips;

public sealed class InsightRequestValidator : AbstractValidator<InsightRequest>
{
    private const int MaxDays = 366;
    private static readonly DateTime Earliest = new(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public InsightRequestValidator(TimeProvider time)
    {
        RuleFor(r => r.Language)
            .Must(l => l is null or "de" or "en")
            .WithMessage("Die Sprache muss de oder en sein.");

        RuleFor(r => r.TimeZoneId)
            .Must(id => id is null || TimeZoneInfo.TryFindSystemTimeZoneById(id, out _))
            .WithMessage("Unbekannte Zeitzone (erwartet wird eine IANA-Kennung wie Europe/Berlin).");

        RuleFor(r => r.From)
            .Must((request, _) => IsValidPeriod(request, time.GetUtcNow().UtcDateTime))
            .WithMessage($"Der Zeitraum muss ab dem Jahr 2000 liegen, 'from' vor 'to', und darf höchstens {MaxDays} Tage lang sein.");
    }

    private static bool IsValidPeriod(InsightRequest request, DateTime now)
    {
        var to = BloodPressureHandler.ToUtc(request.To) ?? now;
        if (to < Earliest)
        {
            return false;
        }

        var from = BloodPressureHandler.ToUtc(request.From) ?? to.AddDays(-InsightsHandler.DefaultDays);
        return from >= Earliest.AddDays(-InsightsHandler.DefaultDays) && from < to && to - from <= TimeSpan.FromDays(MaxDays);
    }
}
