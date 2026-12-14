using System.Net;
using CleanArchitecture.Contracts;
using FluentValidation;

namespace CleanArchitecture.Application.Push;

public sealed class DeviceRegistrationValidator : AbstractValidator<DeviceRegistrationRequest>
{
    // Grenze des eindeutigen Index in PostgreSQL; FCM- und APNs-Token sind deutlich kürzer.
    private const int MaxLength = 2048;
    private const int MaxKeyLength = 200;

    public DeviceRegistrationValidator()
    {
        RuleFor(r => r.Platform).Must(p => p is "ios" or "android" or "web")
            .WithMessage("Platform muss ios, android oder web sein.");
        RuleFor(r => r.Culture).Must(c => c is "de" or "en").WithMessage("Culture muss de oder en sein.");
        RuleFor(r => r.Token).NotEmpty().MaximumLength(MaxLength)
            .When(r => r.Platform is "ios" or "android");
        RuleFor(r => r.Subscription)
            .Must(s => s is not null && IsAllowedEndpoint(s.Endpoint) && IsKey(s.Keys?.P256dh) && IsKey(s.Keys?.Auth))
            .When(r => r.Platform == "web")
            .WithMessage("Subscription braucht einen https-Endpunkt und die Schlüssel p256dh und auth.");
    }

    private static bool IsKey(string? key) => !string.IsNullOrWhiteSpace(key) && key.Length <= MaxKeyLength;

    // Der Server ruft diese Adresse später selbst auf: nur https mit DNS-Namen, nie IP-Adressen oder der eigene Rechner.
    private static bool IsAllowedEndpoint(string? endpoint)
        => endpoint is { Length: <= MaxLength }
           && Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)
           && uri.Scheme == Uri.UriSchemeHttps
           && uri.HostNameType == UriHostNameType.Dns
           && !IPAddress.TryParse(uri.Host, out _)
           && !uri.IsLoopback
           && uri.Host.Contains('.');
}
