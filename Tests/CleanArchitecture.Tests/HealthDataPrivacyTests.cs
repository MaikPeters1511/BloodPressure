using System.Net;
using System.Net.Http.Json;
using CleanArchitecture.Application.Tips;
using CleanArchitecture.Contracts;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Tests;

/// <summary>
/// Sicherheitsprüfung T11.9: Gesundheitsdaten dürfen auch dann nicht ins Log gelangen, wenn eine Anfrage scheitert.
/// Der Fehler wird durch eine entfernte Tabelle erzwungen.
/// </summary>
[Category("Integration")]
[ClassDataSource<PostgresFixture>(Shared = SharedType.PerTestSession)]
public class HealthDataInErrorLogTests(PostgresFixture postgres)
{
    private async Task<(ApiFactory Factory, HttpClient Http)> StartWithoutTableAsync(string table)
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using (var context = PostgresFixture.CreateContext(connectionString))
        {
            await context.Database.MigrateAsync();
        }

        var factory = new ApiFactory(connectionString);
        var http = await RealApiHarness.SignInAsync(factory, "a@example.test");
        await using (var context = PostgresFixture.CreateContext(connectionString))
        {
#pragma warning disable EF1002 // Fester Tabellenname aus dem Test.
            await context.Database.ExecuteSqlRawAsync($"DROP TABLE \"{table}\" CASCADE");
#pragma warning restore EF1002
        }

        return (factory, http);
    }

    private static string Errors(ApiFactory factory) => string.Join('\n', factory.Logs.Entries.Select(e => e.Message));

    [Test]
    public async Task FailedMeasurement_DoesNotLogTheValues()
    {
        var (factory, http) = await StartWithoutTableAsync("BloodPressure");
        await using var _ = factory;

        var response = await http.PostAsJsonAsync("/api/v1/BloodPressure",
            new BloodPressureRequest(187, 113, new DateTime(2026, 11, 20, 7, 30, 0, DateTimeKind.Utc), 141, 93));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.InternalServerError);
        var logs = Errors(factory);
        await Assert.That(logs).DoesNotContain("Systolisch = ");
        await Assert.That(logs).DoesNotContain("Pulse = 141");
    }

    [Test]
    public async Task FailedProfileSave_DoesNotLogTheValues()
    {
        var (factory, http) = await StartWithoutTableAsync("UserProfile");
        await using var _ = factory;

        var response = await http.PutAsJsonAsync("/api/v1/profile", new ProfileDto(47, 183, 117.3m));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.InternalServerError);
        var logs = Errors(factory);
        await Assert.That(logs).DoesNotContain("WeightKg = ");
        await Assert.That(logs).DoesNotContain("HeightCm = ");
    }
}

[Category("Unit")]
public class TimeZoneInputTests
{
    /// <summary>Die Zeitzone kommt vom Client: nur IANA-Kennungen, keine Pfade ins Dateisystem.</summary>
    [Test]
    [Arguments("/usr/share/zoneinfo/Europe/Berlin")]
    [Arguments("Europe/../Europe/Berlin")]
    [Arguments("../zoneinfo/Europe/Berlin")]
    public async Task PathsAreRejected(string id)
    {
        var insight = await new InsightRequestValidator(TimeProvider.System).ValidateAsync(new InsightRequest(TimeZoneId: id));
        var reminder = await new CleanArchitecture.Application.Reminders.ReminderSettingsValidator()
            .ValidateAsync(new ReminderSettingsDto(id, ["08:00"]));

        await Assert.That(insight.IsValid).IsFalse();
        await Assert.That(reminder.IsValid).IsFalse();
    }

    [Test]
    [Arguments("Europe/Berlin")]
    [Arguments("America/Argentina/Buenos_Aires")]
    [Arguments("Etc/GMT+3")]
    [Arguments("UTC")]
    public async Task RealIdsAreAccepted(string id)
    {
        var result = await new InsightRequestValidator(TimeProvider.System).ValidateAsync(new InsightRequest(TimeZoneId: id));

        await Assert.That(result.IsValid).IsTrue();
    }
}
