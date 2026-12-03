using System.Net;
using System.Text;
using System.Text.Json;
using CleanArchitecture.Application.Tips;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Tips;
using CleanArchitecture.Infrastructure.Insights;
using Microsoft.Extensions.DependencyInjection;

namespace CleanArchitecture.Tests;

[Category("Unit")]
public class OpenAiInsightGeneratorTests
{
    private static readonly InsightPrompt Prompt = new("Systemtext", "{\"anzahlMessungen\":8}", "de");

    private sealed class Server(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> answer) : HttpMessageHandler
    {
        public List<(Uri Uri, string Body, string? Authorization)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add((request.RequestUri!, body, request.Headers.Authorization?.ToString()));
            return await answer(request, cancellationToken);
        }
    }

    private static Server Answers(HttpStatusCode status, string content = "") => new((_, _) => Task.FromResult(new HttpResponseMessage(status)
    {
        Content = new StringContent(JsonSerializer.Serialize(new
        {
            id = "x", @object = "chat.completion", created = 1, model = "m",
            choices = new[] { new { index = 0, finish_reason = "stop", message = new { role = "assistant", content } } }
        }), Encoding.UTF8, "application/json")
    }));

    private static OpenAiInsightGenerator Create(HttpMessageHandler server, TimeSpan? timeout = null, string? apiKey = null)
        => new(new LlmOptions(new Uri("http://localhost:1234/v1"), "llama-test", apiKey), timeout ?? TimeSpan.FromSeconds(5), server);

    [Test]
    public async Task Sends_AStructuredRequest_ToTheConfiguredEndpoint_AndReturnsTheContent()
    {
        var server = Answers(HttpStatusCode.OK, ModelAnswers.Good);

        var answer = await Create(server).GenerateAsync(Prompt, CancellationToken.None);

        await Assert.That(answer).IsEqualTo(ModelAnswers.Good);
        var (uri, body, _) = server.Requests.Single();
        await Assert.That(uri.ToString()).IsEqualTo("http://localhost:1234/v1/chat/completions");
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        await Assert.That(root.GetProperty("model").GetString()).IsEqualTo("llama-test");
        await Assert.That(root.GetProperty("temperature").GetDouble()).IsEqualTo(0.2).Within(0.001);
        await Assert.That(root.GetProperty("response_format").GetProperty("type").GetString()).IsEqualTo("json_schema");
        await Assert.That(root.GetProperty("messages").GetArrayLength()).IsEqualTo(2);
        await Assert.That(body).Contains("Systemtext");
        await Assert.That(body).Contains("anzahlMessungen");
    }

    [Test]
    public async Task ConfiguredKey_IsSent()
    {
        var server = Answers(HttpStatusCode.OK, "x");

        await Create(server, apiKey: "test-schluessel").GenerateAsync(Prompt, CancellationToken.None);

        await Assert.That(server.Requests.Single().Authorization).IsEqualTo("Bearer test-schluessel");
    }

    [Test]
    public async Task ServerError_Throws_WithoutHiddenRetries()
    {
        var server = Answers(HttpStatusCode.InternalServerError);

        await Assert.That(async () => await Create(server).GenerateAsync(Prompt, CancellationToken.None)).Throws<Exception>();

        await Assert.That(server.Requests.Count).IsEqualTo(1);
    }

    [Test]
    public async Task RepeatedFailures_OpenTheCircuit_SoTheServerIsLeftAlone()
    {
        var server = Answers(HttpStatusCode.InternalServerError);
        var generator = Create(server);

        for (var i = 0; i < 8; i++)
        {
            try { await generator.GenerateAsync(Prompt, CancellationToken.None); }
            catch (Exception) { /* erwartet */ }
        }

        await Assert.That(server.Requests.Count).IsEqualTo(OpenAiInsightGenerator.FailuresBeforeBreak);
    }

    [Test]
    public async Task SlowServer_IsCutOff()
    {
        var server = new Server(async (_, token) => { await Task.Delay(Timeout.Infinite, token); return new HttpResponseMessage(); });

        await Assert.That(async () => await Create(server, TimeSpan.FromMilliseconds(100)).GenerateAsync(Prompt, CancellationToken.None))
            .Throws<Exception>();
    }

    [Test]
    [Arguments("http://localhost:1234/v1", false)]
    [Arguments("https://llm.example.org/v1", true)]
    public async Task Transport_NeverFollowsRedirects_AndBypassesProxiesLocally(string endpoint, bool useProxy)
    {
        using var handler = OpenAiInsightGenerator.CreateHandler(new Uri(endpoint));

        // Eine Weiterleitung könnte die Kennzahlen an einen anderen Rechner schicken.
        await Assert.That(handler.AllowAutoRedirect).IsFalse();
        await Assert.That(handler.UseProxy).IsEqualTo(useProxy);
    }

    [Test]
    [Arguments(null, null, false)]
    [Arguments("http://localhost:1234/v1", null, false)]
    [Arguments("http://localhost:1234/v1", "llama-test", true)]
    public async Task Registration_UsesTheClientOnlyWithEndpointAndModel(string? endpoint, string? model, bool expected)
    {
        var settings = new Dictionary<string, string>();
        if (endpoint is not null) settings["Llm:Endpoint"] = endpoint;
        if (model is not null) settings["Llm:Model"] = model;
        await using var factory = new ApiFactory(settings: settings);

        var generator = factory.Services.GetRequiredService<IInsightGenerator>();

        await Assert.That(generator is OpenAiInsightGenerator).IsEqualTo(expected);
    }
}

/// <summary>Nur lokal: <c>LMSTUDIO_URL=http://localhost:1234/v1 LMSTUDIO_MODEL=… dotnet test …</c> mit geladenem Modell.</summary>
[Category("Manual")]
public class LmStudioManualTests
{
    [Test]
    public async Task RealServer_AnswersWithTheRequestedStructure()
    {
        var url = Environment.GetEnvironmentVariable("LMSTUDIO_URL");
        var model = Environment.GetEnvironmentVariable("LMSTUDIO_MODEL");
        if (string.IsNullOrEmpty(url) || string.IsNullOrEmpty(model))
        {
            Skip.Test("LMSTUDIO_URL und LMSTUDIO_MODEL sind nicht gesetzt.");
        }

        var generator = new OpenAiInsightGenerator(new LlmOptions(new Uri(url!), model!, null), TimeSpan.FromSeconds(120));
        // Der echte Prompt: er nennt auch die Anzahl der Tipps, denn die Bibliothek reicht die Grenzen des Schemas
        // (minItems/maxItems) nur als Beschreibungstext weiter.
        var readings = Enumerable.Range(1, 14)
            .Select(i => new BloodPressure { Systolisch = 132 + i % 5, Diastolisch = 83 + i % 3, Pulse = 70, Oxygen = 97, DateTime = DateTime.UtcNow.AddDays(-i) })
            .ToList();
        var evaluation = TipRules.Evaluate(new TipInput(
            readings.Select(r => new TipReading(r.Systolisch, r.Diastolisch, r.DateTime)).ToList(), [], 27.5m));
        var prompt = InsightPromptBuilder.Build(evaluation, readings, 30, 52, 27.5m, "de");

        var answer = await generator.GenerateAsync(prompt, CancellationToken.None);

        using var json = JsonDocument.Parse(answer);
        await Assert.That(json.RootElement.GetProperty("tips").GetArrayLength()).IsBetween(1, 5);
        Console.WriteLine($"Antwort: {answer}");
        Console.WriteLine($"Besteht den Prüfer: {ModelAnswerValidator.TryParse(answer, "de", out _)}");
    }
}
