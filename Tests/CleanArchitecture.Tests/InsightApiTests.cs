using System.Net;
using System.Net.Http.Json;
using CleanArchitecture.Contracts;
using Refit;

namespace CleanArchitecture.Tests;

/// <summary>Endpunkte der persönlichen Tipps (Epic 11, T11.6 ohne Modell).</summary>
[Category("Integration")]
[ClassDataSource<PostgresFixture>(Shared = SharedType.PerTestSession)]
public class InsightApiTests(PostgresFixture postgres)
{
    private static readonly Dictionary<string, string> Enabled = new() { ["Insights:Enabled"] = "true" };

    private Task<ApiFactory> StartAsync(IReadOnlyDictionary<string, string>? settings = null)
        => RealApiHarness.StartAsync(postgres, settings ?? Enabled);

    private static async Task<(HttpClient Http, IInsightApi Api)> SignInAsync(ApiFactory factory, string email, bool consent = true)
    {
        var http = await RealApiHarness.SignInAsync(factory, email);
        var api = RestService.For<IInsightApi>(http);
        if (consent)
        {
            await api.SetConsentAsync(new InsightConsentRequest(true));
        }

        return (http, api);
    }

    /// <summary>Legt Messungen an den letzten Tagen an, jeweils zur angegebenen UTC-Uhrzeit.</summary>
    private static async Task MeasureAsync(HttpClient http, int count, int systolic, int diastolic, double utcHour = 10.5, int daysAgo = 1)
    {
        var api = RestService.For<IBloodPressureApi>(http);
        for (var i = 0; i < count; i++)
        {
            var time = DateTime.SpecifyKind(DateTime.UtcNow.Date.AddDays(-daysAgo - i).AddHours(utcHour), DateTimeKind.Utc);
            await api.CreateAsync(new BloodPressureRequest(systolic, diastolic, time, 70, 97));
        }
    }

    private static async Task<HttpStatusCode> StatusOf(Func<Task> call)
    {
        try
        {
            await call();
            return HttpStatusCode.OK;
        }
        catch (ApiException ex)
        {
            return ex.StatusCode;
        }
    }

    [Test]
    public async Task ByDefault_TheFeatureIsOff_AndEveryCallReturns404()
    {
        await using var factory = await StartAsync(new Dictionary<string, string>());
        var (_, api) = await SignInAsync(factory, "off@example.test", consent: false);

        await Assert.That(await StatusOf(() => api.GetConsentAsync())).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await StatusOf(() => api.SetConsentAsync(new InsightConsentRequest(true)))).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await StatusOf(() => api.GenerateAsync(new InsightRequest()))).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task WithoutSignIn_Returns401()
    {
        await using var factory = await StartAsync();

        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/insights", new { });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task WithoutConsent_Returns403()
    {
        await using var factory = await StartAsync();
        var (_, api) = await SignInAsync(factory, "a@example.test", consent: false);

        await Assert.That(await api.GetConsentAsync()).IsEqualTo(new InsightConsentDto(false, null));
        await Assert.That(await StatusOf(() => api.GenerateAsync(new InsightRequest()))).IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Consent_IsStoredWithTime_AndCanBeWithdrawn()
    {
        await using var factory = await StartAsync();
        var (_, api) = await SignInAsync(factory, "a@example.test");

        var granted = await api.GetConsentAsync();
        await Assert.That(granted.Granted).IsTrue();
        await Assert.That(granted.GrantedAt).IsNotNull();

        await api.SetConsentAsync(new InsightConsentRequest(false));

        await Assert.That(await api.GetConsentAsync()).IsEqualTo(new InsightConsentDto(false, null));
        await Assert.That(await StatusOf(() => api.GenerateAsync(new InsightRequest()))).IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task SavingTheProfile_KeepsConsent_DeletingItWithdraws()
    {
        await using var factory = await StartAsync();
        var (http, api) = await SignInAsync(factory, "a@example.test");
        var profile = RestService.For<IProfileApi>(http);

        await profile.PutAsync(new ProfileDto(42, 180, 82.5m));
        await Assert.That((await api.GetConsentAsync()).Granted).IsTrue();

        await profile.DeleteAsync();
        await Assert.That((await api.GetConsentAsync()).Granted).IsFalse();
    }

    [Test]
    public async Task HighAverage_GivesRuleBasedTips_DoctorHintAndDisclaimer()
    {
        await using var factory = await StartAsync();
        var (http, api) = await SignInAsync(factory, "a@example.test");
        await MeasureAsync(http, 6, 150, 95);
        await RestService.For<IProfileApi>(http).PutAsync(new ProfileDto(50, 180, 100m));

        var insight = await api.GenerateAsync(new InsightRequest());

        await Assert.That(insight.Source).IsEqualTo("rules");
        await Assert.That(insight.Observations[0]).Contains("150/95");
        await Assert.That(insight.DoctorHint).Contains("135/85");
        await Assert.That(insight.Tips.Select(t => t.Title)).Contains("Gewicht im Blick");
        await Assert.That(insight.Tips.Select(t => t.Category).Distinct()).IsEquivalentTo(new[] { "measuring", "lifestyle" });
        await Assert.That(insight.Disclaimer).Contains("keine Diagnose");
        await Assert.That(insight.PeriodTo - insight.PeriodFrom).IsEqualTo(TimeSpan.FromDays(30));
    }

    [Test]
    public async Task FewReadings_AskForMore_WithoutTips()
    {
        await using var factory = await StartAsync();
        var (http, api) = await SignInAsync(factory, "a@example.test");
        await MeasureAsync(http, 2, 118, 70);

        var insight = await api.GenerateAsync(new InsightRequest());

        await Assert.That(insight.Observations.Single()).Contains("zu wenige");
        await Assert.That(insight.Tips).IsEmpty();
        await Assert.That(insight.DoctorHint).IsNull();
    }

    [Test]
    public async Task OnlyOwnReadings_AreEvaluated()
    {
        await using var factory = await StartAsync();
        var (other, _) = await SignInAsync(factory, "other@example.test");
        await MeasureAsync(other, 6, 190, 120);
        var (_, api) = await SignInAsync(factory, "a@example.test");

        var insight = await api.GenerateAsync(new InsightRequest());

        await Assert.That(insight.DoctorHint).IsNull();
        await Assert.That(insight.Observations.Single()).Contains("zu wenige");
    }

    [Test]
    public async Task PreviousPeriod_IsUsedForTheTrend_AndEnglishIsAvailable()
    {
        await using var factory = await StartAsync();
        var (http, api) = await SignInAsync(factory, "a@example.test");
        await MeasureAsync(http, 6, 130, 80);
        await MeasureAsync(http, 6, 120, 78, daysAgo: 35);

        var insight = await api.GenerateAsync(new InsightRequest(Language: "en"));

        await Assert.That(insight.Observations).Contains("Your systolic value rose by 10 mmHg compared with the previous period.");
        await Assert.That(insight.Disclaimer).StartsWith("This is general information");
    }

    [Test]
    [Arguments("UTC", true)]
    [Arguments("Europe/Berlin", false)]
    public async Task MeasuringTimes_FollowTheRequestedTimeZone(string timeZone, bool expectMorningTip)
    {
        await using var factory = await StartAsync();
        var (http, api) = await SignInAsync(factory, "a@example.test");
        await MeasureAsync(http, 12, 118, 68, utcHour: 10.5); // 10:30 UTC = vormittags; in Berlin 11:30 oder 12:30

        var insight = await api.GenerateAsync(new InsightRequest(TimeZoneId: timeZone));

        await Assert.That(insight.Tips.Any(t => t.Title == "Zu zwei Tageszeiten messen")).IsEqualTo(expectMorningTip);
    }

    [Test]
    [Arguments("{\"language\":\"fr\"}", "language")]
    [Arguments("{\"timeZoneId\":\"Mond/Basis\"}", "timeZoneId")]
    [Arguments("{\"from\":\"2026-11-01T00:00:00Z\",\"to\":\"2026-10-01T00:00:00Z\"}", "from")]
    [Arguments("{\"from\":\"2020-01-01T00:00:00Z\",\"to\":\"2026-10-01T00:00:00Z\"}", "from")]
    public async Task InvalidInput_Returns400_NamingTheField(string json, string field)
    {
        await using var factory = await StartAsync();
        var (http, _) = await SignInAsync(factory, "a@example.test");

        var response = await http.PostAsync("/api/v1/insights", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await response.Content.ReadAsStringAsync()).Contains($"\"{field}\"");
    }

    [Test]
    public async Task Logs_ContainNeitherValuesNorTexts()
    {
        await using var factory = await StartAsync();
        var (http, api) = await SignInAsync(factory, "a@example.test");
        await MeasureAsync(http, 6, 187, 113);

        await api.GenerateAsync(new InsightRequest());

        var logs = string.Join('\n', factory.Logs.Entries.Select(e => e.Message));
        await Assert.That(logs).DoesNotContain("187/113");
        await Assert.That(logs).DoesNotContain("Notruf");
    }
}
