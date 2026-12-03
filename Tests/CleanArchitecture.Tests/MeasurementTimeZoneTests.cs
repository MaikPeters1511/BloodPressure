using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using CleanArchitecture.Contracts;
using Refit;

namespace CleanArchitecture.Tests;

/// <summary>Messzeiten kommen mit <c>Z</c>, mit Versatz oder ohne Angabe (gilt als UTC) und werden immer als UTC gespeichert.</summary>
[Category("Integration")]
[ClassDataSource<PostgresFixture>(Shared = SharedType.PerTestSession)]
public class MeasurementTimeZoneTests(PostgresFixture postgres)
{
    private static StringContent Body(string dateTime) => new(
        $$"""{"systolisch":120,"diastolisch":80,"dateTime":"{{dateTime}}","pulse":65,"oxygen":98}""", Encoding.UTF8, "application/json");

    private static readonly DateTime Expected = new(2026, 11, 20, 7, 30, 0, DateTimeKind.Utc);

    [Test]
    [Arguments("2026-11-20T07:30:00Z")]
    [Arguments("2026-11-20T07:30:00+00:00")]
    [Arguments("2026-11-20T09:30:00+02:00")]
    [Arguments("2026-11-20T02:30:00-05:00")]
    [Arguments("2026-11-20T07:30:00")]
    public async Task Create_StoresTheSameInstantInUtc(string sent)
    {
        await using var factory = await RealApiHarness.StartAsync(postgres);
        var http = await RealApiHarness.SignInAsync(factory, "a@example.test");

        var response = await http.PostAsync("/api/v1/BloodPressure", Body(sent));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        var stored = (await RestService.For<IBloodPressureApi>(http).GetAllAsync()).Items.Single();
        await Assert.That(stored.DateTime.ToUniversalTime()).IsEqualTo(Expected);
    }

    [Test]
    [Arguments("2026-11-20T07:30:00+00:00")]
    [Arguments("2026-11-20T09:30:00+02:00")]
    [Arguments("2026-11-20T02:30:00-05:00")]
    [Arguments("2026-11-20T07:30:00")]
    public async Task Update_StoresTheSameInstantInUtc(string sent)
    {
        await using var factory = await RealApiHarness.StartAsync(postgres);
        var http = await RealApiHarness.SignInAsync(factory, "a@example.test");
        var api = RestService.For<IBloodPressureApi>(http);
        var created = await api.CreateAsync(new BloodPressureRequest(120, 80, Expected.AddDays(-1), 65, 98));

        var response = await http.PutAsync($"/api/v1/BloodPressure/{created.Id}", Body(sent));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That((await api.GetByIdAsync(created.Id)).DateTime.ToUniversalTime()).IsEqualTo(Expected);
    }

    /// <summary>Die Prüfung "nicht in der Zukunft" muss den Zeitpunkt vergleichen, nicht die Uhrzeit der Schreibweise.</summary>
    [Test]
    [Arguments(-1, 14, HttpStatusCode.Created)]
    [Arguments(-1, -11, HttpStatusCode.Created)]
    [Arguments(180, -11, HttpStatusCode.BadRequest)]
    [Arguments(180, 14, HttpStatusCode.BadRequest)]
    public async Task FutureCheck_ComparesTheInstant(int minutesFromNow, int offsetHours, HttpStatusCode expected)
    {
        await using var factory = await RealApiHarness.StartAsync(postgres);
        var http = await RealApiHarness.SignInAsync(factory, "a@example.test");
        var sent = DateTimeOffset.UtcNow.AddMinutes(minutesFromNow).ToOffset(TimeSpan.FromHours(offsetHours))
            .ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);

        var response = await http.PostAsync("/api/v1/BloodPressure", Body(sent));

        await Assert.That(response.StatusCode).IsEqualTo(expected);
    }
}
