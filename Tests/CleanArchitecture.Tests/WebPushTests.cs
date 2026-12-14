using System.Buffers.Binary;
using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CleanArchitecture.Application.Push;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Infrastructure.Push;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace CleanArchitecture.Tests;

/// <summary>Web-Push-Sender (RFC 8291, RFC 8292, ADR 0009).</summary>
public class WebPushTests
{
    // Öffentliche Beispielwerte aus RFC 8291, Abschnitt 5 – keine Geheimnisse dieser Anwendung.
    private const string Plaintext = "When I grow up, I want to be a watermelon";
    private const string AsPublic = "BP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27mlmlMoZIIgDll6e3vCYLocInmYWAmS6TlzAC8wEqKK6PBru3jl7A8";
    private const string AsPrivate = "yfWPiYE-n46HLnH0KqZOF1fJJU3MYrct3AELtAQ-oRw";
    private const string UaPublic = "BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4";
    private const string UaPrivate = "q1dXpw3UpT5VOmu_cf_v6ih07Aems3njxI-JWgLcM94";
    private const string Salt = "DGv6ra1nlYgDCS1FRnbzlw";
    private const string AuthSecret = "BTBZMqHH6r4Tts7J_aSIgg";
    private const string Body =
        "DGv6ra1nlYgDCS1FRnbzlwAAEABBBP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27mlmlMoZIIgDll6e3vCYLocInmYWAmS6TlzAC8wEqKK6PBru3jl7A_" +
        "yl95bQpu6cVPTpK4Mqgkf1CXztLVBSt2Ks3oZwbuwXPXLWyouBWLVWGNWQexSgSxsj_Qulcy4a-fN";

    private const string Endpoint = "https://fcm.googleapis.com/fcm/send/geheime-kennung";
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 8, 0, 0, TimeSpan.Zero);

    private static byte[] B64(string value) => Base64Url.DecodeFromChars(value);

    private static ECDiffieHellman Key(string publicKey, string privateKey)
        => ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = B64(publicKey)[1..33], Y = B64(publicKey)[33..] },
            D = B64(privateKey)
        });

    private static WebPushOptions Options(IReadOnlyList<string>? allowedHosts = null)
        => new(AsPublic, AsPrivate, "mailto:betrieb@example.test", allowedHosts ?? WebPushOptions.DefaultAllowedHosts);

    private static PushTarget Target(string endpoint = Endpoint, string? p256dh = UaPublic, string? auth = AuthSecret)
        => new(DevicePlatform.Web, endpoint, p256dh, auth);

    private sealed record Sent(Uri Uri, string Authorization, string? Ttl, string Encoding, byte[] Body);

    private sealed class RecordingHandler(HttpStatusCode status) : HttpMessageHandler
    {
        public List<Sent> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(new Sent(
                request.RequestUri!,
                request.Headers.GetValues("Authorization").Single(),
                request.Headers.TryGetValues("TTL", out var ttl) ? ttl.Single() : null,
                request.Content!.Headers.ContentEncoding.Single(),
                await request.Content.ReadAsByteArrayAsync(cancellationToken)));
            return new HttpResponseMessage(status);
        }
    }

    private static (WebPushSender Sender, RecordingHandler Handler) Sender(
        HttpStatusCode status = HttpStatusCode.Created, IReadOnlyList<string>? allowedHosts = null)
    {
        var handler = new RecordingHandler(status);
        return (new WebPushSender(new HttpClient(handler), Options(allowedHosts), new FakeTimeProvider(Now)), handler);
    }

    /// <summary>Entschlüsselt wie der Browser mit dem privaten Schlüssel des Empfängers.</summary>
    private static string Decrypt(byte[] body)
    {
        var salt = body[..16];
        var keyLength = body[20];
        var senderPublic = body[21..(21 + keyLength)];
        var record = body[(21 + keyLength)..];

        using var receiver = Key(UaPublic, UaPrivate);
        using var sender = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = senderPublic[1..33], Y = senderPublic[33..] }
        });
        var secret = receiver.DeriveRawSecretAgreement(sender.PublicKey);
        byte[] info = [.. "WebPush: info\0"u8, .. B64(UaPublic), .. senderPublic];
        var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, secret, 32, B64(AuthSecret), info);
        var key = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 16, salt, "Content-Encoding: aes128gcm\0"u8.ToArray());
        var nonce = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 12, salt, "Content-Encoding: nonce\0"u8.ToArray());

        var plain = new byte[record.Length - 16];
        using var aes = new AesGcm(key, 16);
        aes.Decrypt(nonce, record.AsSpan(..^16), record.AsSpan(record.Length - 16), plain);
        return Encoding.UTF8.GetString(plain.AsSpan(..^1));
    }

    [Test]
    public async Task Encrypt_ReproducesTheExampleOfRfc8291()
    {
        using var sender = Key(AsPublic, AsPrivate);

        var body = WebPushEncryption.Encrypt(Encoding.UTF8.GetBytes(Plaintext), B64(UaPublic), B64(AuthSecret), sender, B64(Salt));

        await Assert.That(Base64Url.EncodeToString(body)).IsEqualTo(Body);
        await Assert.That(BinaryPrimitives.ReadUInt32BigEndian(body.AsSpan(16))).IsEqualTo(4096u);
    }

    [Test]
    public async Task Send_PostsTheEncryptedMessage_WithFreshKeysEachTime()
    {
        var (sender, handler) = Sender();

        var first = await sender.SendAsync(Target(), PushTexts.For("de"));
        await sender.SendAsync(Target(), PushTexts.For("de"));

        await Assert.That(first).IsEqualTo(PushSendResult.Accepted);
        var request = handler.Requests[0];
        await Assert.That(request.Uri).IsEqualTo(new Uri(Endpoint));
        await Assert.That(request.Encoding).IsEqualTo("aes128gcm");
        await Assert.That(request.Ttl).IsEqualTo("86400");
        var message = JsonDocument.Parse(Decrypt(request.Body)).RootElement;
        await Assert.That(message.GetProperty("title").GetString()).IsEqualTo("Neuer Hinweis in der App");
        await Assert.That(message.GetProperty("body").GetString()).IsEqualTo("Neuer Hinweis in der App");
        // Salt und Sender-Schlüssel sind je Nachricht neu.
        await Assert.That(handler.Requests[1].Body[..86]).IsNotEquivalentTo(request.Body[..86]);
    }

    [Test]
    public async Task Send_SignsTheRequestForTheOriginOfThePushService()
    {
        var (sender, handler) = Sender();

        await sender.SendAsync(Target(), PushTexts.For("de"));

        var header = handler.Requests[0].Authorization;
        await Assert.That(header).StartsWith("vapid t=");
        await Assert.That(header).EndsWith($", k={AsPublic}");
        var token = header["vapid t=".Length..header.IndexOf(',')].Split('.');
        using var publicKey = ECDsa.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = B64(AsPublic)[1..33], Y = B64(AsPublic)[33..] }
        });
        await Assert.That(publicKey.VerifyData(
            Encoding.ASCII.GetBytes($"{token[0]}.{token[1]}"), B64(token[2]), HashAlgorithmName.SHA256)).IsTrue();
        var claims = JsonDocument.Parse(B64(token[1])).RootElement;
        await Assert.That(claims.GetProperty("aud").GetString()).IsEqualTo("https://fcm.googleapis.com");
        await Assert.That(claims.GetProperty("sub").GetString()).IsEqualTo("mailto:betrieb@example.test");
        await Assert.That(claims.GetProperty("exp").GetInt64()).IsEqualTo(Now.AddHours(12).ToUnixTimeSeconds());
    }

    [Test]
    [Arguments(HttpStatusCode.OK, PushSendStatus.Accepted, null)]
    [Arguments(HttpStatusCode.NotFound, PushSendStatus.InvalidRegistration, null)]
    [Arguments(HttpStatusCode.Gone, PushSendStatus.InvalidRegistration, null)]
    [Arguments(HttpStatusCode.Forbidden, PushSendStatus.Failed, "Http403")]
    [Arguments(HttpStatusCode.Found, PushSendStatus.Failed, "Http302")]
    [Arguments(HttpStatusCode.TooManyRequests, PushSendStatus.Failed, "Http429")]
    [Arguments(HttpStatusCode.InternalServerError, PushSendStatus.Failed, "Http500")]
    public async Task Send_MapsTheAnswerOfThePushService(HttpStatusCode status, PushSendStatus expected, string? code)
    {
        var (sender, _) = Sender(status);

        var result = await sender.SendAsync(Target(), PushTexts.For("de"));

        await Assert.That(result).IsEqualTo(new PushSendResult(expected, code));
    }

    [Test]
    [Arguments("https://fcm.googleapis.com/x")]
    [Arguments("https://updates.push.services.mozilla.com/wpush/v2/x")]
    [Arguments("https://wns2-par02p.notify.windows.com/w/x")]
    [Arguments("https://web.push.apple.com/x")]
    public async Task Send_ReachesTheKnownPushServices(string endpoint)
    {
        var (sender, handler) = Sender();

        await sender.SendAsync(Target(endpoint), PushTexts.For("de"));

        await Assert.That(handler.Requests).Count().IsEqualTo(1);
    }

    [Test]
    [Arguments("https://push.example.test/x")]
    [Arguments("https://evilfcm.googleapis.com/x")]
    [Arguments("https://fcm.googleapis.com.example.test/x")]
    [Arguments("https://notify.windows.com.example.test/x")]
    [Arguments("https://evilpush.apple.com/x")]
    [Arguments("http://fcm.googleapis.com/x")]
    public async Task Send_NeverContactsOtherHosts(string endpoint)
    {
        var (sender, handler) = Sender();

        var result = await sender.SendAsync(Target(endpoint), PushTexts.For("de"));

        await Assert.That(result).IsEqualTo(PushSendResult.Failed("HostNotAllowed"));
        await Assert.That(handler.Requests).IsEmpty();
    }

    [Test]
    public async Task Send_ConfiguredHostsReplaceTheDefaults()
    {
        var (sender, handler) = Sender(allowedHosts: ["push.example.test"]);

        await sender.SendAsync(Target("https://push.example.test/x"), PushTexts.For("de"));
        var other = await sender.SendAsync(Target(), PushTexts.For("de"));

        await Assert.That(handler.Requests).Count().IsEqualTo(1);
        await Assert.That(other.ErrorCode).IsEqualTo("HostNotAllowed");
    }

    [Test]
    [Arguments(null, AuthSecret)]
    [Arguments("kein-schluessel", AuthSecret)]
    [Arguments("%%%", AuthSecret)]
    [Arguments(UaPublic, "kurz")]
    public async Task Send_UnusableKeys_InvalidatesTheRegistration(string? p256dh, string auth)
    {
        var (sender, handler) = Sender();

        var result = await sender.SendAsync(Target(p256dh: p256dh, auth: auth), PushTexts.For("de"));

        await Assert.That(result).IsEqualTo(PushSendResult.InvalidRegistration);
        await Assert.That(handler.Requests).IsEmpty();
    }

    [Test]
    [Arguments(DevicePlatform.Ios)]
    [Arguments(DevicePlatform.Android)]
    public async Task Send_OtherPlatforms_HaveNoSenderYet(DevicePlatform platform)
    {
        var (sender, handler) = Sender();

        var result = await sender.SendAsync(new PushTarget(platform, "token", null, null), PushTexts.For("de"));

        await Assert.That(result).IsEqualTo(PushSendResult.Failed("NotConfigured"));
        await Assert.That(handler.Requests).IsEmpty();
    }

    [Test]
    public async Task HttpClient_FollowsNoRedirect_AndRecordsNoTraceWithTheAddress()
    {
        var activities = new ConcurrentBag<string>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "System.Net.Http",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity => activities.Add(string.Join(' ', activity.TagObjects.Select(t => t.Value)))
        };
        ActivitySource.AddActivityListener(listener);

        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var serving = Task.Run(async () =>
        {
            using var connection = await server.AcceptTcpClientAsync();
            var stream = connection.GetStream();
            _ = await stream.ReadAsync(new byte[4096]);
            await stream.WriteAsync("HTTP/1.1 302 Found\r\nLocation: /anderswo\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"u8.ToArray());
        });

        using var http = WebPushSender.CreateHttpClient();
        using var response = await http.GetAsync($"http://127.0.0.1:{((IPEndPoint)server.LocalEndpoint).Port}/geheime-kennung-302");
        await serving;

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Found);
        await Assert.That(activities.Where(a => a.Contains("geheime-kennung-302"))).IsEmpty();
    }

    [Test]
    public async Task Startup_WithVapidKeys_UsesTheWebPushSender_AndAllowsProduction()
    {
        await using var factory = new ApiFactory(settings: new Dictionary<string, string>
        {
            ["Push:WebPush:PublicKey"] = AsPublic,
            ["Push:WebPush:PrivateKey"] = AsPrivate,
            ["Push:WebPush:Subject"] = "mailto:betrieb@example.test"
        });

        var sender = factory.Services.GetRequiredService<IPushSender>();

        await Assert.That(sender).IsTypeOf<WebPushSender>();
        PushStartupCheck.Validate(new PushOptions(true), isProduction: true, sender);
    }

    [Test]
    public async Task Startup_WithoutPrivateKey_HasNoSender()
    {
        await using var factory = new ApiFactory();

        await Assert.That(factory.Services.GetRequiredService<IPushSender>()).IsTypeOf<UnconfiguredPushSender>();
    }

    [Test]
    [Arguments("", AsPrivate, "mailto:betrieb@example.test")]
    [Arguments(UaPublic, AsPrivate, "mailto:betrieb@example.test")]
    [Arguments(AsPublic, "kaputt", "mailto:betrieb@example.test")]
    [Arguments(AsPublic, AsPrivate, "")]
    [Arguments(AsPublic, AsPrivate, "betrieb")]
    public async Task Options_IncompleteOrMismatchedKeys_AreRejected(string publicKey, string privateKey, string subject)
    {
        await Assert.That(() => new WebPushSender(
                new HttpClient(), new WebPushOptions(publicKey, privateKey, subject, WebPushOptions.DefaultAllowedHosts),
                TimeProvider.System))
            .Throws<InvalidOperationException>();
    }
}
