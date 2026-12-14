namespace CleanArchitecture.Application.Push;

/// <summary>Einstellungen der Push-Zustellung (ADR 0009). Standardmäßig abgeschaltet.</summary>
public sealed record PushOptions(bool Enabled)
{
    public int MaxAttempts { get; init; } = 8;
    public TimeSpan MaxAge { get; init; } = TimeSpan.FromHours(24);
    public TimeSpan RegistrationLifetime { get; init; } = TimeSpan.FromDays(60);
    public string? WebPushPublicKey { get; init; }
    public TimeSpan ReminderRetryDelay { get; init; } = TimeSpan.FromSeconds(2);
}
