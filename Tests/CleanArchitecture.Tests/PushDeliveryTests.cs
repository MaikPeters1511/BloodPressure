using System.Net.Http.Json;
using CleanArchitecture.Application.Push;
using CleanArchitecture.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Refit;

namespace CleanArchitecture.Tests;

/// <summary>Outbox für kritische Hinweise (Push-Spec „Push-Zustellung der Hinweise“, ADR 0009) gegen PostgreSQL.</summary>
[Category("Integration")]
[ClassDataSource<PostgresFixture>(Shared = SharedType.PerTestSession)]
public class PushDeliveryTests(PostgresFixture postgres)
{
    private static readonly Dictionary<string, string> Enabled = new()
    {
        ["Push:Enabled"] = "true",
        ["Push:WorkerEnabled"] = "false"
    };

    private readonly FakePushSender _sender = new();

    private Action<IServiceCollection> UseFakeSender => services =>
    {
        services.RemoveAll<IPushSender>();
        services.AddSingleton<IPushSender>(_sender);
    };

    private async Task<ApiFactory> StartAsync()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using (var context = PostgresFixture.CreateContext(connectionString))
        {
            await Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.MigrateAsync(context.Database);
        }

        return new ApiFactory(connectionString, Enabled, UseFakeSender);
    }

    private static async Task<HttpClient> UserWithDevicesAsync(ApiFactory factory, string email, params string[] tokens)
    {
        var http = await RealApiHarness.SignInAsync(factory, email);
        foreach (var token in tokens)
        {
            (await http.PutAsJsonAsync($"/api/v1/devices/{Guid.NewGuid()}", new { platform = "ios", culture = "de", token }))
                .EnsureSuccessStatusCode();
        }

        return http;
    }

    private static Task MeasureCriticalAsync(HttpClient http)
        => RestService.For<IBloodPressureApi>(http).CreateAsync(
            new BloodPressureRequest(185, 115, new DateTime(2026, 11, 4, 8, 0, 0, DateTimeKind.Utc), 70, 97));

    private static async Task DispatchAsync(ApiFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<PushDispatcher>().DispatchDueAsync(CancellationToken.None);
    }

    private static async Task<List<(string Status, int Attempts, DateTime NextAttemptAt, string? LastError)>> DeliveriesAsync(ApiFactory factory)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """SELECT "Status", "Attempts", "NextAttemptAt", "LastError" FROM "PushDelivery" ORDER BY "CreatedAt" """, connection);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<(string, int, DateTime, string?)>();
        while (await reader.ReadAsync())
        {
            rows.Add((reader.GetString(0), reader.GetInt32(1), reader.GetDateTime(2), reader.IsDBNull(3) ? null : reader.GetString(3)));
        }

        return rows;
    }

    private static async Task<long> ScalarAsync(ApiFactory factory, string sql)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync() ?? 0L);
    }

    [Test]
    public async Task CriticalReading_PlansOnePendingDeliveryPerDevice_WithoutSendingYet()
    {
        await using var factory = await StartAsync();
        var http = await UserWithDevicesAsync(factory, "a@example.test", "T1", "T2");

        await MeasureCriticalAsync(http);

        var deliveries = await DeliveriesAsync(factory);
        await Assert.That(deliveries.Select(d => d.Status)).IsEquivalentTo(new[] { "Pending", "Pending" });
        await Assert.That(_sender.Sent).IsEmpty();
    }

    [Test]
    public async Task Dispatch_SendsTheGenericText_AndMarksSent()
    {
        await using var factory = await StartAsync();
        var http = await UserWithDevicesAsync(factory, "a@example.test", "T1");
        await MeasureCriticalAsync(http);

        await DispatchAsync(factory);
        await DispatchAsync(factory);

        var (target, message) = _sender.Sent.Single();
        await Assert.That(target.Token).IsEqualTo("T1");
        await Assert.That(message).IsEqualTo(new PushMessage("Neuer Hinweis in der App", "Neuer Hinweis in der App"));
        await Assert.That((await DeliveriesAsync(factory)).Single().Status).IsEqualTo("Sent");
    }

    [Test]
    public async Task PendingDelivery_IsSentAfterARestart()
    {
        await using var first = await StartAsync();
        var http = await UserWithDevicesAsync(first, "a@example.test", "T1");
        await MeasureCriticalAsync(http);

        await using var restarted = new ApiFactory(first.ConnectionString, Enabled, UseFakeSender);
        await DispatchAsync(restarted);

        await Assert.That(_sender.Sent).Count().IsEqualTo(1);
    }

    [Test]
    public async Task TransientFailure_StaysPendingWithBackoff()
    {
        _sender.Result = _ => PushSendResult.Failed("503");
        await using var factory = await StartAsync();
        var http = await UserWithDevicesAsync(factory, "a@example.test", "T1");
        await MeasureCriticalAsync(http);
        var before = DateTime.UtcNow;

        await DispatchAsync(factory);
        await DispatchAsync(factory); // noch nicht wieder fällig

        var delivery = (await DeliveriesAsync(factory)).Single();
        await Assert.That(delivery.Status).IsEqualTo("Pending");
        await Assert.That(delivery.Attempts).IsEqualTo(1);
        await Assert.That(delivery.LastError).IsEqualTo("503");
        await Assert.That(delivery.NextAttemptAt).IsGreaterThan(before.AddSeconds(50));
        await Assert.That(delivery.NextAttemptAt).IsLessThan(before.AddSeconds(90));
        await Assert.That(_sender.Sent).Count().IsEqualTo(1);
    }

    [Test]
    [Arguments("""UPDATE "PushDelivery" SET "Attempts" = 7""")]
    [Arguments("""UPDATE "PushDelivery" SET "CreatedAt" = now() - interval '25 hours'""")]
    public async Task ExhaustedDelivery_IsFailed_AndLoggedWithoutToken(string prepare)
    {
        _sender.Result = _ => PushSendResult.Failed("503");
        await using var factory = await StartAsync();
        var http = await UserWithDevicesAsync(factory, "a@example.test", "geheimes-token");
        await MeasureCriticalAsync(http);
        await ScalarAsync(factory, prepare);

        await DispatchAsync(factory);

        await Assert.That((await DeliveriesAsync(factory)).Single().Status).IsEqualTo("Failed");
        var warnings = factory.Logs.Entries.Where(e => e.Level == Microsoft.Extensions.Logging.LogLevel.Warning).ToList();
        await Assert.That(warnings.Any(e => e.Message.Contains("Push"))).IsTrue();
        await Assert.That(factory.Logs.Entries.Any(e => e.Message.Contains("geheimes-token"))).IsFalse();
    }

    [Test]
    public async Task TwoDispatchers_SendEveryDeliveryOnce()
    {
        _sender.Duration = TimeSpan.FromMilliseconds(100);
        await using var factory = await StartAsync();
        var http = await UserWithDevicesAsync(factory, "a@example.test", "T1", "T2", "T3", "T4");
        await MeasureCriticalAsync(http);

        await Task.WhenAll(DispatchAsync(factory), DispatchAsync(factory));

        await Assert.That(_sender.Sent.Select(s => s.Target.Token)).IsEquivalentTo(new[] { "T1", "T2", "T3", "T4" });
    }

    [Test]
    public async Task InvalidRegistration_DeletesTheDevice()
    {
        _sender.Result = _ => PushSendResult.InvalidRegistration;
        await using var factory = await StartAsync();
        var http = await UserWithDevicesAsync(factory, "a@example.test", "T1");
        await MeasureCriticalAsync(http);

        await DispatchAsync(factory);

        await Assert.That(await ScalarAsync(factory, """SELECT count(*) FROM "DeviceRegistration" """)).IsEqualTo(0L);
        await Assert.That(await DeliveriesAsync(factory)).IsEmpty();
    }

    [Test]
    public async Task SenderException_KeepsMeasurementAndDelivery_AndDoesNotLogTheToken()
    {
        _sender.Result = target => throw new InvalidOperationException($"Fehler für {target.Token}");
        await using var factory = await StartAsync();
        var http = await UserWithDevicesAsync(factory, "a@example.test", "geheimes-token");
        await MeasureCriticalAsync(http);

        await DispatchAsync(factory);

        var delivery = (await DeliveriesAsync(factory)).Single();
        await Assert.That(delivery.Status).IsEqualTo("Pending");
        await Assert.That(delivery.LastError).IsEqualTo(nameof(InvalidOperationException));
        await Assert.That((await RestService.For<INotificationApi>(http).GetAllAsync()).Count).IsEqualTo(1);
        await Assert.That(factory.Logs.Entries.Any(e => e.Message.Contains("geheimes-token"))).IsFalse();
    }

    [Test]
    public async Task DeviceMovingToAnotherUser_DropsItsPendingDeliveries()
    {
        await using var factory = await StartAsync();
        var userA = await UserWithDevicesAsync(factory, "a@example.test", "T1");
        await MeasureCriticalAsync(userA);

        await UserWithDevicesAsync(factory, "b@example.test", "T1");
        await DispatchAsync(factory);

        await Assert.That(_sender.Sent).IsEmpty();
    }

    [Test]
    public async Task SameInstallationSigningInAsAnotherUser_DropsPendingDeliveries()
    {
        await using var factory = await StartAsync();
        var userA = await RealApiHarness.SignInAsync(factory, "a@example.test");
        var userB = await RealApiHarness.SignInAsync(factory, "b@example.test");
        var id = Guid.NewGuid();
        var body = new { platform = "ios", culture = "de", token = "T1" };
        (await userA.PutAsJsonAsync($"/api/v1/devices/{id}", body)).EnsureSuccessStatusCode();
        await MeasureCriticalAsync(userA);

        (await userB.PutAsJsonAsync($"/api/v1/devices/{id}", body)).EnsureSuccessStatusCode();
        await DispatchAsync(factory);

        await Assert.That(_sender.Sent).IsEmpty();
        await Assert.That(await DeliveriesAsync(factory)).IsEmpty();
    }

    [Test]
    public async Task Disabled_PlansAndSendsNothing()
    {
        await using var enabled = await StartAsync();
        await UserWithDevicesAsync(enabled, "a@example.test", "T1");
        await using var disabled = new ApiFactory(enabled.ConnectionString, new Dictionary<string, string>(), UseFakeSender);
        // Die Registrierung stammt aus der Zeit mit Push; sie wird dem Nutzer zugeordnet, der jetzt misst.
        var client = await RealApiHarness.SignInAsync(disabled, "b@example.test");
        await ScalarAsync(disabled, """UPDATE "DeviceRegistration" SET "UserId" = (SELECT "Id" FROM "AspNetUsers" WHERE "Email" = 'b@example.test')""");
        await MeasureCriticalAsync(client);
        await DispatchAsync(disabled);

        await Assert.That(await DeliveriesAsync(disabled)).IsEmpty();
        await Assert.That(_sender.Sent).IsEmpty();
    }

    [Test]
    public async Task Maintenance_RemovesRegistrationsOlderThanTheLifetime()
    {
        await using var factory = await StartAsync();
        await UserWithDevicesAsync(factory, "a@example.test", "alt", "neu");
        await ScalarAsync(factory, """UPDATE "DeviceRegistration" SET "UpdatedAt" = now() - interval '61 days' WHERE "Token" = 'alt'""");

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<PushDispatcher>().RemoveExpiredRegistrationsAsync(CancellationToken.None);
        }

        await Assert.That(await ScalarAsync(factory, """SELECT count(*) FROM "DeviceRegistration" WHERE "Token" = 'neu'""")).IsEqualTo(1L);
        await Assert.That(await ScalarAsync(factory, """SELECT count(*) FROM "DeviceRegistration" """)).IsEqualTo(1L);
    }

    [Test]
    public async Task DeleteAllForUser_RemovesDevicesAndOpenDeliveries_OnlyForThatUser()
    {
        await using var factory = await StartAsync();
        var userA = await UserWithDevicesAsync(factory, "a@example.test", "A1", "A2");
        await UserWithDevicesAsync(factory, "b@example.test", "B1");
        await MeasureCriticalAsync(userA);
        await using var context = PostgresFixture.CreateContext(factory.ConnectionString!);
        var userId = context.Users.Single(u => u.Email == "a@example.test").Id;

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<CleanArchitecture.Domain.IRepository.IDeviceRepository>()
                .DeleteAllForUserAsync(userId);
        }

        await Assert.That(await ScalarAsync(factory, """SELECT count(*) FROM "DeviceRegistration" """)).IsEqualTo(1L);
        await Assert.That(await DeliveriesAsync(factory)).IsEmpty();
    }
}
