using CleanArchitecture.Domain.Entities;

namespace CleanArchitecture.Application.Push;

/// <summary>Ziel einer Push-Nachricht.</summary>
public sealed record PushTarget(DevicePlatform Platform, string Token, string? P256dh, string? Auth)
{
    // Token und Schlüssel dürfen in keinem Log erscheinen.
    public override string ToString() => $"PushTarget {{ Platform = {Platform} }}";
}

public sealed record PushMessage(string Title, string Body);

public enum PushSendStatus
{
    Accepted,
    InvalidRegistration,
    Failed
}

/// <summary><c>ErrorCode</c> ist eine kurze Kennung ohne Token oder Nachrichtentext.</summary>
public sealed record PushSendResult(PushSendStatus Status, string? ErrorCode = null)
{
    public static PushSendResult Accepted { get; } = new(PushSendStatus.Accepted);
    public static PushSendResult InvalidRegistration { get; } = new(PushSendStatus.InvalidRegistration);
    public static PushSendResult Failed(string errorCode) => new(PushSendStatus.Failed, errorCode);
}

/// <summary>Versand an FCM, APNs bzw. Web-Push (ADR 0009).</summary>
public interface IPushSender
{
    Task<PushSendResult> SendAsync(PushTarget target, PushMessage message, CancellationToken cancellationToken = default);
}

/// <summary>Platzhalter, solange es keinen echten Sender gibt.</summary>
public sealed class UnconfiguredPushSender : IPushSender
{
    public Task<PushSendResult> SendAsync(PushTarget target, PushMessage message, CancellationToken cancellationToken = default)
        => Task.FromResult(PushSendResult.Failed("NotConfigured"));
}

public static class PushStartupCheck
{
    public static void Validate(PushOptions options, bool isProduction, IPushSender sender)
    {
        if (options.Enabled && isProduction && sender is UnconfiguredPushSender)
        {
            throw new InvalidOperationException("Push:Enabled ist gesetzt, aber es ist kein Push-Sender eingerichtet (ADR 0009).");
        }
    }
}
