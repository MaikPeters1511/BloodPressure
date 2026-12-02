using CleanArchitecture.Contracts;
using Refit;

namespace CleanArchitecture.Presentation.UI.Services;

/// <summary>Liest Fehlermeldungen aus API-Antworten, ohne technische Details nach außen zu geben.</summary>
public static class ApiErrors
{
    /// <summary>Alle Feldmeldungen einer 400-Antwort (ValidationProblemDetails); leer, wenn es keine gibt.</summary>
    public static async Task<IReadOnlyList<string>> ValidationMessagesAsync(ApiException exception)
    {
        try
        {
            var problem = await exception.GetContentAsAsync<ProblemResponse>();
            return problem?.Errors?.Values.SelectMany(messages => messages).Distinct().ToList() ?? [];
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or ApiException or InvalidOperationException)
        {
            return [];
        }
    }

    /// <summary>
    /// <c>true</c>, wenn die Login-Antwort (401) sagt, dass die E-Mail-Adresse noch nicht bestätigt ist
    /// (ProblemDetails <c>detail</c> = "NotAllowed"). Alles andere ("Failed") heißt: Zugangsdaten falsch.
    /// </summary>
    public static Task<bool> IsEmailNotConfirmedAsync(ApiException exception) => HasDetailAsync(exception, "NotAllowed");

    /// <summary>
    /// <c>true</c>, wenn die Login-Antwort (401) einen Zwei-Faktor-Code verlangt (<c>detail</c> genau "RequiresTwoFactor").
    /// </summary>
    public static Task<bool> IsTwoFactorRequiredAsync(ApiException exception) => HasDetailAsync(exception, "RequiresTwoFactor");

    /// <summary>
    /// <c>true</c>, wenn das Konto nach zu vielen Fehlversuchen vorübergehend gesperrt ist (<c>detail</c> = "LockedOut").
    /// </summary>
    public static Task<bool> IsLockedOutAsync(ApiException exception) => HasDetailAsync(exception, "LockedOut");

    /// <summary><c>true</c>, wenn die 400-Antwort (ValidationProblemDetails) einen Fehler unter genau diesem Schlüssel enthält (z. B. "InvalidToken").</summary>
    public static async Task<bool> HasValidationKeyAsync(ApiException exception, string key)
    {
        try
        {
            var problem = await exception.GetContentAsAsync<ProblemResponse>();
            return problem?.Errors?.ContainsKey(key) == true;
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or ApiException or InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>
    /// <c>true</c>, wenn die Registrierung (400) am fehlenden oder falschen Einladungscode scheitert (<c>detail</c> genau "InviteCodeInvalid").
    /// </summary>
    public static Task<bool> IsInviteCodeInvalidAsync(ApiException exception) => HasDetailAsync(exception, "InviteCodeInvalid");

    private static async Task<bool> HasDetailAsync(ApiException exception, string detail)
    {
        try
        {
            var problem = await exception.GetContentAsAsync<ProblemResponse>();
            return string.Equals(problem?.Detail, detail, StringComparison.Ordinal);
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or ApiException or InvalidOperationException)
        {
            return false;
        }
    }
}
