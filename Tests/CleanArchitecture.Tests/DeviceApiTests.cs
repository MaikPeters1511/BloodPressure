using System.Net;
using System.Net.Http.Json;
using CleanArchitecture.Contracts;
using Npgsql;

namespace CleanArchitecture.Tests;

/// <summary>Geräte-Registrierung für Push (Push-Spec, Requirement „Geräte-Token und Web-Subscriptions verwalten“).</summary>
[Category("Integration")]
[ClassDataSource<PostgresFixture>(Shared = SharedType.PerTestSession)]
public class DeviceApiTests(PostgresFixture postgres)
{
    private static readonly Dictionary<string, string> Enabled = new()
    {
        ["Push:Enabled"] = "true",
        ["Push:WorkerEnabled"] = "false"
    };

    private static object Ios(string token, string culture = "de") => new { platform = "ios", culture, token };

    private static object Web(string endpoint, string? p256dh = "key", string? auth = "secret")
        => new { platform = "web", culture = "en", subscription = new { endpoint, keys = new { p256dh, auth } } };

    private static Task<HttpResponseMessage> PutAsync(HttpClient http, Guid id, object body)
        => http.PutAsJsonAsync($"/api/v1/devices/{id}", body);

    private static async Task<List<string>> TokensAsync(ApiFactory factory, string email)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT d."Token" FROM "DeviceRegistration" d JOIN "AspNetUsers" u ON u."Id" = d."UserId"
            WHERE u."Email" = @email ORDER BY d."Token"
            """, connection);
        command.Parameters.AddWithValue("email", email);
        await using var reader = await command.ExecuteReaderAsync();
        var tokens = new List<string>();
        while (await reader.ReadAsync())
        {
            tokens.Add(reader.GetString(0));
        }

        return tokens;
    }

    [Test]
    public async Task ByDefault_PushIsOff_AndTheEndpointsReturn404()
    {
        await using var factory = await RealApiHarness.StartAsync(postgres);
        var http = await RealApiHarness.SignInAsync(factory, "a@example.test");
        var id = Guid.NewGuid();

        await Assert.That((await PutAsync(http, id, Ios("T1"))).StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That((await http.DeleteAsync($"/api/v1/devices/{id}")).StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That((await http.GetAsync("/api/v1/devices/web-push-key")).StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task WithoutSignIn_Returns401()
    {
        await using var factory = await RealApiHarness.StartAsync(postgres, Enabled);
        var http = factory.CreateClient();

        await Assert.That((await PutAsync(http, Guid.NewGuid(), Ios("T1"))).StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That((await http.DeleteAsync($"/api/v1/devices/{Guid.NewGuid()}")).StatusCode)
            .IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Put_Creates_ThenReplacesTheTokenOfTheSameInstallation()
    {
        await using var factory = await RealApiHarness.StartAsync(postgres, Enabled);
        var http = await RealApiHarness.SignInAsync(factory, "a@example.test");
        var id = Guid.NewGuid();

        await Assert.That((await PutAsync(http, id, Ios("T1"))).StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That((await PutAsync(http, id, Ios("T2"))).StatusCode).IsEqualTo(HttpStatusCode.NoContent);

        await Assert.That(await TokensAsync(factory, "a@example.test")).IsEquivalentTo(new[] { "T2" });
    }

    [Test]
    public async Task Put_TokenOfAnotherUser_MovesItToTheCaller()
    {
        await using var factory = await RealApiHarness.StartAsync(postgres, Enabled);
        var userA = await RealApiHarness.SignInAsync(factory, "a@example.test");
        var userB = await RealApiHarness.SignInAsync(factory, "b@example.test");
        await PutAsync(userA, Guid.NewGuid(), Ios("T"));

        await Assert.That((await PutAsync(userB, Guid.NewGuid(), Ios("T"))).StatusCode).IsEqualTo(HttpStatusCode.NoContent);

        await Assert.That(await TokensAsync(factory, "a@example.test")).IsEmpty();
        await Assert.That(await TokensAsync(factory, "b@example.test")).IsEquivalentTo(new[] { "T" });
    }

    [Test]
    public async Task Put_SameInstallationByAnotherUser_MovesItToTheCaller()
    {
        await using var factory = await RealApiHarness.StartAsync(postgres, Enabled);
        var userA = await RealApiHarness.SignInAsync(factory, "a@example.test");
        var userB = await RealApiHarness.SignInAsync(factory, "b@example.test");
        var id = Guid.NewGuid();
        await PutAsync(userA, id, Ios("T"));

        await Assert.That((await PutAsync(userB, id, Ios("T"))).StatusCode).IsEqualTo(HttpStatusCode.NoContent);

        await Assert.That(await TokensAsync(factory, "a@example.test")).IsEmpty();
        await Assert.That(await TokensAsync(factory, "b@example.test")).IsEquivalentTo(new[] { "T" });
    }

    [Test]
    public async Task Put_InstallationTakingTheTokenOfAnotherOne_KeepsOnlyOneRegistration()
    {
        await using var factory = await RealApiHarness.StartAsync(postgres, Enabled);
        var http = await RealApiHarness.SignInAsync(factory, "a@example.test");
        var first = Guid.NewGuid();
        await PutAsync(http, first, Ios("T1"));
        await PutAsync(http, Guid.NewGuid(), Ios("T2"));

        await Assert.That((await PutAsync(http, first, Ios("T2"))).StatusCode).IsEqualTo(HttpStatusCode.NoContent);

        await Assert.That(await TokensAsync(factory, "a@example.test")).IsEquivalentTo(new[] { "T2" });
    }

    [Test]
    public async Task GeneratedClient_RegistersReadsTheKeyAndRemoves()
    {
        var settings = new Dictionary<string, string>(Enabled) { ["Push:WebPush:PublicKey"] = "public-key" };
        await using var factory = await RealApiHarness.StartAsync(postgres, settings);
        var api = Refit.RestService.ForGenerated<IDeviceApi>(
            await RealApiHarness.SignInAsync(factory, "a@example.test"), ContractsJsonContext.Default);
        var id = Guid.NewGuid();

        await api.RegisterAsync(id, new DeviceRegistrationRequest(
            "web", "de", Subscription: new WebPushSubscription("https://push.example.test/1", new WebPushKeys("k", "a"))));
        await Assert.That((await api.GetWebPushKeyAsync()).PublicKey).IsEqualTo("public-key");
        await api.RemoveAsync(id);

        await Assert.That(await TokensAsync(factory, "a@example.test")).IsEmpty();
    }

    [Test]
    public async Task RequestAndCommand_NeverPrintTheSecrets()
    {
        var request = new DeviceRegistrationRequest(
            "web", "de", "geheimes-token",
            new WebPushSubscription("https://push.example.test/geheim", new WebPushKeys("geheim-p256dh", "geheim-auth")));

        var printed = $"{request} {request.Subscription} {request.Subscription!.Keys} " +
                      new CleanArchitecture.Application.Push.RegisterDevice("u1", Guid.Empty, request);

        await Assert.That(printed).DoesNotContain("geheim");
    }

    [Test]
    public async Task Put_SixthDevice_ReplacesTheLeastRecentlyRefreshedOne()
    {
        await using var factory = await RealApiHarness.StartAsync(postgres, Enabled);
        var http = await RealApiHarness.SignInAsync(factory, "a@example.test");
        var ids = Enumerable.Range(1, 5).Select(_ => Guid.NewGuid()).ToList();
        for (var i = 0; i < 5; i++)
        {
            await PutAsync(http, ids[i], Ios($"T{i + 1}"));
        }

        await PutAsync(http, ids[0], Ios("T1")); // erneuert: jetzt ist T2 am längsten nicht aktualisiert

        await Assert.That((await PutAsync(http, Guid.NewGuid(), Ios("T6"))).StatusCode).IsEqualTo(HttpStatusCode.NoContent);

        await Assert.That(await TokensAsync(factory, "a@example.test"))
            .IsEquivalentTo(new[] { "T1", "T3", "T4", "T5", "T6" });
    }

    [Test]
    public async Task Delete_RemovesTheOwnDevice_AndReturns404ForAForeignOne()
    {
        await using var factory = await RealApiHarness.StartAsync(postgres, Enabled);
        var userA = await RealApiHarness.SignInAsync(factory, "a@example.test");
        var userB = await RealApiHarness.SignInAsync(factory, "b@example.test");
        var id = Guid.NewGuid();
        await PutAsync(userA, id, Ios("T"));

        await Assert.That((await userB.DeleteAsync($"/api/v1/devices/{id}")).StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await TokensAsync(factory, "a@example.test")).Count().IsEqualTo(1);
        await Assert.That((await userA.DeleteAsync($"/api/v1/devices/{id}")).StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(await TokensAsync(factory, "a@example.test")).IsEmpty();
    }

    [Test]
    public async Task Put_WebSubscription_IsStoredByItsEndpoint()
    {
        await using var factory = await RealApiHarness.StartAsync(postgres, Enabled);
        var http = await RealApiHarness.SignInAsync(factory, "a@example.test");

        var response = await PutAsync(http, Guid.NewGuid(), Web("https://push.example.test/sub/1"));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(await TokensAsync(factory, "a@example.test")).IsEquivalentTo(new[] { "https://push.example.test/sub/1" });
    }

    [Test]
    [Arguments("""{"platform":"windows","culture":"de","token":"T"}""", "platform")]
    [Arguments("""{"platform":"ios","culture":"fr","token":"T"}""", "culture")]
    [Arguments("""{"platform":"android","culture":"de"}""", "token")]
    [Arguments("""{"platform":"web","culture":"de"}""", "subscription")]
    [Arguments("""{"platform":"web","culture":"de","subscription":{"endpoint":"https://push.example.test/1","keys":{"p256dh":"k"}}}""", "subscription")]
    [Arguments("""{"platform":"web","culture":"de","subscription":{"endpoint":"http://push.example.test/1","keys":{"p256dh":"k","auth":"a"}}}""", "subscription")]
    [Arguments("""{"platform":"web","culture":"de","subscription":{"endpoint":"https://127.0.0.1/1","keys":{"p256dh":"k","auth":"a"}}}""", "subscription")]
    [Arguments("""{"platform":"web","culture":"de","subscription":{"endpoint":"https://localhost/1","keys":{"p256dh":"k","auth":"a"}}}""", "subscription")]
    [Arguments("""{"platform":"web","culture":"de","subscription":{"endpoint":"https://localhost./1","keys":{"p256dh":"k","auth":"a"}}}""", "subscription")]
    [Arguments("""{"platform":"web","culture":"de","subscription":{"endpoint":"https://api.localhost/1","keys":{"p256dh":"k","auth":"a"}}}""", "subscription")]
    [Arguments("""{"platform":"web","culture":"de","subscription":{"endpoint":"https://db.internal/1","keys":{"p256dh":"k","auth":"a"}}}""", "subscription")]
    [Arguments("""{"platform":"web","culture":"de","subscription":{"endpoint":"https://printer.local/1","keys":{"p256dh":"k","auth":"a"}}}""", "subscription")]
    [Arguments("""{"platform":"web","culture":"de","subscription":{"endpoint":"https://router.home.arpa/1","keys":{"p256dh":"k","auth":"a"}}}""", "subscription")]
    [Arguments("""{"platform":"web","culture":"de","subscription":{"endpoint":"https://push.example.test:5432/1","keys":{"p256dh":"k","auth":"a"}}}""", "subscription")]
    public async Task Put_InvalidInput_Returns400WithTheField(string json, string field)
    {
        await using var factory = await RealApiHarness.StartAsync(postgres, Enabled);
        var http = await RealApiHarness.SignInAsync(factory, "a@example.test");

        var response = await http.PutAsync($"/api/v1/devices/{Guid.NewGuid()}",
            new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await response.Content.ReadAsStringAsync()).Contains($"\"{field}\"");
    }

    [Test]
    public async Task WebPushKey_ReturnsTheConfiguredPublicKey()
    {
        var settings = new Dictionary<string, string>(Enabled) { ["Push:WebPush:PublicKey"] = "public-key" };
        await using var factory = await RealApiHarness.StartAsync(postgres, settings);
        var http = await RealApiHarness.SignInAsync(factory, "a@example.test");

        await Assert.That(await http.GetStringAsync("/api/v1/devices/web-push-key")).IsEqualTo("""{"publicKey":"public-key"}""");
    }

    [Test]
    public async Task WebPushKey_WithoutConfiguration_Returns404()
    {
        await using var factory = await RealApiHarness.StartAsync(postgres, Enabled);
        var http = await RealApiHarness.SignInAsync(factory, "a@example.test");

        await Assert.That((await http.GetAsync("/api/v1/devices/web-push-key")).StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }
}
