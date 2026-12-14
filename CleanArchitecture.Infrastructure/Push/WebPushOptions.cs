namespace CleanArchitecture.Infrastructure.Push;

/// <summary>
/// VAPID-Schlüssel (base64url; öffentlich: 65 Bytes, privat: 32 Bytes), Kontaktangabe für den Push-Dienst
/// (<c>mailto:</c> oder <c>https:</c>) und die Hosts, an die gesendet werden darf.
/// </summary>
public sealed record WebPushOptions(string PublicKey, string PrivateKey, string Subject, IReadOnlyList<string> AllowedHosts)
{
    /// <summary>Push-Dienste von Chrome, Firefox, Edge und Safari; <c>*.</c> steht für Unterdomains.</summary>
    public static IReadOnlyList<string> DefaultAllowedHosts { get; } =
        ["fcm.googleapis.com", "*.push.services.mozilla.com", "*.notify.windows.com", "*.push.apple.com"];

    public bool Allows(Uri endpoint)
        => endpoint.Scheme == Uri.UriSchemeHttps
           && AllowedHosts.Any(entry => entry.StartsWith("*.", StringComparison.Ordinal)
               ? endpoint.Host.EndsWith(entry[1..], StringComparison.OrdinalIgnoreCase)
               : endpoint.Host.Equals(entry, StringComparison.OrdinalIgnoreCase));

    // Der private Schlüssel darf in keinem Log erscheinen.
    public override string ToString() => "WebPushOptions";
}
