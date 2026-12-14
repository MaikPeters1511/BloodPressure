namespace CleanArchitecture.Contracts;

/// <summary>
/// Registrierung für Push-Hinweise. <c>Platform</c>: <c>ios</c>, <c>android</c> (mit <c>Token</c>) oder <c>web</c>
/// (mit <c>Subscription</c>). <c>Culture</c>: <c>de</c> oder <c>en</c>.
/// </summary>
public sealed record DeviceRegistrationRequest(string Platform, string Culture, string? Token = null, WebPushSubscription? Subscription = null)
{
    // Token und Subscription dürfen in keinem Log erscheinen.
    public override string ToString() => $"DeviceRegistrationRequest {{ Platform = {Platform}, Culture = {Culture} }}";
}

public sealed record WebPushSubscription(string? Endpoint, WebPushKeys? Keys)
{
    public override string ToString() => "WebPushSubscription";
}

public sealed record WebPushKeys(string? P256dh, string? Auth)
{
    public override string ToString() => "WebPushKeys";
}

public sealed record WebPushKeyDto(string PublicKey);
