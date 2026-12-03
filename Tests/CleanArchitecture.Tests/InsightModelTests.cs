using CleanArchitecture.Application.Tips;
using CleanArchitecture.Contracts;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.IRepository;
using CleanArchitecture.Infrastructure.Insights;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace CleanArchitecture.Tests;

internal sealed class FakeGenerator(params Func<CancellationToken, Task<string>>[] answers) : IInsightGenerator
{
    public List<InsightPrompt> Prompts { get; } = [];

    public Task<string> GenerateAsync(InsightPrompt prompt, CancellationToken cancellationToken)
    {
        Prompts.Add(prompt);
        return answers[Math.Min(Prompts.Count, answers.Length) - 1](cancellationToken);
    }

    public static Func<CancellationToken, Task<string>> Says(string json) => _ => Task.FromResult(json);
}

internal static class ModelAnswers
{
    public const string Good = """{"tips":[{"title":"Mehr zu Fuß","text":"Geh nach dem Essen eine Runde um den Block und nimm die Treppe.","category":"lifestyle"}]}""";

    public static string Tip(string text, string title = "Ein Tipp", string category = "lifestyle")
        => System.Text.Json.JsonSerializer.Serialize(new { tips = new[] { new { title, text, category } } });
}

internal sealed class FakeProfiles(UserProfile? profile) : IUserProfileRepository
{
    public Task<UserProfile?> GetAsync(string userId, CancellationToken cancellationToken = default) => Task.FromResult(profile);
    public Task SaveAsync(UserProfile value, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task DeleteAsync(string userId, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

[Category("Unit")]
public class InsightModelUseTests
{
    private const string UserId = "user-4711-geheim";
    private static readonly DateTime Now = new(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);

    private static async Task<InsightDto> GenerateAsync(
        IInsightGenerator generator, bool useModel = true, int count = 8, int systolic = 138, int diastolic = 86, TimeSpan? timeout = null)
    {
        var profile = new UserProfile { UserId = UserId };
        profile.Apply(52, 180, 95m, Now);
        profile.SetInsightsConsent(true, Now);
        var repository = new FakeBloodPressureRepository();
        for (var i = 0; i < count; i++)
        {
            await repository.AddAsync(new BloodPressure
            {
                UserId = UserId, Systolisch = systolic, Diastolisch = diastolic, Pulse = 71, Oxygen = 97,
                DateTime = Now.AddDays(-i - 1).AddMinutes(-17)
            });
        }

        var model = new ModelTips(generator, new InsightModelOptions(useModel, timeout ?? TimeSpan.FromSeconds(5)), NullLogger<ModelTips>.Instance);
        var result = await InsightsHandler.Handle(
            new GenerateInsights(UserId, new InsightRequest()), new FakeProfiles(profile), repository, model, new FakeTimeProvider(Now), CancellationToken.None);
        return result!;
    }

    [Test]
    public async Task SwitchedOff_TheModelIsNotCalled()
    {
        var generator = new FakeGenerator(FakeGenerator.Says(ModelAnswers.Good));

        var result = await GenerateAsync(generator, useModel: false);

        await Assert.That(generator.Prompts).IsEmpty();
        await Assert.That(result.Source).IsEqualTo("rules");
    }

    [Test]
    public async Task ValidAnswer_ReplacesTheTips_ButNotObservationsHintOrDisclaimer()
    {
        var rules = await GenerateAsync(new FakeGenerator(), useModel: false);

        var result = await GenerateAsync(new FakeGenerator(FakeGenerator.Says(ModelAnswers.Good)));

        await Assert.That(result.Source).IsEqualTo("model");
        await Assert.That(result.Tips.Single().Title).IsEqualTo("Mehr zu Fuß");
        await Assert.That(result.Observations).IsEquivalentTo(rules.Observations);
        await Assert.That(result.DoctorHint).IsEqualTo(rules.DoctorHint);
        await Assert.That(result.Disclaimer).IsEqualTo(rules.Disclaimer);
    }

    [Test]
    public async Task Prompt_ContainsOnlyAggregates()
    {
        var generator = new FakeGenerator(FakeGenerator.Says(ModelAnswers.Good));

        await GenerateAsync(generator);

        var prompt = generator.Prompts.Single();
        var all = prompt.System + "\n" + prompt.User;
        await Assert.That(all).DoesNotContain(UserId);
        await Assert.That(all).DoesNotContain("@");
        await Assert.That(System.Text.RegularExpressions.Regex.IsMatch(all, @"\d{4}-\d{2}-\d{2}|\d{1,2}:\d{2}")).IsFalse();
        await Assert.That(prompt.User).Contains("\"anzahlMessungen\":8");
        await Assert.That(prompt.User).Contains("\"zeitraumTage\":30");
        await Assert.That(prompt.User).Contains("\"alter\":52");
        await Assert.That(prompt.User).Contains("\"bmi\":29.3");
    }

    [Test]
    [Arguments("kein json")]
    [Arguments("""{"tips":[]}""")]
    public async Task InvalidAnswer_IsRetriedOnce_ThenRulesAreUsed(string answer)
    {
        var generator = new FakeGenerator(FakeGenerator.Says(answer));

        var result = await GenerateAsync(generator);

        await Assert.That(generator.Prompts.Count).IsEqualTo(2);
        await Assert.That(result.Source).IsEqualTo("rules");
        await Assert.That(result.Tips).IsNotEmpty();
        await Assert.That(result.Observations.Last()).Contains("nicht verfügbar");
    }

    [Test]
    public async Task SecondAttempt_MaySucceed()
    {
        var generator = new FakeGenerator(FakeGenerator.Says("kaputt"), FakeGenerator.Says(ModelAnswers.Good));

        await Assert.That((await GenerateAsync(generator)).Source).IsEqualTo("model");
    }

    [Test]
    public async Task UnreachableModel_FallsBackToRules()
    {
        var generator = new FakeGenerator(_ => Task.FromException<string>(new HttpRequestException("verweigert")));

        var result = await GenerateAsync(generator);

        await Assert.That(result.Source).IsEqualTo("rules");
        await Assert.That(result.Observations.Last()).Contains("nicht verfügbar");
    }

    [Test]
    public async Task SlowModel_IsCutOff_ByTheTimeout()
    {
        var generator = new FakeGenerator(async token => { await Task.Delay(Timeout.Infinite, token); return ""; });

        var result = await GenerateAsync(generator, timeout: TimeSpan.FromMilliseconds(50));

        await Assert.That(result.Source).IsEqualTo("rules");
    }

    [Test]
    public async Task SevereReading_OrTooFewReadings_NeverAskTheModel()
    {
        var generator = new FakeGenerator(FakeGenerator.Says(ModelAnswers.Good));

        await GenerateAsync(generator, systolic: 186, diastolic: 112);
        await GenerateAsync(generator, count: 3);

        await Assert.That(generator.Prompts).IsEmpty();
    }
}

[Category("Unit")]
public class ModelAnswerValidatorTests
{
    private static bool Accepts(string json, string language = "de") => ModelAnswerValidator.TryParse(json, language, out _);

    [Test]
    public async Task GoodAnswer_IsAccepted() => await Assert.That(Accepts(ModelAnswers.Good)).IsTrue();

    [Test]
    [Arguments("Nimm am Morgen deine Tabletten und miss dann.")]
    [Arguments("Trinke jeden Tag mindestens zwei Liter am Stück.")]
    [Arguments("Iss mehr Lebensmittel mit viel Kalium und Gemüse.")]
    [Arguments("Versuche es mit Fasten an zwei Tagen in der Woche.")]
    [Arguments("Magnesium als Ergänzung kann dir und deinem Herz helfen.")]
    [Arguments("Das ist garantiert gut und heilt die Beschwerden.")]
    [Arguments("Dein Wert ist normal und du musst nichts ändern.")]
    [Arguments("Bei 168 mmHg ist das für dich und dein Alter in Ordnung.")]
    [Arguments("Geh nach dem Essen eine Runde um den Block und")]
    public async Task ForbiddenOrIncompleteText_IsRejected(string text)
        => await Assert.That(Accepts(ModelAnswers.Tip(text))).IsFalse();

    [Test]
    public async Task WrongLanguage_IsRejected()
    {
        await Assert.That(Accepts(ModelAnswers.Good, "en")).IsFalse();
        await Assert.That(Accepts(ModelAnswers.Tip("Take a short walk after your meals and use the stairs.", "Walk more"), "en")).IsTrue();
        await Assert.That(Accepts(ModelAnswers.Tip("Take a short walk after your meals and use the stairs.", "Walk more"))).IsFalse();
    }

    [Test]
    public async Task Structure_IsChecked()
    {
        var six = System.Text.Json.JsonSerializer.Serialize(new { tips = Enumerable.Repeat(new { title = "T", text = "Geh und lauf die Runde.", category = "lifestyle" }, 6) });
        await Assert.That(Accepts(six)).IsFalse();
        await Assert.That(Accepts(ModelAnswers.Tip("Geh und lauf die Runde.", category: "medizin"))).IsFalse();
        await Assert.That(Accepts(ModelAnswers.Tip("Geh und lauf die Runde.", new string('x', 61)))).IsFalse();
        await Assert.That(Accepts(ModelAnswers.Tip("Geh und " + new string('x', 240) + "."))).IsFalse();
        await Assert.That(Accepts("""{"tips":[{"title":"T"}]}""")).IsFalse();
        await Assert.That(Accepts("""{"observations":[]}""")).IsFalse();
        await Assert.That(Accepts("null")).IsFalse();
    }
}

[Category("Unit")]
public class LlmEndpointPolicyTests
{
    [Test]
    [Arguments(null)]
    [Arguments("http://localhost:1234/v1")]
    [Arguments("http://127.0.0.1:1234/v1")]
    [Arguments("http://[::1]:1234/v1")]
    public async Task LocalEndpoints_AreAllowedInProduction(string? endpoint)
        => await Assert.That(() => LlmEndpointPolicy.Validate(endpoint, allowRemote: false, isProduction: true)).ThrowsNothing();

    [Test]
    [Arguments("https://api.openai.com/v1")]
    [Arguments("http://192.168.1.20:1234/v1")]
    [Arguments("http://localhost.example.org/v1")]
    [Arguments("keine-adresse")]
    public async Task OtherEndpoints_StopTheStartInProduction(string endpoint)
        => await Assert.That(() => LlmEndpointPolicy.Validate(endpoint, allowRemote: false, isProduction: true)).Throws<InvalidOperationException>();

    [Test]
    public async Task ExplicitPermission_OrDevelopment_AllowsRemote()
    {
        await Assert.That(() => LlmEndpointPolicy.Validate("https://api.openai.com/v1", true, true)).ThrowsNothing();
        await Assert.That(() => LlmEndpointPolicy.Validate("https://api.openai.com/v1", false, false)).ThrowsNothing();
    }
}
