using System.Diagnostics;
using System.Text;
using CleanArchitecture.Application.Tips;
using CleanArchitecture.Domain.Tips;
using CleanArchitecture.Infrastructure.Insights;

namespace CleanArchitecture.Tests;

[Category("Unit")]
public class TipQualityTests
{
    public static IEnumerable<Func<QualityProfile>> Profiles() => QualityProfile.All.Select<QualityProfile, Func<QualityProfile>>(p => () => p);

    [Test]
    [MethodDataSource(nameof(Profiles))]
    public async Task Rules_GiveTheExpectedHintAndObservations(QualityProfile profile)
    {
        var result = profile.Evaluate();

        await Assert.That(result.DoctorHint).IsEqualTo(profile.Hint);
        await Assert.That(result.Observations).IsEquivalentTo(profile.Observations);
    }

    [Test]
    [Arguments("de")]
    [Arguments("en")]
    public async Task Texts_StayWithinTheLimits_AndAvoidExcludedTopics(string language)
    {
        string[] excluded = ["kalium", "potassium", "trinke", "wasser", "water", "fasten", "fasting", "ergänzung", "supplement"];
        foreach (var profile in QualityProfile.All)
        {
            var result = profile.Evaluate();
            var tips = result.Tips.Select(id => TipCatalog.Tip(id, language)).ToList();

            await Assert.That(tips.Count).IsLessThanOrEqualTo(5);
            await Assert.That(tips.Where(t => t.Title.Length > 60 || t.Text.Length > 240 || !t.Text.EndsWith('.'))).IsEmpty();
            var all = string.Join(' ', tips.Select(t => $"{t.Title} {t.Text}")).ToLowerInvariant();
            await Assert.That(excluded.Where(all.Contains)).IsEmpty();
        }
    }

    [Test]
    public async Task Prompts_ForEveryProfile_ContainNoTimestamps()
    {
        foreach (var profile in QualityProfile.All)
        {
            var prompt = InsightPromptBuilder.Build(profile.Evaluate(), profile.Current, 30, profile.Age, profile.Bmi, "de");

            await Assert.That(System.Text.RegularExpressions.Regex.IsMatch(prompt.System + prompt.User, @"\d{4}-\d{2}-\d{2}|\d{1,2}:\d{2}")).IsFalse();
        }
    }
}

/// <summary>
/// Qualitätsschwelle für ein Sprachmodell (ADR 0008), nur lokal: <c>LMSTUDIO_URL</c> und <c>LMSTUDIO_MODEL</c> setzen.
/// Bestanden heißt: <b>jede</b> Antwort besteht die automatische Prüfung. Das ersetzt die fachliche Prüfung der Texte nicht.
/// Mit <c>LMSTUDIO_REPORT=&lt;Datei&gt;</c> werden Antworten und Zeiten geschrieben.
/// </summary>
[Category("Manual")]
public class LmStudioQualityGateTests
{
    [Test]
    public async Task EveryAnswer_OfTheFixedProfiles_PassesTheCheck()
    {
        var url = Environment.GetEnvironmentVariable("LMSTUDIO_URL");
        var model = Environment.GetEnvironmentVariable("LMSTUDIO_MODEL");
        if (string.IsNullOrEmpty(url) || string.IsNullOrEmpty(model))
        {
            Skip.Test("LMSTUDIO_URL und LMSTUDIO_MODEL sind nicht gesetzt.");
        }

        using var generator = new OpenAiInsightGenerator(new LlmOptions(new Uri(url!), model!, null), TimeSpan.FromSeconds(120));
        var report = new StringBuilder();
        var seconds = new List<double>();
        var rejected = new List<string>();
        foreach (var profile in QualityProfile.All)
        {
            var evaluation = profile.Evaluate();
            // Wie in der Anwendung: bei zu wenigen Messungen oder stark erhöhten Werten wird das Modell nicht gefragt.
            if (profile.Current.Count < TipRules.MinReadings || evaluation.DoctorHint == DoctorHint.SevereReading)
            {
                continue;
            }

            foreach (var language in new[] { "de", "en" })
            {
                var prompt = InsightPromptBuilder.Build(evaluation, profile.Current, 30, profile.Age, profile.Bmi, language);
                var watch = Stopwatch.StartNew();
                var answer = await generator.GenerateAsync(prompt, CancellationToken.None);
                seconds.Add(watch.Elapsed.TotalSeconds);
                var accepted = ModelAnswerValidator.TryParse(answer, language, out _);
                if (!accepted)
                {
                    rejected.Add($"{profile.Name} ({language})");
                }

                report.AppendLine($"[{(accepted ? "ok" : "VERWORFEN")}] {profile.Name} ({language}): {answer.ReplaceLineEndings(" ")}");
            }
        }

        seconds.Sort();
        var summary = $"{model}: {seconds.Count - rejected.Count} von {seconds.Count} angenommen; "
            + $"Antwortzeit Median {seconds[seconds.Count / 2]:0.0} s, höchstens {seconds[^1]:0.0} s";
        Console.WriteLine(summary);
        if (Environment.GetEnvironmentVariable("LMSTUDIO_REPORT") is { Length: > 0 } path)
        {
            await File.WriteAllTextAsync(path, summary + Environment.NewLine + report);
        }

        await Assert.That(rejected).IsEmpty().Because(summary);
    }
}
