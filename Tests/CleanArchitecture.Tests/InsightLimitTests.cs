using CleanArchitecture.Application.Tips;
using CleanArchitecture.Contracts;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Presentation.API.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace CleanArchitecture.Tests;

/// <summary>Requirement „Last begrenzen“ (Epic 11): gilt für Modellaufrufe; die Regel-Tipps sind jederzeit möglich.</summary>
[Category("Unit")]
public class InsightLimitTests
{
    private static readonly DateTime Start = new(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);

    private sealed class App
    {
        private readonly Dictionary<string, (FakeProfiles Profiles, FakeBloodPressureRepository Readings)> _users = [];

        public App(IInsightGenerator generator, int maxConcurrent = 2)
        {
            Time = new FakeTimeProvider(Start);
            Model = new ModelTips(
                generator, new InsightModelOptions(true, TimeSpan.FromSeconds(30)) { Cooldown = TimeSpan.FromMinutes(10), MaxConcurrent = maxConcurrent },
                NullLogger<ModelTips>.Instance, Time);
        }

        public FakeTimeProvider Time { get; }
        public ModelTips Model { get; }

        public async Task MeasureAsync(string user, int systolic = 138)
        {
            if (!_users.TryGetValue(user, out var data))
            {
                var profile = new UserProfile { UserId = user };
                profile.SetInsightsConsent(true, Start);
                _users[user] = data = (new FakeProfiles(profile), new FakeBloodPressureRepository());
            }

            for (var i = 0; i < 6; i++)
            {
                await data.Readings.AddAsync(new BloodPressure
                    { UserId = user, Systolisch = systolic, Diastolisch = 84, Pulse = 70, Oxygen = 97, DateTime = Start.AddDays(-i - 1) });
            }
        }

        public async Task<InsightDto> AskAsync(string user, string language = "de")
            => (await InsightsHandler.Handle(
                new GenerateInsights(user, new InsightRequest(Language: language)), _users[user].Profiles, _users[user].Readings, Model, Time,
                CancellationToken.None))!;
    }

    private static FakeGenerator Good() => new(FakeGenerator.Says(ModelAnswers.Good));

    [Test]
    public async Task UnchangedData_ComesFromTheCache()
    {
        var generator = Good();
        var app = new App(generator);
        await app.MeasureAsync("a");
        var first = await app.AskAsync("a");
        app.Time.Advance(TimeSpan.FromHours(1));

        var second = await app.AskAsync("a");

        await Assert.That(generator.Prompts.Count).IsEqualTo(1);
        await Assert.That(second.Source).IsEqualTo("model");
        await Assert.That(second.Tips).IsEquivalentTo(first.Tips);
    }

    [Test]
    public async Task ChangedData_WithinTheCooldown_GetsRuleTipsWithTheWaitingTime()
    {
        var generator = Good();
        var app = new App(generator);
        await app.MeasureAsync("a");
        await app.AskAsync("a");
        await app.MeasureAsync("a", 150);
        app.Time.Advance(TimeSpan.FromMinutes(4));

        var result = await app.AskAsync("a");

        await Assert.That(generator.Prompts.Count).IsEqualTo(1);
        await Assert.That(result.Source).IsEqualTo("rules");
        await Assert.That(result.Tips).IsNotEmpty();
        await Assert.That(result.Observations.Last()).Contains("in 6 Minuten");
    }

    [Test]
    public async Task AfterTheCooldown_ChangedData_AsksTheModelAgain()
    {
        var generator = Good();
        var app = new App(generator);
        await app.MeasureAsync("a");
        await app.AskAsync("a");
        await app.MeasureAsync("a", 150);
        app.Time.Advance(TimeSpan.FromMinutes(10));

        await Assert.That((await app.AskAsync("a")).Source).IsEqualTo("model");
        await Assert.That(generator.Prompts.Count).IsEqualTo(2);
    }

    [Test]
    public async Task FailedCalls_DoNotStartTheCooldown()
    {
        var generator = new FakeGenerator(FakeGenerator.Says("kaputt"), FakeGenerator.Says("kaputt"), FakeGenerator.Says(ModelAnswers.Good));
        var app = new App(generator);
        await app.MeasureAsync("a");
        await app.AskAsync("a");

        await Assert.That((await app.AskAsync("a")).Source).IsEqualTo("model");
    }

    [Test]
    public async Task Forgetting_DropsTheCachedTips_ButKeepsTheCooldown()
    {
        var generator = Good();
        var app = new App(generator);
        await app.MeasureAsync("a");
        await app.AskAsync("a");

        app.Model.Forget("a");
        var result = await app.AskAsync("a");

        await Assert.That(result.Source).IsEqualTo("rules");
        await Assert.That(generator.Prompts.Count).IsEqualTo(1);
    }

    [Test]
    public async Task UsersDoNotShareCacheOrCooldown()
    {
        var generator = Good();
        var app = new App(generator);
        await app.MeasureAsync("a");
        await app.MeasureAsync("b");

        await app.AskAsync("a");
        await app.AskAsync("b");

        await Assert.That(generator.Prompts.Count).IsEqualTo(2);
    }

    [Test]
    public async Task TooManyConcurrentCalls_AreRejectedWithAWaitingTime()
    {
        var gate = new TaskCompletionSource<string>();
        var app = new App(new FakeGenerator(_ => gate.Task, FakeGenerator.Says(ModelAnswers.Good)), maxConcurrent: 1);
        await app.MeasureAsync("a");
        await app.MeasureAsync("b");
        var first = app.AskAsync("a");

        var busy = await Assert.That(async () => await app.AskAsync("b")).Throws<ModelBusyException>();
        gate.SetResult(ModelAnswers.Good);

        await Assert.That(busy!.RetryAfter).IsGreaterThan(TimeSpan.Zero);
        await Assert.That((await first).Source).IsEqualTo("model");
        await Assert.That((await app.AskAsync("b")).Source).IsEqualTo("model");
    }

    [Test]
    public async Task Busy_BecomesA429WithRetryAfter()
    {
        var context = new DefaultHttpContext { Response = { Body = new MemoryStream() } };

        await new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance)
            .TryHandleAsync(context, new ModelBusyException(TimeSpan.FromSeconds(30)), CancellationToken.None);

        await Assert.That(context.Response.StatusCode).IsEqualTo(429);
        await Assert.That(context.Response.Headers.RetryAfter.ToString()).IsEqualTo("30");
    }
}
