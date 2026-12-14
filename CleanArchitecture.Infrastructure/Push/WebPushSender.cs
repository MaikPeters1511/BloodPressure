using System.Buffers.Text;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CleanArchitecture.Application.Push;
using CleanArchitecture.Domain.Entities;

namespace CleanArchitecture.Infrastructure.Push;

/// <summary>
/// Sendet an die Push-Dienste der Browser (RFC 8030, VAPID nach RFC 8292). Die Adresse enthält ein Geheimnis der
/// Registrierung: Sie wird nicht geloggt, und der <see cref="HttpClient"/> zeichnet keine Traces auf.
/// </summary>
public sealed class WebPushSender : IPushSender
{
    private const int AuthSecretLength = 16;
    private const string TimeToLiveSeconds = "86400";

    // Höchstens 24 Stunden sind erlaubt (RFC 8292).
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromHours(12);

    private readonly HttpClient _http;
    private readonly WebPushOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ECParameters _signingKey;

    public WebPushSender(HttpClient http, WebPushOptions options, TimeProvider timeProvider)
    {
        _http = http;
        _options = options;
        _timeProvider = timeProvider;
        _signingKey = ReadKeys(options);
    }

    /// <summary>
    /// Ohne Weiterleitungen (sonst ließe sich die Host-Liste umgehen) und ohne Traces (sie enthielten die Adresse).
    /// Keine Wiederholungen: die übernimmt die Outbox.
    /// </summary>
    public static HttpClient CreateHttpClient() => new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        ActivityHeadersPropagator = null,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    });

    public async Task<PushSendResult> SendAsync(PushTarget target, PushMessage message, CancellationToken cancellationToken = default)
    {
        if (target.Platform != DevicePlatform.Web)
        {
            return PushSendResult.Failed("NotConfigured");
        }

        if (!Uri.TryCreate(target.Token, UriKind.Absolute, out var endpoint) || !_options.Allows(endpoint))
        {
            return PushSendResult.Failed("HostNotAllowed");
        }

        byte[] body;
        try
        {
            body = Encrypt(target, message);
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException or ArgumentException)
        {
            // Mit diesen Schlüsseln kann nie zugestellt werden.
            return PushSendResult.InvalidRegistration;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = new ByteArrayContent(body) };
        request.Content.Headers.ContentEncoding.Add("aes128gcm");
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        request.Headers.Add("TTL", TimeToLiveSeconds);
        request.Headers.TryAddWithoutValidation("Authorization", $"vapid t={CreateToken(endpoint)}, k={_options.PublicKey}");

        using var response = await _http.SendAsync(request, cancellationToken);
        return response.StatusCode switch
        {
            HttpStatusCode.NotFound or HttpStatusCode.Gone => PushSendResult.InvalidRegistration,
            _ when response.IsSuccessStatusCode => PushSendResult.Accepted,
            var status => PushSendResult.Failed($"Http{(int)status}")
        };
    }

    private static byte[] Encrypt(PushTarget target, PushMessage message)
    {
        var receiver = Base64Url.DecodeFromChars(target.P256dh ?? string.Empty);
        var auth = Base64Url.DecodeFromChars(target.Auth ?? string.Empty);
        if (auth.Length != AuthSecretLength)
        {
            throw new FormatException("Das Auth-Geheimnis hat die falsche Länge.");
        }

        var payload = JsonSerializer.SerializeToUtf8Bytes(
            new Dictionary<string, string> { ["title"] = message.Title, ["body"] = message.Body });
        // Neuer Schlüssel und neues Salt je Nachricht.
        using var sender = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        return WebPushEncryption.Encrypt(payload, receiver, auth, sender, RandomNumberGenerator.GetBytes(16));
    }

    private string CreateToken(Uri endpoint)
    {
        var header = Encode(new Dictionary<string, object> { ["typ"] = "JWT", ["alg"] = "ES256" });
        var claims = Encode(new Dictionary<string, object>
        {
            ["aud"] = endpoint.GetLeftPart(UriPartial.Authority),
            ["exp"] = _timeProvider.GetUtcNow().Add(TokenLifetime).ToUnixTimeSeconds(),
            ["sub"] = _options.Subject
        });
        using var key = ECDsa.Create(_signingKey);
        var signature = key.SignData(Encoding.ASCII.GetBytes($"{header}.{claims}"), HashAlgorithmName.SHA256);
        return $"{header}.{claims}.{Base64Url.EncodeToString(signature)}";

        static string Encode(Dictionary<string, object> value)
            => Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(value));
    }

    /// <summary>Prüft beim Start, dass beide Schlüssel zusammengehören und eine Kontaktangabe vorhanden ist.</summary>
    private static ECParameters ReadKeys(WebPushOptions options)
    {
        if (!options.Subject.StartsWith("mailto:", StringComparison.Ordinal)
            && !options.Subject.StartsWith("https:", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Push:WebPush:Subject muss mit mailto: oder https: beginnen.");
        }

        try
        {
            var publicKey = WebPushEncryption.ReadPoint(Base64Url.DecodeFromChars(options.PublicKey));
            var parameters = new ECParameters
            {
                Curve = ECCurve.NamedCurves.nistP256,
                Q = publicKey,
                D = Base64Url.DecodeFromChars(options.PrivateKey)
            };
            var probe = "vapid"u8.ToArray();
            using var signing = ECDsa.Create(parameters);
            using var verifying = ECDsa.Create(new ECParameters { Curve = ECCurve.NamedCurves.nistP256, Q = publicKey });
            if (verifying.VerifyData(probe, signing.SignData(probe, HashAlgorithmName.SHA256), HashAlgorithmName.SHA256))
            {
                return parameters;
            }
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException or ArgumentException)
        {
            // Die Meldung der Ausnahme wird nicht weitergegeben, sie könnte Schlüsselteile enthalten.
        }

        throw new InvalidOperationException(
            "Push:WebPush:PublicKey und Push:WebPush:PrivateKey sind kein zusammengehöriges VAPID-Schlüsselpaar.");
    }
}
