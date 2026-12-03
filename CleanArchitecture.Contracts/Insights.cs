using Refit;

namespace CleanArchitecture.Contracts;

/// <summary>
/// Anfrage für persönliche Tipps; alles optional. Zeitraum: Standard letzte 30 Tage (UTC). <c>Language</c>: <c>de</c> (Standard)
/// oder <c>en</c>. <c>TimeZoneId</c>: IANA-Kennung für die Messzeiten, Standard <c>Europe/Berlin</c>.
/// </summary>
public sealed record InsightRequest(DateTime? From = null, DateTime? To = null, string? Language = null, string? TimeZoneId = null);

/// <summary><c>Category</c>: <c>measuring</c> oder <c>lifestyle</c>.</summary>
public sealed record InsightTipDto(string Title, string Text, string Category);

/// <summary><c>Source</c> ist <c>rules</c> (Regelwerk). Allgemeine Informationen, keine Diagnose; siehe <c>Disclaimer</c>.</summary>
public sealed record InsightDto(
    DateTime GeneratedAt, DateTime PeriodFrom, DateTime PeriodTo, string Source,
    IReadOnlyList<string> Observations, IReadOnlyList<InsightTipDto> Tips, string? DoctorHint, string Disclaimer);

public sealed record InsightConsentDto(bool Granted, DateTime? GrantedAt);

public sealed record InsightConsentRequest(bool Granted);

/// <summary>
/// Persönliche Tipps des angemeldeten Nutzers. Die Funktion ist serverseitig abschaltbar und standardmäßig aus
/// (dann antworten alle Aufrufe mit 404).
/// </summary>
public interface IInsightApi
{
    [Get("/api/v1/insights/consent")]
    Task<InsightConsentDto> GetConsentAsync(CancellationToken cancellationToken = default);

    [Put("/api/v1/insights/consent")]
    Task<InsightConsentDto> SetConsentAsync([Body] InsightConsentRequest request, CancellationToken cancellationToken = default);

    /// <summary>403 ohne Einwilligung.</summary>
    [Post("/api/v1/insights")]
    Task<InsightDto> GenerateAsync([Body] InsightRequest request, CancellationToken cancellationToken = default);
}
