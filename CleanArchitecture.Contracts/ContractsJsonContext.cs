using System.Text.Json;
using System.Text.Json.Serialization;

namespace CleanArchitecture.Contracts;

/// <summary>
/// Teil einer Fehlerantwort (ProblemDetails/ValidationProblemDetails), den die Oberflächen auswerten:
/// Feldmeldungen bei 400 (<see cref="Errors"/>) und die Kennung bei 401 (<see cref="Detail"/>, z. B. "NotAllowed", "RequiresTwoFactor").
/// </summary>
public sealed record ProblemResponse(Dictionary<string, string[]>? Errors, string? Detail);

/// <summary>
/// JSON-Metadaten (Source Generator) für alle Anfragen und Antworten der Refit-Clients. Refit 17 liest und schreibt JSON ohne
/// Reflektion; jeder Typ, der über die Clients läuft oder aus einer <c>ApiException</c> gelesen wird, muss hier stehen.
/// Die Einstellungen entsprechen den Web-Standards von ASP.NET Core (camelCase, Groß-/Kleinschreibung egal).
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(BloodPressureDto))]
[JsonSerializable(typeof(BloodPressureRequest))]
[JsonSerializable(typeof(PagedResult<BloodPressureDto>))]
[JsonSerializable(typeof(IReadOnlyList<StatisticsBucketDto>))]
[JsonSerializable(typeof(ProfileDto))]
[JsonSerializable(typeof(ReminderSettingsDto))]
[JsonSerializable(typeof(IReadOnlyList<NotificationDto>))]
[JsonSerializable(typeof(CredentialsRequest))]
[JsonSerializable(typeof(LoginRequest))]
[JsonSerializable(typeof(RefreshRequest))]
[JsonSerializable(typeof(ResendConfirmationRequest))]
[JsonSerializable(typeof(ForgotPasswordRequest))]
[JsonSerializable(typeof(ResetPasswordRequest))]
[JsonSerializable(typeof(TokenResponse))]
[JsonSerializable(typeof(TwoFactorRequest))]
[JsonSerializable(typeof(TwoFactorResponse))]
[JsonSerializable(typeof(InsightRequest))]
[JsonSerializable(typeof(InsightDto))]
[JsonSerializable(typeof(InsightConsentDto))]
[JsonSerializable(typeof(InsightConsentRequest))]
[JsonSerializable(typeof(DeviceRegistrationRequest))]
[JsonSerializable(typeof(WebPushKeyDto))]
[JsonSerializable(typeof(ProblemResponse))]
public sealed partial class ContractsJsonContext : JsonSerializerContext;
