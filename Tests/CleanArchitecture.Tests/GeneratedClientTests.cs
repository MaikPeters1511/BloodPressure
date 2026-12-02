using System.Net;
using System.Net.Http.Json;
using CleanArchitecture.Contracts;
using Refit;

namespace CleanArchitecture.Tests;

/// <summary>
/// Refit 17 liest und schreibt JSON über generierte Clients mit Source-Generator-Metadaten (<see cref="ContractsJsonContext"/>),
/// ohne Reflektion. Diese Tests laufen so wie die Apps (generierter Client plus JSON-Kontext) gegen die echte API und PostgreSQL;
/// ein Typ, den der Kontext nicht kennt, würde hier mit einer NotSupportedException scheitern.
/// </summary>
[Category("Integration")]
[ClassDataSource<PostgresFixture>(Shared = SharedType.PerTestSession)]
public class GeneratedClientTests(PostgresFixture postgres)
{
    private static T Client<T>(HttpClient http) where T : class => RestService.ForGenerated<T>(http, ContractsJsonContext.Default);

    [Test]
    public async Task BloodPressureClient_RoundTripsAllMeasurementTypes()
    {
        await using var factory = await RealApiHarness.StartAsync(postgres);
        var http = await RealApiHarness.SignInAsync(factory, "gen1@example.test");
        var api = Client<IBloodPressureApi>(http);
        var measured = new DateTime(2026, 11, 4, 8, 0, 0, DateTimeKind.Utc);

        var created = await api.CreateAsync(new BloodPressureRequest(185, 115, measured, 70, 97));
        var loaded = await api.GetByIdAsync(created.Id);
        var page = await api.GetAllAsync(page: 1, pageSize: 10);
        var statistics = await api.GetStatisticsAsync(interval: StatisticsQuery.Day);

        await Assert.That(loaded.Systolisch).IsEqualTo(185);
        await Assert.That(page.TotalCount).IsEqualTo(1);
        await Assert.That(page.Items.Single().Id).IsEqualTo(created.Id);
        await Assert.That(statistics.Count).IsEqualTo(1);
        await Assert.That(statistics[0].Systolisch.Average).IsEqualTo(185.0);

        await api.DeleteAsync(created.Id);
        await Assert.That((await api.GetAllAsync()).TotalCount).IsEqualTo(0);
    }

    [Test]
    public async Task ProfileReminderNotificationAndTwoFactorClients_RoundTrip()
    {
        await using var factory = await RealApiHarness.StartAsync(postgres);
        var http = await RealApiHarness.SignInAsync(factory, "gen2@example.test");

        var profile = await Client<IProfileApi>(http).PutAsync(new ProfileDto(42, 183, 82.5m));
        var reminders = await Client<IReminderApi>(http).PutAsync(new ReminderSettingsDto("Europe/Berlin", ["08:00", "20:00"]));
        // Eine kritische Messung erzeugt einen Hinweis.
        await Client<IBloodPressureApi>(http).CreateAsync(new BloodPressureRequest(185, 115, new DateTime(2026, 11, 4, 8, 0, 0, DateTimeKind.Utc), 70, 97));
        var notifications = await Client<INotificationApi>(http).GetAllAsync();
        var twoFactor = await Client<ITwoFactorApi>(http).ManageTwoFactorAsync(new TwoFactorRequest());

        await Assert.That(profile.HeightCm).IsEqualTo(183);
        await Assert.That(profile.WeightKg).IsEqualTo(82.5m);
        await Assert.That(reminders.Times).IsEquivalentTo(["08:00", "20:00"]);
        await Assert.That(notifications.Count).IsEqualTo(1);
        await Assert.That(notifications[0].Type).IsEqualTo("CriticalReading");
        await Assert.That(twoFactor.IsTwoFactorEnabled).IsFalse();
        await Assert.That(twoFactor.SharedKey).IsNotNull().And.IsNotEmpty();
    }

    [Test]
    public async Task AuthClient_ReturnsTokens_AndErrorsCarryTheProblemDetail()
    {
        await using var factory = await RealApiHarness.StartAsync(postgres);
        var http = factory.CreateClient();
        var auth = Client<IAuthApi>(http);
        var password = $"Pw{Guid.NewGuid():N}!aA1";
        await auth.RegisterAsync(new CredentialsRequest("gen3@example.test", password));
        // Die Test-Factory bestätigt die Adresse beim Versand automatisch (siehe ApiFactory).

        var tokens = await auth.LoginAsync(new LoginRequest("gen3@example.test", password));
        var refreshed = await auth.RefreshAsync(new RefreshRequest(tokens.RefreshToken));
        var rejected = await Assert.ThrowsAsync<ApiException>(() => auth.LoginAsync(new LoginRequest("gen3@example.test", "falsch")));
        var problem = await rejected.GetContentAsAsync<ProblemResponse>();

        await Assert.That(tokens.AccessToken).IsNotEmpty();
        await Assert.That(refreshed.AccessToken).IsNotEmpty();
        await Assert.That(rejected.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(problem!.Detail).IsEqualTo("Failed");
    }

    [Test]
    public async Task ValidationErrors_AreReadAsFieldMessages()
    {
        await using var factory = await RealApiHarness.StartAsync(postgres);
        var api = Client<IBloodPressureApi>(await RealApiHarness.SignInAsync(factory, "gen4@example.test"));

        var rejected = await Assert.ThrowsAsync<ApiException>(() =>
            api.CreateAsync(new BloodPressureRequest(9999, 80, new DateTime(2026, 11, 4, 8, 0, 0, DateTimeKind.Utc), 70, 97)));
        var problem = await rejected.GetContentAsAsync<ProblemResponse>();

        await Assert.That(rejected.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(problem!.Errors).IsNotNull();
        await Assert.That(problem.Errors!.Values.SelectMany(m => m).Any()).IsTrue();
    }
}
