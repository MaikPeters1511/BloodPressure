using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace CleanArchitecture.Tests;

/// <summary>Enden alle Sitzungen eines Nutzers, erhalten seine Geräte keine Push-Hinweise mehr (Push-Spec).</summary>
[Category("Integration")]
[ClassDataSource<PostgresFixture>(Shared = SharedType.PerTestSession)]
public class PushRegistrationCleanupTests(PostgresFixture postgres)
{
    // Zur Laufzeit erzeugt, kein festes Passwort im Quelltext.
    private static readonly string Password = $"Pw{Guid.NewGuid():N}!aA1";
    private static readonly string NewPassword = $"Neu{Guid.NewGuid():N}!bB2";
    private const string UserA = "a@example.test";
    private const string UserB = "b@example.test";

    private sealed record Api(
        ApiFactory Factory, HttpClient A, HttpClient B, HttpClient Anonymous, CapturingEmailSender Mails) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => Factory.DisposeAsync();

        public async Task<long> DevicesOfAsync(string email)
        {
            await using var connection = new NpgsqlConnection(Factory.ConnectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(
                """
                SELECT COUNT(*) FROM "DeviceRegistration" d JOIN "AspNetUsers" u ON u."Id" = d."UserId" WHERE u."Email" = @email
                """, connection);
            command.Parameters.AddWithValue("email", email);
            return (long)(await command.ExecuteScalarAsync())!;
        }
    }

    /// <summary>Zwei angemeldete Nutzer: A mit zwei registrierten Geräten, B mit einem.</summary>
    private async Task<Api> StartAsync()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using (var context = PostgresFixture.CreateContext(connectionString))
        {
            await context.Database.MigrateAsync();
        }

        var mails = new CapturingEmailSender();
        var factory = new ApiFactory(connectionString,
            new Dictionary<string, string> { ["Push:Enabled"] = "true", ["Push:WorkerEnabled"] = "false" });
        var configured = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailSender<IdentityUser>>();
            services.AddSingleton<IEmailSender<IdentityUser>>(new AccountRecoveryTests.AutoConfirmingCapture(mails, factory));
        }));

        var api = new Api(factory, await SignInAsync(UserA), await SignInAsync(UserB), configured.CreateClient(), mails);
        await RegisterDeviceAsync(api.A, "A1");
        await RegisterDeviceAsync(api.A, "A2");
        await RegisterDeviceAsync(api.B, "B1");
        return api;

        async Task<HttpClient> SignInAsync(string email)
        {
            var http = configured.CreateClient();
            (await http.PostAsJsonAsync("/api/auth/register", new { email, password = Password })).EnsureSuccessStatusCode();
            var login = await http.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
            login.EnsureSuccessStatusCode();
            var tokens = JsonDocument.Parse(await login.Content.ReadAsStringAsync()).RootElement;
            http.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", tokens.GetProperty("accessToken").GetString());
            return http;
        }

        static async Task RegisterDeviceAsync(HttpClient http, string token)
            => (await http.PutAsJsonAsync($"/api/v1/devices/{Guid.NewGuid()}", new { platform = "ios", culture = "de", token }))
                .EnsureSuccessStatusCode();
    }

    private static async Task<string> ResetCodeAsync(Api api)
    {
        (await api.Anonymous.PostAsJsonAsync("/api/auth/forgotPassword", new { email = UserA })).EnsureSuccessStatusCode();
        return WebUtility.HtmlDecode(api.Mails.ResetCodes[0].Code);
    }

    [Test]
    public async Task Logout_RemovesAllDevicesOfThatUserOnly()
    {
        await using var api = await StartAsync();

        (await api.A.PostAsync("/api/auth/logout", null)).EnsureSuccessStatusCode();

        await Assert.That(await api.DevicesOfAsync(UserA)).IsEqualTo(0);
        await Assert.That(await api.DevicesOfAsync(UserB)).IsEqualTo(1);
    }

    [Test]
    public async Task ChangingThePassword_RemovesAllDevicesOfThatUserOnly()
    {
        await using var api = await StartAsync();

        (await api.A.PostAsJsonAsync("/api/auth/manage/info", new { oldPassword = Password, newPassword = NewPassword }))
            .EnsureSuccessStatusCode();

        await Assert.That(await api.DevicesOfAsync(UserA)).IsEqualTo(0);
        await Assert.That(await api.DevicesOfAsync(UserB)).IsEqualTo(1);
    }

    [Test]
    public async Task FailedPasswordChange_KeepsTheDevices()
    {
        await using var api = await StartAsync();

        var response = await api.A.PostAsJsonAsync("/api/auth/manage/info",
            new { oldPassword = "falsch", newPassword = NewPassword });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await api.DevicesOfAsync(UserA)).IsEqualTo(2);
    }

    [Test]
    public async Task ResettingThePassword_RemovesAllDevicesOfThatUserOnly()
    {
        await using var api = await StartAsync();
        var code = await ResetCodeAsync(api);

        (await api.Anonymous.PostAsJsonAsync("/api/auth/resetPassword",
            new { email = UserA, resetCode = code, newPassword = NewPassword })).EnsureSuccessStatusCode();

        await Assert.That(await api.DevicesOfAsync(UserA)).IsEqualTo(0);
        await Assert.That(await api.DevicesOfAsync(UserB)).IsEqualTo(1);
    }

    [Test]
    public async Task ResetWithAnInvalidCode_KeepsTheDevices()
    {
        await using var api = await StartAsync();

        var response = await api.Anonymous.PostAsJsonAsync("/api/auth/resetPassword",
            new { email = UserA, resetCode = "ungueltig", newPassword = NewPassword });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await api.DevicesOfAsync(UserA)).IsEqualTo(2);
    }
}
